using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Generation;

public class StructureTests
{
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(7UL)]
    public void A_vault_graph_joins_every_vault_to_every_other(ulong seed)
    {
        var area = new Box(0, 0, 899, 659);
        var graph = new VaultGraph(new Rng(seed), area, bay: 300, wall: 8, hall: 56, loopPercent: 20, exits: false);

        // Flood the open floor from the first vault's middle.
        var reached = new bool[area.Width, area.Height];
        var queue = new Queue<(int X, int Y)>([graph.Vaults[0].Center]);
        reached[graph.Vaults[0].Center.X, graph.Vaults[0].Center.Y] = true;
        while (queue.TryDequeue(out var at))
        {
            foreach (var (x, y) in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
            {
                if (area.Contains(x, y) && !reached[x, y] && graph.Classify(x, y, out _) == VaultPart.Inside)
                {
                    reached[x, y] = true;
                    queue.Enqueue((x, y));
                }
            }
        }

        Assert.True(graph.Vaults.Count > 1);
        Assert.All(graph.Vaults, vault => Assert.True(reached[vault.Center.X, vault.Center.Y], $"Vault {vault} is cut off."));
    }

    [Fact]
    public void Every_vault_lies_inside_its_area_and_is_walled_in()
    {
        var area = new Box(-450, -330, 450, 330);
        var graph = new VaultGraph(new Rng(3), area, bay: 300, wall: 8, hall: 56, loopPercent: 20, exits: false);

        foreach (var vault in graph.Vaults)
        {
            Assert.True(area.Contains(vault.Left, vault.Top) && area.Contains(vault.Right, vault.Bottom), $"Vault {vault} leaves the area.");
            Assert.Equal(VaultPart.Inside, graph.Classify(vault.Center.X, vault.Center.Y, out var index));
            Assert.Equal(vault, graph.Vaults[index]);
        }

        Assert.Equal(VaultPart.Outside, graph.Classify(area.Left - 50, area.Top - 50, out _));
    }

    [Fact]
    public void A_vault_graph_is_a_pure_function_of_its_rng()
    {
        var area = new Box(0, 0, 899, 659);
        var a = new VaultGraph(new Rng(5), area, 300, 8, 56, 20, exits: true);
        var b = new VaultGraph(new Rng(5), area, 300, 8, 56, 20, exits: true);

        Assert.Equal(a.Vaults, b.Vaults);
        Assert.Equal(a.Exits, b.Exits);
        Assert.NotEqual(a.Vaults, new VaultGraph(new Rng(6), area, 300, 8, 56, 20, exits: true).Vaults);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void A_structure_comes_out_whole_across_every_chunk_it_spans_in_any_order(ulong seed)
    {
        var crypt = Crypt(seed);
        var site = crypt.Site;
        var coords = new List<ChunkCoord>();
        for (var cy = ChunkCoord.Of(0, site.Top).Y; cy <= ChunkCoord.Of(0, site.Bottom).Y; cy++)
        {
            for (var cx = ChunkCoord.Of(site.Left, 0).X; cx <= ChunkCoord.Of(site.Right, 0).X; cx++)
            {
                coords.Add(new ChunkCoord(cx, cy));
            }
        }

        var forward = new StructureLayout(new NoiseChunks(), [Crypt(seed)]);
        var backward = new StructureLayout(new NoiseChunks(), [Crypt(seed)]);
        var chunks = coords.ToDictionary(c => c, c => Generate(forward, seed, c));
        var lands = coords.ToDictionary(c => c, c => Generate(new NoiseChunks(), seed, c));
        foreach (var coord in Enumerable.Reverse(coords))
        {
            Assert.Equal(chunks[coord], Generate(backward, seed, coord));
        }

        for (var y = site.Top; y <= site.Bottom; y += 3)
        {
            for (var x = site.Left; x <= site.Right; x += 3)
            {
                var (coord, index) = (ChunkCoord.Of(x, y), ChunkCoord.IndexOf(x, y));
                Assert.Equal(crypt.CellAt(x, y, lands[coord][index]), chunks[coord][index]);
            }
        }
    }

    [Fact]
    public void Land_between_structures_is_left_as_generated()
    {
        var layout = new StructureLayout(new NoiseChunks(), [Crypt(1)]);
        var coord = ChunkCoord.Of(3000, 3000);

        Assert.Equal(Generate(new NoiseChunks(), 1, coord), Generate(layout, 1, coord));
        Assert.Null(layout.At(3000, 3000));
        Assert.Same(layout.Structures[0], layout.At(0, 0));
    }

    [Fact]
    public void A_flooded_crypt_is_walled_in_masonry_and_its_drowned_vaults_hold_deep_water()
    {
        var crypt = Crypt(1);
        var counts = Count(crypt);

        Assert.True(counts[MaterialId.Water] > 0.08 * counts.Values.Sum(), "The crypt is drowned.");
        Assert.True(counts[MaterialId.Masonry] > 0 && counts[MaterialId.Flagstone] > 0 && counts[MaterialId.Rubble] > 0);
        Assert.True(counts[MaterialId.Moss] > 0, "No moss grows over the floors.");
        var (cx, cy) = DrownedVault(crypt);
        Assert.Equal(new Cell(MaterialId.Water, MaterialId.Flagstone, (byte)(crypt.Site.Height - FloodedCryptScript.PoolDepth), 0), crypt.CellAt(cx, cy, default));
    }

    [Fact]
    public void A_flooded_crypt_sets_statues_on_open_flagstone_in_every_dry_vault()
    {
        var crypt = Crypt(1);
        var statues = crypt.Props.Where(p => p.Kind == PropKind.Statue).ToList();
        var dry = Enumerable.Range(0, crypt.Graph.Vaults.Count).Count(r => !crypt.IsDrowned(r));

        Assert.Equal(2 * dry, statues.Count);
        Assert.All(statues, s =>
        {
            var cell = crypt.CellAt(s.X, s.Y, default);
            Assert.NotEqual(MaterialPhase.Liquid, MaterialCatalog.Get(cell.Material).Phase);
            Assert.False(FootingCatalog.Of(cell).Impassable);
        });
    }

    [Fact]
    public void A_structures_edge_band_gives_way_to_its_floor_in_clumps_that_grow_denser_inward()
    {
        var script = Crypt(1);
        var site = script.Site;
        const int Margin = FloodedCryptScript.Margin;
        var land = Cell.Bare(MaterialId.Sand, 60);
        var eighth = Margin / 8;

        // The share of the Structure's floor over a range of depths into the west band, down its whole height.
        double Floor(int from, int to)
        {
            var (floor, all) = (0, 0);
            for (var y = site.Top + Margin; y <= site.Bottom - Margin; y++)
            {
                for (var depth = from; depth < to; depth++)
                {
                    floor += script.CellAt(site.Left + depth, y, land).Ground == MaterialId.Sand ? 0 : 1;
                    all++;
                }
            }

            return (double)floor / all;
        }

        Assert.InRange(Floor(0, eighth), 0, 0.2);
        Assert.InRange(Floor(3 * eighth, 5 * eighth), 0.3, 0.7);
        Assert.InRange(Floor(Margin - eighth, Margin), 0.8, 1);
        Assert.True(Floor(Margin - eighth, Margin) < 1, "The band's inner edge runs straight.");
    }

    [Fact]
    public void Every_prop_and_entrance_lies_inside_its_footprint_off_the_walls()
    {
        var crypt = Crypt(1);

        Assert.NotEmpty(crypt.Props);
        Assert.NotEmpty(crypt.Entrances);
        foreach (var (x, y) in crypt.Entrances.Concat(crypt.Props.Select(p => (p.X, p.Y))))
        {
            Assert.True(crypt.Site.Contains(x, y));
        }

        Assert.All(crypt.Entrances, e => Assert.NotEqual(MaterialId.Masonry, crypt.CellAt(e.X, e.Y, default).Material));
    }

    [Fact]
    public void Generated_pools_and_puddles_lie_still()
    {
        var crypt = Crypt(1);
        var (x, y) = DrownedVault(crypt);
        using var layer = new MaterialLayer(1, new MaterialLayerOptions { ActiveWidth = 256, ActiveHeight = 256 }, new StructureLayout(new NoiseChunks(), [crypt]));
        layer.SetFocus(x, y);
        layer.Step();
        var before = Water(layer, x, y);

        for (var i = 0; i < 120; i++)
        {
            layer.Step();
        }

        Assert.NotEmpty(before);
        Assert.Equal(before, Water(layer, x, y));
    }

    private static List<(int, int)> Water(MaterialLayer layer, int x, int y)
    {
        var water = new List<(int, int)>();
        for (var dy = -120; dy < 120; dy++)
        {
            for (var dx = -120; dx < 120; dx++)
            {
                if (layer.TryGetCell(x + dx, y + dy, out var cell) && cell.Material == MaterialId.Water)
                {
                    water.Add((x + dx, y + dy));
                }
            }
        }

        return water;
    }

    private static FloodedCryptScript Crypt(ulong seed) => new(new StructureSite(0, 0, CryptScene.HalfWidth, CryptScene.HalfHeight, 72, seed, 1));

    private static (int X, int Y) DrownedVault(FloodedCryptScript crypt) =>
        crypt.Graph.Vaults[Enumerable.Range(0, crypt.Graph.Vaults.Count).First(crypt.IsDrowned)].Center;

    private static Dictionary<MaterialId, int> Count(StructureScript script)
    {
        var counts = Enum.GetValues<MaterialId>().ToDictionary(m => m, _ => 0);
        var site = script.Site;
        var land = Cell.Bare(MaterialId.Sand, site.Height);
        for (var y = site.Top; y <= site.Bottom; y += 2)
        {
            for (var x = site.Left; x <= site.Right; x += 2)
            {
                counts[script.CellAt(x, y, land).Material]++;
            }
        }

        return counts;
    }

    private static Cell[] Generate(IChunkSource source, ulong seed, ChunkCoord coord)
    {
        var cells = new Cell[ChunkCoord.CellCount];
        source.Generate(seed, coord, cells);
        return cells;
    }
}
