namespace Wandcrawl.Core.Determinism;

/// <summary>
/// Deterministic xoshiro256** generator. Each system owns one stream, created once with
/// <see cref="Stream"/> from the run seed and a stable stream name (ADR 0002).
/// </summary>
public sealed class Rng : IStateHashed
{
    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    /// <summary>Seeds the state by expanding <paramref name="seed"/> with SplitMix64.</summary>
    public Rng(ulong seed)
    {
        Reseed(seed);
    }

    private Rng(ulong s0, ulong s1, ulong s2, ulong s3)
    {
        (_s0, _s1, _s2, _s3) = (s0, s1, s2, s3);
    }

    /// <summary>The named stream for a run seed. Same seed and name always give the same sequence.</summary>
    public static Rng Stream(ulong seed, string name)
    {
        var hasher = new StateHasher();
        hasher.Add(seed);
        hasher.Add(name);
        return new Rng(hasher.Value);
    }

    /// <summary>Creates a generator from raw state words, for reference vectors and restored state.</summary>
    public static Rng FromState(ulong s0, ulong s1, ulong s2, ulong s3)
    {
        if ((s0 | s1 | s2 | s3) == 0)
        {
            throw new ArgumentException("xoshiro256** state must not be all zero.");
        }

        return new Rng(s0, s1, s2, s3);
    }

    /// <summary>Restarts the sequence exactly as <c>new Rng(seed)</c> would, reusing this instance.</summary>
    public void Reseed(ulong seed)
    {
        _s0 = SplitMix64(ref seed);
        _s1 = SplitMix64(ref seed);
        _s2 = SplitMix64(ref seed);
        _s3 = SplitMix64(ref seed);
    }

    public ulong NextUInt64()
    {
        var result = ulong.RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = ulong.RotateLeft(_s3, 45);
        return result;
    }

    public uint NextUInt32() => (uint)(NextUInt64() >> 32);

    /// <summary>Uniform integer in [0, maxExclusive).</summary>
    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return (int)NextBelow((uint)maxExclusive);
    }

    /// <summary>Uniform integer in [minInclusive, maxExclusive).</summary>
    public int NextInt(int minInclusive, int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxExclusive, minInclusive);
        var range = (uint)((long)maxExclusive - minInclusive);
        return (int)(minInclusive + NextBelow(range));
    }

    public bool NextBool() => (NextUInt64() >> 63) != 0;

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(_s0);
        hasher.Add(_s1);
        hasher.Add(_s2);
        hasher.Add(_s3);
    }

    // Lemire's multiply-and-reject: unbiased and usually a single draw.
    private uint NextBelow(uint range)
    {
        var product = (ulong)NextUInt32() * range;
        var low = (uint)product;
        if (low < range)
        {
            var threshold = (0u - range) % range;
            while (low < threshold)
            {
                product = (ulong)NextUInt32() * range;
                low = (uint)product;
            }
        }

        return (uint)(product >> 32);
    }

    private static ulong SplitMix64(ref ulong state)
    {
        var mixed = state += 0x9E3779B97F4A7C15;
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
        return mixed ^ (mixed >> 31);
    }
}
