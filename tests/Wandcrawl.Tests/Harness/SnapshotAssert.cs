using Wandcrawl.Art.Output;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Harness;

/// <summary>Bit-exact comparison of a framebuffer against tests/Snapshots/Golden/{name}.png.</summary>
public static class SnapshotAssert
{
    private static readonly Rgba32 Mismatch = new(255, 0, 255);

    public static void Matches(Framebuffer actual, string name)
    {
        var golden = Path.Combine(RepoPaths.Golden, name + ".png");
        var received = Path.Combine(RepoPaths.SnapshotFailures, name + ".received.png");
        var diff = Path.Combine(RepoPaths.SnapshotFailures, name + ".diff.png");
        Directory.CreateDirectory(RepoPaths.SnapshotFailures);
        File.Delete(received);
        File.Delete(diff);

        if (Approval.Enabled)
        {
            PngFile.Write(actual, golden);
            return;
        }

        if (!File.Exists(golden))
        {
            PngFile.Write(actual, received);
            Assert.Fail($"No golden snapshot '{name}'. Inspect {received}. {Approval.Hint}");
        }

        var expected = PngFile.Read(golden);
        if (expected.PixelsEqual(actual))
        {
            return;
        }

        PngFile.Write(actual, received);
        if (expected.Width != actual.Width || expected.Height != actual.Height)
        {
            Assert.Fail(
                $"Snapshot '{name}' size changed from {expected.Width}x{expected.Height} to {actual.Width}x{actual.Height}. "
                + $"Inspect {received}. {Approval.Hint}");
        }

        var diffFrame = Diff(expected, actual, out var count);
        PngFile.Write(diffFrame, diff);
        Assert.Fail($"Snapshot '{name}' differs in {count} pixel(s). Inspect {diff} and {received}. {Approval.Hint}");
    }

    /// <summary>Differing pixels in magenta over a dimmed grayscale copy of the expected image.</summary>
    public static Framebuffer Diff(Framebuffer expected, Framebuffer actual, out int mismatches)
    {
        var result = new Framebuffer(expected.Width, expected.Height);
        var e = expected.Pixels;
        var a = actual.Pixels;
        var r = result.Pixels;
        mismatches = 0;
        for (var i = 0; i < r.Length; i++)
        {
            if (e[i] != a[i])
            {
                r[i] = Mismatch;
                mismatches++;
                continue;
            }

            var gray = (byte)((e[i].R + e[i].G + e[i].B) / 9);
            r[i] = new Rgba32(gray, gray, gray);
        }

        return result;
    }
}
