using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Tests.Core.Rendering;

public class VfxTests
{
    private static readonly Rgba32 Red = new(255, 0, 0);

    private static readonly ParticleStyle[] Styles =
    [
        new(new Ramp(Red)),
        new(new Ramp(Red)) { Gravity = Position.SubCells },
        new(new Ramp(Red)) { Additive = true, LightRadius = 3, LightColor = Red },
    ];

    [Fact]
    public void Particles_move_by_their_velocity_and_fall_by_gravity()
    {
        var particles = new ParticleSystem(8, Styles);
        particles.Emit(0, 2, 2, 2 * Position.SubCells, 0, 10);
        particles.Emit(1, 2, 10, 0, 0, 10);

        particles.Step();
        particles.Step();
        particles.Step();

        var frame = Draw(particles, out _);
        Assert.Equal(Red, frame[8, 2]);

        // Gravity adds one Cell per tick to the speed: 0 + 1 + 2 Cells over three ticks.
        Assert.Equal(Red, frame[2, 13]);
    }

    [Fact]
    public void Particles_die_after_their_life()
    {
        var particles = new ParticleSystem(8, Styles);
        particles.Emit(0, 1, 1, 0, 0, 3);
        particles.Emit(0, 1, 1, 0, 0, 5);

        particles.Step();
        particles.Step();
        Assert.Equal(2, particles.Count);
        particles.Step();
        Assert.Equal(1, particles.Count);
        particles.Step();
        particles.Step();
        Assert.Equal(0, particles.Count);
    }

    [Fact]
    public void A_full_pool_refuses_new_particles()
    {
        var particles = new ParticleSystem(2, Styles);

        Assert.True(particles.Emit(0, 0, 0, 0, 0, 5));
        Assert.True(particles.Emit(0, 0, 0, 0, 0, 5));
        Assert.False(particles.Emit(0, 0, 0, 0, 0, 5));
        Assert.False(new ParticleSystem(2, Styles).Emit(0, 0, 0, 0, 0, 0));
        Assert.Equal(2, particles.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => particles.Emit(Styles.Length, 0, 0, 0, 0, 5));
    }

    [Fact]
    public void Same_emissions_give_the_same_state_hash_and_different_ones_do_not()
    {
        ulong Run(int vx)
        {
            var particles = new ParticleSystem(64, Styles);
            var rng = new Rng(7);
            for (var tick = 0; tick < 40; tick++)
            {
                particles.Emit(tick % Styles.Length, rng.NextInt(50), rng.NextInt(50), vx, rng.NextInt(-300, 300), rng.NextInt(5, 30));
                particles.Step();
            }

            var hasher = new StateHasher();
            particles.AddTo(hasher);
            return hasher.Value;
        }

        Assert.Equal(Run(40), Run(40));
        Assert.NotEqual(Run(40), Run(41));
    }

    [Fact]
    public void Glowing_particles_queue_lights_and_additive_ones_add()
    {
        var particles = new ParticleSystem(4, Styles);
        particles.Emit(2, 5, 5, 0, 0, 10);

        var frame = new Framebuffer(12, 12);
        frame.Clear(new Rgba32(10, 20, 30));
        var lights = new LightList();
        particles.Draw(frame, default, lights);

        Assert.Equal(new Rgba32(255, 20, 30), frame[5, 5]);
        Assert.Equal(1, lights.Count);
    }

    [Fact]
    public void Lights_add_color_around_their_cell_and_clear()
    {
        var lights = new LightList();
        lights.Add(10, 10, 4, new Rgba32(100, 50, 0));
        lights.Add(10, 10, 0, Red);
        lights.Add(10, 10, 4, Red, 0);
        Assert.Equal(1, lights.Count);

        var frame = new Framebuffer(20, 20);
        frame.Clear(new Rgba32(100, 100, 100));
        lights.Apply(frame, new Camera(5, 5), AmbientLight.Even(new Rgba32(128, 128, 128), new Rgba32(128, 128, 128)), new byte[400]);

        Assert.True(frame[5, 5].R > frame[5, 5].B, $"The light's color shows at its Cell, got {frame[5, 5]}.");
        Assert.Equal(frame[15, 15].R, frame[15, 15].B);
        lights.Clear();
        Assert.Equal(0, lights.Count);
    }

    [Fact]
    public void Ambient_light_dims_the_frame_and_lights_pool_back_its_colors()
    {
        var gray = new Rgba32(160, 160, 160);
        var frame = new Framebuffer(40, 20);
        frame.Clear(gray);
        var foreground = new byte[frame.Pixels.Length];
        foreground[(10 * 40) + 30] = SpriteBatch.Covered;
        var lights = new LightList();
        lights.Add(8, 10, 6, new Rgba32(200, 150, 80));

        lights.Apply(frame, default, AmbientLight.Even(new Rgba32(128, 128, 128), new Rgba32(224, 224, 224)), foreground);

        var dim = frame[20, 10];
        Assert.True(dim.R is > 70 and < 90, $"Unlit pixels dim to the ambient, got {dim}.");
        Assert.True(frame[8, 10].R > gray.R, "A light's center is brighter than the unlit color.");
        Assert.True(frame[8, 10].R > frame[8, 10].B, "A light tints toward its color.");
        Assert.True(frame[30, 10].R > dim.R + 40, "Foreground pixels dim less.");
    }

    [Fact]
    public void Light_lifts_sprites_only_a_little_keeps_their_hue_and_never_lifts_their_outlines()
    {
        var red = new Rgba32(200, 40, 40);
        var ambient = new Rgba32(128, 128, 128);
        var spriteAmbient = new Rgba32(224, 224, 224);
        var marks = new byte[20 * 10];
        marks[(5 * 20) + 5] = SpriteBatch.Covered;
        marks[(5 * 20) + 6] = SpriteBatch.Outline;
        Framebuffer Lit(int lights)
        {
            var frame = new Framebuffer(20, 10);
            frame.Clear(red);
            var list = new LightList();
            for (var i = 0; i < lights; i++)
            {
                list.Add(5, 5, 8, new Rgba32(255, 210, 140));
            }

            list.Apply(frame, default, AmbientLight.Even(ambient, spriteAmbient), marks);
            return frame;
        }

        var unlit = Lit(0);
        var lit = Lit(4);

        var sprite = lit[5, 5];
        Assert.True(sprite.R > unlit[5, 5].R, "Light still lifts a Sprite.");
        Assert.True(sprite.R <= 240 && sprite.G < sprite.R / 3, $"A lit Sprite keeps its hue and stays below white, got {sprite}.");
        Assert.Equal(unlit[6, 5], lit[6, 5]);
        Assert.True(lit[4, 5].G > sprite.G, "Ground takes more of the light's own color than a Sprite.");
    }

    [Fact]
    public void Weather_depends_only_on_the_tick_and_camera()
    {
        Framebuffer Rain(Weather weather, long tick, Camera camera)
        {
            var frame = Framebuffer.CreateWorld();
            weather.DrawRain(frame, camera, tick);
            return frame;
        }

        var camera = new Camera(-240, -135);
        Assert.True(Rain(Weather.Drizzle, 30, camera).PixelsEqual(Rain(Weather.Drizzle, 30, camera)));
        Assert.False(Rain(Weather.Drizzle, 30, camera).PixelsEqual(Rain(Weather.Drizzle, 31, camera)));
        Assert.True(Rain(Weather.Clear, 30, camera).PixelsEqual(Framebuffer.CreateWorld()));
    }

    [Fact]
    public void Rain_falls_on_between_ticks()
    {
        Framebuffer At(long time)
        {
            var frame = Framebuffer.CreateWorld();
            new WorldRenderer(PlaceholderAtlas.Create()).Render(frame, new Camera(-240, -135), weatherTime: time);
            return frame;
        }

        var tick = At(30 * Motion.Full);
        var between = At((30 * Motion.Full) + (Motion.Full / 2));
        var next = At(31 * Motion.Full);

        Assert.False(between.PixelsEqual(tick));
        Assert.False(between.PixelsEqual(next));
    }

    [Fact]
    public void Rain_stays_put_in_the_world_as_the_camera_moves()
    {
        var near = Framebuffer.CreateWorld();
        var moved = Framebuffer.CreateWorld();
        Weather.Drizzle.DrawRain(near, new Camera(0, 0), 12);
        Weather.Drizzle.DrawRain(moved, new Camera(7, 3), 12);

        for (var y = 20; y < 200; y++)
        {
            for (var x = 20; x < 400; x++)
            {
                Assert.Equal(near[x + 7, y + 3], moved[x, y]);
            }
        }
    }

    [Fact]
    public void Motes_glow_and_queue_their_lights()
    {
        var frame = Framebuffer.CreateWorld();
        var lights = new LightList();

        Weather.Drizzle.DrawMotes(frame, new Camera(-240, -135), 0, lights);
        Weather.Clear.DrawMotes(frame, new Camera(-240, -135), 0, lights);

        // Motes just off screen still light its edge, so there can be more lights than mote pixels.
        var glowing = frame.Pixels.ToArray().Count(p => p != default);
        Assert.True(glowing > 0);
        Assert.True(lights.Count >= glowing);
    }

    [Fact]
    public void Vignette_darkens_the_corners_and_leaves_the_center()
    {
        var frame = Framebuffer.CreateWorld();
        frame.Clear(Rgba32.White);

        new Vignette(Rgba32.Black).Apply(frame);

        Assert.Equal(Rgba32.White, frame[240, 135]);
        Assert.True(frame[0, 0].R < 200);
        Assert.True(frame[479, 269].R < 200);
        Assert.True(frame[0, 135].R > frame[0, 0].R);
    }

    private static Framebuffer Draw(ParticleSystem particles, out LightList lights)
    {
        var frame = new Framebuffer(20, 20);
        lights = new LightList();
        particles.Draw(frame, default, lights);
        return frame;
    }
}
