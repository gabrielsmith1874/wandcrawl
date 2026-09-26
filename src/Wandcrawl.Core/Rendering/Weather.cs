using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Rain and drifting motes, drawn over the world from the tick alone: no state and no Rng, so it
/// never touches the State Hash. Both are anchored to world squares, so they stay put as the camera
/// moves. Motes are lit like the world and cast light; rain is drawn over the lit frame.
/// </summary>
/// <param name="StreaksPerSquare">Rain streaks falling at once in each <see cref="RainSquare"/>-Cell square.</param>
/// <param name="MoteChance">Out of 256, how many <see cref="MoteSquare"/>-Cell squares hold a glowing mote.</param>
public sealed record Weather(int StreaksPerSquare, int MoteChance)
{
    public const int RainSquare = 64;
    public const int MoteSquare = 96;

    private const int FallTicks = 14;
    private const int SplashTicks = 4;
    private const int Speed = 6;
    private const int Streak = 5;

    private static readonly Rgba32 Rain = Rgba32.FromRgb(0xa2b0e2);
    private static readonly Rgba32 Mote = Rgba32.FromRgb(0xd8fff0);
    private static readonly Rgba32 MoteLight = new(40, 140, 150);

    public static readonly Weather Clear = new(0, 0);

    /// <summary>A light, steady rain with a few motes.</summary>
    public static readonly Weather Drizzle = new(3, 72);

    /// <summary>Heavy rain and no motes.</summary>
    public static readonly Weather Downpour = new(9, 0);

    /// <summary>How wet the rain leaves open ground, 0 to 255, so it glints where light falls.</summary>
    public int Wetness => Math.Min(160, StreaksPerSquare * 18);

    /// <summary>Draws the motes and queues their lights; call before lighting.</summary>
    public void DrawMotes(Framebuffer target, Camera camera, long tick, LightList lights)
    {
        if (MoteChance == 0)
        {
            return;
        }

        var (left, top, right, bottom) = Squares(target, camera, MoteSquare, 16);
        for (var ty = top; ty <= bottom; ty++)
        {
            for (var tx = left; tx <= right; tx++)
            {
                DrawMote(target, camera, tick, lights, tx, ty);
            }
        }
    }

    /// <summary>Draws the rain; call after lighting, so it reads over dim ground.</summary>
    public void DrawRain(Framebuffer target, Camera camera, long tick)
    {
        List<(int X, int Y, int Age)> drops = [];
        PrepareRain(target, camera, tick * Motion.Full, drops);
        DrawRainRows(target, drops, 0, target.Height);
    }

    /// <summary>Lists the drops of this frame (each landing pixel and how far through its fall or splash it is), for <see cref="DrawRainRows"/>.</summary>
    /// <param name="time">When, in 1/<see cref="Motion.Full"/> ticks, so drops fall smoothly between ticks.</param>
    internal void PrepareRain(Framebuffer target, Camera camera, long time, List<(int X, int Y, int Age)> drops)
    {
        const int Cycle = (FallTicks + SplashTicks) * Motion.Full;
        time = Math.Max(0, time);
        drops.Clear();
        if (StreaksPerSquare == 0)
        {
            return;
        }

        var (left, top, right, bottom) = Squares(target, camera, RainSquare, Streak * Speed);
        for (var ty = top; ty <= bottom; ty++)
        {
            for (var tx = left; tx <= right; tx++)
            {
                for (var i = 0; i < StreaksPerSquare; i++)
                {
                    var offset = (int)(Noise.Hash(71, (tx * 8) + i, ty) % (FallTicks + SplashTicks)) * Motion.Full;
                    var round = (time + offset) / Cycle;
                    var landing = Noise.Hash(73, (tx * 8) + i, (int)(round & 0xffff) ^ (ty * 131));
                    var x = camera.ScreenX((tx * RainSquare) + (int)(landing % RainSquare));
                    var y = camera.ScreenY((ty * RainSquare) + (int)((landing >> 8) % RainSquare));
                    drops.Add((x, y, (int)((time + offset) % Cycle)));
                }
            }
        }
    }

    /// <summary>
    /// Draws the <paramref name="drops"/> listed by <see cref="PrepareRain"/> (their age in 1/<see cref="Motion.Full"/> ticks) in frame rows [<paramref name="top"/>,
    /// <paramref name="bottom"/>). Each drop falls for <see cref="FallTicks"/> ticks, then splashes where
    /// it lands; drops are staggered so rain never pulses. Drops catch the light of <paramref name="lights"/>
    /// where it falls (as its last apply summed it), brighter and tinted by it.
    /// </summary>
    internal static void DrawRainRows(Framebuffer target, List<(int X, int Y, int Age)> drops, int top, int bottom, LightList? lights = null)
    {
        foreach (var (x, y, age) in drops)
        {
            if (age < FallTicks * Motion.Full)
            {
                var head = y - (((FallTicks * Motion.Full) - age) * Speed / Motion.Full);
                for (var s = 0; s < Streak; s++)
                {
                    Drop(target, x, head - s, s == 0 ? 150 : 124 - (s * 18), top, bottom, lights);
                }
            }
            else if (age / Motion.Full == FallTicks)
            {
                Drop(target, x, y - 1, 140, top, bottom, lights);
                Drop(target, x - 1, y, 110, top, bottom, lights);
                Drop(target, x + 1, y, 110, top, bottom, lights);
            }
            else
            {
                Drop(target, x - 2, y, 80, top, bottom, lights);
                Drop(target, x + 2, y, 80, top, bottom, lights);
            }
        }
    }

    private static void Drop(Framebuffer target, int x, int y, int alpha, int top, int bottom, LightList? lights)
    {
        if (y < top || y >= bottom || (uint)x >= (uint)target.Width)
        {
            return;
        }

        if (lights is null)
        {
            target.Blend(x, y, Rain, alpha);
            return;
        }

        // A drop in light shines with it, most where the light is strongest.
        var (r, g, b) = lights.LightAt(x, y);
        var lit = Math.Min(255, Math.Max(r, Math.Max(g, b)));
        var color = new Rgba32((byte)Math.Min(255, Rain.R + (r * 3 / 4)), (byte)Math.Min(255, Rain.G + (g * 3 / 4)), (byte)Math.Min(255, Rain.B + (b * 3 / 4)));
        target.Blend(x, y, color, Math.Min(256, alpha + (lit / 2)));
    }

    /// <summary>The world squares of <paramref name="size"/> Cells whose contents, reaching <paramref name="reach"/> Cells, can show in the view.</summary>
    private static (int Left, int Top, int Right, int Bottom) Squares(Framebuffer target, Camera camera, int size, int reach) =>
        (DivideDown(camera.Left - reach, size), DivideDown(camera.Top - reach, size),
            DivideDown(camera.Left + target.Width + reach, size), DivideDown(camera.Top + target.Height + reach, size));

    /// <summary>A mote wanders its square along two slow triangle waves and pulses its light.</summary>
    private void DrawMote(Framebuffer target, Camera camera, long tick, LightList lights, int tx, int ty)
    {
        var h = Noise.Hash(79, tx, ty);
        if ((h & 255) >= MoteChance)
        {
            return;
        }

        var wx = (tx * MoteSquare) + 16 + (int)((h >> 8) % (MoteSquare - 32)) + (Triangle(tick + (h >> 16), 400) / 8);
        var wy = (ty * MoteSquare) + 16 + (int)((h >> 20) % (MoteSquare - 32)) + (Triangle(tick + (h >> 12), 260) / 8);
        var pulse = 128 + (Triangle(tick + h, 90) * 2);
        target.Blend(camera.ScreenX(wx), camera.ScreenY(wy), Mote, Math.Min(255, pulse + 60));
        lights.Add(wx, wy, 9, MoteLight, pulse);
    }

    /// <summary>A triangle wave over <paramref name="period"/> ticks, from -period/4 to period/4.</summary>
    private static int Triangle(long t, int period)
    {
        var phase = (int)(t % period);
        return (phase < period / 2 ? phase : period - phase) - (period / 4);
    }

    private static int DivideDown(int a, int b) => a >= 0 ? a / b : ((a + 1) / b) - 1;
}
