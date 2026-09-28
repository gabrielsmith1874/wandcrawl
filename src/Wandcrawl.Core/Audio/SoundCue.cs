using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Audio;

/// <summary>A moment of play that a sound effect answers.</summary>
public enum SoundCue : byte
{
    Steam,
    Ignite,
    Shatter,
    Glaze,
    FootstepSoft,
    FootstepHard,
    FootstepWet,
    Click,
    MenuOpen,
    MenuMove,
    Cast,

    /// <summary>A Spark Bolt meets something: the impact of a Spell that names no other.</summary>
    Impact,
    SpellFound,
    Refused,

    /// <summary>The Wizard is hit.</summary>
    Hurt,

    /// <summary>An enemy is slain.</summary>
    Slain,

    /// <summary>A spitter fires its Shot.</summary>
    Spit,

    /// <summary>A Room's enemies begin to spawn.</summary>
    Spawn,

    /// <summary>A guarded Room's Doors lock.</summary>
    Lock,

    /// <summary>A Room is cleared and its Doors open.</summary>
    Clear,

    /// <summary>The Wizard dies and the run ends.</summary>
    GameOver,

    /// <summary>A Projectile hits an enemy or a Training Dummy.</summary>
    Hit,

    /// <summary>A Bouncing Burst bounces off a wall, or meets something.</summary>
    Bounce,

    /// <summary>A Projectile meets something and releases its Payload.</summary>
    Release,

    /// <summary>A Shot bursts on a wall.</summary>
    Splat,

    /// <summary>A Door's slab slides open.</summary>
    DoorOpen,

    /// <summary>A Door's slab slams shut.</summary>
    DoorShut,

    /// <summary>The Wizard vanishes in a Blink.</summary>
    Blink,

    /// <summary>A Boss starts the Telegraph of an attack.</summary>
    BossRoar,

    /// <summary>A Boss bursts a ring of Shots.</summary>
    BossRing,

    /// <summary>A Boss is slain.</summary>
    BossSlain,

    /// <summary>A Boss lands in its Room at the end of its Boss Intro.</summary>
    BossLand,

    /// <summary>Lightning meets something, or a Projectile arcs on to another enemy.</summary>
    Zap,

    /// <summary>A Projectile explodes in a Blast.</summary>
    Explosion,

    /// <summary>The Cinder Colossus starts the Telegraph of an attack.</summary>
    ColossusRoar,

    /// <summary>A charging body slams into a wall.</summary>
    Slam,

    /// <summary>The Rime Lich starts the Telegraph of an attack.</summary>
    LichWail,

    /// <summary>The Wizard picks up Gold.</summary>
    Coin,

    /// <summary>The Wizard buys a Ware in the Shop.</summary>
    Buy,

    /// <summary>The Hollow Pharaoh starts the Telegraph of an attack.</summary>
    PharaohDirge,

    /// <summary>The Tempest Engine starts the Telegraph of an attack.</summary>
    EngineWhine,
}

/// <summary>
/// A raised Sound Cue: where it happened, in Cells from the Wizard (the middle of the view), and how
/// many times it was raised since it was last taken, which the Mixer hears as one louder sound.
/// </summary>
public readonly record struct CueEvent(SoundCue Cue, int X, int Y, int Count);

/// <summary>
/// Sound cues a scene raised since they were last taken. This is output for the shell's Mixer, like
/// pixels: it is derived from state, never read back by the simulation, and neither hashed nor
/// replayed. Each cue is kept once until taken, at the raise nearest the Wizard, counting its
/// raises, so a frame of several ticks or a burst of hits plays it once.
/// </summary>
public sealed class SoundCues
{
    private static readonly int Count = Enum.GetValues<SoundCue>().Length;

    private readonly List<SoundCue> _order = [];
    private readonly int[] _raised = new int[Count];
    private readonly (int X, int Y)[] _at = new (int, int)[Count];

    /// <summary>The cues waiting to be taken, in the order first raised.</summary>
    public IReadOnlyList<SoundCue> Pending => _order;

    /// <summary>The baked file name of a cue's sound, without extension or variation: kebab case, such as "rank-up".</summary>
    public static string FileName(SoundCue cue) => SpriteNames.Kebab(cue.ToString());

    /// <summary>The cue of a Reaction of <paramref name="rule"/> on a Cell of <paramref name="other"/>, if it makes a sound.</summary>
    public static SoundCue? Of(ReactionRule rule, MaterialId other) =>
        rule.OtherInto == MaterialId.Steam || rule.ActiveInto == MaterialId.Steam || (other == MaterialId.Ice && rule.OtherInto == MaterialId.Water) ? SoundCue.Steam
        : rule.OtherInto == MaterialId.Fire && other != MaterialId.Fire ? SoundCue.Ignite
        : rule.OtherInto == MaterialId.Glass ? SoundCue.Glaze
        : rule.OtherInto == MaterialId.Rubble ? SoundCue.Shatter
        : null;

    /// <summary>The cue of a footstep on <paramref name="underfoot"/>.</summary>
    public static SoundCue Footstep(MaterialId underfoot) => underfoot switch
    {
        MaterialId.Water or MaterialId.Oil or MaterialId.ChargedWater => SoundCue.FootstepWet,
        MaterialId.Stone or MaterialId.Flagstone or MaterialId.Masonry or MaterialId.Rubble or MaterialId.Glass or MaterialId.Ice => SoundCue.FootstepHard,
        _ => SoundCue.FootstepSoft,
    };

    /// <summary>Raises <paramref name="cue"/> (<paramref name="x"/>, <paramref name="y"/>) Cells from the Wizard.</summary>
    public void Raise(SoundCue cue, int x = 0, int y = 0)
    {
        var i = (int)cue;
        if (_raised[i]++ == 0)
        {
            _order.Add(cue);
            _at[i] = (x, y);
        }
        else if (Math.Abs(x) + Math.Abs(y) < Math.Abs(_at[i].X) + Math.Abs(_at[i].Y))
        {
            _at[i] = (x, y);
        }
    }

    /// <summary>
    /// Raises the sound of <paramref name="impact"/>, a Projectile of <paramref name="spell"/> meeting
    /// something, for the Wizard at (<paramref name="wizardX"/>, <paramref name="wizardY"/>): the Spell's
    /// own impact, or the release of its Payload, and a hit when it met a body; water putting its trail out hisses instead,
    /// fire lighting it catches, an arc zaps and a Blast explodes.
    /// </summary>
    public void Raise(in Impact impact, SpellDef spell, int wizardX, int wizardY)
    {
        var (x, y) = (impact.X - wizardX, impact.Y - wizardY);
        SoundCue? only = impact.Kind switch
        {
            ImpactKind.Quench => SoundCue.Steam,
            ImpactKind.Kindle => SoundCue.Ignite,
            ImpactKind.Arc => SoundCue.Zap,
            ImpactKind.Blast => SoundCue.Explosion,
            _ => null,
        };
        if (only is { } cue)
        {
            Raise(cue, x, y);
            return;
        }

        Raise(impact.Released ? SoundCue.Release : spell.Impact, x, y);
        if (impact.Kind is ImpactKind.Enemy or ImpactKind.Dummy)
        {
            Raise(SoundCue.Hit, x, y);
        }
    }

    /// <summary>Moves every pending cue into <paramref name="into"/>, in the order first raised.</summary>
    public void TakeInto(List<CueEvent> into)
    {
        foreach (var cue in _order)
        {
            var i = (int)cue;
            into.Add(new CueEvent(cue, _at[i].X, _at[i].Y, _raised[i]));
            _raised[i] = 0;
        }

        _order.Clear();
    }
}
