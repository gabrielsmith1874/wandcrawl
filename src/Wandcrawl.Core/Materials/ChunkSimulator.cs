using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Materials;

/// <summary>
/// Updates the Cells of one chunk in the patches due this tick (<see cref="Chunk.Updating"/>): lifetimes,
/// Reactions, liquid flow and gas drift. It writes only its own Cells and the one-Cell border of
/// its four neighbors, and reads at most <see cref="ReadReach"/> Cells into them. Chunks of one
/// checkerboard phase are a chunk apart, so they never touch the same Cells and can update in parallel.
/// </summary>
internal static class ChunkSimulator
{
    /// <summary>How far a liquid looks across flat ground for a way down. Must stay well under half a chunk (see class remarks).</summary>
    public const int FlowReach = 4;

    /// <summary>The farthest Cell, along either axis, whose state an update reads: the flat path and its sides.</summary>
    public const int ReadReach = FlowReach;

    private static readonly (int Dx, int Dy)[] Directions = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    public static void Simulate(Chunk chunk, long tick)
    {
        // Alternate the scan direction so ties do not always drift the same way. Patches not due are
        // skipped inside each row, so due Cells keep the order a full row-by-row scan gives them.
        var flipX = (tick & 1) != 0;
        var flipY = (tick & 2) != 0;
        var cells = chunk.Cells;
        var patches = chunk.Updating;
        var rng = chunk.Rng;
        for (var row = 0; row < ChunkCoord.Size; row++)
        {
            var y = flipY ? ChunkCoord.Mask - row : row;
            var due = (int)(patches >> ((y >> Chunk.PatchShift) * Chunk.Patches)) & ((1 << Chunk.Patches) - 1);
            if (due == 0)
            {
                continue;
            }

            for (var t = 0; t < Chunk.Patches; t++)
            {
                var patch = flipX ? Chunk.Patches - 1 - t : t;
                if ((due & (1 << patch)) == 0)
                {
                    continue;
                }

                for (var column = 0; column < Chunk.PatchSize; column++)
                {
                    var x = (patch << Chunk.PatchShift) + (flipX ? Chunk.PatchSize - 1 - column : column);
                    var index = (y << ChunkCoord.SizeShift) | x;
                    if (!chunk.Moved[index] && MaterialCatalog.Acts(cells[index].Material))
                    {
                        Update(chunk, x, y, index, rng);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Turns Cell (<paramref name="x"/>, <paramref name="y"/>), local to <paramref name="chunk"/> or one
    /// Cell outside it, into <paramref name="product"/>; <see cref="MaterialId.None"/> clears it back to Ground.
    /// A product that can be Ground becomes the Ground of a bare Cell, unless <paramref name="keepGround"/> lays it over the Ground instead.
    /// </summary>
    public static void Transform(Chunk chunk, int x, int y, MaterialId product, bool keepGround = false)
    {
        ref var cell = ref CellAt(chunk, x, y);
        if (product == cell.Material)
        {
            return;
        }

        if (product == MaterialId.None)
        {
            cell.Material = cell.Ground;
            cell.State = 0;
        }
        else
        {
            var into = MaterialCatalog.Get(product);
            var fuel = MaterialCatalog.Get(cell.Material).BurnTicks;
            if (into.CanBeGround && cell.IsBare && !keepGround)
            {
                cell.Ground = product;
            }

            cell.Material = product;
            cell.State = (byte)(into.Lifetime > 0 && into.FedByFuel && fuel > 0 ? fuel : into.Lifetime);
        }

        chunk.Changed(x, y);
    }

    private static void Update(Chunk chunk, int x, int y, int index, Rng rng)
    {
        ref var cell = ref chunk.Cells[index];
        var material = MaterialCatalog.Get(cell.Material);
        if (material.Lifetime > 0)
        {
            if (cell.State <= 1)
            {
                RunOut(chunk, x, y, index);
                return;
            }

            cell.State--;
            chunk.Changed(x, y);
        }

        if (MaterialCatalog.Reacts(cell.Material) && React(chunk, x, y, index, rng))
        {
            return;
        }

        if (material.Phase == MaterialPhase.Liquid)
        {
            Flow(chunk, x, y, index, material, rng);
        }
        else if (material.Phase == MaterialPhase.Gas)
        {
            Drift(chunk, x, y, material, rng);
        }
    }

    private static void RunOut(Chunk chunk, int x, int y, int index)
    {
        ref var cell = ref chunk.Cells[index];
        if (MaterialCatalog.Get(cell.Material).BurnsGround)
        {
            var burnt = MaterialCatalog.Get(cell.Ground).BurnsTo;
            if (burnt != MaterialId.None)
            {
                cell.Ground = burnt;
            }
        }

        var decays = MaterialCatalog.Get(cell.Material).DecaysTo;
        cell.Material = decays == MaterialId.None ? cell.Ground : decays;
        cell.State = (byte)MaterialCatalog.Get(decays).Lifetime;
        chunk.Moved[index] = true;
        chunk.Changed(x, y);
    }

    /// <summary>Applies the rules for this Cell against each neighbor. True if this Cell itself turned into something else.</summary>
    private static bool React(Chunk chunk, int x, int y, int index, Rng rng)
    {
        var active = chunk.Cells[index].Material;
        var start = rng.NextInt(Directions.Length);
        for (var k = 0; k < Directions.Length; k++)
        {
            var (dx, dy) = Directions[(start + k) & 3];
            var target = Resolve(chunk, x + dx, y + dy, out var tx, out var ty);
            if (target is null)
            {
                continue;
            }

            var targetIndex = (ty << ChunkCoord.SizeShift) | tx;
            var other = target.Cells[targetIndex];
            var rule = MaterialCatalog.RuleFor(active, other.Material);
            if (rule is null || (rule.OnlyOverGround && other.IsBare))
            {
                continue;
            }

            if (rng.NextInt(100) >= rule.ChancePercent)
            {
                // A Material without a lifetime, such as a vent, would otherwise fall asleep on the failed roll.
                chunk.Retry(x, y);
                continue;
            }

            chunk.Reactions.Add(new Reaction(rule.Active, rule.Other, target.Coord.OriginX + tx, target.Coord.OriginY + ty));
            Transform(chunk, x + dx, y + dy, rule.OtherInto);
            target.Moved[targetIndex] = true;
            if (rule.ActiveInto != rule.Active)
            {
                Transform(chunk, x, y, rule.ActiveInto);
                chunk.Moved[index] = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves a liquid to its lowest lower bare neighbor, ties to a random direction. With none, it
    /// steps across flat ground toward the nearest lower Cell within <see cref="FlowReach"/> Cells,
    /// so it does not stall on the flat steps between integer Heights, or, when the same liquid
    /// presses on it from uphill, onto any flat neighbor, so a pool spreads until it lies flat.
    /// </summary>
    private static void Flow(Chunk chunk, int x, int y, int index, Material material, Rng rng)
    {
        var height = chunk.Cells[index].Height;
        Span<int> around = stackalloc int[Directions.Length];
        var open = false;
        for (var direction = 0; direction < Directions.Length; direction++)
        {
            var (dx, dy) = Directions[direction];
            around[direction] = BareHeight(chunk, x + dx, y + dy);
            open |= around[direction] <= height;
        }

        // Hemmed in by other Cells and higher ground, as inside a pool: nothing to choose, so no roll.
        if (!open)
        {
            return;
        }

        bool? pressed = null;
        var start = rng.NextInt(Directions.Length);
        var bestDirection = -1;
        var bestScore = int.MaxValue;
        for (var k = 0; k < Directions.Length; k++)
        {
            var direction = (start + k) & 3;
            var (dx, dy) = Directions[direction];
            var neighbor = around[direction];

            // Lower neighbors win by Height; flat ones by distance to the next drop, then by pressure.
            var score = neighbor < height ? neighbor - 256
                : neighbor == height ? Math.Min(DescentDistance(chunk, x, y, dx, dy, height), (pressed ??= PressedFromUphill(chunk, x, y, chunk.Cells[index])) ? FlowReach + 1 : int.MaxValue)
                : int.MaxValue;
            if (score < bestScore)
            {
                (bestDirection, bestScore) = (direction, score);
            }
        }

        if (bestDirection < 0)
        {
            return;
        }

        if (rng.NextInt(100) < material.MovePercent)
        {
            var (dx, dy) = Directions[bestDirection];
            Move(chunk, x, y, dx, dy);
        }
        else
        {
            // It could have moved, so it must not fall asleep on a failed roll.
            chunk.Retry(x, y);
        }
    }

    private static bool PressedFromUphill(Chunk chunk, int x, int y, Cell self)
    {
        foreach (var (dx, dy) in Directions)
        {
            var target = Resolve(chunk, x + dx, y + dy, out var tx, out var ty);
            var neighbor = target?.Cells[(ty << ChunkCoord.SizeShift) | tx];
            if (neighbor is { } n && n.Material == self.Material && n.Height > self.Height)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Steps along (dx, dy) over flat bare ground until a bare Cell lower than <paramref name="height"/>
    /// lies ahead or beside the path. Returns the steps taken, or int.MaxValue if none within reach.
    /// </summary>
    private static int DescentDistance(Chunk chunk, int x, int y, int dx, int dy, int height)
    {
        for (var step = 1; step <= FlowReach; step++)
        {
            var px = x + (dx * step);
            var py = y + (dy * step);
            var path = BareHeight(chunk, px, py);
            if (path != height)
            {
                return path < height ? step : int.MaxValue;
            }

            if (BareHeight(chunk, px + dy, py + dx) < height || BareHeight(chunk, px - dy, py - dx) < height)
            {
                return step;
            }
        }

        return int.MaxValue;
    }

    /// <summary>Height of an active bare Cell, or int.MaxValue when it is occupied or not active.</summary>
    private static int BareHeight(Chunk chunk, int x, int y)
    {
        var target = Resolve(chunk, x, y, out var tx, out var ty);
        if (target is null)
        {
            return int.MaxValue;
        }

        var cell = target.Cells[(ty << ChunkCoord.SizeShift) | tx];
        return cell.IsBare ? cell.Height : int.MaxValue;
    }

    /// <summary>Moves a gas to a random bare neighbor at any Height.</summary>
    private static void Drift(Chunk chunk, int x, int y, Material material, Rng rng)
    {
        if (rng.NextInt(100) >= material.MovePercent)
        {
            chunk.Retry(x, y);
            return;
        }

        var (dx, dy) = Directions[rng.NextInt(Directions.Length)];
        var target = Resolve(chunk, x + dx, y + dy, out var tx, out var ty);
        if (target is not null && target.Cells[(ty << ChunkCoord.SizeShift) | tx].IsBare)
        {
            Move(chunk, x, y, dx, dy);
        }
        else
        {
            chunk.Retry(x, y);
        }
    }

    /// <summary>Moves the Material of local Cell (<paramref name="x"/>, <paramref name="y"/>) one Cell along (<paramref name="dx"/>, <paramref name="dy"/>).</summary>
    private static void Move(Chunk chunk, int x, int y, int dx, int dy)
    {
        var to = Resolve(chunk, x + dx, y + dy, out var tx, out var ty)!;
        var toIndex = (ty << ChunkCoord.SizeShift) | tx;
        ref var source = ref chunk.Cells[(y << ChunkCoord.SizeShift) | x];
        ref var target = ref to.Cells[toIndex];
        target.Material = source.Material;
        target.State = source.State;
        source.Material = source.Ground;
        source.State = 0;
        to.Moved[toIndex] = true;
        chunk.Changed(x, y);
        chunk.Changed(x + dx, y + dy);
    }

    private static ref Cell CellAt(Chunk chunk, int x, int y)
    {
        var target = Resolve(chunk, x, y, out var tx, out var ty)!;
        return ref target.Cells[(ty << ChunkCoord.SizeShift) | tx];
    }

    /// <summary>The active chunk owning local Cell (<paramref name="x"/>, <paramref name="y"/>), which may be one Cell outside <paramref name="chunk"/>.</summary>
    private static Chunk? Resolve(Chunk chunk, int x, int y, out int localX, out int localY)
    {
        var column = x < 0 ? 0 : x > ChunkCoord.Mask ? 2 : 1;
        var row = y < 0 ? 0 : y > ChunkCoord.Mask ? 2 : 1;
        localX = x & ChunkCoord.Mask;
        localY = y & ChunkCoord.Mask;
        return chunk.Neighbors[(row * 3) + column];
    }
}
