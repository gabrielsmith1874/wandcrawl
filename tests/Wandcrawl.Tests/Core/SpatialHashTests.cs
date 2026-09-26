using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;

namespace Wandcrawl.Tests.Core;

public class SpatialHashTests
{
    [Theory]
    [InlineData(3, 12)]
    [InlineData(5, 0)] // a single bucket: every bin collides
    [InlineData(0, 4)]
    public void Rect_queries_match_brute_force_without_duplicates(int binShift, int bucketBits)
    {
        var (hash, points) = Scatter(binShift, bucketBits, count: 600, seed: 1);
        var rng = new Rng(2);
        var results = new List<int>();
        for (var q = 0; q < 200; q++)
        {
            var minX = rng.NextInt(-300, 300);
            var minY = rng.NextInt(-300, 300);
            var maxX = minX + rng.NextInt(0, 120);
            var maxY = minY + rng.NextInt(0, 120);
            results.Clear();

            hash.Query(minX, minY, maxX, maxY, results);

            var expected = points.Where(p => p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY).Select(p => p.Id);
            Assert.Equal(expected.Order(), results.Order());
        }
    }

    [Fact]
    public void Radius_queries_are_inclusive_and_match_brute_force()
    {
        var (hash, points) = Scatter(binShift: 4, bucketBits: 6, count: 800, seed: 3);
        var rng = new Rng(4);
        var results = new List<int>();
        for (var q = 0; q < 200; q++)
        {
            var x = rng.NextInt(-300, 300);
            var y = rng.NextInt(-300, 300);
            var r = rng.NextInt(0, 60);
            results.Clear();

            hash.QueryRadius(x, y, r, results);

            var expected = points
                .Where(p => ((long)(p.X - x) * (p.X - x)) + ((long)(p.Y - y) * (p.Y - y)) <= (long)r * r)
                .Select(p => p.Id);
            Assert.Equal(expected.Order(), results.Order());
        }

        var edge = new SpatialHash(2);
        edge.Add(9, 5, 0);
        results.Clear();
        edge.QueryRadius(0, 0, 5, results);
        Assert.Equal([9], results);
    }

    [Fact]
    public void Results_come_bin_by_bin_row_major_then_in_insertion_order()
    {
        var hash = new SpatialHash(binShift: 4);
        hash.Add(0, 20, 20); // bin (1, 1)
        hash.Add(1, 3, 3); // bin (0, 0)
        hash.Add(2, 20, 2); // bin (1, 0)
        hash.Add(3, 5, 5); // bin (0, 0)
        hash.Add(4, -1, -1); // bin (-1, -1)
        var results = new List<int>();

        hash.Query(-16, -16, 31, 31, results);

        Assert.Equal([4, 1, 3, 2, 0], results);
    }

    [Fact]
    public void Adding_after_a_query_and_clearing_are_reflected()
    {
        var hash = new SpatialHash(binShift: 3);
        var results = new List<int>();
        hash.Add(1, 0, 0);
        hash.Query(0, 0, 0, 0, results);

        hash.Add(2, 0, 0);
        results.Clear();
        hash.Query(0, 0, 0, 0, results);
        Assert.Equal([1, 2], results);

        hash.Clear();
        results.Clear();
        hash.Query(-100, -100, 100, 100, results);
        Assert.Empty(results);
        Assert.Equal(0, hash.Count);
    }

    [Fact]
    public void Inverted_rect_finds_nothing()
    {
        var hash = new SpatialHash(binShift: 3);
        hash.Add(1, 5, 5);
        var results = new List<int>();

        hash.Query(10, 10, 0, 0, results);

        Assert.Empty(results);
    }

    [Fact]
    public void Grows_past_its_initial_capacity()
    {
        var (hash, points) = Scatter(binShift: 6, bucketBits: 8, count: 3000, seed: 9);
        var results = new List<int>();

        hash.Query(-1000, -1000, 1000, 1000, results);

        Assert.Equal(points.Select(p => p.Id).Order(), results.Order());
    }

    private static (SpatialHash Hash, List<(int Id, int X, int Y)> Points) Scatter(int binShift, int bucketBits, int count, ulong seed)
    {
        var hash = new SpatialHash(binShift, bucketBits);
        var rng = new Rng(seed);
        var points = new List<(int Id, int X, int Y)>();
        for (var i = 0; i < count; i++)
        {
            var point = (Id: i, X: rng.NextInt(-300, 300), Y: rng.NextInt(-300, 300));
            points.Add(point);
            hash.Add(point.Id, point.X, point.Y);
        }

        return (hash, points);
    }
}
