using System.Buffers.Binary;

namespace Wandcrawl.Art.Synth;

/// <summary>Encodes and decodes 16-bit PCM WAV files, samples interleaved over their channels.</summary>
public static class WavFile
{
    private const int HeaderSize = 44;

    public static byte[] Encode(float[] samples, int channels = 1, int sampleRate = Synthesizer.SampleRate)
    {
        var data = samples.Length * 2;
        var bytes = new byte[HeaderSize + data];
        var span = bytes.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], HeaderSize - 8 + data);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], (short)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], sampleRate * channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], (short)(channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 16);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], data);
        for (var i = 0; i < samples.Length; i++)
        {
            var value = (short)Math.Clamp((int)Math.Round(samples[i] * short.MaxValue), short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(span[(HeaderSize + (i * 2))..], value);
        }

        return bytes;
    }

    /// <summary>Reads a 16-bit PCM WAV file. Throws <see cref="FormatException"/> for anything else.</summary>
    public static (short[] Samples, int Channels, int SampleRate) Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..12].SequenceEqual("WAVE"u8))
        {
            throw new FormatException("Not a WAV file.");
        }

        var (channels, rate, format) = (0, 0, 0);
        for (var at = 12; at + 8 <= bytes.Length;)
        {
            var id = bytes.Slice(at, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(bytes[(at + 4)..]);
            var body = bytes.Slice(at + 8, Math.Min(Math.Max(0, size), bytes.Length - at - 8));
            if (id.SequenceEqual("fmt "u8) && body.Length >= 16)
            {
                format = BinaryPrimitives.ReadInt16LittleEndian(body);
                channels = BinaryPrimitives.ReadInt16LittleEndian(body[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                if (format != 1 || BinaryPrimitives.ReadInt16LittleEndian(body[14..]) != 16 || channels < 1)
                {
                    throw new FormatException("Only 16-bit PCM WAV files are read.");
                }
            }
            else if (id.SequenceEqual("data"u8) && format == 1)
            {
                var samples = new short[body.Length / 2];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = BinaryPrimitives.ReadInt16LittleEndian(body[(i * 2)..]);
                }

                return (samples, channels, rate);
            }

            at += 8 + size + (size & 1);
        }

        throw new FormatException("A WAV file without format and data.");
    }
}
