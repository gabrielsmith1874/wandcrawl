namespace Wandcrawl.Art.Synth;

/// <summary>The source of a layer. The pitched waves are band-limited (<see cref="Wavetables"/>); the noises are shaped.</summary>
public enum Osc : byte
{
    Sine,

    Triangle,

    Saw,

    /// <summary>A pulse of <see cref="Layer.Width"/>.</summary>
    Square,

    White,

    /// <summary>White noise falling 3 dB an octave.</summary>
    Pink,

    /// <summary>White noise falling 6 dB an octave.</summary>
    Brown,

    /// <summary>Sparse random clicks, <see cref="Layer.Pitch"/> a second on average: fire, ice, debris, droplets.</summary>
    Crackle,
}

public enum FilterMode : byte
{
    None,
    LowPass,
    BandPass,
    HighPass,
}

/// <summary>
/// One layer of a sound: a source (optionally unison, frequency- or ring-modulated) gliding in pitch,
/// through a resonant state-variable filter sweeping its cutoff, a soft drive and an
/// attack, hold and exponential decay. Times are seconds, pitches and cutoffs hertz.
/// </summary>
public sealed record Layer
{
    /// <summary>When the layer starts, from the start of the sound.</summary>
    public double Start { get; init; }

    public Osc Osc { get; init; } = Osc.Sine;

    public double Pitch { get; init; } = 440;

    /// <summary>Where the pitch glides to; 0 holds <see cref="Pitch"/>.</summary>
    public double PitchEnd { get; init; }

    /// <summary>Time constant of the glide.</summary>
    public double Glide { get; init; } = 0.1;

    /// <summary>Share of each <see cref="Osc.Square"/> period spent high.</summary>
    public double Width { get; init; } = 0.5;

    /// <summary>Copies of the source, spread over <see cref="Detune"/> cents with random phases.</summary>
    public int Unison { get; init; } = 1;

    public double Detune { get; init; } = 14;

    /// <summary>Pitch wobble depth in cents.</summary>
    public double Vibrato { get; init; }

    public double VibratoRate { get; init; } = 5;

    /// <summary>Frequency modulation of a sine: the modulator's pitch ratio and the modulation index.</summary>
    public double FmRatio { get; init; } = 1;

    public double FmIndex { get; init; }

    /// <summary>Time constant of the index falling away; 0 holds it.</summary>
    public double FmDecay { get; init; }

    /// <summary>Ring modulation by a sine of this pitch; 0 for none.</summary>
    public double Ring { get; init; }

    public double Attack { get; init; } = 0.002;

    public double Hold { get; init; }

    /// <summary>Time to fall 60 dB after the hold.</summary>
    public double Decay { get; init; } = 0.2;

    /// <summary>Loudness wobble depth, 0 to 1.</summary>
    public double Tremolo { get; init; }

    public double TremoloRate { get; init; } = 6;

    public FilterMode Filter { get; init; }

    public double Cutoff { get; init; } = 2000;

    /// <summary>Where the cutoff sweeps to; 0 holds <see cref="Cutoff"/>.</summary>
    public double CutoffEnd { get; init; }

    /// <summary>Time constant of the cutoff sweep.</summary>
    public double Sweep { get; init; } = 0.1;

    /// <summary>The filter's Q: 0.7 is flat, higher rings.</summary>
    public double Resonance { get; init; } = 0.707;

    /// <summary>Slow cutoff wobble depth in octaves.</summary>
    public double CutoffLfo { get; init; }

    public double CutoffLfoRate { get; init; } = 0.1;

    /// <summary>Soft saturation after the filter; 0 for none.</summary>
    public double Drive { get; init; }

    public double Gain { get; init; } = 1;

    /// <summary>Place in the stereo field, -1 left to 1 right. Only Stems are stereo.</summary>
    public double Pan { get; init; }

    public double End => Start + Attack + Hold + Decay;
}

/// <summary>A reverb on the tail: <paramref name="Mix"/> of wet, a room of <paramref name="Size"/> and <paramref name="Damp"/> (both 0 to 1).</summary>
public sealed record Space(double Mix, double Size = 0.5, double Damp = 0.5);

/// <summary>A feedback delay whose repeats darken through a low-pass at <paramref name="Tone"/>.</summary>
public sealed record Echo(double Delay, double Feedback, double Mix, double Tone = 4000);

/// <summary>
/// A sound effect: layers mixed (transient, body, tail), then the echo and the reverb, normalized to
/// its <paramref name="Loudness"/>: the loudest 50 ms, weighted, in dBFS (see <see cref="Meter"/>).
/// </summary>
public sealed record Sound(double Loudness, params Layer[] Layers)
{
    public Space? Reverb { get; init; }

    public Echo? Echo { get; init; }
}
