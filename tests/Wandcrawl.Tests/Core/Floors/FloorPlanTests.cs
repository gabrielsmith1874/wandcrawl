using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Floors;

public class FloorPlanTests
{
    public static TheoryData<ulong> Seeds => [1, 2, 3, 17, 99];

    public static TheoryData<ulong, int, string> Arenas => [.. ((ulong[])[1, 2, 3, 17, 99]).SelectMany(s => (IEnumerable<(ulong, int, string)>)[(s, 1, RoomKind.BroodNest), (s, 2, RoomKind.Crucible), (s, 3, RoomKind.RimeSanctum), (s, 4, RoomKind.PharaohsVault)])];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_floor_has_about_a_dozen_rooms_one_start_and_a_different_exit_all_reachable_through_doors(ulong seed)
    {
        var plan = FloorPlan.Generate(seed, Content.Base, depth: 1);

        Assert.Equal(FloorPlan.RoomCount, plan.Rooms.Count);
        Assert.NotEqual(plan.Start, plan.Exit);
        var reached = new HashSet<int> { plan.Start };
        var queue = new Queue<int>([plan.Start]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var door in plan.Rooms[at].Doors)
            {
                if (reached.Add(plan.Beyond(door)))
                {
                    queue.Enqueue(plan.Beyond(door));
                }
            }
        }

        Assert.Equal(plan.Rooms.Count, reached.Count);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Rooms_lie_apart_inside_the_floor_and_every_passage_runs_straight_between_its_two_doors(ulong seed)
    {
        var plan = FloorPlan.Generate(seed, Content.Base, depth: 1);

        foreach (var a in plan.Rooms)
        {
            Assert.True(plan.Area.Contains(a.Bounds.Left, a.Bounds.Top) && plan.Area.Contains(a.Bounds.Right, a.Bounds.Bottom));
            Assert.All(plan.Rooms.Where(b => b != a), b => Assert.False(a.Bounds.Left <= b.Bounds.Right && a.Bounds.Right >= b.Bounds.Left && a.Bounds.Top <= b.Bounds.Bottom && a.Bounds.Bottom >= b.Bounds.Top));
        }

        foreach (var passage in plan.Passages)
        {
            var (from, to) = (plan.Doors[passage.FromDoor].Opening, plan.Doors[passage.ToDoor].Opening);
            Assert.Equal(passage.Across ? (from.Top, from.Bottom) : (from.Left, from.Right), passage.Across ? (to.Top, to.Bottom) : (to.Left, to.Right));
            Assert.Equal(passage.Across ? from.Right + 1 : from.Bottom + 1, passage.Across ? passage.Floor.Left : passage.Floor.Top);
            Assert.Equal(passage.Across ? to.Left - 1 : to.Top - 1, passage.Across ? passage.Floor.Right : passage.Floor.Bottom);
            Assert.Equal(FloorPlan.DoorWidth, passage.Across ? from.Height : from.Width);
        }
    }

    [Fact]
    public void Some_floors_have_loops_through_extra_passages()
    {
        var plans = Enumerable.Range(1, 20).Select(s => FloorPlan.Generate((ulong)s, Content.Base, depth: 1)).ToList();

        Assert.Contains(plans, p => p.Passages.Count > p.Rooms.Count - 1);
        Assert.All(plans, p => Assert.Equal(2 * p.Passages.Count, p.Doors.Count));
    }

    [Fact]
    public void A_floor_is_a_pure_function_of_its_seed()
    {
        var a = FloorPlan.Generate(5, Content.Base, depth: 1);
        var b = FloorPlan.Generate(5, Content.Base, depth: 1);
        var c = FloorPlan.Generate(6, Content.Base, depth: 1);

        Assert.Equal(a.Rooms.Select(r => (r.Bounds, r.Kind)), b.Rooms.Select(r => (r.Bounds, r.Kind)));
        Assert.Equal(a.Doors, b.Doors);
        Assert.NotEqual(a.Rooms.Select(r => r.Bounds), c.Rooms.Select(r => r.Bounds));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_start_and_exit_rooms_of_a_floor_without_a_boss_are_of_quiet_kinds(ulong seed)
    {
        foreach (var depth in (ReadOnlySpan<int>)[2, 3])
        {
            var plan = FloorPlan.Generate(seed, NoBoss.On(depth), depth);

            Assert.True(Content.Base.RoomKinds[plan.Rooms[plan.Start].Kind].Quiet);
            Assert.True(Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Quiet);
        }
    }

    [Theory]
    [MemberData(nameof(Arenas))]
    public void The_exit_of_a_floor_whose_boss_names_an_arena_is_that_arena_filling_the_view_and_the_other_rooms_are_as_without_it(ulong seed, int depth, string kind)
    {
        var arena = Content.Base.RoomKinds.HandleOf(NamespacedId.Of(kind));
        var plan = FloorPlan.Generate(seed, Content.Base, depth);
        var plain = FloorPlan.Generate(seed, new ContentBuilder().Add("no-arena", new NoArena(depth)).Build(), depth);
        var exit = plan.Rooms[plan.Exit];

        Assert.Equal(arena, exit.Kind);
        Assert.True(exit.Bounds.Width <= Framebuffer.WorldWidth && exit.Bounds.Height <= Framebuffer.WorldHeight);
        Assert.True(exit.Bounds.Width >= Framebuffer.WorldWidth * 9 / 10 && exit.Bounds.Height >= Framebuffer.WorldHeight - 2);
        Assert.Equal(plain.Exit, plan.Exit);
        Assert.Equal(plain.Rooms.Where(r => r.Index != plain.Exit).Select(r => (r.Bounds, r.Kind)), plan.Rooms.Where(r => r.Index != plan.Exit).Select(r => (r.Bounds, r.Kind)));
        Assert.DoesNotContain(arena, plain.Rooms.Select(r => r.Kind));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_brood_nest_has_pillars_to_hide_behind_and_pools_of_oil_to_light(ulong seed)
    {
        var nest = new FloorChunks(seed, Content.Base).Structures(1).OfType<BroodNestScript>().Single();
        var inside = nest.Shape.Inside;
        var cells = Enumerable.Range(inside.Top, inside.Height).SelectMany(y => Enumerable.Range(inside.Left, inside.Width).Select(x => nest.CellAt(x, y, default))).ToList();

        Assert.True(cells.Count(c => c.Material == MaterialId.Oil) >= 1000, "The nest has too little oil.");
        Assert.True(cells.Count(c => FootingCatalog.Of(c).Impassable) >= 400, "The nest has too few pillars.");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_crucible_has_pillars_to_bait_charges_into_and_troughs_of_water_to_put_out_fire(ulong seed)
    {
        var crucible = new FloorChunks(seed, Content.Base).Structures(2).OfType<CrucibleScript>().Single();
        var inside = crucible.Shape.Inside;
        var cells = Enumerable.Range(inside.Top, inside.Height).SelectMany(y => Enumerable.Range(inside.Left, inside.Width).Select(x => crucible.CellAt(x, y, default))).ToList();

        Assert.True(cells.Count(c => c.Material == MaterialId.Water) >= 1500, "The crucible has too little water.");
        Assert.True(cells.Count(c => FootingCatalog.Of(c).Impassable) >= 1200, "The crucible has too few pillars.");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_rime_sanctum_has_pillars_to_shelter_behind_and_pools_of_water_to_boil_into_steam(ulong seed)
    {
        var sanctum = new FloorChunks(seed, Content.Base).Structures(3).OfType<RimeSanctumScript>().Single();
        var inside = sanctum.Shape.Inside;
        var cells = Enumerable.Range(inside.Top, inside.Height).SelectMany(y => Enumerable.Range(inside.Left, inside.Width).Select(x => sanctum.CellAt(x, y, default))).ToList();

        Assert.True(cells.Count(c => c.Material == MaterialId.Water) >= 3000, "The sanctum has too little water.");
        Assert.True(cells.Count(c => FootingCatalog.Of(c).Impassable) >= 1000, "The sanctum has too few pillars.");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_pharaohs_vault_is_sand_to_swim_through_with_obelisks_a_ring_of_glass_pools_of_oil_and_spark_coils(ulong seed)
    {
        var vault = new FloorChunks(seed, Content.Base).Structures(4).OfType<PharaohsVaultScript>().Single();
        var inside = vault.Shape.Inside;
        var cells = Enumerable.Range(inside.Top, inside.Height).SelectMany(y => Enumerable.Range(inside.Left, inside.Width).Select(x => vault.CellAt(x, y, default))).ToList();

        Assert.True(cells.Count(c => c.Material == MaterialId.Sand) * 2 > cells.Count, "The vault is not mostly sand.");
        Assert.True(cells.Count(c => c.Material == MaterialId.Glass) >= 500, "The vault's ring of glass is too small.");
        Assert.True(cells.Count(c => c.Material == MaterialId.Oil) >= 1500, "The vault has too little oil.");
        Assert.True(cells.Count(c => FootingCatalog.Of(c).Impassable) >= 800, "The vault has too few obelisks.");
        Assert.InRange(vault.Vents.Count(v => v.Material == MaterialId.Spark), 1, 2);
    }

    [Fact]
    public void Every_floor_rolls_every_room_kind_of_its_own_and_none_of_another_floors()
    {
        var kinds = Content.Base.RoomKinds;
        Assert.Equal(6, Content.Base.LastFloor);
        foreach (var depth in Content.Base.Floors)
        {
            var seen = Enumerable.Range(1, 16).SelectMany(s => FloorPlan.Generate((ulong)s, Content.Base, depth).Rooms.Select(r => r.Kind)).ToHashSet();
            var own = kinds.Handles.Where(h => kinds[h].Floor == depth && !kinds.IsExcluded(h));

            Assert.True(own.Count() >= 4);
            Assert.Equal(own, seen.Where(k => !kinds.IsExcluded(k)).OrderBy(k => k.Index));
        }
    }

    [Fact]
    public void A_room_kind_a_mod_excludes_never_turns_up()
    {
        var content = new ContentBuilder().Add("no-bogs", new NoBogs()).Build();
        var bog = content.RoomKinds.HandleOf(NamespacedId.Of("gas-bog"));

        Assert.All(Enumerable.Range(1, 12), s => Assert.DoesNotContain(bog, FloorPlan.Generate((ulong)s, content, depth: 1).Rooms.Select(r => r.Kind)));
    }

    [Fact]
    public void No_floor_builds_two_rooms_of_one_kind()
    {
        foreach (var depth in (int[])[1, 2])
        {
            for (var seed = 1UL; seed <= 24; seed++)
            {
                var kinds = FloorPlan.Generate(seed, Content.Base, depth).Rooms.Select(r => r.Kind).ToList();

                Assert.Equal(kinds.Count, kinds.Distinct().Count());
            }
        }
    }

    [Fact]
    public void A_floor_is_refused_with_fewer_room_kinds_than_rooms()
    {
        var content = new ContentBuilder().Add("few-kinds", new FewKinds()).Build();

        Assert.Equal(FloorPlan.RoomCount - 1, content.RoomKinds.Handles.Count(h => !content.RoomKinds.IsExcluded(h) && content.RoomKinds[h].Floor == 1));
        Assert.Throws<InvalidOperationException>(() => FloorPlan.Generate(1, content, depth: 1));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Every_room_is_walled_in_but_for_its_doorways_and_its_middle_and_lanes_to_them_are_dry_open_floor(ulong seed)
    {
        var chunks = new FloorChunks(seed, Content.Base);
        var plan = chunks.Plan(1);
        var cells = new Dictionary<ChunkCoord, Cell[]>();
        Cell At(int x, int y)
        {
            var coord = ChunkCoord.Of(x, y);
            if (!cells.TryGetValue(coord, out var chunk))
            {
                chunk = cells[coord] = new Cell[ChunkCoord.CellCount];
                chunks.Generate(plan.Seed, coord, chunk);
            }

            return chunk[ChunkCoord.IndexOf(x, y)];
        }

        bool Open(int x, int y) => !FootingCatalog.Of(At(x, y)).Impassable;
        bool Clear(int x, int y) => Open(x, y) && MaterialCatalog.Get(At(x, y).Material).Phase != MaterialPhase.Liquid;

        foreach (var room in plan.Rooms)
        {
            var bounds = room.Bounds;
            var doorways = room.Doors.Select(d => plan.Doors[d].Opening).ToList();
            for (var x = bounds.Left; x <= bounds.Right; x++)
            {
                foreach (var y in (int[])[bounds.Top, bounds.Bottom])
                {
                    Assert.Equal(doorways.Exists(o => o.Contains(x, y)), Open(x, y));
                }
            }

            for (var y = bounds.Top; y <= bounds.Bottom; y++)
            {
                foreach (var x in (int[])[bounds.Left, bounds.Right])
                {
                    Assert.Equal(doorways.Exists(o => o.Contains(x, y)), Open(x, y));
                }
            }

            var shape = plan.ShapeOf(room.Index);
            foreach (var door in room.Doors)
            {
                var (middle, turn, mouth) = shape.Way(plan.Doors[door]);
                foreach (var (from, to) in new[] { (middle, turn), (turn, mouth) })
                {
                    for (var i = 0; i <= 64; i++)
                    {
                        var (x, y) = (from.X + ((to.X - from.X) * i / 64), from.Y + ((to.Y - from.Y) * i / 64));
                        Assert.True(Clear(x, y) && Clear(x - WizardSystem.Radius, y - WizardSystem.Radius) && Clear(x + WizardSystem.Radius, y + WizardSystem.Radius), $"Room {room.Index}'s lane to Door {door} is blocked or wet at ({x}, {y}).");
                    }
                }
            }

            for (var y = shape.Center.Y - RoomShape.MiddleHalf; y <= shape.Center.Y + RoomShape.MiddleHalf; y += 4)
            {
                for (var x = shape.Center.X - RoomShape.MiddleHalf; x <= shape.Center.X + RoomShape.MiddleHalf; x += 4)
                {
                    Assert.True(Clear(x, y), $"Room {room.Index}'s middle is blocked or wet at ({x}, {y}).");
                }
            }

            foreach (var prop in chunks.Structures(1).SelectMany(s => s.Props).Where(p => room.Inside.Contains(p.X, p.Y)))
            {
                Assert.True(Open(prop.X, prop.Y), $"A prop stands on a wall at ({prop.X}, {prop.Y}).");
            }
        }

        foreach (var passage in plan.Passages)
        {
            var (x, y) = passage.Floor.Center;
            Assert.True(Open(x, y));
        }
    }

    [Fact]
    public void A_floor_no_room_kind_is_rolled_on_is_skipped_and_left_solid_rock()
    {
        var content = new ContentBuilder().Add("no-floor-2", new NoFloor(2)).Build();
        var chunks = new FloorChunks(1, content);
        var cells = new Cell[ChunkCoord.CellCount];
        chunks.Generate(1, ChunkCoord.Of(FloorChunks.Stride + ChunkCoord.Size, ChunkCoord.Size), cells);

        Assert.DoesNotContain(2, content.Floors);
        Assert.Equal(3, content.NextFloor(1));
        Assert.Equal(2 * FloorChunks.Stride, chunks.Plan(3).Area.Left);
        Assert.All(cells, c => Assert.True(FootingCatalog.Of(c).Impassable));
    }

    // Takes the Arena off the Boss of Floor depth.
    private sealed class NoArena(int depth) : IMod
    {
        public void Register(ModBuilder builder) =>
            builder.Content.Enemies.Replace(builder.Content.Enemies.All.Single(k => k.BossOf == depth) with { Arena = null });
    }

    // Leaves Floor 1 one rolled Room kind fewer than it has Rooms, the quiet ones kept.
    private sealed class FewKinds : IMod
    {
        public void Register(ModBuilder builder)
        {
            var kinds = builder.Content.RoomKinds;
            var loud = kinds.Handles.Where(h => !kinds.IsExcluded(h) && !kinds[h].Quiet && kinds[h].Floor == 1).ToList();
            var rolled = kinds.Handles.Count(h => !kinds.IsExcluded(h) && kinds[h].Floor == 1);
            foreach (var h in loud.Take(rolled - FloorPlan.RoomCount + 1))
            {
                kinds.Exclude(kinds[h].Id);
            }
        }
    }

    // Rolls no Room kind on Floor depth.
    private sealed class NoFloor(int depth) : IMod
    {
        public void Register(ModBuilder builder)
        {
            var kinds = builder.Content.RoomKinds;
            foreach (var h in kinds.Handles.Where(h => kinds[h].Floor == depth).ToList())
            {
                kinds.Exclude(kinds[h].Id);
            }
        }
    }

    private sealed class NoBogs : IMod
    {
        public void Register(ModBuilder builder) => builder.Content.RoomKinds.Exclude(NamespacedId.Of("gas-bog"));
    }
}
