using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How the Wand's work looks: every Projectile at its height over its ground point, facing the way it
/// flies and lit by its own glow, a flash of light where one hits, the Training Dummies flashing as
/// they are hit with the damage rising over them, and the Reticle. Presentation only.
/// </summary>
internal sealed class WandView
{
    /// <summary>How far along the Aim a render without a pointer draws the Reticle, in Cells; the pad's right stick puts it as far.</summary>
    public const int ReticleReach = 56;

    private const int FlashTicks = 10;
    private const int GlowRadius = 18;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly QueryDescription Dummies = new QueryDescription().WithAll<Dummy, Position>();
    private static readonly Rgba32 SparkLight = new(170, 120, 255);
    private static readonly Rgba32 BurstLight = LightColors.Kelvin(3000);
    private static readonly Rgba32 DamageInk = Rgba32.FromRgb(0xffe07a);
    private static readonly Rgba32 BigDamageInk = Rgba32.FromRgb(0xffb24a);

    private readonly int[]?[] _looks;
    private readonly Rgba32[] _glows;
    private readonly int _dummy;
    private readonly int _dummyHit;
    private readonly int _reticle;
    private readonly List<(Impact Impact, long Tick)> _recent = [];

    public WandView(SpriteAtlas atlas, Registry<SpellId, SpellDef> spells)
    {
        _looks = [.. spells.All.Select(s => atlas.Contains(SpriteNames.Projectile(s.Look, 0))
            ? Enumerable.Range(0, SpriteNames.ProjectileDirections).Select(d => atlas.IndexOf(SpriteNames.Projectile(s.Look, d))).ToArray()
            : null)];
        _glows = [.. spells.All.Select(s => s.Look switch
        {
            SpriteNames.BurstLook => BurstLight,
            SpriteNames.TriggerLook => LightColors.Crystal,
            _ => SparkLight,
        })];
        _dummy = atlas.IndexOf(SpriteNames.Dummy);
        _dummyHit = atlas.IndexOf(SpriteNames.DummyHit);
        _reticle = atlas.IndexOf(SpriteNames.Reticle);
    }

    /// <summary>Keeps the impacts of tick <paramref name="tick"/> for their flashes.</summary>
    public void Record(IReadOnlyList<Impact> impacts, long tick)
    {
        _recent.RemoveAll(r => tick - r.Tick >= FlashTicks);
        foreach (var impact in impacts)
        {
            _recent.Add((impact, tick));
        }
    }

    /// <summary>The glow of a Projectile of <paramref name="spell"/>, a fire trail's when it leaves one.</summary>
    public Rgba32 Glow(SpellId spell, Materials.MaterialId trail) => trail == Materials.MaterialId.None ? _glows[spell.Index] : LightColors.Fire;

    /// <summary>Queues the Projectiles, the Training Dummies and, with <paramref name="flashes"/>, the hits' light for a frame <paramref name="blend"/> of the way to tick <paramref name="tick"/>.</summary>
    public void Queue(WorldRenderer renderer, World world, Motion motion, int blend, long tick, bool flashes = true)
    {
        var (sprites, lights) = (renderer.Sprites, renderer.Lights);
        foreach (ref var chunk in world.Query(Flying))
        {
            var projectiles = chunk.GetSpan<Projectile>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var p = projectiles[i];
                var at = motion.At(chunk.Entities[i], positions[i], blend);
                var (x, y) = (at.CellX, at.CellY);
                if (_looks[p.Spell.Index] is { } look)
                {
                    sprites.Add(look[SpriteNames.Direction(p.Vx, p.Vy)], x, y, SpriteLayer.Standing, lift: Projectile.Height);
                }

                lights.Add(x, y - Projectile.Height, GlowRadius, Glow(p.Spell, p.Stats.Trail), 190);
            }
        }

        foreach (ref var chunk in world.Query(Dummies))
        {
            var dummies = chunk.GetSpan<Dummy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                sprites.Add(dummies[i].ShownTicks > Dummy.FlashTicks ? _dummyHit : _dummy, positions[i].CellX, positions[i].CellY);
            }
        }

        foreach (var (impact, at) in flashes ? _recent : [])
        {
            var age = (tick - at) * Motion.Full / FlashTicks;
            var strength = LightFlash.Strength(age, Motion.Full, impact.Kind == ImpactKind.Bounce ? 120 : 240);
            if (strength > 0)
            {
                lights.Add(impact.X, impact.Y - Projectile.Height, 24, LightFlash.Color(age, Motion.Full, _glows[impact.Spell.Index]), strength);
            }
        }
    }

    /// <summary>Draws the damage each Training Dummy shows, rising over it.</summary>
    public static void DrawDamage(Framebuffer target, Camera camera, World world)
    {
        Span<char> text = stackalloc char[12];
        foreach (ref var chunk in world.Query(Dummies))
        {
            var dummies = chunk.GetSpan<Dummy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var d = dummies[i];
                if (d.ShownTicks > 0)
                {
                    var rise = (Dummy.ShowTicks - d.ShownTicks) / 5;
                    DrawNumber(target, d.Shown, camera.ScreenX(positions[i].CellX), camera.ScreenY(positions[i].CellY) - 30 - rise);
                }
            }
        }
    }

    /// <summary>Draws a damage number centered on screen column <paramref name="x"/>, its top at row <paramref name="y"/>, over a deep shadow: gold, orange from 10 up.</summary>
    public static void DrawNumber(Framebuffer target, int damage, int x, int y, int cover = 256)
    {
        Span<char> text = stackalloc char[12];
        var shown = UiDraw.Format(text, $"{damage}");
        TinyFont.DrawCentered(target, shown, x + 1, y + 1, UiDraw.Shadow, cover: cover);
        TinyFont.DrawCentered(target, shown, x, y, damage >= 10 ? BigDamageInk : DamageInk, cover: cover);
    }

    public void DrawReticle(Framebuffer target, UiArt art, int x, int y) => art.DrawAt(target, _reticle, x, y);
}
