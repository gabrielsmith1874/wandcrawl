using System.Globalization;
using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Hub: the Wizard's throne hall (<see cref="ThroneRoomScript"/>), where the Hero beat it, looted its hoards and
/// took its power. The game starts here with the Prologue (<see cref="Prologue"/>), which shows it, and a run over
/// returns here without it. The Wizard walks the hall and casts its starting Wand, and sets off down after what it
/// lost by the Trapdoor: coming up to it starts the way down (<see cref="TrapdoorDrop"/>), which holds the Wizard while it
/// walks to the rim as the lid swings up, hops onto the hole and drops through, until the view has faded to black, and
/// then asks for the run.
/// </summary>
public sealed class HubScene : IPlayScene, IDisposable
{
    public const string Name = "hub";

    /// <summary>The Hub opening with the Prologue, the scene the game starts in.</summary>
    public const string PrologueName = "prologue";

    /// <summary>How near the Trapdoor's middle, in Cells along either axis, the Wizard must come to set off down through it.</summary>
    public const int TrapdoorReach = 16;

    private const int FootstepTicks = 14;
    private const int ChunkMargin = 2 * ChunkCoord.Size;
    private const int Drips = 20;
    private const int Crackle = 30;
    private const int Sub = Position.SubCells;

    // The Wizard's poses facing down: standing, and a stride; each facing has its idle, then its walk frames.
    private const int Striding = SpriteNames.WizardIdleFrames + 1;

    // A cold blue-violet dark, so the fire and candlelight pool warm against it, as the windows' light falls cold.
    private static readonly AmbientLight Hall = AmbientLight.Even(new(80, 76, 108), new(198, 190, 216));
    private static readonly Rgba32 GoldLight = LightColors.Dimmed(LightColors.Candle, 220);
    private static readonly Rgba32 PowerLight = new(170, 110, 230);
    private static readonly EffectLook Gore = EffectLook.Of(new(142, 38, 54));
    private static readonly Rgba32 WakeLight = new(190, 68, 68);

    private readonly Run _run;
    private readonly MaterialLayer _layer;
    private readonly Entity _wizard;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private readonly FloorView _bars;
    private readonly Motion _motion = new();
    private readonly int[] _wizardSprites;
    private readonly int[] _wizardHitSprites;
    private readonly int[] _trapdoorSprites;
    private readonly int[] _heroSprites;
    private readonly int _heroStrike;
    private readonly int _heroSwing;
    private readonly int _fallen;
    private readonly int _waking;
    private readonly int[] _hoards;
    private readonly int _kneeling;
    private readonly int _marker;
    private readonly WandSystem _wand;
    private readonly ProjectileSystem _projectiles;
    private readonly WandView _wandView;
    private readonly FeelView _feel;
    private readonly WandHud _hud;
    private readonly UiArt _ui;
    private readonly Effects _effects;
    private long _ticks;

    // Ticks the Prologue has played, Prologue.Ticks once over or never played; ticks since the Wizard came up to the Trapdoor, 0 while it walks.
    private int _prologue;
    private int _descent;

    // Presentation only: whether the last tick moved the world.
    private bool _advanced;

    /// <param name="prologue">Whether the Hub opens with the Prologue.</param>
    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    public HubScene(ulong seed, Content content, SpriteAtlas? atlas = null, bool prologue = false, int workers = MaterialLayerOptions.PlayWorkers)
    {
        atlas ??= PlaceholderAtlas.Create();
        var bounds = ThroneRoomScript.Bounds;
        _layer = new MaterialLayer(
            seed,
            new MaterialLayerOptions
            {
                ActiveWidth = bounds.Right - bounds.Left + 1 + (2 * ChunkMargin),
                ActiveHeight = bounds.Bottom - bounds.Top + 1 + (2 * ChunkMargin),
                Workers = workers,
            },
            new StructureLayout(new RockChunks(), [new ThroneRoomScript()]));
        _layer.SetFocus((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
        _run = new Run(seed, content);
        _run.Register<Position>();
        _run.Register<Wizard>();
        _run.Register<Projectile>();
        var (x, y) = Body.NearestFit(_layer, ThroneRoomScript.Start.X, ThroneRoomScript.Start.Y, WizardSystem.Radius);
        _wizard = _run.World.Create(Position.FromCells(x, y), default(Wizard));
        _run.Add(new WizardSystem(_wizard, _layer));
        _projectiles = new ProjectileSystem(_layer, [.. ThroneRoomScript.Fixtures.Where(p => p.Kind is PropKind.Brazier or PropKind.FireBowl).Select(p => (p.X, p.Y))]);
        _wand = new WandSystem(_wizard, BaseSpells.Make(content, BaseSpells.StartingStats, BaseSpells.StartingDeck, _run.Stream("wand.wizard")), _projectiles);
        _run.Add(_wand);
        _run.Add(_projectiles);
        _prologue = prologue ? 0 : Prologue.Ticks;

        _renderer = new WorldRenderer(atlas);
        _props = new StructureView(atlas);
        var poses = SpriteNames.WizardPoses().ToList();
        _wizardSprites = [.. poses.Select(atlas.IndexOf)];
        _wizardHitSprites = [.. poses.Select(name => atlas.IndexOf(name + "-hit"))];
        _trapdoorSprites = [.. Enumerable.Range(0, SpriteNames.TrapdoorFrames).Select(f => atlas.IndexOf(SpriteNames.Trapdoor(f)))];
        _heroSprites = [.. Enum.GetValues<WizardFacing>().SelectMany(facing => Enumerable.Range(0, SpriteNames.HeroFrames).Select(f => atlas.IndexOf(SpriteNames.Hero(facing, f))))];
        _heroStrike = atlas.IndexOf(SpriteNames.HeroStrike);
        _heroSwing = atlas.IndexOf(SpriteNames.HeroSwing);
        _fallen = atlas.IndexOf(SpriteNames.WizardFallen);
        _waking = atlas.IndexOf(SpriteNames.WizardWaking);
        _hoards = [.. Enumerable.Range(0, SpriteNames.HoardStages).Select(s => atlas.IndexOf(SpriteNames.Hoard(s)))];
        _kneeling = atlas.IndexOf(SpriteNames.WizardKneeling);
        _marker = atlas.IndexOf(SpriteNames.WizardMarker);
        _ui = new UiArt(atlas);
        _bars = new FloorView(_ui, content.RoomKinds);
        _effects = new Effects(seed);
        _wandView = new WandView(atlas, content.Spells, _effects);
        _feel = new FeelView(_wandView);
        _hud = new WandHud(_ui, content.Spells);
    }

    public SoundCues Cues { get; } = new();

    public MusicMood Mood => new(0, !_advanced) { Drips = Drips, Crackle = Crackle };

    public Camera View { get; private set; }

    public Settings Settings { get; set; } = new();

    public string? NextScene { get; private set; }

    public Position WizardPosition => _run.World.Get<Position>(_wizard);

    public MaterialLayer Layer => _layer;

    /// <summary>The Entities: the Wizard and its Projectiles.</summary>
    public World World => _run.World;

    public Wand Wand => _wand.Wand;

    /// <summary>Whether the Prologue plays, and the Wizard is held.</summary>
    public bool InPrologue => _prologue < Prologue.Ticks;

    /// <summary>Whether the Wizard is on its way down through the Trapdoor, held until the run begins.</summary>
    public bool Descending => _descent > 0;

    public (int X, int Y) AimOrigin { get; private set; } = (Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);

    public void Step(long tick, in TickInput input)
    {
        _motion.Capture(_run.World);
        var before = WizardPosition;
        var held = InPrologue || _descent > 0;
        if (InPrologue)
        {
            // A confirm that comes with a dodge is Space; only Enter, pad A or a click skips.
            var skip = (input.Has(InputActions.Confirm) && !input.Has(InputActions.Dodge)) || input.Has(InputActions.PointerPressed);
            _prologue = skip ? Prologue.Ticks : _prologue + 1;
            if (!skip)
            {
                Tell(_prologue - 1);
            }
        }
        else if (_descent == 0 && AtTrapdoor(before))
        {
            _run.World.Get<Wizard>(_wizard).Velocity = (0, 0);
            (_descent, held) = (1, true);
        }
        else if (_descent > 0)
        {
            _descent++;
        }

        var stepped = held ? new TickInput(0, 0, input.PointerX, input.PointerY, InputActions.None, input.Aim) : input;
        _run.Step(_ticks++, stepped);
        _layer.Step();
        _advanced = true;

        // The world's VFX hold with the blow, as a Hitstop holds them.
        if (!Prologue.Holding((long)(_prologue - 1) * Motion.Full))
        {
            _effects.Step();
        }

        _wandView.Record(_run.World, _projectiles.Impacts, _wand.LastCast, WandSystem.Orb(WizardPosition, stepped.Aim), stepped.Aim, _ticks, Settings.Flashes);
        _feel.Advance(_ticks, stepped, _run.World.Get<Wizard>(_wizard), WizardPosition, _wand.LastCast, _projectiles.Impacts, Cues);
        RaiseCues(before);
        if (_descent > TrapdoorDrop.Ticks)
        {
            NextScene = FloorScene.Name;
        }
    }

    /// <summary>Draws the latest tick with the Reticle <see cref="WandView.ReticleReach"/> along the Aim, where a pad puts it.</summary>
    public void Render(Framebuffer target)
    {
        DrawWorld(target, Motion.Full);
        var (x, y) = IntMath.Around(AimOrigin.X, AimOrigin.Y, WandView.ReticleReach, _run.Input.Aim);
        DrawOverlay(target, x, y);
    }

    public void Render(Framebuffer target, int pointerX, int pointerY)
    {
        DrawWorld(target, Motion.Full);
        DrawOverlay(target, pointerX, pointerY);
    }

    public void Present(Framebuffer target, int pointerX, int pointerY, int blend)
    {
        DrawWorld(target, _advanced ? blend : Motion.Full);
        RoomScene.MarkStill(target, _renderer.Drawn);
        DrawOverlay(target, pointerX, pointerY);
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(_ticks);
        hasher.Add(_prologue);
        hasher.Add(_descent);
        _run.HashState(hasher);
        _layer.HashState(hasher);
        Wand.AddTo(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        var p = WizardPosition;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"hub: ticks={_ticks} prologue={_prologue} descent={_descent} next={NextScene ?? "-"}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wizard: x={p.X} y={p.Y}"));
        var wand = Wand;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wand: mana={wand.Mana}/{wand.MaxMana} wait={wand.Wait} recharging={wand.Recharging} deck={string.Join(',', wand.Deck)} discard={string.Join(',', wand.Discard)}"));
        _run.DumpState(writer);
        _layer.DumpState(writer);
    }

    public void Dispose()
    {
        _run.Dispose();
        _layer.Dispose();
    }

    /// <summary>Whether the Wizard at <paramref name="at"/> has come up to the Trapdoor.</summary>
    public static bool AtTrapdoor(Position at)
    {
        var (x, y) = ThroneRoomScript.Trapdoor;
        return Math.Abs(at.CellX - x) <= TrapdoorReach && Math.Abs(at.CellY - y) <= TrapdoorReach;
    }

    /// <summary>
    /// What real tick <paramref name="beat"/> of the Prologue is heard and seen to do: the Hero's footsteps, the blow and
    /// its hold, the Wizard thrown down, gold and power streaming into the Hero, its drop, the slam, the Wizard rising.
    /// </summary>
    private void Tell(int beat)
    {
        var t = Prologue.Clock((long)beat * Motion.Full);
        var tick = (int)(t / Motion.Full);

        // The hold repeats the blow's tick; its beats sound once.
        if (beat > 0 && Prologue.Clock((long)(beat - 1) * Motion.Full) / Motion.Full == tick)
        {
            return;
        }

        var hero = Prologue.Hero(t);
        var start = ThroneRoomScript.Start;
        var (bx, by, _) = Prologue.Flung(t, start);
        var (tx, ty) = ThroneRoomScript.Trapdoor;
        if (hero.Striding && tick > 0 && Prologue.Frame(hero, t) != Prologue.Frame(Prologue.Hero(t - Motion.Full), t - Motion.Full) && Prologue.Frame(hero, t) % 2 == 1)
        {
            Cues.Raise(SoundCue.FootstepHard, hero.X - start.X, hero.Y - start.Y);
        }

        switch (tick)
        {
            case Prologue.Charge:
                Cues.Raise(SoundCue.Lock);
                break;
            case Prologue.Raise:
                // A glint runs up the raised blade.
                _effects.Mote(MoteKind.Glint, EffectLook.Crystal, (hero.X + 4) * Sub, (hero.Y - 24) * Sub, 0, 0, 0, 0, 12, 2);
                break;
            case Prologue.Blow:
                // A small gold flash where the blade meets the upper left of the body, gold sparks and blood flung off it,
                // so the struck Wizard still shows through the blow.
                Cues.Raise(SoundCue.Hit);
                Cues.Raise(SoundCue.Hurt);
                _feel.Hurt();
                _feel.Shake(90);
                _effects.Burst(EffectLook.Gold, (start.X - 2) * Sub, start.Y * Sub, 11 * Sub, 6, 10, BurstParts.Core, 44, 230);
                _effects.Spray(MoteKind.Spark, EffectLook.Gold, (start.X - 2) * Sub, start.Y * Sub, 11 * Sub, 12, 320, 0, Turns.Whole, 18, lift: 80);
                _effects.Spray(MoteKind.Debris, Gore, (start.X - 2) * Sub, start.Y * Sub, 10 * Sub, 10, 240, 3 * Turns.Whole / 4, 900, 30, lift: 70, size: 2);
                break;
            case Prologue.Landed:
                Cues.Raise(SoundCue.BossLand);
                _feel.Land(_effects, Position.FromCells(bx, by));
                break;
            case Prologue.Drain:
                Cues.Raise(SoundCue.Spawn);
                break;
            case Prologue.Down:
                Cues.Raise(SoundCue.DoorOpen, tx - start.X, ty - start.Y);
                break;
            case Prologue.Down + TrapdoorDrop.Open + TrapdoorDrop.Hop:
                Cues.Raise(SoundCue.Blink, tx - start.X, ty - start.Y);
                break;
            case Prologue.Slam:
                Cues.Raise(SoundCue.DoorShut, tx - start.X, ty - start.Y);
                _feel.Shake(30);
                foreach (var side in (int[])[Turns.Whole / 4, 3 * Turns.Whole / 4])
                {
                    _effects.Spray(MoteKind.Smoke, EffectLook.Dust, (tx + (side < Turns.Whole / 2 ? 9 : -9)) * Sub, ty * Sub, 0, 5, 200, side, 300, 22, lift: 2, size: 2);
                }

                break;
            case Prologue.Wake:
                // The eyes catch light again: a red flash at the helm and embers rising off it.
                Cues.Raise(SoundCue.Ignite);
                _effects.Burst(EffectLook.Of(WakeLight), (bx - 7) * Sub, by * Sub, 2 * Sub, 2, 12, BurstParts.Core, 24, 200);
                _effects.Spray(MoteKind.Ember, EffectLook.Fire, (bx - 7) * Sub, by * Sub, 3 * Sub, 6, 50, 0, Turns.Whole, 30, lift: 40);
                break;
            case Prologue.Rise:
                Cues.Raise(SoundCue.FootstepHard);
                break;
            case Prologue.Risen:
                Cues.Raise(SoundCue.BossRoar);
                _feel.Shake(25);
                _effects.Burst(EffectLook.Arcane, start.X * Sub, start.Y * Sub, 10 * Sub, 18, 14, BurstParts.Ring, 40, 200);
                _effects.Spray(MoteKind.Ember, EffectLook.Arcane, start.X * Sub, start.Y * Sub, 8 * Sub, 14, 120, 0, Turns.Whole, 30, lift: 60);
                break;
        }

        // The Wizard's power, then both hoards at once, flow into the Hero: streaks flying straight to its chest, glints where
        // they land. None set off that would still be flying once the Hero moves on.
        foreach (var (from, span, (sx, sy), look) in ((int, int, (int, int), EffectLook)[])[(Prologue.Drain, Prologue.Draining, (bx, by - 4), EffectLook.Arcane), (Prologue.Loot, Prologue.Looting, ThroneRoomScript.HoardWest, EffectLook.Gold), (Prologue.Loot, Prologue.Looting, ThroneRoomScript.HoardEast, EffectLook.Gold)])
        {
            const int Flight = 16;
            if (!Prologue.Taking(tick, from, span))
            {
                continue;
            }

            for (var i = 0; i < 2 && tick < from + span - Flight; i++)
            {
                // Each streak flies up and over in an arc, so the gold clears the fire bowls on its way.
                var (jx, jy) = ((((tick * 37) + (i * 71)) % 21) - 10, (((tick * 53) + (i * 29)) % 7) - 5);
                var (x0, y0) = ((sx + jx) * Sub, (sy + jy) * Sub);
                var (x1, y1) = (hero.X * Sub, (hero.Y - 10) * Sub);
                _effects.Mote(MoteKind.Stream, look, x0, y0, 0, (x1 - x0) / Flight, (y1 - y0) / Flight, Effects.StreamFall * Flight / 2, Flight, 1);
            }

            if (tick % 4 == 0 && tick < from + span - Flight)
            {
                _effects.Mote(MoteKind.Glint, look, hero.X * Sub, (hero.Y - 10) * Sub, 0, 0, 0, 0, 10, 2);
            }

            // The chimes quicken as the gold runs out; the drain hums low instead.
            var into = tick - from;
            var every = from == Prologue.Drain ? 12 : into < span / 3 ? 8 : into < 2 * span / 3 ? 6 : 4;
            if (into % every == 0)
            {
                Cues.Raise(from == Prologue.Drain ? SoundCue.Steam : SoundCue.SpellFound, sx - start.X, sy - start.Y);
            }

            // Each time a hoard sinks a stage, a scatter of gold jumps off it; the last with the bells.
            if (from != Prologue.Drain && Stage(Prologue.Left(t)) != Stage(Prologue.Left(t - Motion.Full)))
            {
                _effects.Spray(MoteKind.Debris, EffectLook.Gold, sx * Sub, sy * Sub, 2 * Sub, 12, 200, 0, Turns.Whole, 30, lift: 60);
                if (Prologue.Left(t) == 0)
                {
                    Cues.Raise(SoundCue.Clear, sx - start.X, sy - start.Y);
                }
            }
        }
    }

    private void RaiseCues(Position before)
    {
        var wizard = WizardPosition;
        foreach (var reaction in _layer.Reactions)
        {
            if (MaterialCatalog.RuleFor(reaction.Active, reaction.Other) is { } rule && SoundCues.Of(rule, reaction.Other) is { } cue)
            {
                Cues.Raise(cue, reaction.X - wizard.CellX, reaction.Y - wizard.CellY);
            }
        }

        if (_wand.LastCast is { Projectiles.Count: > 0 })
        {
            Cues.Raise(SoundCue.Cast);
        }

        foreach (var impact in _projectiles.Impacts)
        {
            Cues.Raise(impact, _run.Content.Spells[impact.Spell], wizard.CellX, wizard.CellY);
        }

        // The Trapdoor creaks up, the Wizard's feet leave the floor, and it drops with a rush of air.
        var beat = _descent - 1;
        if (beat == 0)
        {
            Cues.Raise(SoundCue.DoorOpen);
        }
        else if (beat == TrapdoorDrop.Open)
        {
            Cues.Raise(SoundCue.FootstepHard);
        }
        else if (beat == TrapdoorDrop.Open + TrapdoorDrop.Hop)
        {
            Cues.Raise(SoundCue.Blink);
        }

        if (_descent == 0 && !InPrologue && wizard != before && _ticks % FootstepTicks == 0 && _layer.TryGetCell(wizard.CellX, wizard.CellY, out var underfoot))
        {
            Cues.Raise(SoundCues.Footstep(underfoot.Material));
        }
    }

    /// <summary>Draws the world <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before the latest to it.</summary>
    private void DrawWorld(Framebuffer target, int blend)
    {
        var world = _run.World;
        var now = WizardPosition;
        var wizard = _motion.At(_wizard, now, blend);

        // The Prologue's own time, where it stands once it is over; the way down's.
        var real = InPrologue ? Math.Max(0L, ((_prologue - 1L) * Motion.Full) + blend) : (long)Prologue.Ticks * Motion.Full;
        var told = Prologue.Clock(real);
        var at = Math.Max(0L, ((_descent - 1L) * Motion.Full) + blend);

        var bounds = ThroneRoomScript.Bounds;
        var (fx, fy) = Prologue.Focus(told);
        var camera = InPrologue ? Camera.CenteredOn(fx, fy, target.Width, target.Height) : Camera.CenteredOn(wizard, target.Width, target.Height);
        var (left, top) = (RoomScene.Keep(camera.Left, bounds.Left, bounds.Right, target.Width), RoomScene.Keep(camera.Top, bounds.Top, bounds.Bottom, target.Height));
        var leaned = _feel.Lean(new Camera(left, top, left == camera.Left ? camera.SubX : 0, top == camera.Top ? camera.SubY : 0), blend);
        camera = _feel.Shaken(leaned, blend, Settings.ShakePercent);

        _renderer.Begin(target, camera, _layer);
        _renderer.Lights.Field.Roofed = true;
        _renderer.Lights.Detail = Settings.Lighting;
        _props.Queue(_renderer, camera, target.Width, target.Height, ThroneRoomScript.Fixtures, lit: true, _ticks);
        QueueHoard(ThroneRoomScript.HoardWest, Prologue.Left(told));
        QueueHoard(ThroneRoomScript.HoardEast, Prologue.Left(told));

        var (tx, ty) = ThroneRoomScript.Trapdoor;
        _renderer.Sprites.Add(_trapdoorSprites[_descent > 0 ? TrapdoorDrop.Trapdoor(at) : InPrologue ? Prologue.Trapdoor(told) : 0], tx, ty, SpriteLayer.Ground);
        if (InPrologue)
        {
            QueueHero(told);
        }

        var drawn = wizard;
        if (InPrologue && Prologue.Holding(real))
        {
            // Struck: the world holds on the Wizard as the blow lands, flashing pale where it stood.
            _renderer.Sprites.AddWizard(_wizardHitSprites[0], now.CellX, now.CellY, false, _marker, now.CellY - 2);
        }
        else if (InPrologue && Prologue.Fallen(told))
        {
            // Thrown back in an arc to lie at the throne's foot, its power ebbing as the Hero drains it, its eyes burning again as it wakes.
            var (x, y, lift) = Prologue.Flung(told, (now.CellX, now.CellY));
            _renderer.Sprites.Add(Prologue.Waking(told) ? _waking : _fallen, x, y, SpriteLayer.Standing, lift: lift);
            var power = Prologue.Power(told);
            if (power > 0)
            {
                _renderer.Lights.Add(x, y - 4, 10 + (14 * power / 256), PowerLight, 120 * power / 256);
            }

            if (Prologue.Waking(told))
            {
                _renderer.Lights.Add(x - 6, y - 2, 18, WakeLight, 220);

                // The guardians' eyes kindle with their master's.
                foreach (var gx in (int[])[-46, 46])
                {
                    _renderer.Lights.Add(gx, -127, 10, WakeLight, 150);
                }
            }

            drawn = Position.FromCells(x, y);
        }
        else if (InPrologue && Prologue.Rising(told) < 256 && told >= Prologue.Rise * Motion.Full)
        {
            // Pushing up from the floor: on one knee, a gauntlet on the ground, then stretching tall, then itself.
            var (y0, y1) = (now.CellY - Prologue.Knockback, now.CellY);
            var y = y0 + ((y1 - y0) * Prologue.Rising(told) / 256);
            var (sx, sy) = Prologue.RiseSquash(told);
            var kneeling = Prologue.Rising(told) < 128;
            _renderer.Sprites.AddWithWizard(kneeling ? _kneeling : _wizardSprites[0], now.CellX, y, 0, kneeling ? SpriteBatch.FullScale : sx, kneeling ? SpriteBatch.FullScale : sy);
            drawn = Position.FromCells(now.CellX, y);
        }
        else if (_descent > 0 && TrapdoorDrop.Below(at) > 0)
        {
            // Through the hole, shown only above its front edge, so it drops out of sight.
            _renderer.Sprites.Add(_wizardSprites[0], tx, ty, SpriteLayer.Standing, lift: -TrapdoorDrop.Below(at), clip: ty + TrapdoorDrop.Rim + 1);
            drawn = Position.FromCells(tx, ty + TrapdoorDrop.Below(at));
        }
        else if (_descent > 0)
        {
            // Walking up to the rim as the lid swings up, then a crouch, a hop in an arc onto the hole, and a crouch on it.
            var (rx, ry) = (tx, ty - TrapdoorDrop.Edge);
            var walked = TrapdoorDrop.Approach(at);
            var hopped = TrapdoorDrop.Hopped(at);
            var (x, y) = hopped == 0
                ? (now.CellX + ((rx - now.CellX) * walked / 256), now.CellY + ((ry - now.CellY) * walked / 256))
                : (rx + ((tx - rx) * hopped / 256), ry + ((ty - ry) * hopped / 256));
            var (sx, sy) = TrapdoorDrop.HopSquash(at);
            var pose = walked < 256 ? SpriteNames.WizardIdleFrames + (int)(at / Motion.Full / 4 % SpriteNames.WizardWalkFrames) : hopped is > 0 and < 256 ? Striding : 0;
            _renderer.Sprites.AddWithWizard(_wizardSprites[pose], x, y, TrapdoorDrop.HopLift(at), sx, sy);
            drawn = Position.FromCells(x, y);
        }
        else if (!world.Get<Wizard>(_wizard).Vanished)
        {
            var (sprite, flip) = FeelView.Pose(_run.Input, world.Get<Wizard>(_wizard), _ticks, still: InPrologue);
            var (rx, ry) = _feel.Recoil();
            var sprites = InPrologue && Prologue.Holding(real) ? _wizardHitSprites : _wizardSprites;
            _renderer.Sprites.AddWizard(sprites[sprite], wizard.CellX + rx, wizard.CellY + ry, flip, _marker, wizard.CellY - 2);
            if (!InPrologue)
            {
                _feel.QueueWand(_renderer, wizard, _run.Input.Aim, Settings.Flashes);
            }
        }

        _feel.QueueSparks(_renderer.Lights, Settings.Flashes);
        AimOrigin = (leaned.ScreenX(wizard.CellX), leaned.ScreenY(wizard.CellY - Projectile.Height));
        _wandView.Queue(_renderer, world, _motion, blend);

        // The lantern goes with the body as drawn, and goes out while it lies beaten. Before the blow the Wizard glows with
        // the violet power the Hero comes to take, not a lantern's warmth.
        if (InPrologue && told < Prologue.Blow * Motion.Full)
        {
            _renderer.Lights.Add(drawn.CellX, drawn.CellY - 8, 30, PowerLight, 170);
        }
        else if (!(InPrologue && Prologue.Fallen(told)))
        {
            _feel.QueueLantern(_renderer.Lights, drawn, drawn, blend);
        }

        if (Settings.Flashes)
        {
            _effects.QueueLights(_renderer.Lights, blend);
        }

        _renderer.Weather = Weather.Clear;
        _renderer.AmbientLight = Hall;
        _renderer.Render(target, camera, _layer, weatherTime: (_ticks * Motion.Full) + blend);
        View = _advanced ? camera : camera with { SubX = 0, SubY = 0 };
        _effects.Draw(target, View with { SubX = 0, SubY = 0 }, blend);
        _feel.DrawOver(target, View with { SubX = 0, SubY = 0 }, world, _motion, blend, Settings.Flashes);
        if (InPrologue)
        {
            var arriving = Prologue.Title(told, 12, Prologue.Charge - 4);
            var alone = Prologue.Title(told, Prologue.Risen, Prologue.End - 4);
            var (name, epithet, title) = arriving > 0 ? ("THE HERO", "COME FOR YOUR HOARD, DREADLORD", arriving) : ("THE DREADLORD", "GO DOWN. TAKE BACK WHAT WAS YOURS.", alone);
            _bars.DrawIntro(target, name, epithet, UiDraw.Danger, Prologue.Shown(told), title, Prologue.Bars);
            if (told >= Prologue.SkipHint * Motion.Full && Prologue.Shown(told) == 256)
            {
                UiDraw.TextRight(target, "ENTER  SKIP", target.Width - 6, target.Height - Prologue.Bars + ((Prologue.Bars - TinyFont.Height) / 2), UiDraw.Faint);
            }

            UiDraw.Fade(target, Prologue.Dark(told));
        }

        if (_descent > 0)
        {
            UiDraw.Fade(target, TrapdoorDrop.Dark(at));
        }
    }

    /// <summary>Queues a hoard with <paramref name="left"/>/256 of its gold left: sinking a stage at a time as it empties, its glow dimming, then what the Hero left.</summary>
    private void QueueHoard((int X, int Y) at, int left)
    {
        _renderer.Sprites.Add(_hoards[Stage(left)], at.X, at.Y);
        if (left > 0)
        {
            _renderer.Lights.Add(at.X, at.Y - 4, 8 + (16 * left / 256), GoldLight, 90 * left / 256);
        }
    }

    /// <summary>The hoard's stage for <paramref name="left"/>/256 of its gold left: whole, half gone, a scatter, looted.</summary>
    private static int Stage(int left) => left > 170 ? 0 : left > 85 ? 1 : left > 0 ? 2 : SpriteNames.HoardStages - 1;

    /// <summary>Queues the Hero where the Prologue has it at <paramref name="told"/>, with a light at its chest while it takes what is not its own.</summary>
    private void QueueHero(long told)
    {
        var hero = Prologue.Hero(told);
        if (hero.Gone)
        {
            return;
        }

        var sprite = hero.Raised ? _heroStrike : hero.Swung ? _heroSwing : _heroSprites[((int)hero.Facing * SpriteNames.HeroFrames) + Prologue.Frame(hero, told)];
        if (hero.Below > 0)
        {
            var (tx, ty) = ThroneRoomScript.Trapdoor;
            _renderer.Sprites.Add(sprite, tx, ty, SpriteLayer.Standing, lift: -hero.Below, clip: ty + TrapdoorDrop.Rim + 1);
            return;
        }

        _renderer.Sprites.Add(sprite, hero.X, hero.Y, SpriteLayer.Standing, hero.Left, hero.Lift);
        var tick = (int)(told / Motion.Full);
        var drained = Prologue.Taking(tick, Prologue.Drain, Prologue.Draining);
        if (drained || Prologue.Taking(tick, Prologue.Loot, Prologue.Looting))
        {
            _renderer.Lights.Add(hero.X, hero.Y - 10, 22, drained ? PowerLight : GoldLight, 110);
        }
    }

    /// <summary>The Reticle at the pointer and the Wand's corner over the drawn world, while the Wizard walks.</summary>
    private void DrawOverlay(Framebuffer target, int pointerX, int pointerY)
    {
        if (_descent > 0 || InPrologue)
        {
            return;
        }

        _wandView.DrawReticle(target, _ui, pointerX, pointerY);
        _feel.DrawReticle(target, pointerX, pointerY, Wand);
        _hud.Draw(target, Wand);
    }
}
