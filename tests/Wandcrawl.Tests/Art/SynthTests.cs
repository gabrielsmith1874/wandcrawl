using System.Buffers.Binary;
using Wandcrawl.Art.Scripts;
using Wandcrawl.Art.Synth;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Tests.Art;

public class SynthTests
{
    private const int Rate = Synthesizer.SampleRate;

    // Every variation of every cue's sound, synthesized once for the class.
    private static readonly Lazy<List<(SoundCue Cue, int Variation, float[] Samples)>> Baked = new(() =>
        [.. Enum.GetValues<SoundCue>().SelectMany(cue => Enumerable.Range(0, SoundScripts.Variations(cue)).Select(v => (cue, v, SoundScripts.Render(cue, v, ArtScripts.DefaultSeed))))]);

    [Fact]
    public void Every_cue_bakes_several_variations_that_differ()
    {
        foreach (var cue in Enum.GetValues<SoundCue>())
        {
            var takes = Baked.Value.Where(b => b.Cue == cue).Select(b => b.Samples).ToList();

            Assert.True(takes.Count >= 2, cue.ToString());
            Assert.NotEqual(takes[0], takes[1]);
        }
    }

    [Fact]
    public void Every_sound_meets_its_loudness_without_clipping_dc_or_clicks()
    {
        foreach (var (cue, v, samples) in Baked.Value)
        {
            var name = $"{cue} {v}";
            var target = SoundScripts.For(cue, new Rng(0)).Loudness;

            Assert.InRange(Meter.ShortTermDb(samples), target - 0.5, target + 0.5);
            Assert.All(samples, s => Assert.True(float.IsFinite(s), name));
            Assert.True(Meter.Peak(samples) <= Synthesizer.Ceiling + 1e-4, $"{name} peaks at {Meter.Peak(samples)}");
            Assert.True(Math.Abs(Meter.Dc(samples)) < 0.004, $"{name} has DC {Meter.Dc(samples)}");
            Assert.True(Math.Abs(samples[0]) < 1e-3 && Math.Abs(samples[^1]) < 1e-3, $"{name} starts or ends off zero");
            Assert.InRange((double)samples.Length / Rate, 0.02, 8);
        }
    }

    [Fact]
    public void Louder_moments_sound_louder()
    {
        SoundCue[] rising = [SoundCue.FootstepSoft, SoundCue.Click, SoundCue.MenuOpen, SoundCue.Shatter];

        var loudness = rising.Select(cue => Meter.ShortTermDb(Baked.Value.First(b => b.Cue == cue).Samples)).ToList();

        Assert.Equal(loudness.Order(), loudness);
        Assert.True(loudness[^1] - loudness[0] > 6);
    }

    [Fact]
    public void The_sound_effects_rise_from_footsteps_to_the_biggest_moments_and_the_interface_stays_under_them()
    {
        double Loudness(SoundCue cue) => Baked.Value.Where(b => b.Cue == cue).Max(b => Meter.ShortTermDb(b.Samples));
        var impacts = Content.Base.Spells.All.Select(s => s.Impact).Distinct().ToList();
        SoundCue[] footsteps = [SoundCue.FootstepSoft, SoundCue.FootstepHard, SoundCue.FootstepWet];
        SoundCue[] biggest = [SoundCue.Hurt, SoundCue.Lock, SoundCue.Clear, SoundCue.GameOver, SoundCue.BossSlain];
        var interfaceCues = Enum.GetValues<SoundCue>().Where(c => CueMix.For(c).Bus == Bus.Ui).ToList();

        Assert.All(footsteps, step => Assert.True(Loudness(step) < Loudness(SoundCue.Cast), $"{step} is louder than a cast."));
        Assert.All(impacts, impact => Assert.True(Loudness(SoundCue.Cast) < Loudness(impact), $"{impact} is quieter than a cast."));
        Assert.All(impacts, impact => Assert.True(Loudness(impact) < Loudness(SoundCue.Hit), $"{impact} is louder than a hit."));
        Assert.True(Loudness(SoundCue.Hit) < Loudness(SoundCue.Slain));
        Assert.All(biggest, moment => Assert.True(Loudness(moment) > Loudness(SoundCue.Slain), $"{moment} is no louder than a slaying."));
        Assert.NotEmpty(interfaceCues);
        Assert.All(interfaceCues, ui => Assert.True(Loudness(ui) < biggest.Min(Loudness), $"{ui} is as loud as the biggest moments."));
    }

    [Fact]
    public void The_same_seed_and_variation_synthesize_the_same_samples()
    {
        Assert.Equal(SoundScripts.Render(SoundCue.Steam, 1, 5), SoundScripts.Render(SoundCue.Steam, 1, 5));
        Assert.NotEqual(SoundScripts.Render(SoundCue.Steam, 1, 5), SoundScripts.Render(SoundCue.Steam, 1, 6));
    }

    [Theory]
    [InlineData(Osc.Saw)]
    [InlineData(Osc.Square)]
    [InlineData(Osc.Triangle)]
    public void Pitched_waves_are_band_limited(Osc osc)
    {
        // At 4700 Hz the harmonics past Nyquist would fold back to these, between the true harmonics.
        int[] aliases = [1800, 6500, 11200, 15900, 20600];
        var samples = Synthesizer.Render(new Sound(-12, new Layer { Osc = osc, Pitch = 4700, Attack = 0.01, Hold = 1.5, Decay = 0.01 }), new Rng(1));
        var steady = samples[(Rate / 10)..(Rate / 10 + Rate)];

        var fundamental = Power(steady, 4700);
        var worst = aliases.Max(f => Power(steady, f));

        Assert.True(10 * Math.Log10(worst / fundamental) < -40, $"{osc}: alias at {10 * Math.Log10(worst / fundamental):F1} dB");
    }

    [Fact]
    public void Filters_keep_their_band()
    {
        static float[] Noise(FilterMode mode) => Synthesizer.Render(new Sound(-20, new Layer { Osc = Osc.White, Filter = mode, Cutoff = 1000, Resonance = 4, Hold = 1, Decay = 0.01 }), new Rng(3));
        static double Band(float[] x, int from, int to) => Enumerable.Range(from / 50, (to - from) / 50).Sum(f => Power(x.AsSpan(Rate / 10, Rate / 2), f * 50));

        var low = Noise(FilterMode.LowPass);
        var high = Noise(FilterMode.HighPass);
        var band = Noise(FilterMode.BandPass);

        Assert.True(Band(low, 100, 600) > 100 * Band(low, 6000, 8000));
        Assert.True(Band(high, 6000, 8000) > 100 * Band(high, 100, 200));
        Assert.True(Band(band, 900, 1100) > 5 * Band(band, 3000, 3200));
        Assert.True(Band(band, 900, 1100) > 5 * Band(band, 250, 450));
    }

    [Fact]
    public void Reverb_and_echo_carry_a_sound_past_its_end()
    {
        var dry = new Sound(-20, new Layer { Pitch = 600, Decay = 0.1 });

        var wet = Synthesizer.Render(dry with { Reverb = new(0.4, 0.8) }, new Rng(1));
        var echoed = Synthesizer.Render(dry with { Echo = new(0.25, 0.4, 0.5) }, new Rng(1));

        Assert.True(Synthesizer.Render(dry, new Rng(1)).Length < Rate * 0.2);
        Assert.True(wet.Length > Rate * 0.8);
        Assert.True(Meter.Peak(echoed[(int)(Rate * 0.25)..(int)(Rate * 0.35)]) > 0.3 * Meter.Peak(echoed[..(Rate / 10)]));
    }

    [Fact]
    public void Wav_files_are_16_bit_pcm_of_every_sample_and_read_back()
    {
        var samples = new[] { 0f, 1f, -1f, 0.5f };
        var wav = WavFile.Encode(samples, channels: 2);

        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(2, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22)));
        Assert.Equal(Rate, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)));
        Assert.Equal(Rate * 4, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(28)));
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)));
        Assert.Equal(samples.Length * 2, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)));
        Assert.Equal(wav.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));

        var (read, channels, rate) = WavFile.Decode(wav);

        Assert.Equal([0, short.MaxValue, -short.MaxValue, 16384], read.Select(s => (int)s));
        Assert.Equal((2, Rate), (channels, rate));
        Assert.Throws<FormatException>(() => WavFile.Decode("RIFF0000WAVX"u8));
    }

    // The power of the component at a whole number of hertz over a window of whole seconds (Goertzel).
    private static double Power(ReadOnlySpan<float> x, int hz)
    {
        var k = 2 * Math.Cos(2 * Math.PI * hz / Rate);
        var (s1, s2) = (0.0, 0.0);
        foreach (var sample in x)
        {
            (s1, s2) = (sample + (k * s1) - s2, s1);
        }

        return (s1 * s1) + (s2 * s2) - (k * s1 * s2);
    }
}
