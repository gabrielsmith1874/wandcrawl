using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Tests.Core.Rendering;

public class EffectsTests
{
    private const int Sub = Position.SubCells;

    [Fact]
    public void Motes_and_bursts_are_gone_after_their_life()
    {
        var effects = new Effects(1);
        effects.Mote(MoteKind.Ember, EffectLook.Fire, 10 * Sub, 10 * Sub, 0, 0, 0, 0, 5);
        effects.Burst(EffectLook.Fire, 10 * Sub, 10 * Sub, 0, 6, 3, BurstParts.Core);

        Step(effects, 2);
        Assert.Equal((1, 1), (effects.Count, effects.Bursts));

        Step(effects, 3);
        Assert.Equal((0, 0), (effects.Count, effects.Bursts));
    }

    [Fact]
    public void A_full_pool_drops_new_motes_and_thins_what_is_sprayed_as_it_fills()
    {
        var effects = new Effects(1);
        for (var i = 0; i < Effects.Capacity * 3 / 4; i++)
        {
            effects.Mote(MoteKind.Ember, EffectLook.Fire, 0, 0, 0, 0, 0, 0, 100);
        }

        effects.Spray(MoteKind.Spark, EffectLook.Fire, 0, 0, 0, 100, 200, 0, Turns.Whole, 100);
        Assert.Equal((Effects.Capacity * 3 / 4) + 100, effects.Count);

        var before = effects.Count;
        effects.Spray(MoteKind.Spark, EffectLook.Fire, 0, 0, 0, 100, 200, 0, Turns.Whole, 100);
        Assert.InRange(effects.Count - before, 1, 99);

        for (var i = 0; i < Effects.Capacity; i++)
        {
            effects.Spray(MoteKind.Spark, EffectLook.Fire, 0, 0, 0, 10, 200, 0, Turns.Whole, 100);
            effects.Mote(MoteKind.Ember, EffectLook.Fire, 0, 0, 0, 0, 0, 0, 100);
        }

        Assert.Equal(Effects.Capacity, effects.Count);
        Assert.True(effects.Dropped > 0);
    }

    [Fact]
    public void A_burst_past_the_pool_replaces_the_oldest()
    {
        var effects = new Effects(1);
        for (var i = 0; i < Effects.BurstCapacity + 5; i++)
        {
            effects.Burst(EffectLook.Fire, i * Sub, 0, 0, 4, 10 + i, BurstParts.Core);
        }

        Assert.Equal(Effects.BurstCapacity, effects.Bursts);

        // The five oldest, the shortest lived, are gone: none ends before the sixth's life.
        Step(effects, 14);
        Assert.Equal(Effects.BurstCapacity, effects.Bursts);
    }

    [Fact]
    public void Only_the_newest_bursts_give_light()
    {
        var effects = new Effects(1);
        for (var i = 0; i < Effects.MostLights * 3; i++)
        {
            effects.Burst(EffectLook.Fire, i * 20 * Sub, 0, 0, 4, 20, BurstParts.Core | BurstParts.Shadowed, 20, 400);
        }

        effects.Burst(EffectLook.Fire, 0, 0, 0, 4, 20, BurstParts.Core);
        effects.Step();
        var lights = new LightList();
        effects.QueueLights(lights);

        Assert.Equal(Effects.MostLights, lights.Count);
    }

    [Fact]
    public void A_blast_flares_casts_light_and_throws_motes_that_fall_to_the_ground()
    {
        var effects = new Effects(7);
        effects.Blast(EffectLook.Fire, 240, 135, 8, 20);
        Assert.Equal(1, effects.Bursts);
        Assert.True(effects.Count > 20, $"only {effects.Count} motes");

        effects.Step();
        var lights = new LightList();
        effects.QueueLights(lights);
        var frame = Draw(effects, new Camera(0, 0));

        Assert.Equal(1, lights.Count);
        Assert.True(Lit(frame) > 60, "the blast drew next to nothing");

        Step(effects, 200);
        Assert.Equal((0, 0), (effects.Count, effects.Bursts));
    }

    [Fact]
    public void An_arc_draws_a_lit_bolt_between_its_ends_that_flickers_and_is_gone_after_its_life()
    {
        var effects = new Effects(7);
        effects.Arc(EffectLook.Storm, 100, 100, 160, 120, 0, life: 4);
        var lights = new LightList();
        effects.QueueLights(lights);
        var first = Draw(effects, new Camera(0, 0));
        effects.Step();
        var next = Draw(effects, new Camera(0, 0));

        Assert.Equal(1, effects.Arcs);
        Assert.Equal(1, lights.Count);
        Assert.True(Lit(first) > 60, "the arc drew next to nothing");
        Assert.NotEqual(first.Pixels.ToArray(), next.Pixels.ToArray());

        Step(effects, 3);
        Assert.Equal(0, effects.Arcs);
    }

    [Fact]
    public void An_arc_past_the_pool_replaces_the_oldest()
    {
        var effects = new Effects(1);
        for (var i = 0; i <= Effects.ArcCapacity; i++)
        {
            effects.Arc(EffectLook.Storm, 0, 0, 10, 10, 0);
        }

        Assert.Equal(Effects.ArcCapacity, effects.Arcs);
        effects.Clear();
        Assert.Equal(0, effects.Arcs);
    }

    [Fact]
    public void An_unlit_blast_queues_no_light()
    {
        var effects = new Effects(7);
        effects.Blast(EffectLook.Fire, 240, 135, 8, 20, peak: 0);
        effects.Step();
        var lights = new LightList();

        effects.QueueLights(lights);

        Assert.Equal(0, lights.Count);
    }

    [Fact]
    public void The_same_seed_and_emissions_draw_the_same_pixels_and_a_frame_between_ticks_draws_motes_part_way()
    {
        Framebuffer Run(int blend)
        {
            var effects = new Effects(3);
            for (var t = 0; t < 30; t++)
            {
                if (t % 5 == 0)
                {
                    effects.Blast(EffectLook.Crystal, 100 + (t * 7), 120, 10, 12);
                }

                effects.Step();
            }

            return Draw(effects, new Camera(0, 0), blend);
        }

        Assert.True(Run(Motion.Full).PixelsEqual(Run(Motion.Full)));
        Assert.False(Run(Motion.Full).PixelsEqual(Run(Motion.Full / 2)));
    }

    [Fact]
    public void A_ring_asked_wider_than_any_circle_draws_through_its_whole_life()
    {
        var effects = new Effects(1);
        effects.Burst(EffectLook.Dust, 0, 0, 0, 200, 20, BurstParts.Ring | BurstParts.Flat);
        effects.Burst(EffectLook.Fire, 0, 0, 0, 200, 20, BurstParts.Core | BurstParts.Ring);

        for (var t = 0; t < 20; t++)
        {
            Assert.True(Lit(Draw(effects, new Camera(-240, -135))) > 0);
            effects.Step();
        }
    }

    [Fact]
    public void A_mote_is_drawn_where_the_camera_sees_it()
    {
        var effects = new Effects(1);
        effects.Mote(MoteKind.Debris, EffectLook.Bile, (50 * Sub) + (Sub / 2), (40 * Sub) + (Sub / 2), 0, 0, 0, 0, 10);

        var frame = Draw(effects, new Camera(20, 10));

        Assert.NotEqual(Rgba32.Black, frame[30, 30]);
        Assert.Equal(1, Lit(frame));
    }

    [Fact]
    public void Stepping_and_drawing_a_crowded_pool_allocates_nothing()
    {
        var effects = new Effects(5);
        var frame = Framebuffer.CreateWorld();
        var lights = new LightList();
        var camera = new Camera(0, 0);
        void Frame(int t)
        {
            effects.Blast(EffectLook.Fire, 40 + (t * 37 % 400), 30 + (t * 53 % 210), 8, 26);
            effects.Arc(EffectLook.Storm, 40 + (t * 37 % 400), 30 + (t * 53 % 210), 60 + (t * 41 % 380), 20 + (t * 29 % 230), 10);
            effects.Spray(MoteKind.Smoke, EffectLook.Smoke, 100 * Sub, 100 * Sub, Sub, 4, 100, 0, Turns.Whole, 30, lift: 40, size: 3);
            effects.Step();
            effects.QueueLights(lights);
            effects.Draw(frame, camera, Motion.Full / 2);
            lights.Clear();
        }

        for (var t = 0; t < 120; t++)
        {
            Frame(t);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var t = 120; t < 240; t++)
        {
            Frame(t);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(effects.Count > 300, $"only {effects.Count} motes under load");
    }

    private static void Step(Effects effects, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            effects.Step();
        }
    }

    private static Framebuffer Draw(Effects effects, Camera camera, int blend = Motion.Full)
    {
        var frame = Framebuffer.CreateWorld();
        frame.Clear(Rgba32.Black);
        effects.Draw(frame, camera, blend);
        return frame;
    }

    private static int Lit(Framebuffer frame)
    {
        var lit = 0;
        foreach (var pixel in frame.Pixels)
        {
            lit += pixel == Rgba32.Black ? 0 : 1;
        }

        return lit;
    }
}
