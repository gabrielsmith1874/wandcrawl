using System.Globalization;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>How hard a <see cref="StressScene"/> pushes the lighting: the explosions flaring at once and the lights drifting round the Wizard.</summary>
public sealed record StressLoad(string Name, int Explosions, int Wisps)
{
    /// <summary>The load the bench holds to the budget of ADR 0007.</summary>
    public static readonly StressLoad Budgeted = new(StressScene.Name, 12, 150);

    /// <summary>The lighting's worst case, past the budget by design: explosions and lights all over.</summary>
    public static readonly StressLoad Heavy = new(StressScene.HeavyName, 40, 400);
}

/// <summary>
/// The performance budget as a scene: the <see cref="RoomScene"/> with Materials scattered all over
/// the Room every tick, so the Material Layer keeps simulating everywhere, explosions going off all
/// round the Wizard, each flaring and fading, and lights drifting round it, standing in for a fight's
/// projectiles (both presentation only, from the tick). The Wizard walks a square by itself; Tick
/// Input is ignored. The bench times it.
/// </summary>
public sealed class StressScene : IScene, IDisposable
{
    public const string Name = "stress";

    public const string HeavyName = "stress-heavy";

    /// <summary>Ticks after which the scattered Materials have spread over the Room.</summary>
    public const int FillTicks = 120;

    private const int SideTicks = 150;
    private const int ScatterPerTick = 48;

    // An explosion's life in ticks, its light's reach and peak (past full, so the tone curve shows its flare).
    private const int ExplosionTicks = 40;
    private const int ExplosionRadius = 56;
    private const int ExplosionPeak = 720;
    private const long ExplosionLife = ExplosionTicks * Motion.Full;

    private static readonly Rgba32 Fireball = new(255, 150, 60);
    private static readonly Rgba32[] WispColors =
    [
        LightColors.Dimmed(LightColors.Fire, 150), LightColors.Dimmed(LightColors.Crystal, 150), LightColors.Dimmed(LightColors.Moon, 150), new(130, 230, 70),
    ];

    private static readonly MaterialId[] Scattered = [MaterialId.Water, MaterialId.Sand, MaterialId.Oil, MaterialId.Water, MaterialId.Fire, MaterialId.Sand];

    private static readonly (sbyte X, sbyte Y)[] Path = [(TickInput.MoveMax, 0), (0, TickInput.MoveMax), (-TickInput.MoveMax, 0), (0, -TickInput.MoveMax)];

    private readonly RoomScene _room;
    private readonly Rng _scatter;
    private readonly GlowMask[] _fireballs = [.. Enumerable.Range(1, 12).Select(r => new GlowMask(r, r))];

    // Where each explosion went off, and in which of its rounds, so it stays put for its life as the Wizard walks on.
    private readonly (int X, int Y, long Round)[] _blasts;

    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    public StressScene(ulong seed, Content content, SpriteAtlas? atlas = null, int workers = 1, StressLoad? load = null)
    {
        Load = load ?? StressLoad.Budgeted;
        _blasts = [.. Enumerable.Repeat((0, 0, -1L), Load.Explosions)];
        _room = new RoomScene(seed, content, atlas, workers);
        _scatter = Rng.Stream(seed, "stress.scatter");
    }

    public StressLoad Load { get; }

    /// <summary>The lighting this scene draws with.</summary>
    public LightingDetail Lighting
    {
        get => _room.Settings.Lighting;
        set => _room.Settings = _room.Settings with { Lighting = value };
    }

    /// <summary>Lights queued for the last frame drawn.</summary>
    public int Lights => _room.Lights;

    public int ActiveChunks => _room.Layer.ActiveChunkCount;

    public int AwakeChunks => _room.Layer.AwakeChunkCount;

    public void Step(long tick, in TickInput input)
    {
        var (mx, my) = Path[(int)(tick / SideTicks % Path.Length)];
        _room.Step(tick, new TickInput(mx, my, 0, 0, InputActions.None));
        Scatter();
    }

    public void Render(Framebuffer target) => Render(target, Motion.Full);

    /// <summary>Draws a display frame <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before the latest to it, as the game does at display refresh.</summary>
    public void Render(Framebuffer target, int blend)
    {
        var now = (_room.Layer.Tick * Motion.Full) + blend - Motion.Full;
        var wizard = _room.WizardPosition;
        _room.DrawWorld(target, blend, lights =>
        {
            for (var i = 0; i < Load.Wisps; i++)
            {
                var reach = 30 + (int)(Noise.Hash(0x3157, i, 0) % 220);
                var angle = (int)((Noise.Hash(0x3157, i, 1) % Turns.Whole) + (now * (1 + (i % 5)) / Motion.Full));
                var (x, y) = IntMath.Around(wizard.CellX, wizard.CellY, reach, angle);
                lights.AddShadowed(x, wizard.CellY + ((y - wizard.CellY) * 3 / 5), 10 + (i % 9), WispColors[i % WispColors.Length], 200);
            }

            for (var i = 0; i < Load.Explosions; i++)
            {
                var (x, y, age) = Explosion(i, now, wizard);
                lights.AddShadowed(x, y, ExplosionRadius, LightFlash.Color(age, ExplosionLife, Fireball), LightFlash.Strength(age, ExplosionLife, ExplosionPeak));
            }
        });

        var camera = _room.View;
        for (var i = 0; i < Load.Explosions; i++)
        {
            // The fireball itself glows over the lit frame, shrinking as it cools, inside a fading ring of smoke and flame.
            var (x, y, age) = Explosion(i, now, wizard);
            var (sx, sy) = (camera.ScreenX(x), camera.ScreenY(y));
            var fade = (int)(256 - (age * 256 / ExplosionLife));
            var color = LightFlash.Color(age, ExplosionLife, Fireball);
            target.AddGlow(_fireballs[(int)Math.Clamp(12 - (age * 10 / ExplosionLife), 1, _fireballs.Length) - 1], sx, sy, LightColors.Dimmed(color, 200), (fade / 2) + 60);
            var reach = (int)(4 + (age * 26 / ExplosionLife));
            target.Ring(sx, sy, reach - 2, reach, color, fade / 2);
        }
    }

    public void HashState(StateHasher hasher)
    {
        _room.HashState(hasher);
        _scatter.AddTo(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        _room.DumpState(writer);
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"chunks: active={ActiveChunks} awake={AwakeChunks}"));
    }

    public void Dispose() => _room.Dispose();

    /// <summary>
    /// Where explosion <paramref name="i"/> is at <paramref name="now"/> (in 1/<see cref="Motion.Full"/>
    /// ticks), and how old: each goes off again as soon as it is spent, somewhere else in view of where the Wizard then stands, and the
    /// load's explosions are spread evenly over a life, so as many are always alive.
    /// </summary>
    private (int X, int Y, long Age) Explosion(int i, long now, Position wizard)
    {
        var shifted = now + (i * ExplosionLife / Load.Explosions);
        ref var blast = ref _blasts[i];
        if (blast.Round != shifted / ExplosionLife)
        {
            var at = Noise.Hash(0xB1A57, i, (int)(shifted / ExplosionLife));
            blast = (wizard.CellX - 220 + (int)(at % 440), wizard.CellY - 125 + (int)((at >> 12) % 250), shifted / ExplosionLife);
        }

        return (blast.X, blast.Y, shifted % ExplosionLife);
    }

    /// <summary>Scatters Materials on random Cells of the Room's floor, waking every chunk under it.</summary>
    private void Scatter()
    {
        var inside = TestRoomScript.Inside;
        for (var i = 0; i < ScatterPerTick; i++)
        {
            var x = inside.Left + _scatter.NextInt(inside.Right - inside.Left + 1);
            var y = inside.Top + _scatter.NextInt(inside.Bottom - inside.Top + 1);
            _room.Layer.Place(x, y, Scattered[_scatter.NextInt(Scattered.Length)]);
        }
    }
}
