using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Rendering;

/// <summary>How light is exposed and toned, how bursts flare and fade, and the sky over a Run.</summary>
public class LightingTests
{
    private static readonly Rgba32 Grey = new(120, 120, 120);
    private static readonly Rgba32 Lamp = new(255, 170, 80);

    [Fact]
    public void The_tone_curve_passes_ordinary_light_and_rolls_bright_light_off_below_white_keeping_its_hue()
    {
        Assert.Equal(new Rgba32(100, 50, 20), ToneCurve.Map(100, 50, 20));

        var flare = ToneCurve.Map(900, 450, 180);
        Assert.InRange(flare.R, (byte)240, (byte)254);
        Assert.InRange(flare.G * 256 / flare.R, 128, 176);
        Assert.True(flare.G > flare.B, $"The flare keeps its hue, got {flare}.");

        var last = 0;
        for (var v = 0; v <= ToneCurve.MaxInput + 100; v += 7)
        {
            var mapped = ToneCurve.Map(v, 0, 0).R;
            Assert.True(mapped >= last, $"The curve falls at {v}.");
            last = mapped;
        }

        Assert.True(last < 255, "The curve never reaches flat white.");
    }

    [Fact]
    public void A_flash_flares_at_once_then_fades_to_nothing_by_its_end_cooling_from_white_hot()
    {
        const long Life = 40;
        var strengths = Enumerable.Range(0, (int)Life + 2).Select(age => LightFlash.Strength(age, Life, 600)).ToArray();
        var peak = Array.IndexOf(strengths, strengths.Max());

        Assert.True(peak <= Life / 8, $"The flash peaks at age {peak}.");
        Assert.True(strengths[peak] > 400);
        for (var age = peak + 1; age < strengths.Length; age++)
        {
            Assert.True(strengths[age] <= strengths[age - 1], $"The flash brightens again at age {age}.");
        }

        Assert.Equal(0, strengths[Life]);
        Assert.True(strengths[(int)Life / 2] < strengths[peak] / 4, "Most of the light is gone by half its life.");
        var fire = new Rgba32(255, 120, 30);
        Assert.True(LightFlash.Color(0, Life, fire).B > 200, "It starts white hot.");
        Assert.True(LightFlash.Color(Life - 1, Life, fire).R < fire.R, "It ends darker than its own color.");
    }

    [Fact]
    public void A_lamp_shows_less_by_day_than_by_night()
    {
        int Gain(AmbientLight ambient)
        {
            var unlit = Lit(ambient, _ => { });
            var lit = Lit(ambient, l => l.Add(20, 20, 16, Lamp));
            return (lit[20, 20].R - unlit[20, 20].R) * 256 / Math.Max(1, (int)unlit[20, 20].R);
        }

        Assert.True(Gain(AmbientLight.Day) * 2 < Gain(AmbientLight.Night), $"By day the lamp lifts its pixel by {Gain(AmbientLight.Day)}/256, by night {Gain(AmbientLight.Night)}/256.");
    }

    [Fact]
    public void A_frame_crowded_with_light_is_seen_by_an_eye_adapted_to_it()
    {
        var alone = Lit(AmbientLight.Night, l => l.Add(20, 20, 12, Lamp));
        var crowded = Lit(AmbientLight.Night, l =>
        {
            l.Add(20, 20, 12, Lamp);
            for (var i = 0; i < 40; i++)
            {
                l.Add(120 + (i % 8 * 10), 10 + (i / 8 * 10), 40, Lamp, 600);
            }
        });

        Assert.True(crowded[20, 20].R < alone[20, 20].R, $"The same lamp shows {crowded[20, 20].R} among a crowd of bursts, {alone[20, 20].R} alone.");
        Assert.True(crowded[20, 20].R > Lit(AmbientLight.Night, _ => { })[20, 20].R, "It still shows.");
    }

    [Fact]
    public void A_steady_frame_of_many_moving_shadowed_lights_allocates_nothing()
    {
        using var layer = Layers.Create((x, y) => Cell.Bare((x & 31) == 0 && (y & 7) < 5 ? MaterialId.Masonry : MaterialId.Grass, 50));
        var renderer = new WorldRenderer(PlaceholderAtlas.Create()) { Weather = Weather.Downpour, AmbientLight = AmbientLight.Night };
        var frame = Framebuffer.CreateWorld();
        var camera = Camera.CenteredOn(0, 0, frame.Width, frame.Height);
        void Draw(int t)
        {
            for (var i = 0; i < 300; i++)
            {
                var (x, y) = ((((i * 37) + t) % 480) - 240, ((i * 53) % 270) - 135);
                if (i % 10 == 0)
                {
                    renderer.Lights.AddShadowed(x, y, 20 + (i % 30), Lamp, 300);
                }
                else
                {
                    renderer.Lights.Add(x, y, 6 + (i % 24), Lamp, 200);
                }
            }

            renderer.Lights.Field.AddPoint(10, 10, 40, Lamp, 200);
            renderer.Render(frame, camera, layer);
        }

        // Moving lights see from new Cells for a while, until the sights they left are let go and reused.
        for (var t = 0; t < 240; t++)
        {
            Draw(t);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var t = 240; t < 280; t++)
        {
            Draw(t);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static Framebuffer Lit(AmbientLight ambient, Action<LightList> queue)
    {
        var frame = new Framebuffer(200, 60);
        frame.Clear(Grey);
        var lights = new LightList();
        queue(lights);
        lights.Apply(frame, default, ambient, new byte[frame.Pixels.Length]);
        return frame;
    }
}
