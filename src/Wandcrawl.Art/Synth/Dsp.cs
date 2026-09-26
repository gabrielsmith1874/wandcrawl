namespace Wandcrawl.Art.Synth;

/// <summary>Soft clipping, for peaks that would pass the ceiling.</summary>
internal static class Dsp
{
    /// <summary>Unity below <paramref name="knee"/>, bending smoothly to never pass <paramref name="ceiling"/>.</summary>
    public static double SoftClip(double x, double knee, double ceiling)
    {
        var a = Math.Abs(x);
        return a <= knee ? x : Math.Sign(x) * (knee + ((ceiling - knee) * Math.Tanh((a - knee) / (ceiling - knee))));
    }
}

/// <summary>
/// Band-limited single cycles of the saw and the triangle, one per octave of pitch: each holds only
/// the harmonics that stay under 0.45 of the sample rate at the top of its octave, so no pitch read
/// from it aliases. A pulse is the difference of two saws.
/// </summary>
internal static class Wavetables
{
    private const int Size = 2048;
    private const int Octaves = 11;

    // The top pitch of the lowest octave; its table holds 992 harmonics, within Size / 2.
    private const double Lowest = 20;

    private static readonly double[][] Saws = Build((k, phase) => -2 / (Math.PI * k) * Math.Sin(2 * Math.PI * k * phase));
    private static readonly double[][] Triangles = Build((k, phase) => k % 2 == 0 ? 0 : -8 / (Math.PI * Math.PI * k * k) * Math.Cos(2 * Math.PI * k * phase));

    /// <summary>The octave whose tables serve <paramref name="hz"/>.</summary>
    public static int Octave(double hz) => Math.Clamp((int)Math.Ceiling(Math.Log2(Math.Max(hz, 1) / Lowest)), 0, Octaves - 1);

    /// <summary>A rising saw from -1 to 1 over each cycle.</summary>
    public static double Saw(int octave, double phase) => Read(Saws[octave], phase);

    /// <summary>A triangle from -1 at the start of each cycle to 1 halfway.</summary>
    public static double Triangle(int octave, double phase) => Read(Triangles[octave], phase);

    private static double Read(double[] table, double phase)
    {
        var x = phase * Size;
        var i = (int)x;
        var a = table[i & (Size - 1)];
        return a + ((table[(i + 1) & (Size - 1)] - a) * (x - i));
    }

    private static double[][] Build(Func<int, double, double> harmonic)
    {
        var tables = new double[Octaves][];
        for (var octave = 0; octave < Octaves; octave++)
        {
            var harmonics = Math.Max(1, (int)(0.45 * Synthesizer.SampleRate / (Lowest * Math.Pow(2, octave))));
            var table = tables[octave] = new double[Size];
            for (var k = 1; k <= harmonics; k++)
            {
                for (var j = 0; j < Size; j++)
                {
                    table[j] += harmonic(k, (double)j / Size);
                }
            }
        }

        return tables;
    }
}

/// <summary>A resonant state-variable filter, topology preserving (Zavalishin, Simper): stable under fast sweeps.</summary>
internal struct Svf
{
    private double _ic1;
    private double _ic2;
    private double _g;
    private double _k;

    /// <summary>Sets the cutoff (hertz) and Q.</summary>
    public void Tune(double cutoff, double q, int sampleRate)
    {
        _g = Math.Tan(Math.PI * Math.Clamp(cutoff, 10, sampleRate * 0.45) / sampleRate);
        _k = 1 / Math.Max(q, 0.1);
    }

    public double Process(double v0, FilterMode mode)
    {
        var a1 = 1 / (1 + (_g * (_g + _k)));
        var a2 = _g * a1;
        var v3 = v0 - _ic2;
        var v1 = (a1 * _ic1) + (a2 * v3);
        var v2 = _ic2 + (a2 * _ic1) + (_g * a2 * v3);
        _ic1 = (2 * v1) - _ic1;
        _ic2 = (2 * v2) - _ic2;
        return mode switch
        {
            FilterMode.LowPass => v2,
            FilterMode.BandPass => v1 * _k,
            FilterMode.HighPass => v0 - (_k * v1) - v2,
            _ => v0,
        };
    }
}

/// <summary>
/// A small algorithmic reverb in the manner of Freeverb: eight damped feedback combs in parallel, then
/// four allpasses in series. <c>spread</c> offsets the delay lengths, so a second one gives the other channel.
/// </summary>
internal sealed class Reverb
{
    private static readonly int[] CombLengths = [1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617];
    private static readonly int[] AllpassLengths = [556, 441, 341, 225];

    private readonly double[][] _combs;
    private readonly double[] _stores;
    private readonly int[] _combAt;
    private readonly double[][] _allpasses;
    private readonly int[] _allpassAt;
    private readonly double _feedback;
    private readonly double _damp;

    public Reverb(double size, double damp, int spread = 0)
    {
        _combs = [.. CombLengths.Select(n => new double[n + spread])];
        _stores = new double[CombLengths.Length];
        _combAt = new int[CombLengths.Length];
        _allpasses = [.. AllpassLengths.Select(n => new double[n + spread])];
        _allpassAt = new int[AllpassLengths.Length];
        _feedback = 0.7 + (0.28 * Math.Clamp(size, 0, 1));
        _damp = 0.4 * Math.Clamp(damp, 0, 1);
    }

    /// <summary>The wet output of one input sample, at about the input's loudness.</summary>
    public double Process(double input)
    {
        var x = input * 0.015;
        var output = 0.0;
        for (var c = 0; c < _combs.Length; c++)
        {
            var line = _combs[c];
            var y = line[_combAt[c]];
            _stores[c] = (y * (1 - _damp)) + (_stores[c] * _damp);
            line[_combAt[c]] = x + (_stores[c] * _feedback);
            _combAt[c] = (_combAt[c] + 1) % line.Length;
            output += y;
        }

        for (var a = 0; a < _allpasses.Length; a++)
        {
            var line = _allpasses[a];
            var b = line[_allpassAt[a]];
            line[_allpassAt[a]] = output + (b * 0.5);
            _allpassAt[a] = (_allpassAt[a] + 1) % line.Length;
            output = b - output;
        }

        return output * 3;
    }
}
