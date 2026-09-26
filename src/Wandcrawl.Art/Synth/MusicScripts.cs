using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Synth;

/// <summary>
/// The Sound Scripts of the Stems: generative ambient music in D at 96 beats a minute, and the
/// Ambience, every Stem one loop of 8 bars (20 s) long, so the Mixer plays them in step and fades them
/// by play state. Each variation is its own draw: the drone's progression and scattered bells, the
/// pulse's plucks, the surge's arpeggios, where the drips fall. The Mixer picks one each loop.
/// </summary>
public static class MusicScripts
{
    public const int LoopFrames = 20 * Synthesizer.SampleRate;

    private const double Beat = 0.625;
    private const double Bar = 4 * Beat;
    private const double LoopSeconds = 8 * Bar;

    public static int Variations(MusicStem stem) => stem == MusicStem.Crackle ? 1 : 2;

    /// <summary>The loudness of a Stem over its whole loop (<see cref="Meter.IntegratedDb"/>): the music under the sound effects, the Ambience under the music.</summary>
    public static double Loudness(MusicStem stem) => stem switch
    {
        MusicStem.Drone => -25,
        MusicStem.Pulse => -27,
        MusicStem.Surge => -28,
        MusicStem.Drips => -34,
        _ => -32,
    };

    /// <summary>Variation <paramref name="variation"/> of <paramref name="stem"/>: one loop, interleaved stereo.</summary>
    public static float[] Render(MusicStem stem, int variation, ulong seed)
    {
        var rng = Rng.Stream(seed, $"music.{SoundBank.FileName(stem)}.{variation}");
        var loop = new Loop(LoopFrames);
        switch (stem)
        {
            case MusicStem.Drone:
                Drone(loop, rng, variation);
                return loop.Finish(new Space(0.5, 0.92, 0.65), Loudness(stem));
            case MusicStem.Pulse:
                Pulse(loop, rng, variation);
                return loop.Finish(new Space(0.2, 0.5, 0.5), Loudness(stem));
            case MusicStem.Surge:
                Surge(loop, rng);
                return loop.Finish(new Space(0.18, 0.5, 0.5), Loudness(stem));
            case MusicStem.Drips:
                Drips(loop, rng);
                return loop.Finish(new Space(0.6, 0.9, 0.55), Loudness(stem));
            case MusicStem.Crackle:
                Crackle(loop, rng);
                return loop.Finish(new Space(0.15, 0.4, 0.6), Loudness(stem));
            default:
                throw new ArgumentOutOfRangeException(nameof(stem), stem, "No Sound Script for this Stem.");
        }
    }

    private static void Drone(Loop loop, Rng rng, int variation)
    {
        loop.Bed(new Layer { Osc = Osc.Saw, Unison = 4, Detune = 20, Pitch = Midi(38), Filter = FilterMode.LowPass, Cutoff = 300, CutoffLfo = 0.8, CutoffLfoRate = 1 / LoopSeconds, Drive = 0.5, Gain = 0.3, Pan = 0.15 }, rng);
        loop.Bed(new Layer { Pitch = Midi(33), Tremolo = 0.25, TremoloRate = 1 / LoopSeconds, Gain = 0.15 }, rng);
        loop.Bed(new Layer { Osc = Osc.Brown, Filter = FilterMode.BandPass, Cutoff = 700, Resonance = 0.7, CutoffLfo = 1, CutoffLfoRate = 2 / LoopSeconds, Tremolo = 0.4, TremoloRate = 1 / LoopSeconds, Gain = 0.3, Pan = -0.3 }, rng);
        loop.Bed(new Layer { Osc = Osc.Crackle, Pitch = 6, Filter = FilterMode.BandPass, Cutoff = 2500, Gain = 0.2, Pan = 0.4 }, rng);
        int[][] chords = variation == 0
            ? [[50, 53, 57, 63], [46, 50, 53, 57], [50, 55, 58, 62], [45, 52, 55, 58]]
            : [[50, 53, 57, 62], [51, 55, 58, 63], [48, 51, 55, 60], [46, 50, 53, 58]];
        Pads(loop, rng, chords, Osc.Saw, 1300, 0.18);
        Bells(loop, rng, [62, 63, 67, 69, 74, 75], 4, 3, 1.41, 0.22);
    }

    private static void Pulse(Loop loop, Rng rng, int variation)
    {
        int[] roots = [38, 38, 34, 36];
        bool[] plucks = variation == 0 ? [true, false, true, true, false, true, true, false] : [true, false, false, true, false, true, false, true];
        double[] shakes = [1, 0.4, 0.7, 0.4];
        for (var beat = 0; beat < 32; beat++)
        {
            var at = beat * Beat;
            loop.Note(new Layer { Start = at, Pitch = 90, PitchEnd = 50, Glide = 0.04, Decay = 0.3, Drive = 0.6, Gain = 0.7 }, rng);
            loop.Note(new Layer { Start = at, Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 3000, Decay = 0.012, Gain = 0.3 }, rng);
            for (var sixteenth = 0; sixteenth < 4; sixteenth++)
            {
                loop.Note(new Layer { Start = at + (sixteenth * Beat / 4), Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 7000, Decay = 0.04, Gain = 0.18 * shakes[sixteenth], Pan = 0.3 }, rng);
            }
        }

        for (var eighth = 0; eighth < 64; eighth++)
        {
            if (plucks[eighth % 8])
            {
                var root = roots[eighth / 16];
                loop.Note(new Layer { Start = eighth * Beat / 2, Osc = Osc.Saw, Pitch = Midi(root), Filter = FilterMode.LowPass, Cutoff = 900, CutoffEnd = 250, Sweep = 0.08, Resonance = 3, Decay = 0.22, Gain = eighth % 8 == 0 ? 0.6 : 0.4, Pan = -0.2 }, rng);
            }
        }
    }

    /// <summary>
    /// Over the pulse's roots, two bars each: sixteenth-note arpeggios an octave and more up, each bar
    /// its own random order of the chord, a snare on beats two and four, and a tom fill in the last bar.
    /// </summary>
    private static void Surge(Loop loop, Rng rng)
    {
        int[][] chords = [[62, 65, 69, 74], [62, 65, 69, 72], [58, 62, 65, 70], [60, 64, 67, 72]];
        for (var bar = 0; bar < 8; bar++)
        {
            var chord = chords[bar / 2];
            var order = new int[chord.Length];
            for (var i = 0; i < order.Length; i++)
            {
                order[i] = chord[rng.NextInt(chord.Length)];
            }

            for (var sixteenth = 0; sixteenth < 16; sixteenth++)
            {
                var at = (bar * Bar) + (sixteenth * Beat / 4);
                var accent = sixteenth % 4 == 0 ? 0.55 : 0.35;
                loop.Note(new Layer { Start = at, Osc = Osc.Saw, Pitch = Midi(order[sixteenth % order.Length]), Filter = FilterMode.LowPass, Cutoff = 2400, CutoffEnd = 700, Sweep = 0.05, Resonance = 2, Decay = 0.13, Gain = accent, Pan = sixteenth % 2 == 0 ? -0.35 : 0.35 }, rng);
            }

            foreach (var beat in (ReadOnlySpan<int>)[1, 3])
            {
                var at = (bar * Bar) + (beat * Beat);
                loop.Note(new Layer { Start = at, Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 1900, Resonance = 0.9, Decay = 0.14, Gain = 0.45, Pan = 0.1 }, rng);
                loop.Note(new Layer { Start = at, Osc = Osc.Triangle, Pitch = 190, PitchEnd = 130, Glide = 0.03, Decay = 0.1, Gain = 0.3 }, rng);
            }
        }

        for (var sixteenth = 8; sixteenth < 16; sixteenth++)
        {
            var pitch = 180 - (sixteenth * 8);
            loop.Note(new Layer { Start = (7 * Bar) + (sixteenth * Beat / 4), Pitch = pitch, PitchEnd = pitch * 0.6, Glide = 0.05, Decay = 0.18, Drive = 0.5, Gain = 0.5, Pan = (sixteenth - 12) / 6.0 }, rng);
        }
    }

    /// <summary>Damp stone: a low draft of air, and drips falling at random into puddles here and there in the field, some twice.</summary>
    private static void Drips(Loop loop, Rng rng)
    {
        loop.Bed(new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = 220, CutoffLfo = 0.6, CutoffLfoRate = 1 / LoopSeconds, Tremolo = 0.3, TremoloRate = 2 / LoopSeconds, Gain = 0.25, Pan = -0.2 }, rng);
        for (var i = 0; i < 26; i++)
        {
            var at = rng.NextFloat() * LoopSeconds;
            var pitch = 900 + (rng.NextFloat() * 1100);
            var pan = (rng.NextFloat() * 1.6) - 0.8;
            loop.Note(new Layer { Start = at, Pitch = pitch, PitchEnd = pitch * 1.7, Glide = 0.012, Decay = 0.05 + (rng.NextFloat() * 0.07), Gain = 0.5 + (rng.NextFloat() * 0.4), Pan = pan }, rng);
            if (rng.NextInt(3) == 0)
            {
                loop.Note(new Layer { Start = at + 0.09 + (rng.NextFloat() * 0.05), Pitch = pitch * 1.3, PitchEnd = pitch * 2, Glide = 0.01, Decay = 0.04, Gain = 0.25, Pan = pan }, rng);
            }
        }
    }

    /// <summary>A fire: its breathing roar, a hiss of fine crackle, sparser pops, and a few loud snaps.</summary>
    private static void Crackle(Loop loop, Rng rng)
    {
        loop.Bed(new Layer { Osc = Osc.Pink, Filter = FilterMode.LowPass, Cutoff = 450, CutoffLfo = 0.5, CutoffLfoRate = 4 / LoopSeconds, Tremolo = 0.35, TremoloRate = 7 / LoopSeconds, Drive = 0.4, Gain = 0.45, Pan = 0.1 }, rng);
        loop.Bed(new Layer { Osc = Osc.Crackle, Pitch = 30, Filter = FilterMode.BandPass, Cutoff = 3200, Gain = 0.35, Pan = -0.4 }, rng);
        loop.Bed(new Layer { Osc = Osc.Crackle, Pitch = 9, Filter = FilterMode.BandPass, Cutoff = 1100, Resonance = 0.9, Gain = 0.5, Pan = 0.4 }, rng);
        for (var i = 0; i < 10; i++)
        {
            loop.Note(new Layer { Start = rng.NextFloat() * LoopSeconds, Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 1500 + (rng.NextFloat() * 2500), Resonance = 1.2, Decay = 0.03, Gain = 0.5, Pan = (rng.NextFloat() * 1.2) - 0.6 }, rng);
        }
    }

    /// <summary>A chord every 2 bars, each note a slow unison swell overlapping the next, spread across the field.</summary>
    private static void Pads(Loop loop, Rng rng, int[][] chords, Osc osc, double cutoff, double gain)
    {
        for (var c = 0; c < chords.Length; c++)
        {
            for (var n = 0; n < chords[c].Length; n++)
            {
                var pan = (((double)n / (chords[c].Length - 1)) * 1.2) - 0.6;
                loop.Note(new Layer { Start = c * 2 * Bar, Osc = osc, Unison = 3, Detune = 10, Pitch = Midi(chords[c][n]), Filter = FilterMode.LowPass, Cutoff = cutoff, Attack = 1.6, Hold = 2.6, Decay = 3.5, Gain = gain, Pan = pan }, rng);
            }
        }
    }

    /// <summary><paramref name="count"/> bells on random eighths of the loop, each a random note of <paramref name="notes"/> placed at random in the field.</summary>
    private static void Bells(Loop loop, Rng rng, int[] notes, int count, double decay, double ratio, double gain)
    {
        for (var i = 0; i < count; i++)
        {
            var at = rng.NextInt(64) * Beat / 2;
            var bell = SoundScripts.Bell(at, Midi(notes[rng.NextInt(notes.Length)]), decay, gain, ratio, 1.2) with { Pan = (rng.NextFloat() * 1.6) - 0.8 };
            loop.Note(bell, rng);
        }
    }

    private static double Midi(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);

    /// <summary>
    /// One loop of a Stem, rendered over two loops: notes are laid in both and beds run through both
    /// with their pitches, wobbles and noise repeating every loop, then the reverb runs over all of it.
    /// The second loop is kept, so tails that cross the loop point carry into its start and it loops seamlessly.
    /// </summary>
    private sealed class Loop(int frames)
    {
        private readonly double[] _left = new double[2 * frames];
        private readonly double[] _right = new double[2 * frames];

        public void Bed(Layer layer, Rng rng)
        {
            var samples = Synthesizer.RenderLayer(layer with { Attack = 1, Hold = 2.0 * frames / Synthesizer.SampleRate, Decay = 0.1 }, rng, 2 * frames, frames);
            Add(samples, 0, layer.Pan);
        }

        /// <summary>Lays a note at its start in both loops.</summary>
        public void Note(Layer layer, Rng rng)
        {
            var samples = Synthesizer.RenderLayer(layer, new Rng(rng.NextUInt64()), frames);
            var start = (int)(layer.Start * Synthesizer.SampleRate) % frames;
            Add(samples, start, layer.Pan);
            Add(samples, start + frames, layer.Pan);
        }

        public float[] Finish(Space space, double loudness)
        {
            var reverbs = (new Reverb(space.Size, space.Damp), new Reverb(space.Size, space.Damp, 23));
            var both = new double[4 * frames];
            for (var i = 0; i < _left.Length; i++)
            {
                var input = (_left[i] + _right[i]) / 2;
                both[2 * i] = _left[i] + (space.Mix * reverbs.Item1.Process(input));
                both[(2 * i) + 1] = _right[i] + (space.Mix * reverbs.Item2.Process(input));
            }

            Synthesizer.RemoveDc(both, 0, 2);
            Synthesizer.RemoveDc(both, 1, 2);
            return Synthesizer.ToLoudness(both[(2 * frames)..], loudness, 2, Meter.IntegratedDb);
        }

        private void Add(double[] samples, int start, double pan)
        {
            var angle = (pan + 1) * Math.PI / 4;
            var (l, r) = (Math.Cos(angle) * Math.Sqrt(2), Math.Sin(angle) * Math.Sqrt(2));
            var count = Math.Min(samples.Length, _left.Length - start);
            for (var i = 0; i < count; i++)
            {
                _left[start + i] += samples[i] * l;
                _right[start + i] += samples[i] * r;
            }
        }
    }
}
