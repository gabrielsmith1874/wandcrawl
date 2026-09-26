namespace Wandcrawl.Core.Entities;

/// <summary>
/// Uniform-grid spatial hash for Entity neighbor queries at horde scale. Points fall into square
/// bins of 2^binShift units, bins map to a fixed table of buckets, and the table is rebuilt by a
/// stable counting sort, so query results come in a fixed order: bins row by row, then insertion
/// order. Works on unbounded coordinates, including negative ones.
/// </summary>
public sealed class SpatialHash
{
    private readonly int _binShift;
    private readonly int _bucketMask;
    private readonly int[] _bucketStart;
    private int[] _ids = new int[256];
    private int[] _xs = new int[256];
    private int[] _ys = new int[256];
    private int[] _sortedIds = [];
    private int[] _sortedXs = [];
    private int[] _sortedYs = [];
    private int[] _buckets = [];
    private bool _built;

    /// <param name="binShift">Bin side is 2^binShift coordinate units. Pick about the typical query radius.</param>
    /// <param name="bucketBits">The table has 2^bucketBits buckets. More buckets mean fewer shared buckets.</param>
    public SpatialHash(int binShift, int bucketBits = 12)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(binShift);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(binShift, 30);
        ArgumentOutOfRangeException.ThrowIfNegative(bucketBits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bucketBits, 24);
        _binShift = binShift;
        _bucketMask = (1 << bucketBits) - 1;
        _bucketStart = new int[(1 << bucketBits) + 1];
    }

    public int Count { get; private set; }

    public void Clear()
    {
        Count = 0;
        _built = false;
    }

    /// <summary>Adds a point with a caller-chosen id, such as an index into the caller's own arrays.</summary>
    public void Add(int id, int x, int y)
    {
        if (Count == _ids.Length)
        {
            Array.Resize(ref _ids, Count * 2);
            Array.Resize(ref _xs, Count * 2);
            Array.Resize(ref _ys, Count * 2);
        }

        _ids[Count] = id;
        _xs[Count] = x;
        _ys[Count] = y;
        Count++;
        _built = false;
    }

    /// <summary>Appends the ids of all points inside the inclusive rectangle to <paramref name="results"/>.</summary>
    public void Query(int minX, int minY, int maxX, int maxY, List<int> results) =>
        Scan(minX, minY, maxX, maxY, 0, 0, -1, results);

    /// <summary>Appends the ids of all points within <paramref name="radius"/> (inclusive) of a center.</summary>
    public void QueryRadius(int x, int y, int radius, List<int> results)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        Scan(x - radius, y - radius, x + radius, y + radius, x, y, (long)radius * radius, results);
    }

    private void Scan(int minX, int minY, int maxX, int maxY, int cx, int cy, long radiusSquared, List<int> results)
    {
        if (maxX < minX || maxY < minY)
        {
            return;
        }

        Build();
        var binMaxX = maxX >> _binShift;
        var binMaxY = maxY >> _binShift;
        for (var by = minY >> _binShift; by <= binMaxY; by++)
        {
            for (var bx = minX >> _binShift; bx <= binMaxX; bx++)
            {
                var bucket = Bucket(bx, by);
                for (var i = _bucketStart[bucket]; i < _bucketStart[bucket + 1]; i++)
                {
                    int x = _sortedXs[i], y = _sortedYs[i];

                    // Other bins can share this bucket; each point is reported only from its own bin.
                    if (x >> _binShift != bx || y >> _binShift != by || x < minX || x > maxX || y < minY || y > maxY)
                    {
                        continue;
                    }

                    long dx = x - cx, dy = y - cy;
                    if (radiusSquared < 0 || (dx * dx) + (dy * dy) <= radiusSquared)
                    {
                        results.Add(_sortedIds[i]);
                    }
                }
            }
        }
    }

    private int Bucket(int bx, int by)
    {
        var h = unchecked(((uint)bx * 0x9E3779B1u) + ((uint)by * 0x85EBCA77u));
        return (int)((h ^ (h >> 15)) & (uint)_bucketMask);
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }

        if (_sortedIds.Length < Count)
        {
            var size = _ids.Length;
            _sortedIds = new int[size];
            _sortedXs = new int[size];
            _sortedYs = new int[size];
            _buckets = new int[size];
        }

        Array.Clear(_bucketStart);
        for (var i = 0; i < Count; i++)
        {
            _buckets[i] = Bucket(_xs[i] >> _binShift, _ys[i] >> _binShift);
            _bucketStart[_buckets[i] + 1]++;
        }

        for (var b = 1; b < _bucketStart.Length; b++)
        {
            _bucketStart[b] += _bucketStart[b - 1];
        }

        // Stable scatter: bucketStart[b] walks forward, then is shifted back into place below.
        for (var i = 0; i < Count; i++)
        {
            var slot = _bucketStart[_buckets[i]]++;
            _sortedIds[slot] = _ids[i];
            _sortedXs[slot] = _xs[i];
            _sortedYs[slot] = _ys[i];
        }

        for (var b = _bucketStart.Length - 1; b > 0; b--)
        {
            _bucketStart[b] = _bucketStart[b - 1];
        }

        _bucketStart[0] = 0;
        _built = true;
    }
}
