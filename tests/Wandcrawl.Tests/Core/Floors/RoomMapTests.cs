using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Floors;

public class RoomMapTests
{
    // How far a Room keeps from the edge of its bay, so the Passages between neighbors have length.
    private const int BayPad = 12;

    // How far a Room's Inside reaches past the middle of its bay on every side, so the Doors of neighbors line up.
    private const int Reach = FloorPlan.DoorHalf + 16;

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 12).Select(s => (ulong)s)];

    public static TheoryData<string> Maps => [.. RoomMaps.All().Select(m => m.Name)];

    [Fact]
    public void The_rolled_room_kinds_are_the_room_maps_and_only_the_arenas_and_the_shop_besides()
    {
        var kinds = Content.Base.RoomKinds;

        Assert.Equal(RoomMaps.All().Select(m => m.Name), kinds.Handles.Where(h => !kinds.IsExcluded(h)).Select(h => kinds[h].Id.Key));
        Assert.Equal([RoomKind.BroodNest, RoomKind.Crucible, RoomKind.RimeSanctum, RoomKind.PharaohsVault, RoomKind.Shop, RoomKind.DynamoHall, RoomKind.BlightGarden], kinds.Handles.Where(kinds.IsExcluded).Select(h => kinds[h].Id.Key));
        Assert.InRange(RoomMaps.All().Count(m => m.Floor == 1), FloorPlan.RoomCount, 20);
        Assert.InRange(RoomMaps.All().Count(m => m.Floor == 2), FloorPlan.RoomCount, 20);
        Assert.InRange(RoomMaps.All().Count(m => m.Floor == 3), FloorPlan.RoomCount, 20);
        Assert.InRange(RoomMaps.All().Count(m => m.Floor == 4), FloorPlan.RoomCount, 20);
        Assert.InRange(RoomMaps.All().Count(m => m.Floor == 5), FloorPlan.RoomCount, 20);
        Assert.All(RoomMaps.All(), m => Assert.Equal(m.Floor, kinds.Get(NamespacedId.Of(m.Name)).Floor));
    }

    [Fact]
    public void No_two_maps_share_a_name_and_floors_two_and_three_are_walled_in_rough_stone_one_four_and_five_in_masonry()
    {
        // Floor 4's tombs and Floor 5's foundry are masonry again, as Floor 1's.
        var one = RoomMaps.All().Where(m => m.Floor is 1 or 4 or 5).ToList();
        var deeper = RoomMaps.All().Where(m => m.Floor is 2 or 3).ToList();

        Assert.Equal(RoomMaps.All().Count(), RoomMaps.All().Select(m => m.Name).Distinct().Count());
        Assert.All(one, m => Assert.Equal(MaterialId.Masonry, m.Wall));
        Assert.All(deeper, m => Assert.Equal(MaterialId.Stone, m.Wall));
        foreach (var map in deeper)
        {
            var room = Build(map);
            var walls = room.Shape.Bounds;
            Assert.Equal(MaterialId.Stone, room.CellAt(walls.Left, walls.Top, default).Material);
            if (map.Map.Contains('#'))
            {
                var rows = map.Rows();
                var row = Array.FindIndex(rows, r => r.Contains('#'));
                var col = rows[row].IndexOf('#');
                Assert.Equal(MaterialId.Stone, room.CellAt((col * RoomMap.Glyph) + (RoomMap.Glyph / 2), (row * RoomMap.Glyph) + (RoomMap.Glyph / 2), default).Material);
            }
        }
    }

    [Fact]
    public void A_chasm_glyph_is_a_chasm_nothing_walks_into_but_what_flies_passes_over()
    {
        var map = RoomMaps.All().First(m => m.Name == "chasm");
        var room = Build(map);
        var rows = map.Rows();
        var row = Array.FindIndex(rows, r => r.Contains("___")) + 1;
        var col = rows[row].IndexOf("___") + 1;

        var footing = FootingCatalog.Of(room.CellAt((col * RoomMap.Glyph) + (RoomMap.Glyph / 2), (row * RoomMap.Glyph) + (RoomMap.Glyph / 2), default));

        Assert.True(footing.Impassable);
        Assert.False(footing.StopsFlight);
    }

    [Fact]
    public void Every_glyph_has_one_meaning_and_a_map_of_every_glyph_builds()
    {
        Assert.Equal(RoomMap.Glyphs.Length, RoomMap.Glyphs.Distinct().Count());
        var floors = new string([.. RoomMap.Glyphs.Where(g => !RoomMap.IsMark(g))]);
        var all = new RoomMap("all", $"{floors}{floors}\n{floors}SB1{new string('.', floors.Length - 3)}\n{new string('.', floors.Length * 2)}", MaterialId.Flagstone) { Vents = [new('1', MaterialId.Gas, Period: 10)] };

        _ = Build(all);
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void Every_map_builds_with_its_marks_planned(string name)
    {
        var map = Map(name);
        var room = Build(map);

        Assert.Equal(map.Size, (room.Shape.Inside.Width, room.Shape.Inside.Height));
        Assert.All(map.Vents, v => Assert.Contains(v.Mark, map.Map));
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void Every_vent_it_plans_runs_clear_of_the_middle(string name)
    {
        var map = Map(name);
        var room = Build(map);

        Assert.All(map.Vents, v => Assert.Contains(room.Vents, r => r.Material == v.Material && r.Period == v.Period && r.Phase == v.Phase));
    }

    [Fact]
    public void Every_floors_maps_vary_in_size_and_each_fits_a_bay()
    {
        foreach (var depth in Content.Base.Floors)
        {
            var sizes = RoomMaps.All().Where(m => m.Floor == depth).Select(m => m.Size).ToList();
            var areas = sizes.Select(s => s.Width * s.Height).Order().ToList();
            var median = areas[areas.Count / 2];

            Assert.True(areas.Count(a => a * 4 <= median * 3) >= 3, $"Floor {depth} has fewer than three small Rooms.");
            Assert.True(areas.Count(a => a * 4 >= median * 5) >= 3, $"Floor {depth} has fewer than three large Rooms.");
            Assert.All(sizes, s => Assert.True(s.Width + (2 * FloorPlan.Wall) <= FloorPlan.BayWidth - (2 * BayPad) && s.Height + FloorPlan.NorthWall + FloorPlan.Wall <= FloorPlan.BayHeight - (2 * BayPad)));
        }
    }

    [Fact]
    public void A_bad_map_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("ragged", "...\n..\n...", MaterialId.Flagstone)));
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("odd", "...\n.?.\n...", MaterialId.Flagstone)));
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("unplanned", "...\n.1.\n...", MaterialId.Flagstone)));
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("unmarked", "...\n...\n...", MaterialId.Flagstone) { Vents = [new('1', MaterialId.Gas, Period: 10)] }));
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("never", "...\n.1.\n...", MaterialId.Flagstone) { Vents = [new('1', MaterialId.Gas, Period: 0)] }));
        Assert.Throws<ArgumentException>(() => Build(new RoomMap("overrun", "...\n.1.\n...", MaterialId.Flagstone) { Vents = [new('1', MaterialId.Gas, Period: 10, Burst: 11)] }));
    }

    [Fact]
    public void Every_mapped_room_is_its_maps_size_in_the_middle_of_its_bay_with_room_round_it()
    {
        for (var seed = 1UL; seed <= 24; seed++)
        {
            foreach (var depth in Content.Base.Floors)
            {
                var plan = FloorPlan.Generate(seed, Content.Base, depth);

                // A Boss's Arena is built to the view, not to a map.
                foreach (var room in plan.Rooms.Where(r => Content.Base.RoomKinds[r.Kind].Inside is not null))
                {
                    var kind = Content.Base.RoomKinds[room.Kind];
                    var bay = new Box(plan.Area.Left + (room.Column * FloorPlan.BayWidth), room.Row * FloorPlan.BayHeight, plan.Area.Left + ((room.Column + 1) * FloorPlan.BayWidth) - 1, ((room.Row + 1) * FloorPlan.BayHeight) - 1);
                    var (cx, cy) = bay.Center;

                    Assert.Equal(kind.Inside, ((int, int)?)(room.Inside.Width, room.Inside.Height));
                    Assert.True(bay.Inset(BayPad).Contains(room.Bounds.Left, room.Bounds.Top) && bay.Inset(BayPad).Contains(room.Bounds.Right, room.Bounds.Bottom), $"Room {room.Index} ({kind.Id.Key}) of seed {seed} Floor {depth} crowds its bay.");
                    Assert.True(room.Inside.Contains(cx - Reach, cy - Reach) && room.Inside.Contains(cx + Reach, cy + Reach), $"Room {room.Index} ({kind.Id.Key}) of seed {seed} Floor {depth} does not reach past its bay's middle.");
                    Assert.True(Math.Abs(room.Bounds.Center.X - cx) <= 1 && Math.Abs(room.Bounds.Center.Y - cy) <= 1);
                }
            }
        }
    }

    [Fact]
    public void The_quiet_maps_hold_no_hazard_and_every_floor_starts_and_ends_in_one()
    {
        var quiet = RoomMaps.All().Where(m => m.Quiet).ToList();

        Assert.Equal(["colonnade", "chasm", "ossuary", "cloister", "buried-temple", "cinder-vault", "sinkholes", "cooled-flows", "basalt-steps", "ember-crypt", "crystal-grotto", "icefall", "crevasse", "frost-shrine", "glacier-crypt", "mirror-hall", "meltwater-falls", "dune-sea", "obelisk-court", "burial-pits", "oasis", "collapsed-gallery", "processional", "quench-pits", "anvil-hall", "conductor-hall", "cooling-channels", "scrap-heaps", "cistern-vault", "overgrown-nave", "root-maze", "fungus-terraces", "drowned-greenhouse", "hollow-trunk", "mire-pools", "sinkroot-chasm"], quiet.Select(m => m.Name));
        Assert.All(quiet, m => Assert.DoesNotContain(m.Vents, v => v.Material is MaterialId.Fire or MaterialId.Spark or MaterialId.Gas));
        Assert.All(quiet, m => Assert.DoesNotContain('O', m.Map));
        for (var seed = 1UL; seed <= 24; seed++)
        {
            var one = FloorPlan.Generate(seed, Content.Base, depth: 1);
            var two = FloorPlan.Generate(seed, NoBoss.On(2), depth: 2);
            var three = FloorPlan.Generate(seed, NoBoss.On(3), depth: 3);
            var four = FloorPlan.Generate(seed, NoBoss.On(4), depth: 4);
            var five = FloorPlan.Generate(seed, NoBoss.On(5), depth: 5);
            var six = FloorPlan.Generate(seed, NoBoss.On(6), depth: 6);

            Assert.True(Content.Base.RoomKinds[one.Rooms[one.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[two.Rooms[two.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[two.Rooms[two.Exit].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[three.Rooms[three.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[three.Rooms[three.Exit].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[four.Rooms[four.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[four.Rooms[four.Exit].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[five.Rooms[five.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[five.Rooms[five.Exit].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[six.Rooms[six.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[six.Rooms[six.Exit].Kind].Quiet);
        }
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void Its_lanes_to_doors_on_every_side_and_its_middle_are_dry_open_ground_that_no_vent_burns_or_fills_with_gas(string name)
    {
        var room = Build(Map(name), doors: true);
        var clear = Clear(room.Shape);
        foreach (var box in clear)
        {
            for (var y = box.Top; y <= box.Bottom; y++)
            {
                for (var x = box.Left; x <= box.Right; x++)
                {
                    var cell = room.CellAt(x, y, default);
                    Assert.True(cell.IsBare && !FootingCatalog.Of(cell).Impassable && cell.Height == FloorPlan.FloorHeight && MaterialCatalog.Get(cell.Material).Phase == MaterialPhase.Solid, $"{name} lays {cell} at ({x}, {y}) in a lane or the middle.");
                }
            }
        }

        foreach (var vent in room.Vents)
        {
            var phase = MaterialCatalog.Get(vent.Material).Phase;
            var reach = phase == MaterialPhase.Energy ? vent.Radius : 0;
            if (phase != MaterialPhase.Liquid)
            {
                Assert.DoesNotContain(clear, c => c.Inset(-reach).Contains(vent.X, vent.Y));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void Its_vents_never_put_liquid_where_the_map_laid_none(string name)
    {
        var room = Build(Map(name), doors: true);
        using var layer = Layer(room, workers: 1);
        var liquids = room.Vents.Select(v => v.Material).Where(m => MaterialCatalog.Get(m).Phase == MaterialPhase.Liquid).Distinct().ToList();
        foreach (var (x, y, cell) in Inside(layer, room).Where(c => liquids.Contains(c.Cell.Material)))
        {
            layer.Place(x, y, MaterialId.None);
        }

        var last = room.Vents.Count == 0 ? 0 : room.Vents.Max(v => v.Phase + v.Period);
        for (var tick = 0; tick <= last; tick++)
        {
            room.RunVents(layer, tick);
        }

        foreach (var (x, y, cell) in Inside(layer, room).Where(c => liquids.Contains(c.Cell.Material)))
        {
            Assert.True(room.CellAt(x, y, default).Material == cell.Material, $"A Vent of {name} put {cell.Material} at ({x}, {y}), where the map laid none.");
        }

        if (liquids.Count > 0)
        {
            Assert.Contains(Inside(layer, room), c => liquids.Contains(c.Cell.Material));
        }
    }

    [Fact]
    public void A_vent_runs_for_its_burst_once_a_period_from_its_phase()
    {
        var vent = new Vent(0, 0, MaterialId.Gas, Period: 10, Phase: 4, Burst: 3);

        Assert.Equal([4, 5, 6, 14, 15, 16], Enumerable.Range(0, 20).Where(t => vent.RunsOn(t)));
    }

    [Fact]
    public void A_liquid_vent_refills_what_the_room_laid_and_nothing_else()
    {
        var room = Tiny('O', new VentPlan('1', MaterialId.Oil, Period: 100, Phase: 10, Burst: 4, Radius: 40));
        using var layer = Layer(room, workers: 1);
        var laid = Cells(layer, room, MaterialId.Oil);
        Assert.NotEmpty(laid);
        foreach (var (x, y) in laid)
        {
            layer.Place(x, y, MaterialId.None);
        }

        RunVents(room, layer, 0, 10);
        Assert.Empty(Cells(layer, room, MaterialId.Oil));

        RunVents(room, layer, 10, 14);
        Assert.Equal(laid, Cells(layer, room, MaterialId.Oil));
    }

    [Fact]
    public void A_gas_vent_fills_open_ground_but_never_walls_or_pools()
    {
        var room = Tiny('-', new VentPlan('1', MaterialId.Gas, Period: 100, Phase: 0, Burst: 4, Radius: 40));
        using var layer = Layer(room, workers: 1);
        var water = Cells(layer, room, MaterialId.Water);
        var walls = Cells(layer, room, MaterialId.Masonry);

        RunVents(room, layer, 0, 4);

        Assert.NotEmpty(Cells(layer, room, MaterialId.Gas));
        Assert.Equal(water, Cells(layer, room, MaterialId.Water));
        Assert.Equal(walls, Cells(layer, room, MaterialId.Masonry));
    }

    [Fact]
    public void A_fire_vent_sets_fire_on_its_phase_only()
    {
        var room = Tiny('.', new VentPlan('1', MaterialId.Fire, Period: 100, Phase: 5, Burst: 1, Radius: 2));
        using var layer = Layer(room, workers: 1);
        var vent = room.Vents.Single();

        RunVents(room, layer, 0, 5);
        Assert.Empty(Cells(layer, room, MaterialId.Fire));

        RunVents(room, layer, 5, 6);
        Assert.Contains((vent.X, vent.Y), Cells(layer, room, MaterialId.Fire));
        Assert.Equal(13, Cells(layer, room, MaterialId.Fire).Count);
    }

    [Fact]
    public void A_vent_outside_the_active_chunks_does_nothing()
    {
        var room = Tiny('.', new VentPlan('1', MaterialId.Fire, Period: 100, Phase: 0, Burst: 1, Radius: 2));
        using var layer = Layer(room, workers: 1);
        layer.SetFocus(100_000, 100_000);

        room.RunVents(layer, 0);
        layer.SetFocus(room.Shape.Inside.Center.X, room.Shape.Inside.Center.Y);

        Assert.Empty(Cells(layer, room, MaterialId.Fire));
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void A_room_comes_out_the_same_on_any_worker_count_with_its_vents_running(string name)
    {
        var map = Map(name);
        using var one = Layer(Build(map, doors: true), workers: 1);
        using var four = Layer(Build(map, doors: true), workers: 4);
        var room = Build(map, doors: true);

        // Each Vent's first burst and a little after, so every Vent fires without running the longest periods out.
        var ticks = room.Vents.SelectMany(v => Enumerable.Range(v.Phase, v.Burst + 20)).Append(0).Distinct().Order().ToList();
        foreach (var tick in ticks)
        {
            room.RunVents(one, tick);
            room.RunVents(four, tick);
            one.Step();
            four.Step();
        }

        Assert.Equal(one.Hash(), four.Hash());
    }

    [Fact]
    public void The_floor_runs_the_vents_of_rooms_in_the_active_chunks()
    {
        for (var seed = 1UL; seed <= 40; seed++)
        {
            using var host = new SimulationHost(new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck));
            var scene = (FloorScene)host.Scene;
            var burning = new FloorChunks(seed, Content.Base).Structures(1).OfType<RoomScript>()
                .SelectMany(r => r.Vents)
                .FirstOrDefault(v => v.Material is MaterialId.Spark or MaterialId.Fire && v.Phase is > 2 and < 400 && scene.Layer.TryGetCell(v.X, v.Y, out _));
            if (burning.Period == 0)
            {
                continue;
            }

            // The scene's ticks count from 1, so a Vent due on its phase runs on that step.
            bool Burning() => Enumerable.Range(-burning.Radius - 1, (2 * burning.Radius) + 3).Any(dy => Enumerable.Range(-burning.Radius - 1, (2 * burning.Radius) + 3).Any(dx => scene.Layer.At(burning.X + dx, burning.Y + dy).Material == burning.Material));
            while (host.Tick < burning.Phase - 1)
            {
                host.Step(TickInput.Idle);
            }

            Assert.False(Burning());
            host.Step(TickInput.Idle);
            Assert.True(Burning());
            return;
        }

        Assert.Fail("No floor of seeds 1 to 40 has a burning Vent in the chunks round its start.");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_floor_can_be_walked_from_the_middle_of_its_start_room_to_its_exit_stairs(ulong seed)
    {
        var chunks = new FloorChunks(seed, Content.Base);
        foreach (var depth in (int[])[1, 2])
        {
            var plan = chunks.Plan(depth);
            var area = plan.Area;
            var (w, h) = (area.Width, area.Height);

            // Blocked Cells summed over every rectangle from the top-left corner, so a body's box is checked at once.
            var sums = new int[(w + 1) * (h + 1)];
            var cells = new Cell[ChunkCoord.CellCount];
            for (var cy = area.Top; cy <= area.Bottom; cy += ChunkCoord.Size)
            {
                for (var cx = area.Left; cx <= area.Right; cx += ChunkCoord.Size)
                {
                    chunks.Generate(plan.Seed, ChunkCoord.Of(cx, cy), cells);
                    for (var y = cy; y < cy + ChunkCoord.Size; y++)
                    {
                        for (var x = cx; x < cx + ChunkCoord.Size; x++)
                        {
                            sums[((y - area.Top + 1) * (w + 1)) + x - area.Left + 1] = FootingCatalog.Of(cells[ChunkCoord.IndexOf(x, y)]).Impassable ? 1 : 0;
                        }
                    }
                }
            }

            for (var y = 1; y <= h; y++)
            {
                for (var x = 1; x <= w; x++)
                {
                    sums[(y * (w + 1)) + x] += sums[((y - 1) * (w + 1)) + x] + sums[(y * (w + 1)) + x - 1] - sums[((y - 1) * (w + 1)) + x - 1];
                }
            }

            var r = WizardSystem.Radius;
            bool Fits(int x, int y) => x - r >= 0 && y - r >= 0 && x + r < w && y + r < h
                && sums[((y + r + 1) * (w + 1)) + x + r + 1] - sums[((y - r) * (w + 1)) + x + r + 1] - sums[((y + r + 1) * (w + 1)) + x - r] + sums[((y - r) * (w + 1)) + x - r] == 0;

            var start = plan.ShapeOf(plan.Start).Center;
            var goal = plan.ShapeOf(plan.Exit).Landing.Center;
            var from = (start.X - area.Left, start.Y - area.Top);
            Assert.True(Fits(from.Item1, from.Item2), $"Seed {seed} Floor {depth}: the middle of the start Room is blocked.");
            var seen = new bool[w * h];
            var queue = new Queue<(int X, int Y)>([from]);
            seen[(from.Item2 * w) + from.Item1] = true;
            while (queue.TryDequeue(out var at))
            {
                foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var (x, y) = (at.X + dx, at.Y + dy);
                    if (Fits(x, y) && !seen[(y * w) + x])
                    {
                        seen[(y * w) + x] = true;
                        queue.Enqueue((x, y));
                    }
                }
            }

            Assert.True(seen[((goal.Y - area.Top) * w) + goal.X - area.Left], $"Seed {seed} Floor {depth}: no way from the start Room to the exit stairs.");
        }
    }

    private static RoomMap Map(string name) => RoomMaps.All().Single(m => m.Name == name);

    /// <summary>A Room of <paramref name="map"/> on its own at the origin, with a Door in the middle of every side when <paramref name="doors"/>.</summary>
    private static MappedRoomScript Build(RoomMap map, bool doors = false)
    {
        var (width, height) = map.Size;
        var inside = new Box(0, 0, width - 1, height - 1);
        var bounds = new Box(-FloorPlan.Wall, -FloorPlan.NorthWall, width - 1 + FloorPlan.Wall, height - 1 + FloorPlan.Wall);
        var (cx, cy) = inside.Center;
        var half = FloorPlan.DoorHalf;
        List<DoorPlan> plans = doors
            ?
            [
                new(0, 0, Side.North, new Box(cx - half, bounds.Top, cx + half - 1, -1)),
                new(0, 1, Side.East, new Box(width, cy - half, bounds.Right, cy + half - 1)),
                new(0, 2, Side.South, new Box(cx - half, height, cx + half - 1, bounds.Bottom)),
                new(0, 3, Side.West, new Box(bounds.Left, cy - half, -1, cy + half - 1)),
            ]
            : [];
        return new MappedRoomScript(new RoomShape(0, bounds, inside, plans, 7, false), map);
    }

    /// <summary>A small Room of flagstone round a pool of <paramref name="pool"/> glyphs with the Vent marked 1 in it, off the middle.</summary>
    private static MappedRoomScript Tiny(char pool, VentPlan vent) => Build(new RoomMap(
        "tiny",
        $"""
        ....................
        .{pool}{pool}{pool}{pool}...............
        .{pool}{pool}1{pool}...............
        .{pool}{pool}{pool}{pool}...............
        ....................
        ....................
        ....................
        ....................
        ....................
        ....................
        ....................
        ....................
        """,
        MaterialId.Flagstone)
    { Vents = [vent] });

    private static void RunVents(RoomScript room, MaterialLayer layer, long from, long to)
    {
        for (var tick = from; tick < to; tick++)
        {
            room.RunVents(layer, tick);
        }
    }

    private static MaterialLayer Layer(RoomScript room, int workers)
    {
        var box = room.Shape.Bounds;
        var layer = new MaterialLayer(1, new MaterialLayerOptions { ActiveWidth = box.Width + 128, ActiveHeight = box.Height + 128, Workers = workers }, new StructureLayout(new RockChunks(), [room]));
        layer.SetFocus(box.Center.X, box.Center.Y);
        return layer;
    }

    private static List<(int X, int Y, Cell Cell)> Inside(MaterialLayer layer, RoomScript room)
    {
        var box = room.Shape.Inside;
        var cells = new List<(int, int, Cell)>();
        for (var y = box.Top; y <= box.Bottom; y++)
        {
            for (var x = box.Left; x <= box.Right; x++)
            {
                if (layer.TryGetCell(x, y, out var cell))
                {
                    cells.Add((x, y, cell));
                }
            }
        }

        return cells;
    }

    private static List<(int, int)> Cells(MaterialLayer layer, RoomScript room, MaterialId material) =>
        [.. Inside(layer, room).Where(c => c.Cell.Material == material).Select(c => (c.X, c.Y))];

    // The lanes from the middle to each Door and the middle itself.
    private static List<Box> Clear(RoomShape shape)
    {
        var (cx, cy) = shape.Center;
        var clear = new List<Box> { Box.Around(cx, cy, cx, cy, RoomShape.MiddleHalf) };
        foreach (var door in shape.Doors)
        {
            var (middle, turn, mouth) = shape.Way(door);
            clear.Add(Box.Around(middle.X, middle.Y, turn.X, turn.Y, RoomShape.LaneHalf));
            clear.Add(Box.Around(turn.X, turn.Y, mouth.X, mouth.Y, RoomShape.LaneHalf));
        }

        return [.. clear.Select(c => new Box(Math.Max(c.Left, shape.Inside.Left), Math.Max(c.Top, shape.Inside.Top), Math.Min(c.Right, shape.Inside.Right), Math.Min(c.Bottom, shape.Inside.Bottom)))];
    }
}
