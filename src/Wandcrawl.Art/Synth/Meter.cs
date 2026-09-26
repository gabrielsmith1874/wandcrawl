namespace Wandcrawl.Art.Synth;

/// <summary>
/// Measures baked sound. Loudness is RMS after a 100 Hz high-pass (so rumble counts less, as it does
/// to the ear), in dB where a full-scale square reads 0: short-term is the loudest 50 ms, integrated
/// the whole. Samples are interleaved over the given channels.
/// </summary>
public static class Meter
{
    private const int Window = Synthesizer.SampleRate / 20;
    private const int Hop = Synthesizer.SampleRate / 100;

    public static double ShortTermDb(float[] samples, int channels = 1)
    {
        var power = WeightedPower(samples, channels);
        if (power.Length <= Window)
        {
            return Db(power.Length == 0 ? 0 : power.Average());
        }

        var sum = 0.0;
        for (var i = 0; i < Window; i++)
        {
            sum += power[i];
        }

        var loudest = sum;
        for (var start = Hop; start + Window <= power.Length; start += Hop)
        {
            for (var i = start - Hop; i < start; i++)
            {
                sum += power[i + Window] - power[i];
            }

            loudest = Math.Max(loudest, sum);
        }

        return Db(loudest / Window);
    }

    public static double IntegratedDb(float[] samples, int channels = 1)
    {
        var power = WeightedPower(samples, channels);
        return Db(power.Length == 0 ? 0 : power.Average());
    }

    public static double Peak(float[] samples) => samples.Length == 0 ? 0 : samples.Max(Math.Abs);

    /// <summary>The mean of one channel: a DC offset.</summary>
    public static double Dc(float[] samples, int channel = 0, int channels = 1)
    {
        var (sum, count) = (0.0, 0);
        for (var i = channel; i < samples.Length; i += channels)
        {
            (sum, count) = (sum + samples[i], count + 1);
        }

        return count == 0 ? 0 : sum / count;
    }

    /// <summary>
    /// The jump from the last frame of a loop back to its first, over the largest jump between
    /// neighboring frames within 64 frames either side of it, per channel at most. A seamless loop
    /// reads about 1 or less; a click reads many times that.
    /// </summary>
    public static double Seam(float[] loop, int channels)
    {
        const int Near = 64;
        var worst = 0.0;
        var frames = loop.Length / channels;
        for (var c = 0; c < channels; c++)
        {
            float At(int f) => loop[(((f % frames) + frames) % frames * channels) + c];
            var largest = 0.0;
            for (var f = -Near; f < Near; f++)
            {
                largest = f == -1 ? largest : Math.Max(largest, Math.Abs(At(f + 1) - At(f)));
            }

            var seam = Math.Abs(At(0) - At(-1));
            worst = Math.Max(worst, largest > 0 ? seam / largest : 0);
        }

        return worst;
    }

    // Per frame, the mean over channels of the squared high-passed sample.
    private static double[] WeightedPower(float[] samples, int channels)
    {
        var frames = samples.Length / channels;
        var power = new double[frames];
        for (var c = 0; c < channels; c++)
        {
            var filter = default(Svf);
            filter.Tune(100, 0.707, Synthesizer.SampleRate);
            for (var f = 0; f < frames; f++)
            {
                var y = filter.Process(samples[(f * channels) + c], FilterMode.HighPass);
                power[f] += y * y / channels;
            }
        }

        return power;
    }

    // A full-scale square has power 1 and reads 0 dB.
    private static double Db(double power) => power > 0 ? 10 * Math.Log10(power) : double.NegativeInfinity;
}
