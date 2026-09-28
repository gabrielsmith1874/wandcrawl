namespace Wandcrawl.Core.Audio;

/// <summary>A group of sounds under one volume. Every bus sits under the master volume.</summary>
public enum Bus : byte
{
    Sfx,
    Ui,
    Music,
}

/// <summary>
/// How the Mixer treats one Sound Cue.
/// </summary>
/// <param name="Priority">Who wins a Voice when all are taken: higher steals from lower, never the other way.</param>
/// <param name="Voices">The most Voices of this cue playing at once; a new one past it replaces the oldest.</param>
/// <param name="CooldownMs">A raise this soon after the last one merges into that Voice, making it louder, instead of starting another.</param>
public readonly record struct CueMix(Bus Bus, int Priority, int Voices, int CooldownMs)
{
    /// <summary>Panned and softened by where it happened relative to the Wizard.</summary>
    public bool Positional { get; init; }

    /// <summary>How far, in dB, this cue ducks the other sound effects and the music while it plays; 0 for none.</summary>
    public int DuckDb { get; init; }

    public int DuckMs { get; init; }

    /// <summary>The cooldown counts from the last raise, not the last start: a cue raised on and on plays once, until it stops for the cooldown.</summary>
    public bool Sustained { get; init; }

    /// <summary>The random pitch spread of each play, in cents either way.</summary>
    public int PitchCents { get; init; } = 35;

    /// <summary>How much louder, in dB, each raise merged into a Voice makes it; 0 drops the merged raise.</summary>
    public float MergeDb { get; init; } = 1.5f;

    public static CueMix For(SoundCue cue) => cue switch
    {
        SoundCue.MenuOpen => new(Bus.Ui, 3, 1, 80) { DuckDb = 4, DuckMs = 400, PitchCents = 20 },
        SoundCue.Click => new(Bus.Ui, 3, 2, 40) { PitchCents = 25 },
        // Held casting fires every few ticks: one quiet cue per cast at most, never building up.
        SoundCue.Cast => new(Bus.Sfx, 2, 2, 90) { PitchCents = 60, MergeDb = 0 },
        SoundCue.Impact or SoundCue.Release => new(Bus.Sfx, 1, 3, 60) { Positional = true, PitchCents = 80 },
        SoundCue.Bounce => new(Bus.Sfx, 0, 3, 80) { Positional = true, PitchCents = 120, MergeDb = 0.5f },
        SoundCue.Zap => new(Bus.Sfx, 1, 3, 50) { Positional = true, PitchCents = 150, MergeDb = 0.5f },
        SoundCue.Explosion => new(Bus.Sfx, 2, 3, 90) { Positional = true, PitchCents = 80, DuckDb = 2, DuckMs = 200 },
        SoundCue.Hit => new(Bus.Sfx, 2, 4, 50) { Positional = true, PitchCents = 70 },
        SoundCue.Splat => new(Bus.Sfx, 1, 2, 80) { Positional = true, PitchCents = 90 },
        SoundCue.DoorOpen or SoundCue.DoorShut => new(Bus.Sfx, 2, 2, 150) { Positional = true, PitchCents = 40 },
        SoundCue.MenuMove => new(Bus.Ui, 3, 2, 30) { PitchCents = 15 },
        SoundCue.Steam or SoundCue.Shatter or SoundCue.Glaze => new(Bus.Sfx, 1, 2, 120) { Positional = true },

        // Fire spreading raises it nearly every tick: it marks a fire catching, and the Crackle Ambience carries a fire that goes on.
        SoundCue.Ignite => new(Bus.Sfx, 1, 2, 400) { Positional = true, MergeDb = 0.5f, Sustained = true },
        SoundCue.FootstepSoft or SoundCue.FootstepHard or SoundCue.FootstepWet => new(Bus.Sfx, 0, 2, 100) { PitchCents = 60 },
        SoundCue.SpellFound => new(Bus.Sfx, 3, 1, 120) { DuckDb = 3, DuckMs = 300, PitchCents = 0 },
        SoundCue.Refused => new(Bus.Ui, 3, 1, 150) { PitchCents = 10 },
        SoundCue.Hurt => new(Bus.Sfx, 3, 1, 150) { DuckDb = 3, DuckMs = 250, PitchCents = 30 },
        SoundCue.Slain => new(Bus.Sfx, 2, 3, 60) { Positional = true, PitchCents = 60 },
        SoundCue.Spit => new(Bus.Sfx, 1, 2, 80) { Positional = true, PitchCents = 70 },
        SoundCue.Spawn => new(Bus.Sfx, 2, 1, 200) { PitchCents = 20 },
        SoundCue.Lock or SoundCue.Clear => new(Bus.Sfx, 3, 1, 300) { DuckDb = 3, DuckMs = 400, PitchCents = 10 },
        SoundCue.Blink => new(Bus.Sfx, 2, 1, 150) { PitchCents = 60 },
        SoundCue.GameOver => new(Bus.Sfx, 3, 1, 1000) { DuckDb = 8, DuckMs = 1200, PitchCents = 0 },
        SoundCue.BossRoar => new(Bus.Sfx, 3, 1, 400) { Positional = true, DuckDb = 2, DuckMs = 300, PitchCents = 40 },
        SoundCue.BossRing => new(Bus.Sfx, 2, 2, 200) { Positional = true, PitchCents = 50 },
        SoundCue.BossSlain => new(Bus.Sfx, 3, 1, 1000) { DuckDb = 6, DuckMs = 900, PitchCents = 0 },
        SoundCue.BossLand => new(Bus.Sfx, 3, 1, 500) { DuckDb = 4, DuckMs = 500, PitchCents = 0 },
        SoundCue.ColossusRoar => new(Bus.Sfx, 3, 1, 400) { Positional = true, DuckDb = 2, DuckMs = 300, PitchCents = 40 },
        SoundCue.Slam => new(Bus.Sfx, 3, 1, 300) { Positional = true, DuckDb = 3, DuckMs = 300, PitchCents = 30 },
        SoundCue.LichWail => new(Bus.Sfx, 3, 1, 400) { Positional = true, DuckDb = 2, DuckMs = 300, PitchCents = 40 },

        // Several Coins taken at once are one brighter chink, never a pile of them.
        SoundCue.Coin => new(Bus.Sfx, 2, 2, 60) { PitchCents = 80, MergeDb = 0.5f },
        SoundCue.Buy => new(Bus.Sfx, 3, 1, 200) { DuckDb = 3, DuckMs = 300, PitchCents = 0 },
        SoundCue.PharaohDirge => new(Bus.Sfx, 3, 1, 400) { Positional = true, DuckDb = 2, DuckMs = 300, PitchCents = 30 },
        SoundCue.EngineWhine => new(Bus.Sfx, 3, 1, 400) { Positional = true, DuckDb = 2, DuckMs = 300, PitchCents = 40 },
        _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, "No mix for this cue."),
    };
}
