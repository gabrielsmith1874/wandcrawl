using Wandcrawl.Art.Output;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Harness;

public class HarnessTests
{
    [Fact]
    public void Png_round_trip_is_bit_exact()
    {
        var frame = new Framebuffer(5, 3);
        frame[0, 0] = new Rgba32(1, 2, 3, 4);
        frame[4, 2] = new Rgba32(250, 128, 7);
        frame.FillRect(1, 1, 3, 1, new Rgba32(10, 20, 30, 0));
        var path = Path.Combine(RepoPaths.SnapshotFailures, "harness", "round-trip.png");

        PngFile.Write(frame, path);

        Assert.True(frame.PixelsEqual(PngFile.Read(path)));
    }

    [Fact]
    public void Diff_marks_exactly_the_mismatched_pixels()
    {
        var expected = new Framebuffer(3, 2);
        expected.Clear(new Rgba32(90, 90, 90));
        var actual = new Framebuffer(3, 2);
        actual.Clear(new Rgba32(90, 90, 90));
        actual[2, 1] = Rgba32.White;

        var diff = SnapshotAssert.Diff(expected, actual, out var mismatches);

        Assert.Equal(1, mismatches);
        Assert.Equal(new Rgba32(255, 0, 255), diff[2, 1]);
        Assert.Equal(new Rgba32(30, 30, 30), diff[0, 0]);
    }

    [Fact]
    public void Hash_trace_starts_with_the_initial_state()
    {
        var trace = DeterminismAssert.HashTrace(global::Wandcrawl.Core.Scenes.TestPatternScene.Name, 1, 3);

        Assert.Equal(4, trace.Length);
        Assert.Equal(4, trace.Distinct().Count());
    }
}
