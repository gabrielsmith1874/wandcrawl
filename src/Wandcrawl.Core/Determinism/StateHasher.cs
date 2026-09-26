using System.Buffers.Binary;
using System.Text;

namespace Wandcrawl.Core.Determinism;

/// <summary>
/// Stable 64-bit FNV-1a hash, identical across processes and machines.
/// Used for the State Hash and for deriving Rng streams from names.
/// </summary>
public sealed class StateHasher
{
    private const ulong OffsetBasis = 14695981039346656037;
    private const ulong Prime = 1099511628211;

    public ulong Value { get; private set; } = OffsetBasis;

    public static ulong Hash(string text)
    {
        var hasher = new StateHasher();
        hasher.Add(text);
        return hasher.Value;
    }

    /// <summary>The hash of <paramref name="salt"/>, <paramref name="tick"/>, <paramref name="a"/> and <paramref name="b"/> added in that order, without an instance.</summary>
    public static ulong Mix(ulong salt, long tick, int a, int b)
    {
        var hash = Fold(OffsetBasis, salt, sizeof(ulong));
        hash = Fold(hash, unchecked((ulong)tick), sizeof(long));
        hash = Fold(hash, unchecked((uint)a), sizeof(int));
        return Fold(hash, unchecked((uint)b), sizeof(int));
    }

    public void Add(ReadOnlySpan<byte> bytes)
    {
        var hash = Value;
        foreach (var b in bytes)
        {
            hash = (hash ^ b) * Prime;
        }

        Value = hash;
    }

    public void Add(ulong value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
        Add(bytes);
    }

    public void Add(long value) => Add(unchecked((ulong)value));

    public void Add(int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        Add(bytes);
    }

    /// <summary>Adds UTF-8 bytes with a length prefix, so ("ab", "c") and ("a", "bc") differ.</summary>
    public void Add(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Add(bytes.Length);
        Add(bytes);
    }

    // FNV-1a over the low `bytes` bytes of `value`, little-endian, as Add(ulong) and Add(int) hash them.
    private static ulong Fold(ulong hash, ulong value, int bytes)
    {
        for (var i = 0; i < bytes; i++, value >>= 8)
        {
            hash = (hash ^ (byte)value) * Prime;
        }

        return hash;
    }
}
