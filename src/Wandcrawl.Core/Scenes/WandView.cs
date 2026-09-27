using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How the Wand and its work look: the Wand floating by the Wizard with its orb alight, every Projectile at its height over its ground point, facing the way it
/// flies and lit by its own glow, the Training Dummies flashing as they are hit with the damage rising
/// over them, and the Reticle; and the VFX of each Spell, by its <see cref="SpellEffect"/>: a flash at
/// the Wand's orb on a cast, the trail of every Projectile (flames on a burning one, sparks on one a
/// Modifier made stronger), the sparks and flash where one hits, a bolt of lightning along every Chain and an Explosion for every Blast. Presentation only.
/// </summary>
internal sealed class WandView
{
    /// <summary>How far along the Aim a render without a pointer draws the Reticle, in Cells; the pad's right stick puts it as far.</summary>
    public const int ReticleReach = 56;

    private const int GlowRadius = 18;
    private const int OrbRadius = 16;
    private const int Sub = Position.SubCells;
    private const int Air = Projectile.Height * Sub;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly QueryDescription Dummies = new QueryDescription().WithAll<Dummy, Position>();
    private static readonly Rgba32 DamageInk = Rgba32.FromRgb(0xffe07a);
    private static readonly Rgba32 BigDamageInk = Rgba32.FromRgb(0xffb24a);
    private static readonly Rgba32 OrbLight = LightColors.Dimmed(LightColors.Fire, 140);

    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly Effects _effects;
    private readonly int[]?[] _looks;
    private readonly int _dummy;
    private readonly int _dummyHit;
    private readonly int _reticle;
    private readonly int[] _wand;

    public WandView(SpriteAtlas atlas, Registry<SpellId, SpellDef> spells, Effects effects)
    {
        _spells = spells;
        _effects = effects;
        _looks = [.. spells.All.Select(s => atlas.Contains(SpriteNames.Projectile(s.Look, 0))
            ? Enumerable.Range(0, SpriteNames.ProjectileDirections).Select(d => atlas.IndexOf(SpriteNames.Projectile(s.Look, d))).ToArray()
            : null)];
        _dummy = atlas.IndexOf(SpriteNames.Dummy);
        _dummyHit = atlas.IndexOf(SpriteNames.DummyHit);
        _reticle = atlas.IndexOf(SpriteNames.Reticle);
        _wand = [.. Enumerable.Range(0, SpriteNames.WandDirections).Select(d => atlas.IndexOf(SpriteNames.Wand(d)))];
    }

    /// <summary>
    /// Emits the VFX of the tick just stepped: the flash of <paramref name="cast"/> at the Wand's orb over <paramref name="orb"/>
    /// along <paramref name="aim"/>, the trail of every Projectile in <paramref name="world"/> and each of <paramref name="impacts"/>.
    /// </summary>
    public void Record(World world, IReadOnlyList<Impact> impacts, CastResult? cast, Position orb, int aim, long tick, bool flashes = true)
    {
        if (cast is not null)
        {
            Cast(cast, orb, aim, flashes);
        }

        foreach (ref var chunk in world.Query(Flying))
        {
            var projectiles = chunk.GetSpan<Projectile>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                Trail(in projectiles[i], positions[i], tick + chunk.Entities[i].Id);
            }
        }

        for (var i = 0; i < impacts.Count; i++)
        {
            Hit(impacts[i]);
        }
    }

    /// <summary>The glow of a Projectile of <paramref name="spell"/>, a fire trail's when it leaves one.</summary>
    public Rgba32 Glow(SpellId spell, Materials.MaterialId trail) => trail == Materials.MaterialId.None ? _spells[spell].Effect.Look.Light : LightColors.Fire;

    /// <summary>Queues the Projectiles, their glow and the Training Dummies for a frame <paramref name="blend"/> of the way to the latest tick.</summary>
    public void Queue(WorldRenderer renderer, World world, Motion motion, int blend)
    {
        foreach (ref var chunk in world.Query(Flying))
        {
            var projectiles = chunk.GetSpan<Projectile>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var at = motion.At(chunk.Entities[i], positions[i], blend);
                QueueProjectile(renderer, in projectiles[i], at.CellX, at.CellY);
            }
        }

        foreach (ref var chunk in world.Query(Dummies))
        {
            var dummies = chunk.GetSpan<Dummy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                renderer.Sprites.Add(dummies[i].ShownTicks > Dummy.FlashTicks ? _dummyHit : _dummy, positions[i].CellX, positions[i].CellY);
            }
        }
    }

    /// <summary>Queues the Wand held with the Wizard, its orb at <see cref="Projectile.Height"/> over world Cell (<paramref name="x"/>, <paramref name="y"/>) and pointing along <paramref name="aim"/>, and the orb's light.</summary>
    public void QueueWand(WorldRenderer renderer, int x, int y, int aim)
    {
        var (dx, dy) = IntMath.Around(0, 0, Sub, aim);
        renderer.Sprites.AddWithWizard(_wand[SpriteNames.Direction(dx, dy)], x, y, Projectile.Height);
        renderer.Lights.Add(x, y - Projectile.Height, OrbRadius, OrbLight);
    }

    /// <summary>Draws the damage each Training Dummy shows, rising over it.</summary>
    public static void DrawDamage(Framebuffer target, Camera camera, World world)
    {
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

    /// <summary>Queues Projectile <paramref name="p"/> at world Cell (x, y), facing the way it flies, and its glow: its Spell's light, or fire's while it burns.</summary>
    internal void QueueProjectile(WorldRenderer renderer, in Projectile p, int x, int y)
    {
        if (_looks[p.Spell.Index] is { } look)
        {
            renderer.Sprites.Add(look[SpriteNames.Direction(p.Vx, p.Vy)], x, y, SpriteLayer.Standing, lift: Projectile.Height);
        }

        renderer.Lights.Add(x, y - Projectile.Height, GlowRadius, Glow(p.Spell, p.Stats.Trail), 190);
    }

    /// <summary>The flare of <paramref name="cast"/> at the Wand's orb over <paramref name="orb"/>, in the first Projectile's colors, with <paramref name="flashes"/>, and sparks along <paramref name="aim"/> for each Projectile.</summary>
    internal void Cast(CastResult cast, Position orb, int aim, bool flashes = true)
    {
        var count = cast.Projectiles.Count;
        if (count == 0)
        {
            return;
        }

        if (flashes)
        {
            _effects.Burst(_spells[cast.Projectiles[0].Spell].Effect.Look, orb.X, orb.Y, Air, 3 + count, 7, BurstParts.Core);
        }

        for (var i = 0; i < count; i++)
        {
            var effect = _spells[cast.Projectiles[i].Spell].Effect;
            _effects.Spray(MoteKind.Spark, effect.Look, orb.X, orb.Y, Air, 3, 360, aim + cast.Projectiles[i].Offset, 340, 8, lift: 40);
        }
    }

    /// <summary>The motes a Projectile at <paramref name="at"/> sheds this tick, behind it: its Spell's trail, flames when it burns, sparks when a Modifier made it stronger.</summary>
    internal void Trail(in Projectile p, Position at, long beat)
    {
        var spell = _spells[p.Spell];
        var effect = spell.Effect;
        var behind = IntMath.Angle(-p.Vx, -p.Vy);
        if (beat % Math.Max(1, effect.TrailEvery) == 0)
        {
            var life = effect.Trail == MoteKind.Glint ? 9 : 16;
            _effects.Spray(effect.Trail, effect.Look, at.X, at.Y, Air, 1, 70, behind, 700, life, size: 2);
        }

        if (p.Stats.Trail != Materials.MaterialId.None)
        {
            _effects.Spray(MoteKind.Flame, EffectLook.Fire, at.X, at.Y, Air, 1, 60, behind, 900, 12, lift: 50);
            if (beat % 3 == 0)
            {
                _effects.Spray(MoteKind.Smoke, EffectLook.Smoke, at.X, at.Y, Air, 1, 30, behind, 900, 28, lift: 40);
            }
        }

        if (p.Stats.Damage > spell.Projectile.Damage)
        {
            _effects.Spray(MoteKind.Spark, EffectLook.Fire, at.X, at.Y, Air, 1, 110, behind, 500, 7);
        }
    }

    /// <summary>What a hit throws: a skip of sparks off a bounce, steam where water puts a trail out, flames where fire lights one, a bolt of lightning along an arc, the Blast of an explosion, else sparks and a flash, and a crystal flash where a Payload is released.</summary>
    internal void Hit(Impact impact)
    {
        var effect = _spells[impact.Spell].Effect;
        var look = effect.Look;
        var (x, y) = ((impact.X * Sub) + (Sub / 2), (impact.Y * Sub) + (Sub / 2));
        switch (impact.Kind)
        {
            case ImpactKind.Bounce:
                _effects.Burst(look, x, y, Air, 2, 5, BurstParts.Core);
                _effects.Spray(MoteKind.Spark, look, x, y, Air, 3, 260, 0, Turns.Whole, 10, lift: 60);
                break;
            case ImpactKind.Quench:
                _effects.Spray(MoteKind.Smoke, EffectLook.Steam, x, y, Sub * 2, 4, 60, 0, Turns.Whole, 30, lift: 50, size: 2);
                break;
            case ImpactKind.Kindle:
                _effects.Spray(MoteKind.Flame, EffectLook.Fire, x, y, Air, 5, 140, 0, Turns.Whole, 14, lift: 80);
                break;
            case ImpactKind.Arc:
                _effects.Arc(look, impact.FromX, impact.FromY, impact.X, impact.Y, Projectile.Height);
                break;
            case ImpactKind.Blast:
                _effects.Blast(look, impact.X, impact.Y, Projectile.Height, impact.Radius);
                break;
            default:
                _effects.Burst(look, x, y, Air, effect.HitRadius, 9, BurstParts.Core | BurstParts.Ring, 24, 260);
                _effects.Spray(MoteKind.Spark, look, x, y, Air, effect.Sparks, 300, 0, Turns.Whole, 12, lift: 120);
                if (impact.Released)
                {
                    _effects.Burst(EffectLook.Crystal, x, y, Air, 8, 9, BurstParts.Core | BurstParts.Ring, 24, 260);
                    _effects.Spray(MoteKind.Glint, EffectLook.Crystal, x, y, Air, 6, 300, 0, Turns.Whole, 12, lift: 120);
                }

                if (impact.Kind == ImpactKind.Wall)
                {
                    _effects.Spray(MoteKind.Debris, EffectLook.Dust, x, y, Air, 2, 120, 0, Turns.Whole, 30, lift: 40, size: 2);
                }

                break;
        }
    }
}
