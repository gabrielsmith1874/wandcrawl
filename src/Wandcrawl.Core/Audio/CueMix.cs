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

    /// <summary>How far, in dB, this cue ducks the other sound effectsand the music while it plays; 0 for none.</summary>
    public int DuckDb { get; init; }

    public int DuckMs { get; init; }

    /// <summary>The random pitch spread of each play, in cents either way.</summary>
    public int PitchCents { get; init; } = 35;

    public static CueMix For(SoundCue cue) => cue switch
    {
        SoundCue.MenuOpen => new(Bus.Ui, 3, 1, 80) { DuckDb = 4, DuckMs = 400, PitchCents = 20 },
        SoundCue.Click => new(Bus.Ui, 3, 2, 40) { PitchCents = 25 },
        SoundCue.Cast => new(Bus.Sfx, 2, 3, 40) { PitchCents = 50 },
        SoundCue.Impact => new(Bus.Sfx, 1, 3, 60) { Positional = true, PitchCents = 80 },
        SoundCue.MenuMove => new(Bus.Ui, 3, 2, 30) { PitchCents = 15 },
        SoundCue.Steam or SoundCue.Ignite or SoundCue.Shatter or SoundCue.Glaze => new(Bus.Sfx, 1, 2, 120) { Positional = true },
        SoundCue.FootstepSoft or SoundCue.FootstepHard or SoundCue.FootstepWet => new(Bus.Sfx, 0, 2, 100) { PitchCents = 60 },
        SoundCue.SpellFound => new(Bus.Sfx, 3, 1, 120) { DuckDb = 3, DuckMs = 300, PitchCents = 0 },
        SoundCue.Refused => new(Bus.Ui, 3, 1, 150) { PitchCents = 10 },
        SoundCue.Hurt => new(Bus.Sfx, 3, 1, 150) { DuckDb = 3, DuckMs = 250, PitchCents = 30 },
        SoundCue.Slain => new(Bus.Sfx, 2, 3, 60) { Positional = true, PitchCents = 60 },
        SoundCue.Spit => new(Bus.Sfx, 1, 2, 80) { Positional = true, PitchCents = 70 },
        SoundCue.Spawn => new(Bus.Sfx, 2, 1, 200) { PitchCents = 20 },
        SoundCue.Lock or SoundCue.Clear => new(Bus.Sfx, 3, 1, 300) { DuckDb = 3, DuckMs = 400, PitchCents = 10 },
        SoundCue.Roll => new(Bus.Sfx, 2, 1, 150) { PitchCents = 60 },
        SoundCue.GameOver => new(Bus.Sfx, 3, 1, 1000) { DuckDb = 8, DuckMs = 1200, PitchCents = 0 },
        _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, "No mix for this cue."),
    };
}
