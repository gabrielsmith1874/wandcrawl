using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Generation;

/// <summary>A rectangle of world Cells, all bounds inclusive.</summary>
public readonly record struct Box(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left + 1;

    public int Height => Bottom - Top + 1;

    public (int X, int Y) Center => ((Left + Right) / 2, (Top + Bottom) / 2);

    public bool Contains(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;

    public Box Inset(int by) => new(Left + by, Top + by, Right - by, Bottom - by);

    /// <summary>The box spanning two points, grown by <paramref name="half"/> Cells on every side.</summary>
    public static Box Around(int x0, int y0, int x1, int y1, int half) =>
        new(Math.Min(x0, x1) - half, Math.Min(y0, y1) - half, Math.Max(x0, x1) + half, Math.Max(y0, y1) + half);
}

/// <summary>What a Cell of a <see cref="VaultGraph"/> is.</summary>
public enum VaultPart : byte
{
    Outside,
    Wall,

    /// <summary>The open floor of a vault or corridor.</summary>
    Inside,
}

/// <summary>
/// A seeded vault graph laid out in Cells: one vault in each bay of a grid over an area, joined by
/// corridors along a random spanning tree plus a few loops, optionally with a corridor out through
/// each side, and walls around every floor. Built once from an Rng, then asked Cell by Cell.
/// </summary>
public sealed class VaultGraph
{
    private const int BinShift = 5;

    private readonly List<Box> _spaces = [];
    private readonly List<int>[] _bins;
    private readonly Box _bounds;
    private readonly int _wall;
    private readonly int _binsWide;

    /// <param name="bay">Target side of a bay in Cells; vaults take up part of their bay.</param>
    /// <param name="wall">Thickness of the walls around every floor.</param>
    /// <param name="hall">Width of the corridors.</param>
    /// <param name="loopPercent">Chance that two neighboring vaults outside the spanning tree are joined anyway.</param>
    /// <param name="exits">Whether a corridor leads out of the area through each of its four sides.</param>
    public VaultGraph(Rng rng, Box area, int bay, int wall, int hall, int loopPercent, bool exits)
    {
        _wall = wall;
        Area = area;
        var cols = Math.Max(1, area.Width / bay);
        var rows = Math.Max(1, area.Height / bay);
        var (bayW, bayH) = (area.Width / cols, area.Height / rows);
        var vaults = new List<Box>();
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < cols; c++)
            {
                var w = rng.NextInt(bayW * 50 / 100, (bayW * 78 / 100) + 1);
                var h = rng.NextInt(bayH * 50 / 100, (bayH * 78 / 100) + 1);
                var left = area.Left + (c * bayW) + rng.NextInt(wall + 1, Math.Max(wall + 2, bayW - w - wall));
                var top = area.Top + (r * bayH) + rng.NextInt(wall + 1, Math.Max(wall + 2, bayH - h - wall));
                vaults.Add(new Box(left, top, left + w - 1, top + h - 1));
            }
        }

        _spaces.AddRange(vaults);
        Vaults = vaults;
        foreach (var (a, b) in Links(rng, cols, rows, loopPercent))
        {
            Join(rng, vaults[a], vaults[b], hall);
        }

        // Exits run past the walled bounds, so no wall caps their outer end.
        _bounds = area.Inset(-2 * wall);
        if (exits)
        {
            var reach = 3 * wall;
            Exit(vaults[rng.NextInt(cols)], hall, false, area.Top - reach);
            Exit(vaults[((rows - 1) * cols) + rng.NextInt(cols)], hall, false, area.Bottom + reach);
            Exit(vaults[rng.NextInt(rows) * cols], hall, true, area.Left - reach);
            Exit(vaults[(rng.NextInt(rows) * cols) + cols - 1], hall, true, area.Right + reach);
        }

        _binsWide = (_bounds.Width >> BinShift) + 1;
        _bins = new List<int>[_binsWide * ((_bounds.Height >> BinShift) + 1)];
        for (var i = 0; i < _bins.Length; i++)
        {
            _bins[i] = [];
        }

        for (var i = 0; i < _spaces.Count; i++)
        {
            var grown = _spaces[i].Inset(-wall);
            for (var by = Bin(grown.Top, _bounds.Top, _bins.Length / _binsWide); by <= Bin(grown.Bottom, _bounds.Top, _bins.Length / _binsWide); by++)
            {
                for (var bx = Bin(grown.Left, _bounds.Left, _binsWide); bx <= Bin(grown.Right, _bounds.Left, _binsWide); bx++)
                {
                    _bins[(by * _binsWide) + bx].Add(i);
                }
            }
        }
    }

    public Box Area { get; }

    /// <summary>The vaults, row by row of bays.</summary>
    public IReadOnlyList<Box> Vaults { get; }

    /// <summary>The middle of the outer end of each exit corridor, on the edge of the walled bounds: top, bottom, left, right.</summary>
    public List<(int X, int Y)> Exits { get; } = [];

    /// <summary>The vault whose center lies nearest (x, y); the first of those on a tie.</summary>
    public Box NearestVault(int x, int y) =>
        Vaults.MinBy(r => ((long)(r.Center.X - x) * (r.Center.X - x)) + ((long)(r.Center.Y - y) * (r.Center.Y - y)));

    /// <summary>What world Cell (x, y) is, and the index of the vault holding it, or -1 in a corridor or outside.</summary>
    public VaultPart Classify(int x, int y, out int vault)
    {
        vault = -1;
        if (!_bounds.Contains(x, y))
        {
            return VaultPart.Outside;
        }

        var wall = false;

        // Vaults come first in each bin, so a Cell in both a vault and a corridor belongs to the vault.
        foreach (var i in _bins[(((y - _bounds.Top) >> BinShift) * _binsWide) + ((x - _bounds.Left) >> BinShift)])
        {
            var floor = _spaces[i];
            if (floor.Contains(x, y))
            {
                vault = i < Vaults.Count ? i : -1;
                return VaultPart.Inside;
            }

            wall |= floor.Inset(-_wall).Contains(x, y);
        }

        return wall ? VaultPart.Wall : VaultPart.Outside;
    }

    private static int Bin(int v, int origin, int count) => Math.Clamp((v - origin) >> BinShift, 0, count - 1);

    /// <summary>Pairs of neighboring bays to join: a spanning tree grown by random depth-first search, then loops.</summary>
    private static List<(int A, int B)> Links(Rng rng, int cols, int rows, int loopPercent)
    {
        var links = new List<(int, int)>();
        var seen = new bool[cols * rows];
        var stack = new Stack<int>();
        var start = rng.NextInt(seen.Length);
        seen[start] = true;
        stack.Push(start);
        Span<int> next = stackalloc int[4];
        while (stack.Count > 0)
        {
            var at = stack.Peek();
            var count = 0;
            foreach (var n in Neighbors(at, cols, rows))
            {
                if (n >= 0 && !seen[n])
                {
                    next[count++] = n;
                }
            }

            if (count == 0)
            {
                stack.Pop();
                continue;
            }

            var pick = next[rng.NextInt(count)];
            seen[pick] = true;
            links.Add((Math.Min(at, pick), Math.Max(at, pick)));
            stack.Push(pick);
        }

        for (var a = 0; a < seen.Length; a++)
        {
            foreach (var b in Neighbors(a, cols, rows))
            {
                if (b > a && !links.Contains((a, b)) && rng.NextInt(100) < loopPercent)
                {
                    links.Add((a, b));
                }
            }
        }

        return links;
    }

    private static int[] Neighbors(int at, int cols, int rows)
    {
        var (c, r) = (at % cols, at / cols);
        return [c + 1 < cols ? at + 1 : -1, r + 1 < rows ? at + cols : -1, c > 0 ? at - 1 : -1, r > 0 ? at - cols : -1];
    }

    /// <summary>A corridor from the center of <paramref name="a"/> to that of <paramref name="b"/>, bending once in the gap between them.</summary>
    private void Join(Rng rng, Box a, Box b, int hall)
    {
        var half = hall / 2;
        var (ax, ay) = a.Center;
        var (bx, by) = b.Center;
        if (a.Right < b.Left || b.Right < a.Left)
        {
            var (from, to) = a.Right < b.Left ? (a.Right, b.Left) : (b.Right, a.Left);
            var mx = to - from > (2 * half) + 1 ? rng.NextInt(from + half + 1, to - half) : (from + to) / 2;
            _spaces.Add(Box.Around(ax, ay, mx, ay, half));
            _spaces.Add(Box.Around(mx, ay, mx, by, half));
            _spaces.Add(Box.Around(mx, by, bx, by, half));
        }
        else
        {
            var (from, to) = a.Bottom < b.Top ? (a.Bottom, b.Top) : (b.Bottom, a.Top);
            var my = to - from > (2 * half) + 1 ? rng.NextInt(from + half + 1, to - half) : (from + to) / 2;
            _spaces.Add(Box.Around(ax, ay, ax, my, half));
            _spaces.Add(Box.Around(ax, my, bx, my, half));
            _spaces.Add(Box.Around(bx, my, bx, by, half));
        }
    }

    /// <summary>A straight corridor from a vault's center out to x = <paramref name="to"/> when <paramref name="across"/>, else to y = <paramref name="to"/>.</summary>
    private void Exit(Box vault, int hall, bool across, int to)
    {
        var (cx, cy) = vault.Center;
        _spaces.Add(across ? Box.Around(cx, cy, to, cy, hall / 2) : Box.Around(cx, cy, cx, to, hall / 2));
        Exits.Add(across ? (Math.Clamp(to, _bounds.Left, _bounds.Right), cy) : (cx, Math.Clamp(to, _bounds.Top, _bounds.Bottom)));
    }
}
