using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Synth;

/// <summary>
/// The Sound Scripts of the Stems: generative ambient music in D at 96 beats a minute, every Stem one
/// loop of 8 bars (20 s) long, so the Mixer plays them in step and fades them by play state. The
/// drone and pad bake two variations, each its own progression and scattered bells.
/// </summary>
public static class MusicScripts
{
    public const int LoopFrames = 20 * Synthesizer.SampleRate;

    private const double Beat = 0.625;
    private const double Bar = 4 * Beat;
    private const double LoopSeconds = 8 * Bar;

    public static int Variations(MusicStem stem) => stem == MusicStem.Drone ? 2 : 1;

    /// <summary>The loudness of a Stem over its whole loop (<see cref="Meter.IntegratedDb"/>): the drone under the sound effects.</summary>
    public static double Loudness(MusicStem stem) => stem == MusicStem.Pulse ? -27 : -25;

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
                Pulse(loop, rng);
                return loop.Finish(new Space(0.2, 0.5, 0.5), Loudness(stem));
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

    private static void Pulse(Loop loop, Rng rng)
    {
        int[] roots = [38, 38, 34, 36];
        bool[] plucks = [true, false, true, true, false, true, true, false];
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
