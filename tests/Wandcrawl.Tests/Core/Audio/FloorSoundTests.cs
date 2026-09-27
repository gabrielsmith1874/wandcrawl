using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Audio;

public class FloorSoundTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health>();

    [Fact]
    public void A_projectile_sounds_its_spells_impact_and_a_hit_on_a_body_and_a_quenched_trail_hisses()
    {
        var spells = Content.Base.Spells;
        List<SoundCue> Heard(ImpactKind kind, string spell, bool released = false)
        {
            var cues = new SoundCues();
            var id = spells.TryFind(spell, out var found) ? found : throw new ArgumentException(spell);
            cues.Raise(new Impact(kind, id, 30, 40, Released: released), spells[id], 10, 10);
            var heard = new List<SoundCue>();
            cues.TakeInto(heard);
            return heard;
        }

        Assert.Equal([SoundCue.Impact], Heard(ImpactKind.Wall, BaseSpells.SparkBolt));
        Assert.Equal([SoundCue.Bounce], Heard(ImpactKind.Bounce, BaseSpells.BouncingBurst));
        Assert.Equal([SoundCue.Bounce], Heard(ImpactKind.Wall, BaseSpells.BouncingBurst));
        Assert.Equal([SoundCue.Impact, SoundCue.Hit], Heard(ImpactKind.Enemy, BaseSpells.SparkBolt));
        Assert.Equal([SoundCue.Release, SoundCue.Hit], Heard(ImpactKind.Dummy, BaseSpells.SparkBolt, released: true));
        Assert.Equal([SoundCue.Release], Heard(ImpactKind.Wall, BaseSpells.BouncingBurst, released: true));
        Assert.Equal([SoundCue.Steam], Heard(ImpactKind.Quench, BaseSpells.SparkBolt));
        Assert.Equal([SoundCue.Ignite], Heard(ImpactKind.Kindle, BaseSpells.SparkBolt));
    }

    [Fact]
    public void Every_base_projectile_spell_has_an_impact_of_its_own()
    {
        var impacts = Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Projectile).Select(s => s.Impact).ToList();

        Assert.Equal(impacts.Count, impacts.Distinct().Count());
    }

    [Fact]
    public void Doors_sound_as_their_slabs_open_and_shut_under_the_lock_and_the_clear()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        var room = plan.Beyond(plan.Rooms[plan.Start].Doors[0]);
        var route = FloorRoute.Between(plan, plan.Start, room);
        var heard = new List<CueEvent>();
        while (!scene.Encounters.HasSpawned(room))
        {
            Assert.True(host.Tick < 3000, $"No enemies spawned in Room {room}.");
            host.Step(route.Next(scene.WizardPosition));
            scene.Cues.TakeInto(heard);
        }

        // The start Room's Door and the guarded Room's slid open on the way; only the one it came in by was open to shut.
        Assert.True(heard.Count(e => e.Cue == SoundCue.DoorOpen) >= 2);
        var shut = Assert.Single(heard, e => e.Cue == SoundCue.DoorShut);
        Assert.Equal(1, shut.Count);
        Assert.True(Math.Abs(shut.X) + Math.Abs(shut.Y) <= Floor.LockDepth + 60, $"The Door shut {shut.X}, {shut.Y} from the Wizard.");
        Assert.Contains(heard, e => e.Cue == SoundCue.Lock);

        host.Run(EncounterSystem.SpawnTicks);
        heard.Clear();
        scene.Cues.TakeInto(heard);
        foreach (ref var chunk in scene.World.Query(Enemies))
        {
            foreach (ref var body in chunk.GetSpan<Health>()[..chunk.Count])
            {
                body.Points = 0;
            }
        }

        host.Step();
        scene.Cues.TakeInto(heard);

        Assert.Contains(heard, e => e.Cue == SoundCue.Clear);
        Assert.Equal(1, Assert.Single(heard, e => e.Cue == SoundCue.DoorOpen).Count);
        Assert.DoesNotContain(heard, e => e.Cue == SoundCue.DoorShut);
    }

    [Fact]
    public void The_music_thickens_with_the_enemies_left_and_the_drips_follow_the_room_kind()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        host.Step();
        Assert.Equal(0, scene.Mood.Combat);
        Assert.Equal(Content.Base.RoomKinds[plan.Rooms[plan.Start].Kind].Drips, scene.Mood.Drips);

        var room = plan.Beyond(plan.Rooms[plan.Start].Doors[0]);
        var route = FloorRoute.Between(plan, plan.Start, room);
        while (!scene.Encounters.HasSpawned(room))
        {
            host.Step(route.Next(scene.WizardPosition));
        }

        host.Run(EncounterSystem.SpawnTicks);
        var full = scene.Mood.Combat;
        Assert.InRange(full, 1, 100);
        Assert.Equal(Content.Base.RoomKinds[plan.Rooms[room].Kind].Drips, scene.Mood.Drips);

        Slay(scene, allBut: 1);
        host.Step();
        Assert.InRange(scene.Mood.Combat, 1, full - 1);

        host.Run(FloorScene.KillHitstop);
        Slay(scene, allBut: 0);
        host.Step();
        Assert.Equal(0, scene.Mood.Combat);
    }

    [Fact]
    public void Fire_near_the_wizard_crackles_louder_than_none()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        host.Run(30);
        var calm = scene.Mood.Crackle;
        var at = scene.WizardPosition;

        // An oil slick set alight burns for a while.
        for (var y = -20; y < 20; y++)
        {
            for (var x = 40; x < 80; x++)
            {
                scene.Layer.Place(at.CellX + x, at.CellY + y, (x + y) % 9 == 0 ? MaterialId.Fire : MaterialId.Oil);
            }
        }

        host.Run(30);

        Assert.True(scene.Mood.Crackle > calm, $"Crackle {scene.Mood.Crackle} by a fire, {calm} without.");
    }

    /// <summary>Takes the Health of every enemy but <paramref name="allBut"/>.</summary>
    private static void Slay(FloorScene scene, int allBut)
    {
        var left = allBut;
        foreach (ref var chunk in scene.World.Query(Enemies))
        {
            foreach (ref var body in chunk.GetSpan<Health>()[..chunk.Count])
            {
                if (left-- <= 0)
                {
                    body.Points = 0;
                }
            }
        }
    }
}
