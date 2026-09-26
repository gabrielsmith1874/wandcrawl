using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Synth;

/// <summary>
/// Renders a <see cref="Sound"/> to mono samples at its loudness: each layer, then the echo and the
/// reverb, with DC removed, the silent tail trimmed and a short fade at the end. The same sound and
/// generator state always give the same samples.
/// </summary>
public static class Synthesizer
{
    public const int SampleRate = 44100;

    /// <summary>The loudest sample of any baked sound, -1 dBFS.</summary>
    public const double Ceiling = 0.891;

    /// <summary>Where a sound whose peak would pass <see cref="Ceiling"/> starts to bend softly under it.</summary>
    public const double Knee = 0.6 * Ceiling;

    // Pitch, cutoff, modulation and wobbles are recomputed every this many samples.
    private const int ControlRate = 16;
    private const double FadeSeconds = 0.005;

    public static float[] Render(Sound sound, Rng rng)
    {
        var length = (int)Math.Ceiling((sound.Layers.Max(l => l.End) + TailOf(sound)) * SampleRate) + 64;
        var mix = new double[length];
        foreach (var layer in sound.Layers)
        {
            var start = (int)(layer.Start * SampleRate);
            var samples = RenderLayer(layer, rng, length - start);
            for (var i = 0; i < samples.Length; i++)
            {
                mix[start + i] += samples[i];
            }
        }

        if (sound.Echo is { } echo)
        {
            ApplyEcho(mix, echo);
        }

        if (sound.Reverb is { } space)
        {
            var reverb = new Reverb(space.Size, space.Damp);
            for (var i = 0; i < mix.Length; i++)
            {
                mix[i] += space.Mix * reverb.Process(mix[i]);
            }
        }

        RemoveDc(mix, 0, 1);
        var peak = mix.Max(Math.Abs);
        var end = mix.Length;
        while (end > 1 && Math.Abs(mix[end - 1]) < peak * 1e-3)
        {
            end--;
        }

        mix = mix[..end];
        FadeOut(mix, 0, 1);
        return ToLoudness(mix, sound.Loudness, 1, Meter.ShortTermDb);
    }

    /// <summary>
    /// The samples of one layer from its own start, at most <paramref name="maxLength"/>. With a
    /// <paramref name="period"/>, its pitches, wobbles and noise repeat every that many samples, so a
    /// layer without glides loops seamlessly; Stems use it for their beds.
    /// </summary>
    internal static double[] RenderLayer(Layer l, Rng rng, int maxLength, int period = 0)
    {
        var length = Math.Max(0, Math.Min(maxLength, (int)Math.Ceiling((l.Attack + l.Hold + l.Decay) * SampleRate)));
        var output = new double[length];
        var voices = Math.Max(1, l.Unison);
        var ratios = new double[voices];
        var phases = new double[voices];
        var steps = new double[voices];
        var octaves = new int[voices];
        for (var v = 0; v < voices; v++)
        {
            var cents = voices == 1 ? 0 : (-l.Detune / 2) + (l.Detune * v / (voices - 1));
            ratios[v] = Math.Pow(2, cents / 1200);
            phases[v] = voices == 1 ? 0 : rng.NextFloat();
        }

        var noise = period > 0 && l.Osc >= Osc.White ? NoiseTable(rng, period) : null;
        var pitched = l.Osc < Osc.White;
        var loudness = 1 / Math.Sqrt(voices);
        var (vibratoRate, tremoloRate, lfoRate) = (Periodic(l.VibratoRate, period), Periodic(l.TremoloRate, period), Periodic(l.CutoffLfoRate, period));
        var filter = default(Svf);
        var (modPhase, modStep, ringPhase, index, tremolo) = (0.0, 0.0, 0.0, l.FmIndex, 1.0);
        Span<double> pink = stackalloc double[7];
        var brown = 0.0;
        var attack = Math.Max(1, (int)(l.Attack * SampleRate));
        var holdEnd = attack + (int)(l.Hold * SampleRate);
        var fall = Math.Exp(Math.Log(0.001) / Math.Max(1, l.Decay * SampleRate));
        var decay = 1.0;
        var crackle = 1 - (l.Pitch / SampleRate);
        for (var i = 0; i < length; i++)
        {
            if (i % ControlRate == 0)
            {
                var t = (double)i / SampleRate;
                var pitch = Glide(l.Pitch, l.PitchEnd, l.Glide, t) * Math.Pow(2, l.Vibrato / 1200 * Math.Sin(2 * Math.PI * vibratoRate * t));
                for (var v = 0; v < voices; v++)
                {
                    steps[v] = Periodic(pitch * ratios[v], period) / SampleRate;
                    octaves[v] = Wavetables.Octave(steps[v] * SampleRate);
                }

                modStep = pitch * l.FmRatio / SampleRate;
                index = l.FmDecay > 0 ? l.FmIndex * Math.Exp(-t / l.FmDecay) : l.FmIndex;
                tremolo = 1 - (l.Tremolo * (0.5 - (0.5 * Math.Cos(2 * Math.PI * tremoloRate * t))));
                if (l.Filter != FilterMode.None)
                {
                    var cutoff = Glide(l.Cutoff, l.CutoffEnd, l.Sweep, t) * Math.Pow(2, l.CutoffLfo * Math.Sin(2 * Math.PI * lfoRate * t));
                    filter.Tune(cutoff, l.Resonance, SampleRate);
                }
            }

            double s;
            if (pitched)
            {
                s = 0;
                for (var v = 0; v < voices; v++)
                {
                    s += Wave(l, ref phases[v], steps[v], octaves[v], modPhase, index);
                }

                s *= loudness;
                modPhase += modStep;
                modPhase -= Math.Floor(modPhase);
            }
            else
            {
                var n = noise is null ? (rng.NextFloat() * 2) - 1 : noise[i % period];
                s = l.Osc switch
                {
                    Osc.Pink => Pink(pink, n),
                    Osc.Brown => 3.5 * (brown = (brown + (0.02 * n)) / 1.02),
                    Osc.Crackle => Math.Abs(n) > crackle ? Math.Sign(n) * (0.4 + (0.6 * (Math.Abs(n) - crackle) / (1 - crackle))) : 0,
                    _ => n,
                };
            }

            if (l.Ring > 0)
            {
                s *= Math.Sin(2 * Math.PI * ringPhase);
                ringPhase += l.Ring / SampleRate;
                ringPhase -= Math.Floor(ringPhase);
            }

            if (l.Filter != FilterMode.None)
            {
                s = filter.Process(s, l.Filter);
            }

            if (l.Drive > 0)
            {
                s = Math.Tanh(s * (1 + l.Drive));
            }

            double envelope;
            if (i < attack)
            {
                envelope = (double)i / attack;
            }
            else if (i < holdEnd)
            {
                envelope = 1;
            }
            else
            {
                decay *= fall;
                envelope = Math.Max(0, (decay - 0.001) / 0.999);
            }

            output[i] = s * envelope * tremolo * l.Gain;
        }

        return output;
    }

    /// <summary>
    /// Scales <paramref name="x"/> (interleaved over <paramref name="channels"/>) until <paramref name="meter"/>
    /// reads <paramref name="target"/> dB, bending peaks that would pass <see cref="Ceiling"/> softly under it.
    /// </summary>
    internal static float[] ToLoudness(double[] x, double target, int channels, Func<float[], int, double> meter)
    {
        var y = new float[x.Length];
        var peak = x.Length == 0 ? 0 : x.Max(Math.Abs);
        var gain = 1.0;
        for (var pass = 0; pass < 8; pass++)
        {
            var clip = peak * gain > Ceiling;
            for (var i = 0; i < x.Length; i++)
            {
                y[i] = (float)(clip ? Dsp.SoftClip(x[i] * gain, Knee, Ceiling) : x[i] * gain);
            }

            var off = target - meter(y, channels);
            if (!double.IsFinite(off) || Math.Abs(off) < 0.05)
            {
                break;
            }

            gain *= Math.Pow(10, off / 20);
        }

        return y;
    }

    /// <summary>A one-pole high-pass at 15 Hz over one channel of interleaved samples.</summary>
    internal static void RemoveDc(double[] x, int channel, int channels)
    {
        const double pole = 0.9979;
        var (inPrev, outPrev) = (0.0, 0.0);
        for (var i = channel; i < x.Length; i += channels)
        {
            var y = x[i] - inPrev + (pole * outPrev);
            (inPrev, outPrev, x[i]) = (x[i], y, y);
        }
    }

    private static void FadeOut(double[] x, int channel, int channels)
    {
        var frames = x.Length / channels;
        var fade = Math.Min(frames, (int)(FadeSeconds * SampleRate));
        for (var f = 0; f < fade; f++)
        {
            x[((frames - 1 - f) * channels) + channel] *= (double)f / fade;
        }
    }

    private static double Wave(Layer l, ref double phase, double dt, int octave, double modPhase, double index)
    {
        var s = l.Osc switch
        {
            Osc.Saw => Wavetables.Saw(octave, phase),
            Osc.Square => Wavetables.Saw(octave, phase) - Wavetables.Saw(octave, phase < l.Width ? phase - l.Width + 1 : phase - l.Width),
            Osc.Triangle => Wavetables.Triangle(octave, phase),
            _ => Math.Sin((2 * Math.PI * phase) + (index * Math.Sin(2 * Math.PI * modPhase))),
        };
        phase += dt;
        phase -= Math.Floor(phase);
        return s;
    }

    // Paul Kellet's refined pink filter.
    private static double Pink(Span<double> b, double w)
    {
        b[0] = (0.99886 * b[0]) + (w * 0.0555179);
        b[1] = (0.99332 * b[1]) + (w * 0.0750759);
        b[2] = (0.96900 * b[2]) + (w * 0.1538520);
        b[3] = (0.86650 * b[3]) + (w * 0.3104856);
        b[4] = (0.55000 * b[4]) + (w * 0.5329522);
        b[5] = (-0.7616 * b[5]) - (w * 0.0168980);
        var pink = b[0] + b[1] + b[2] + b[3] + b[4] + b[5] + b[6] + (w * 0.5362);
        b[6] = w * 0.115926;
        return pink * 0.11;
    }

    private static double Glide(double from, double to, double tau, double t) =>
        to <= 0 || tau <= 0 ? from : to * Math.Pow(from / to, Math.Exp(-t / tau));

    /// <summary>The nearest rate that repeats a whole number of times every <paramref name="period"/> samples; unchanged without one.</summary>
    private static double Periodic(double hz, int period) => period > 0 ? Math.Round(hz * period / SampleRate) * SampleRate / period : hz;

    private static double[] NoiseTable(Rng rng, int period)
    {
        var table = new double[period];
        for (var i = 0; i < period; i++)
        {
            table[i] = (rng.NextFloat() * 2) - 1;
        }

        return table;
    }

    private static double TailOf(Sound sound)
    {
        var tail = 0.02;
        if (sound.Echo is { } echo)
        {
            tail += Math.Min(2.5, echo.Delay * Math.Log(0.001) / Math.Log(Math.Clamp(echo.Feedback, 0.01, 0.95)));
        }

        if (sound.Reverb is { } space)
        {
            tail += 0.5 + (2.5 * space.Size);
        }

        return tail;
    }

    private static void ApplyEcho(double[] x, Echo echo)
    {
        var line = new double[Math.Max(1, (int)(echo.Delay * SampleRate))];
        var tone = 1 - Math.Exp(-2 * Math.PI * echo.Tone / SampleRate);
        var (at, low) = (0, 0.0);
        for (var i = 0; i < x.Length; i++)
        {
            var delayed = line[at];
            low += tone * ((x[i] + (delayed * echo.Feedback)) - low);
            line[at] = low;
            at = (at + 1) % line.Length;
            x[i] += echo.Mix * delayed;
        }
    }
}
