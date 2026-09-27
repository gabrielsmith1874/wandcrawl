using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core;

/// <summary>Game feel: Hitstop and slow motion in the simulation, the lean, the shake and the flashes in presentation only.</summary>
public class FeelTests
{
    private const short East = 1024;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();
    private static readonly TickInput Walk = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);

    [Fact]
    public void Slaying_an_enemy_holds_the_world_still_for_a_hitstop()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        FightFirstGuardedRoom(host, scene);
        scene.World.Get<Health>(Bodies(scene.World)[0]).Points = 0;
        host.Step();
        Assert.Equal(1, scene.Slain);

        AssertHeld(host, scene, FloorScene.KillHitstop);
    }

    [Fact]
    public void A_blow_that_knocks_the_wizard_holds_the_world_longer()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        FightFirstGuardedRoom(host, scene);
        scene.World.Get<Position>(Bodies(scene.World)[0]) = scene.WizardPosition with { X = scene.WizardPosition.X + (3 * Position.SubCells) };
        host.Step();
        Assert.True(scene.Health.Points < scene.Health.Max);

        AssertHeld(host, scene, FloorScene.HurtHitstop);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_dodge_pressed_during_a_hitstop_starts_its_blink_on_the_first_tick_the_world_moves_again(bool kill)
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        FightFirstGuardedRoom(host, scene);
        var enemy = Bodies(scene.World)[0];
        if (kill)
        {
            scene.World.Get<Health>(enemy).Points = 0;
        }
        else
        {
            scene.World.Get<Position>(enemy) = scene.WizardPosition with { X = scene.WizardPosition.X + (3 * Position.SubCells) };
        }

        host.Step();
        var hitstop = kill ? FloorScene.KillHitstop : FloorScene.HurtHitstop;
        Assert.Equal(kill, scene.Slain == 1);
        Assert.Equal(kill, scene.Health.Points == scene.Health.Max);

        host.Step(new TickInput(0, 0, 0, 0, InputActions.Dodge, East));
        host.Run(hitstop - 1);
        Assert.False(TheWizard(scene).Vanished);

        host.Step();
        Assert.Equal(WizardSystem.VanishTicks, TheWizard(scene).Blink);
    }

    [Fact]
    public void Clearing_a_room_slows_time_after_its_hitstop_then_it_climbs_back_to_full_speed()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        FightFirstGuardedRoom(host, scene);
        foreach (var body in Bodies(scene.World))
        {
            scene.World.Get<Health>(body).Points = 0;
        }

        host.Step();
        Assert.Equal(TimeScale.FullPercent, scene.TimeScale.Percent);
        host.Run(FloorScene.KillHitstop);
        Assert.Equal(FloorScene.ClearSlowPercent, scene.TimeScale.Percent);

        var last = scene.TimeScale.Percent;
        for (var i = 0; i < FloorScene.ClearSlowTicks; i++)
        {
            host.Step();
            Assert.True(scene.TimeScale.Percent >= last, $"The Time Scale fell back to {scene.TimeScale.Percent}%.");
            last = scene.TimeScale.Percent;
        }

        Assert.Equal(TimeScale.FullPercent, last);
    }

    [Theory]
    [InlineData(Framebuffer.WorldWidth - 1, Framebuffer.WorldHeight / 2, 1, 0)]
    [InlineData(0, Framebuffer.WorldHeight / 2, -1, 0)]
    [InlineData(Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight - 1, 0, 1)]
    [InlineData(Framebuffer.WorldWidth / 2, 0, 0, -1)]
    public void The_view_leans_slightly_toward_the_pointer_and_settles_back_when_it_returns(int pointerX, int pointerY, int signX, int signY)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        room.Settings = new Settings { ShakePercent = 0 };
        var frame = Framebuffer.CreateWorld();
        host.Step();
        host.Render(frame);
        var still = room.View;

        for (var i = 0; i < 60; i++)
        {
            host.Step(TickInput.Idle with { PointerX = (short)pointerX, PointerY = (short)pointerY });
        }

        host.Render(frame);
        var (dx, dy) = (room.View.Left - still.Left, room.View.Top - still.Top);
        Assert.Equal(signX, Math.Sign(dx));
        Assert.Equal(signY, Math.Sign(dy));
        Assert.InRange(Math.Abs(dx), 0, (Framebuffer.WorldWidth / 16) + 1);
        Assert.InRange(Math.Abs(dy), 0, (Framebuffer.WorldHeight / 16) + 1);

        host.Run(60);
        host.Render(frame);
        Assert.Equal(still, room.View);
    }

    [Fact]
    public void The_view_eases_toward_the_pointer_rather_than_jumping()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        room.Settings = new Settings { ShakePercent = 0 };
        var frame = Framebuffer.CreateWorld();
        host.Step();
        host.Render(frame);
        var still = room.View.Left;
        var right = TickInput.Idle with { PointerX = Framebuffer.WorldWidth - 1 };

        host.Step(right);
        host.Render(frame);
        var first = room.View.Left - still;
        for (var i = 0; i < 60; i++)
        {
            host.Step(right);
        }

        host.Render(frame);
        Assert.InRange(first, 1, ((room.View.Left - still) / 3) - 1);
    }

    [Fact]
    public void A_cast_never_moves_the_view()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var frame = Framebuffer.CreateWorld();
        host.Step();
        host.Render(frame);
        var still = room.View;

        host.Step(TickInput.Idle with { Actions = InputActions.Cast, Aim = East });
        host.Render(frame);

        Assert.Equal(still, room.View);
    }

    [Fact]
    public void Where_the_pointer_stands_never_changes_the_simulation()
    {
        using var centered = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        using var cornered = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        for (var i = 0; i < 120; i++)
        {
            centered.Step(Walk with { PointerX = Framebuffer.WorldWidth / 2, PointerY = Framebuffer.WorldHeight / 2 });
            cornered.Step(Walk with { PointerX = (short)(i % 2 * Framebuffer.WorldWidth), PointerY = (short)(i % 3 * 100) });
        }

        Assert.Equal(centered.StateHash(), cornered.StateHash());
    }

    [Fact]
    public void A_blow_shakes_the_view_only_as_far_as_the_shake_setting_allows()
    {
        var views = new List<Camera>[2];
        foreach (var (shake, i) in new[] { (100, 0), (0, 1) })
        {
            using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
            var scene = (FloorScene)host.Scene;
            scene.Settings = new Settings { ShakePercent = shake };
            FightFirstGuardedRoom(host, scene);
            scene.World.Get<Position>(Bodies(scene.World)[0]) = scene.WizardPosition with { X = scene.WizardPosition.X + (3 * Position.SubCells) };
            var frame = Framebuffer.CreateWorld();
            views[i] = [];
            for (var t = 0; t < 20; t++)
            {
                host.Step();
                host.Render(frame);
                views[i].Add(scene.View);
            }
        }

        Assert.Contains(views[0].Zip(views[1]), pair => pair.First != pair.Second);
        Assert.Single(views[1].Take(FloorScene.HurtHitstop).Distinct());
    }

    [Fact]
    public void Turning_flashes_off_changes_only_the_frames_that_flash()
    {
        var frames = new Framebuffer[2, 2];
        foreach (var (flashes, i) in new[] { (true, 0), (false, 1) })
        {
            using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
            var room = (RoomScene)host.Scene;
            room.Settings = new Settings { Flashes = flashes };
            host.Step();
            host.Render(frames[i, 0] = Framebuffer.CreateWorld());
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, East));
            host.Render(frames[i, 1] = Framebuffer.CreateWorld());
        }

        Assert.True(frames[0, 0].PixelsEqual(frames[1, 0]));
        Assert.False(frames[0, 1].PixelsEqual(frames[1, 1]));
    }

    /// <summary>Asserts the world holds still, the Wizard walking in place, for <paramref name="ticks"/> ticks, then moves again.</summary>
    private static void AssertHeld(SimulationHost host, FloorScene scene, int ticks)
    {
        var (at, cells) = (scene.WizardPosition, scene.Layer.Hash());
        for (var i = 0; i < ticks; i++)
        {
            host.Step(Walk);
            Assert.Equal((at, cells), (scene.WizardPosition, scene.Layer.Hash()));
        }

        host.Step(Walk);
        Assert.NotEqual(at, scene.WizardPosition);
    }

    /// <summary>Walks into the start Room's first neighbor until its enemies spawn, then waits out their spawn Telegraph.</summary>
    private static void FightFirstGuardedRoom(SimulationHost host, FloorScene scene)
    {
        var plan = scene.Floor.Plan;
        var room = plan.Beyond(plan.Rooms[plan.Start].Doors[0]);
        var route = FloorRoute.Between(plan, plan.Start, room);
        while (!scene.Encounters.HasSpawned(room))
        {
            Assert.True(host.Tick < 3000, $"No enemies spawned in Room {room}.");
            host.Step(route.Next(scene.WizardPosition));
        }

        host.Run(EncounterSystem.SpawnTicks);
    }

    private static Wizard TheWizard(FloorScene scene)
    {
        var found = new List<Wizard>();
        scene.World.Query(new QueryDescription().WithAll<Wizard>(), (ref Wizard w) => found.Add(w));
        return Assert.Single(found);
    }

    private static List<Entity> Bodies(World world)
    {
        var all = new List<Entity>();
        world.Query(Enemies, (Entity entity) => all.Add(entity));
        return all;
    }
}
