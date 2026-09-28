using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Enemies;

public class BossTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private static EnemyKindId Mother => Arena.Kind(EnemyKind.BroodMother);

    private static BroodBrain Brain => (BroodBrain)Content.Base.Enemies[Mother].Brain;

    private static int Rise => Content.Base.Enemies[Mother].RiseTicks;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_exit_room_of_floor_1_is_guarded_by_the_brood_mother_alone_and_no_encounter_rolls_a_boss(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck);
        var plan = scene.Floor.Plan;

        Assert.Equal([Mother], scene.Encounters.Roster(plan.Exit));
        Assert.True(scene.Floor.IsGuarded(plan.Exit));
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            Assert.DoesNotContain(scene.Encounters.Roster(room.Index), k => Content.Base.Enemies[k].IsBoss);
        }
    }

    [Fact]
    public void A_floor_with_no_boss_of_its_own_keeps_a_plain_exit()
    {
        var content = NoBoss.On(2);
        var plan = FloorPlan.Generate(7, content, depth: 2);
        var floor = new Floor(plan, 2);
        using var layer = new MaterialLayer(1);

        new EncounterSystem(default, layer, new Rng(1)).Begin(floor, content);

        Assert.False(floor.IsGuarded(plan.Exit));
        Assert.False(floor.IsGuarded(plan.Start));
        Assert.True(floor.IsGuarded(plan.Rooms.First(r => r.Index != plan.Start && r.Index != plan.Exit).Index));
    }

    [Fact]
    public void Entering_the_boss_room_locks_its_doors_and_the_brood_mother_rises_behind_its_telegraph_at_open_floor()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var exit = scene.Floor.Plan.Exit;

        IntoBossRoom(host, scene);

        Assert.All(scene.Floor.Plan.Rooms[exit].Doors, d => Assert.Equal(DoorState.Locked, scene.Floor.DoorAt(d)));
        var (at, boss, _) = Assert.Single(Bodies(scene.World));
        Assert.Equal((Mother, exit, false), (boss.Kind, boss.Room, boss.Active));
        Assert.True(Body.Fits(scene.Layer, at, Content.Base.Enemies[Mother].Radius));
        host.Run(Rise);
        Assert.True(Assert.Single(Bodies(scene.World)).Enemy.Active);
        Assert.Equal(100, scene.Mood.Combat);
    }

    [Fact]
    public void The_exit_stairs_lead_nowhere_while_the_boss_lives_or_falls_and_down_once_it_has_fallen()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        IntoBossRoom(host, scene);
        var landing = plan.ShapeOf(plan.Exit).Landing.Center;

        MoveWizard(scene, landing.X, landing.Y);
        host.Run(10);
        Assert.Equal((false, 0), (scene.Floor.Reached, scene.Cleared));

        host.Run(Rise);
        Slay(scene.World, e => e.Kind == Mother);
        host.Run((EncounterSystem.BossFallTicks / 2) + FloorScene.KillHitstop);
        MoveWizard(scene, landing.X, landing.Y);
        host.Step();
        Assert.True(scene.Floor.IsGuarded(plan.Exit), "The Boss Room opened before its Boss had fallen.");
        Assert.False(scene.Floor.Reached);

        host.Run((EncounterSystem.BossFallTicks / 2) + FloorScene.KillHitstop);
        MoveWizard(scene, landing.X, landing.Y);
        host.Step();

        Assert.False(scene.Floor.IsGuarded(plan.Exit));
        Assert.True(scene.Floor.Reached);
        Assert.True(scene.Cleared > 0);
    }

    [Fact]
    public void The_brood_mother_rears_then_bursts_rings_of_shots_that_leave_its_gap_open()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.BroodMother, -50, 0);
        Opening(arena, boss, round: 0);
        var enemy = arena.World.Get<Enemy>(boss);
        Assert.Equal(BroodBrain.Rear, enemy.Phase);
        var gap = enemy.AimX;

        var waves = new List<List<Shot>>();
        for (var t = 0; t < Brain.RearTicks + (Brain.Waves * Brain.WaveTicks) + 2; t++)
        {
            arena.Step();
            var fresh = Shots(arena.World).Where(s => s.Age == 1).ToList();
            if (fresh.Count > 0)
            {
                waves.Add(fresh);
            }
        }

        Assert.Equal(Brain.Waves, waves.Count);
        foreach (var wave in waves)
        {
            Assert.InRange(wave.Count, Brain.RingShots - Brain.GapShots - 1, Brain.RingShots - 2);
            var gapWidth = Brain.GapShots * Turns.Whole / Brain.RingShots;
            Assert.All(wave, s => Assert.True(Apart(IntMath.Angle(s.Vx, s.Vy), gap) * 2 >= gapWidth - 2, $"A Shot flew into the gap at {gap}."));
        }

        Assert.NotEqual(IntMath.Angle(waves[0][0].Vx, waves[0][0].Vy), IntMath.Angle(waves[1][0].Vx, waves[1][0].Vy));
    }

    [Fact]
    public void The_same_seed_bursts_the_same_rings_and_lobs()
    {
        static List<(int, int, int, int)> Fight()
        {
            using var arena = new Arena();
            var boss = arena.Spawn(EnemyKind.BroodMother, -50, 0);
            var seen = new List<(int, int, int, int)>();
            for (var round = 0; round < 3; round++)
            {
                Opening(arena, boss, round);
                for (var t = 0; t < 160; t++)
                {
                    arena.Step();
                    arena.WizardHealth.Points = 10;
                    arena.World.Query(new QueryDescription().WithAll<Shot, Position>(), (ref Shot s, ref Position p) => seen.Add((s.Vx, s.Vy, p.X, p.Y)));
                    arena.World.Query(new QueryDescription().WithAll<Lob, Position>(), (ref Lob l, ref Position p) => seen.Add((l.ToX, l.ToY, p.X, p.Y)));
                }
            }

            return seen;
        }

        var first = Fight();

        Assert.NotEmpty(first);
        Assert.Equal(first, Fight());
    }

    [Fact]
    public void The_brood_mother_heaves_then_lobs_oil_that_lands_round_the_wizard_hurts_it_and_slows_it_but_never_coats_a_wall()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.BroodMother, -50, 0);
        MoveTo(arena, Arena.WallX - 6, 0);
        Opening(arena, boss, round: 2);
        Assert.Equal(BroodBrain.Heave, arena.World.Get<Enemy>(boss).Phase);

        arena.Step(Brain.HeaveTicks);
        var lobs = new List<Lob>();
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => lobs.Add(l));
        Assert.Equal(Brain.LobCount, lobs.Count);
        var wizard = arena.World.Get<Position>(arena.TheWizard);
        Assert.Contains(lobs, l => (l.ToX, l.ToY) == (wizard.X, wizard.Y));
        var health = arena.WizardHealth.Points;

        arena.Step(Brain.LobFlight);

        Assert.Empty(Lobs(arena.World));
        Assert.True(arena.WizardHealth.Points < health, "A Lob landing on the Wizard did not hurt it.");
        var oil = 0;
        for (var y = -60; y <= 60; y++)
        {
            for (var x = -60; x < 64; x++)
            {
                Assert.True(arena.Layer.TryGetCell(x, y, out var cell));
                if (x >= Arena.WallX)
                {
                    Assert.Equal(MaterialId.Masonry, cell.Material);
                }
                else
                {
                    oil += cell.Material == MaterialId.Oil ? 1 : 0;
                }
            }
        }

        Assert.True(oil > Brain.LobOil, $"Only {oil} Cells of oil were splashed.");
        Assert.True(FootingCatalog.At(arena.Layer, wizard.CellX, wizard.CellY).SpeedPercent < 100);
    }

    [Fact]
    public void A_lob_passes_the_wizard_while_it_vanishes_in_a_blink()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.BroodMother, -50, 0);
        Opening(arena, boss, round: 2);
        arena.Step(Brain.HeaveTicks + Brain.LobFlight - 4);
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => (l.ToX, l.ToY) = (0, 0));
        MoveTo(arena, 0, 0);

        arena.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge));
        arena.Step(3);

        Assert.Empty(Lobs(arena.World));
        Assert.Equal(10, arena.WizardHealth.Points);
    }

    [Fact]
    public void The_brood_mother_summons_its_brood_behind_the_spawn_telegraph_and_never_more_than_it_allows()
    {
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);
        host.Run(Rise);
        var most = 0;
        for (var summon = 0; summon < 4; summon++)
        {
            var boss = Entities(scene.World).First(e => scene.World.Get<Enemy>(e).Kind == Mother);
            ref var mother = ref scene.World.Get<Enemy>(boss);
            (mother.Phase, mother.Round, mother.Cooldown) = (BroodBrain.Crawl, 1, 1);
            var before = Bodies(scene.World).Count(b => b.Enemy.Kind != Mother);
            host.Run(Brain.ShudderTicks + 1);
            KeepAlive(scene);

            var brood = Bodies(scene.World).Where(b => b.Enemy.Kind != Mother).ToList();
            if (summon == 0)
            {
                Assert.Equal(Brain.Adds.Count, brood.Count - before);
                Assert.All(brood, b => Assert.Equal(Enemy.Spawning, b.Enemy.Phase));
                Assert.All(brood, b => Assert.Contains(Content.Base.Enemies[b.Enemy.Kind].Id, Brain.Adds));

                // Worth no Gold, so a Boss left alive cannot be farmed for its brood.
                Assert.All(brood, b => Assert.Equal(0, b.Enemy.Gold));
            }

            most = Math.Max(most, brood.Count);
            Assert.True(brood.Count <= Brain.MostAdds, $"{brood.Count} adds, more than {Brain.MostAdds}.");
        }

        Assert.Equal(Brain.MostAdds, most);
    }

    [Fact]
    public void Wand_casts_slay_the_brood_mother_its_brood_dies_with_it_and_the_room_opens()
    {
        // Two Spark Bolts: the fall's tick count holds exactly two kill Hitstops, the Boss's and its brood's.
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: [BaseSpells.SparkBolt, BaseSpells.SparkBolt]));
        var scene = (FloorScene)host.Scene;
        var exit = scene.Floor.Plan.Exit;
        IntoBossRoom(host, scene);
        host.Run(Rise);
        var heard = new List<CueEvent>();
        scene.Cues.TakeInto(heard);
        heard.Clear();
        var boss = Entities(scene.World).First(e => scene.World.Get<Enemy>(e).Kind == Mother);
        var seenAdds = false;

        while (scene.World.IsAlive(boss))
        {
            Assert.True(host.Tick < 20_000, "The Brood Mother outlived the Wand.");
            KeepAlive(scene);
            var at = scene.World.Get<Position>(boss);
            var feet = scene.WizardPosition;
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, (short)IntMath.Angle(at.X - feet.X, at.Y - feet.Y)));
            seenAdds |= Bodies(scene.World).Any(b => b.Enemy.Kind != Mother);
            scene.Cues.TakeInto(heard);
        }

        // A Shot still in flight could knock the Wizard during the fall and add its own Hitstop.
        scene.World.Get<Health>(Wizard(scene.World)).Grace = EncounterSystem.BossFallTicks * 2;
        host.Run(EncounterSystem.BossFallTicks + (2 * FloorScene.KillHitstop) + 2);
        scene.Cues.TakeInto(heard);

        Assert.True(seenAdds, "The Brood Mother never summoned its brood.");
        Assert.Empty(Bodies(scene.World));
        Assert.False(scene.Floor.IsGuarded(exit));
        Assert.All(scene.Floor.Plan.Rooms[exit].Doors, d => Assert.Equal(DoorState.Open, scene.Floor.DoorAt(d)));
        Assert.Contains(heard, e => e.Cue == SoundCue.BossSlain);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossRoar);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossRing);
        Assert.Equal(0, scene.Mood.Combat);
    }

    [Fact]
    public void The_boss_bar_shows_its_name_at_the_top_of_the_screen_and_is_marked_still()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, TestArt.Atlas, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);
        host.Run(Rise);
        var frame = Framebuffer.CreateWorld();

        scene.Present(frame, 0, 0, 128);

        var top = Enumerable.Range(0, 30).SelectMany(y => Enumerable.Range(frame.Width / 2 - 60, 120).Select(x => frame[x, y])).ToList();
        Assert.Contains(top, p => p.R == UiDraw.Gold.R && p.G == UiDraw.Gold.G && p.B == UiDraw.Gold.B);
        Assert.Equal(255, frame[frame.Width / 2, 20].A);
    }

    [Fact]
    public void While_the_brood_mother_drops_in_the_wizard_is_held_and_cannot_cast_then_walks_free_once_it_lands()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);
        var held = scene.WizardPosition;
        var push = new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.Cast | InputActions.Dodge | InputActions.Edit | InputActions.Map);

        for (var i = 0; i < Rise - 1; i++)
        {
            host.Step(push);
        }

        Assert.True(scene.Introducing);
        Assert.Equal(held, scene.WizardPosition);
        Assert.Equal(0, scene.World.CountEntities(new QueryDescription().WithAll<Projectile>()));
        Assert.False(scene.Editor.IsOpen || scene.Map.IsOpen);

        host.Step(push);
        Assert.False(scene.Introducing);
        Assert.True(Assert.Single(Bodies(scene.World)).Enemy.Active);
        host.Run(5);
        host.Step(push);
        host.Run(WizardSystem.VanishTicks);
        Assert.NotEqual(held, scene.WizardPosition);
    }

    [Theory]
    [InlineData(InputActions.Confirm)]
    [InlineData(InputActions.PointerPressed)]
    public void A_confirm_or_click_skips_the_boss_intro_to_its_landing_which_still_lands_and_roars(InputActions skip)
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);
        host.Run(10);
        var heard = new List<CueEvent>();
        scene.Cues.TakeInto(heard);
        heard.Clear();

        host.Step(new TickInput(0, 0, 0, 0, skip));
        host.Run(BossIntro.Land - 1);
        Assert.True(scene.Introducing);
        host.Step();
        scene.Cues.TakeInto(heard);

        Assert.False(scene.Introducing);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossLand);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossRoar);
    }

    [Fact]
    public void Space_pressed_to_roll_as_the_doors_lock_never_skips_the_boss_intro()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);

        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm | InputActions.Dodge));
        host.Run(BossIntro.Land);

        Assert.True(scene.Introducing);
    }

    [Fact]
    public void The_boss_intro_draws_the_bosss_name_in_letterbox_bars_and_hides_the_health_bar_until_it_lands()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, TestArt.Atlas, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        IntoBossRoom(host, scene);
        host.Run(Rise - BossIntro.Roar);
        var frame = Framebuffer.CreateWorld();

        scene.Present(frame, 0, 0, Motion.Full);

        Assert.All(Enumerable.Range(0, frame.Width), x => Assert.Equal((UiDraw.Shadow.R, UiDraw.Shadow.G, UiDraw.Shadow.B), (frame[x, 0].R, frame[x, 0].G, frame[x, 0].B)));
        Assert.All(Enumerable.Range(0, frame.Width), x => Assert.Equal(UiDraw.Shadow.B, frame[x, frame.Height - 1].B));
        var title = Enumerable.Range(frame.Height - 60, 60).SelectMany(y => Enumerable.Range(frame.Width / 2 - 80, 160).Select(x => frame[x, y])).ToList();
        Assert.Contains(title, p => p.R == UiDraw.Gold.R && p.G == UiDraw.Gold.G && p.B == UiDraw.Gold.B);
        Assert.Equal(255, frame[frame.Width / 2, 2].A);
        var top = Enumerable.Range(0, 30).SelectMany(y => Enumerable.Range(frame.Width / 2 - 60, 120).Select(x => frame[x, y])).ToList();
        Assert.DoesNotContain(top, p => p.R == UiDraw.Gold.R && p.G == UiDraw.Gold.G && p.B == UiDraw.Gold.B);
    }

    [Fact]
    public void The_view_holds_on_the_boss_room_through_the_intro_then_follows_the_wizard_in_the_fight()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        scene.Settings = new Settings { ShakePercent = 0 };
        IntoBossRoom(host, scene);
        var frame = Framebuffer.CreateWorld();
        var bounds = scene.Floor.Plan.Rooms[scene.Floor.Plan.Exit].Bounds;
        var centered = (((bounds.Left + bounds.Right + 1) / 2) - (frame.Width / 2), ((bounds.Top + bounds.Bottom + 1) / 2) - (frame.Height / 2));

        host.Run(Rise - 1);
        host.Render(frame);
        Assert.True(scene.Introducing);
        Assert.Equal(centered, (scene.View.Left, scene.View.Top));

        for (var i = 0; i < 90; i++)
        {
            KeepAlive(scene);
            host.Step();
        }

        host.Render(frame);
        Assert.Equal((scene.WizardPosition.CellX - (frame.Width / 2), scene.WizardPosition.CellY - (frame.Height / 2)), (scene.View.Left, scene.View.Top));
        Assert.NotEqual(centered, (scene.View.Left, scene.View.Top));
    }

    [Fact]
    public void A_boss_fight_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(3, Content.Base, workers: 1, deck: BaseSpells.StartingDeck));
        using var four = new SimulationHost(new FloorScene(3, Content.Base, workers: 4, deck: BaseSpells.StartingDeck));
        var (a, b) = ((FloorScene)one.Scene, (FloorScene)four.Scene);
        IntoBossRoom(one, a);
        IntoBossRoom(four, b);
        var (pilotA, pilotB) = (new FloorPilot(), new FloorPilot());
        for (var i = 0; i < 900; i++)
        {
            one.Step(pilotA.Next(a.Floor, a.World, a.WizardPosition));
            four.Step(pilotB.Next(b.Floor, b.World, b.WizardPosition));
            if (i % 50 == 0)
            {
                Assert.Equal(one.StateHash(), four.StateHash());
            }
        }

        Assert.True(Shots(a.World).Count > 0 || a.Encounters.HasSpawned(a.Floor.Plan.Exit));
        Assert.Equal(one.StateHash(), four.StateHash());
    }

    /// <summary>Sets the Wizard down in the middle of the exit Room, whose Doors lock, and steps until its Boss begins to rise.</summary>
    internal static void IntoBossRoom(SimulationHost host, FloorScene scene)
    {
        host.Step();
        var (x, y) = scene.Floor.Plan.ShapeOf(scene.Floor.Plan.Exit).Center;
        MoveWizard(scene, x, y - RoomShape.MiddleHalf);
        while (!scene.Encounters.HasSpawned(scene.Floor.Plan.Exit))
        {
            Assert.True(host.Tick < 20, "The Boss never began to rise.");
            host.Step();
        }
    }

    private static void MoveWizard(FloorScene scene, int x, int y)
    {
        scene.Layer.SetFocus(x, y);
        (x, y) = Body.NearestFit(scene.Layer, x, y, WizardSystem.Radius);
        scene.World.Get<Position>(Wizard(scene.World)) = Position.FromCells(x, y);
    }

    /// <summary>Puts the Boss in the arena past its Opening, about to start attack <paramref name="round"/> of its turn.</summary>
    private static void Opening(Arena arena, Entity boss, int round)
    {
        ref var enemy = ref arena.World.Get<Enemy>(boss);
        (enemy.Phase, enemy.Round, enemy.Cooldown) = (BroodBrain.Crawl, round, 1);
        arena.Step();
    }

    private static void MoveTo(Arena arena, int x, int y) => arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(x, y);

    private static void KeepAlive(FloorScene scene)
    {
        ref var health = ref scene.World.Get<Health>(Wizard(scene.World));
        health.Points = health.Max;
    }

    private static void Slay(World world, Func<Enemy, bool> which)
    {
        foreach (var entity in Entities(world))
        {
            if (which(world.Get<Enemy>(entity)))
            {
                world.Get<Health>(entity).Points = 0;
            }
        }
    }

    private static int Apart(int a, int b)
    {
        var off = Math.Abs(a - b) % Turns.Whole;
        return Math.Min(off, Turns.Whole - off);
    }

    private static List<Entity> Entities(World world)
    {
        var all = new List<Entity>();
        world.Query(Enemies, entity => all.Add(entity));
        return all;
    }

    private static List<(Position At, Enemy Enemy, Health Health)> Bodies(World world)
    {
        var all = new List<(Position, Enemy, Health)>();
        world.Query(Enemies, (ref Position at, ref Enemy enemy, ref Health health) => all.Add((at, enemy, health)));
        return all;
    }

    private static List<Shot> Shots(World world)
    {
        var all = new List<Shot>();
        world.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => all.Add(s));
        return all;
    }

    private static List<Lob> Lobs(World world)
    {
        var all = new List<Lob>();
        world.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => all.Add(l));
        return all;
    }

    private static Entity Wizard(World world)
    {
        var found = new List<Entity>();
        world.Query(new QueryDescription().WithAll<Wizard>(), entity => found.Add(entity));
        return Assert.Single(found);
    }
}
