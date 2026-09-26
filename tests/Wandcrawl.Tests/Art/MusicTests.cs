using Wandcrawl.Art.Scripts;
using Wandcrawl.Art.Synth;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Generation;

namespace Wandcrawl.Tests.Art;

public class MusicTests
{
    // Every variation of every Stem, synthesized once for the class.
    private static readonly Lazy<List<(MusicStem Stem, int Variation, float[] Samples)>> Stems = new(() =>
        [.. Enum.GetValues<MusicStem>().SelectMany(stem => Enumerable.Range(0, MusicScripts.Variations(stem)).Select(v => (stem, v, MusicScripts.Render(stem, v, ArtScripts.DefaultSeed))))]);

    [Fact]
    public void Every_stem_is_one_stereo_loop_at_its_loudness_that_loops_without_a_click()
    {
        foreach (var (stem, v, samples) in Stems.Value)
        {
            var name = $"{stem} {v}";

            Assert.Equal(MusicScripts.LoopFrames * 2, samples.Length);
            Assert.InRange(Meter.IntegratedDb(samples, 2), MusicScripts.Loudness(stem) - 0.5, MusicScripts.Loudness(stem) + 0.5);
            Assert.True(Meter.Seam(samples, 2) <= 1.5, $"{name} jumps {Meter.Seam(samples, 2):F2} at its loop point");
            Assert.True(Meter.Peak(samples) <= Synthesizer.Ceiling + 1e-4, name);
            Assert.True(Math.Abs(Meter.Dc(samples, 0, 2)) < 0.002 && Math.Abs(Meter.Dc(samples, 1, 2)) < 0.002, name);
            Assert.Contains(Enumerable.Range(0, samples.Length / 2), f => Math.Abs(samples[2 * f] - samples[(2 * f) + 1]) > 0.01);
        }
    }

    [Fact]
    public void No_stem_is_bent_by_the_soft_clip()
    {
        // A loop the soft clip bent peaks at least where the ceiling itself bends to.
        var bent = Synthesizer.Knee + ((Synthesizer.Ceiling - Synthesizer.Knee) * Math.Tanh(1));

        Assert.All(Stems.Value, s => Assert.True(Meter.Peak(s.Samples) < bent, $"{s.Stem} {s.Variation} peaks at {Meter.Peak(s.Samples):F3}."));
    }

    [Fact]
    public void The_same_seed_renders_the_same_stem_and_variations_differ()
    {
        Assert.Equal(Stems.Value[0].Samples, MusicScripts.Render(Stems.Value[0].Stem, Stems.Value[0].Variation, ArtScripts.DefaultSeed));
        foreach (var stem in Enum.GetValues<MusicStem>().Where(s => MusicScripts.Variations(s) > 1))
        {
            var takes = Stems.Value.Where(s => s.Stem == stem).Select(s => s.Samples).ToList();
            Assert.NotEqual(takes[0], takes[1]);
        }
    }

    [Fact]
    public void The_ambience_sits_under_the_music()
    {
        var music = Enum.GetValues<MusicStem>().Where(s => !SoundBank.IsAmbience(s)).Min(MusicScripts.Loudness);

        Assert.All(Enum.GetValues<MusicStem>().Where(SoundBank.IsAmbience), s => Assert.True(MusicScripts.Loudness(s) < music - 3, s.ToString()));
    }

    [Fact]
    public void The_seam_meter_hears_a_click()
    {
        static float[] Tone(int frames) => [.. Enumerable.Range(0, frames).SelectMany(f => Enumerable.Repeat((float)Math.Sin(2 * Math.PI * f / 1000), 2))];

        Assert.True(Meter.Seam(Tone(750), 2) > 10);
        Assert.True(Meter.Seam(Tone(2000), 2) <= 1.01);
    }
}
