using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Rendering;

public class CellRendererTests
{
    [Fact]
    public void Higher_ground_draws_lighter_than_lower_ground()
    {
        // Two flat plateaus of stone on the same terrace step, left low and right high, no edges between them.
        using var layer = Layers.Create((x, _) => Cell.Bare(MaterialId.Stone, (byte)(x < 0 ? 64 : 76)));

        var frame = Draw(layer, new Camera(-32, -16), 64, 32);

        Assert.True(Brightness(frame, 0, 0, 24, 32) < Brightness(frame, 40, 0, 24, 32));
    }

    // Plain ground for the cliff tests: raised stone shades in large clusters that would swamp them.
    [Fact]
    public void Ground_below_a_steep_fall_draws_a_dark_cliff_face()
    {
        // North half high, south half low: the first rows south of the edge are the cliff face.
        var high = 160;
        var low = 64;
        using var layer = Layers.Create((_, y) => Cell.Bare(MaterialId.Sand, (byte)(y < 0 ? high : low)));

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        Assert.True(Brightness(frame, 0, 16, 32, 3) < Brightness(frame, 0, 24, 32, 6) - 20);
    }

    [Fact]
    public void A_cliff_face_under_grass_is_earth_darkening_row_by_row()
    {
        using var layer = Layers.Create((_, y) => Cell.Bare(MaterialId.Grass, (byte)(y < 0 ? 100 : 60)));

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        var rows = Enumerable.Range(16, CellRenderer.FaceRows).Select(r => Brightness(frame, 0, r, 32, 1)).ToList();
        Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.True(pair.First > pair.Second, $"Face rows should darken downward: {string.Join(", ", rows)}"));
        var face = Pixels(frame, 0, 16, 32, CellRenderer.FaceRows);
        Assert.True(face.Average(p => p.R) > face.Average(p => p.G), "The face shows the earth under the grass, not grass.");
    }

    [Fact]
    public void Gentle_slopes_draw_no_cliff_lines()
    {
        // Height falls a little every row, passing several multiples of the cliff drop, all below high ground.
        using var layer = Layers.Create((_, y) => Cell.Bare(MaterialId.Sand, (byte)(80 - y)));

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        var rows = Enumerable.Range(0, 32).Select(r => Brightness(frame, 0, r, 32, 1)).ToList();
        Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.True(Math.Abs(pair.First - pair.Second) < 40, $"No row should jump like a cliff: {string.Join(", ", rows)}"));
    }

    [Fact]
    public void The_edge_of_impassable_high_ground_draws_a_cliff_even_where_it_rises_gently()
    {
        var high = FootingCatalog.HighGround;
        using var layer = Layers.Create((_, y) => Cell.Bare(MaterialId.Sand, (byte)(y < 0 ? high : high - 2)));

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        Assert.True(Brightness(frame, 0, 16, 32, 3) < Brightness(frame, 0, 26, 32, 6) - 20);
    }

    [Fact]
    public void A_raised_patch_has_a_lit_rim_along_its_top()
    {
        // A stone patch on flat grass, no Height difference: only the raised look sets it apart.
        using var layer = Layers.Create((x, y) => Cell.Bare(Math.Abs(x) < 8 && Math.Abs(y) < 6 ? MaterialId.Stone : MaterialId.Grass, 50));
        using var stone = Layers.Flat(MaterialId.Stone);
        using var grass = Layers.Flat(MaterialId.Grass);
        var plainStone = Draw(stone, new Camera(-16, -16), 32, 32);
        var plainGrass = Draw(grass, new Camera(-16, -16), 32, 32);

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        // The patch covers rows 11 to 21; its rim is its top row. The shadow it casts is the Light Field's moonlight.
        Assert.True(Brightness(frame, 10, 11, 12, 1) > Brightness(plainStone, 10, 11, 12, 1) + 20);
        Assert.True(Brightness(frame, 10, 24, 12, 1) > Brightness(plainGrass, 10, 24, 12, 1) - 10, "The Cells cast no shadow of their own.");
    }

    [Fact]
    public void A_raised_patch_lights_its_left_rim_and_darkens_its_east_side()
    {
        // The patch covers columns 9 to 23 and rows 11 to 21.
        using var layer = Layers.Create((x, y) => Cell.Bare(Math.Abs(x) < 8 && Math.Abs(y) < 6 ? MaterialId.Stone : MaterialId.Grass, 50));
        using var stone = Layers.Flat(MaterialId.Stone);
        using var grass = Layers.Flat(MaterialId.Grass);
        var plainStone = Draw(stone, new Camera(-16, -16), 32, 32);
        var plainGrass = Draw(grass, new Camera(-16, -16), 32, 32);

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        Assert.True(Brightness(frame, 9, 12, 1, 8) > Brightness(plainStone, 9, 12, 1, 8) + 40, "The west rim faces the light.");
        Assert.True(Brightness(frame, 23, 12, 1, 8) < Brightness(plainStone, 23, 12, 1, 8) - 10, "The east side is turned from it.");
    }

    [Fact]
    public void Walkable_ground_meeting_a_wall_draws_a_dark_outline_round_it_and_below_its_face()
    {
        // A masonry wall one cliff step above a flagstone floor covers columns 11 to 21 and rows 11 to 21; its face runs below it.
        using var layer = Layers.Create((x, y) => Math.Abs(x) < 6 && Math.Abs(y) < 6 ? Cell.Bare(MaterialId.Masonry, 82) : Cell.Bare(MaterialId.Flagstone, 64));
        using var floor = Layers.Create((_, _) => Cell.Bare(MaterialId.Flagstone, 64));
        var plain = Draw(floor, new Camera(-16, -16), 32, 32);

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        var foot = 22 + CellRenderer.FaceRows;
        Assert.True(Brightness(frame, 10, 12, 1, 8) < Brightness(plain, 10, 12, 1, 8) - 40, "West of the wall.");
        Assert.True(Brightness(frame, 22, 12, 1, 8) < Brightness(plain, 22, 12, 1, 8) - 40, "East of the wall.");
        Assert.True(Brightness(frame, 12, 10, 8, 1) < Brightness(plain, 12, 10, 8, 1) - 40, "North of the wall.");
        Assert.True(Brightness(frame, 12, foot, 8, 1) < Brightness(plain, 12, foot, 8, 1) - 40, "Along the foot of its face.");
        Assert.True(Brightness(frame, 12, foot + 2, 8, 1) > Brightness(plain, 12, foot + 2, 8, 1) - 10, "Only the one row.");
    }

    [Fact]
    public void Rubble_lies_low_with_no_rim_or_dark_foot()
    {
        // A rubble patch on flat sand covers columns 9 to 23 and rows 11 to 21: walkable, so nothing marks its edges.
        using var layer = Layers.Create((x, y) => Cell.Bare(Math.Abs(x) < 8 && Math.Abs(y) < 6 ? MaterialId.Rubble : MaterialId.Sand, 50));
        using var rubble = Layers.Flat(MaterialId.Rubble);
        var plain = Draw(rubble, new Camera(-16, -16), 32, 32);

        var frame = Draw(layer, new Camera(-16, -16), 32, 32);

        Assert.True(Math.Abs(Brightness(frame, 10, 11, 12, 1) - Brightness(plain, 10, 11, 12, 1)) < 10, "No lit rim along its top.");
        Assert.True(Math.Abs(Brightness(frame, 9, 12, 1, 8) - Brightness(plain, 9, 12, 1, 8)) < 10, "None along its west edge.");
        Assert.True(Math.Abs(Brightness(frame, 10, 21, 12, 1) - Brightness(plain, 10, 21, 12, 1)) < 10, "No dark foot.");
    }

    [Fact]
    public void Water_meets_the_shore_with_a_solid_foam_row_then_lighter_shallows()
    {
        // Sand to the north, water from row 8 of the frame down.
        using var layer = Layers.Create((_, y) => y >= 0 ? new Cell(MaterialId.Water, MaterialId.Sand, 30, 0) : Cell.Bare(MaterialId.Sand, 40));

        var frame = Draw(layer, new Camera(-16, -8), 32, 40);

        Assert.Single(Pixels(frame, 0, 8, 32, 1).Distinct());
        var deep = Brightness(frame, 0, 16, 32, 24);
        Assert.True(Brightness(frame, 0, 8, 32, 1) > Brightness(frame, 0, 9, 32, 2));
        Assert.True(Brightness(frame, 0, 9, 32, 2) > deep + 20);
    }

    [Fact]
    public void Deep_water_lies_in_calm_clusters_not_an_even_checker()
    {
        using var layer = Layers.Create((_, _) => new Cell(MaterialId.Water, MaterialId.Sand, 30, 0));

        var frame = Draw(layer, new Camera(-32, -32), 64, 64);

        var pairs = 0;
        var changes = 0;
        for (var y = 0; y < 64; y++)
        {
            for (var x = 1; x < 64; x++)
            {
                pairs++;
                changes += frame[x, y] != frame[x - 1, y] ? 1 : 0;
            }
        }

        Assert.True(changes < pairs / 5, $"{changes} of {pairs} neighboring pixels differ.");
    }

    [Fact]
    public void Ripples_are_short_horizontal_dashes_never_lone_pixels()
    {
        using var layer = Layers.Create((_, _) => new Cell(MaterialId.Water, MaterialId.Sand, 30, 0));
        var shades = MaterialCatalog.Get(MaterialId.Water).Shades;
        var ripple = shades[shades.Count - 2];
        var seen = 0;
        for (var sample = 0; sample < 6; sample++)
        {
            var frame = Draw(layer, new Camera(-32, -32), 64, 64);
            for (var y = 1; y < 63; y++)
            {
                for (var x = 1; x < 63; x++)
                {
                    if (frame[x, y] != ripple)
                    {
                        continue;
                    }

                    seen++;
                    Assert.True(frame[x - 1, y] == ripple || frame[x + 1, y] == ripple, $"A lone ripple pixel at ({x}, {y}).");
                    Assert.True(frame[x, y - 1] != ripple && frame[x, y + 1] != ripple, $"A ripple runs down at ({x}, {y}).");
                }
            }

            layer.Run(50);
        }

        Assert.True(seen > 0, "Some ripples should show.");
    }

    [Fact]
    public void Same_material_varies_from_cell_to_cell_but_only_by_its_palette()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        var frame = Draw(layer, new Camera(-32, -32), 64, 64);

        var colors = frame.Pixels.ToArray().Distinct().ToList();
        Assert.True(colors.Count > 2, "Grass should show per-Cell variation.");
        var ramp = MaterialCatalog.Get(MaterialId.Grass).Shades;
        Assert.All(colors, c => Assert.Contains(c, Enumerable.Range(0, ramp.Count).Select(i => ramp[i])));
    }

    [Fact]
    public void Cells_outside_the_active_chunks_draw_as_outside()
    {
        using var layer = Layers.Flat(MaterialId.Stone);

        var frame = Draw(layer, new Camera(60, 0), 16, 4);

        Assert.NotEqual(CellRenderer.Outside, frame[0, 0]);
        Assert.Equal(CellRenderer.Outside, frame[15, 0]);
    }

    [Fact]
    public void Water_animates_while_stone_stays_still()
    {
        using var layer = Layers.Create((x, _) => x < 0 ? new Cell(MaterialId.Water, MaterialId.Sand, 30, 0) : Cell.Bare(MaterialId.Stone, 30));
        var camera = new Camera(-32, -16);

        var before = Draw(layer, camera, 64, 32);
        layer.Run(40);
        var after = Draw(layer, camera, 64, 32);

        Assert.NotEqual(Pixels(before, 2, 2, 20, 28), Pixels(after, 2, 2, 20, 28));
        Assert.Equal(Pixels(before, 40, 2, 20, 28), Pixels(after, 40, 2, 20, 28));
    }

    [Fact]
    public void Glowing_cells_queue_lights_and_plain_ones_do_not()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        var lights = new LightList();
        new CellRenderer().Draw(layer, new Framebuffer(32, 32), new Camera(-16, -16), lights);
        Assert.Equal(0, lights.Count);

        layer.Place(0, 0, MaterialId.Fire);
        new CellRenderer().Draw(layer, new Framebuffer(32, 32), new Camera(-16, -16), lights);
        Assert.Equal(1, lights.Count);
    }

    [Fact]
    public void A_frame_reusing_the_cells_shaded_for_the_last_draws_what_a_fresh_shade_draws()
    {
        // Frames between two ticks move the view a little over the same Cells; fire makes lights to compare too.
        using var layer = Layers.Create((x, y) => Cell.Bare(((x * 7) + (y * 3)) % 11 == 0 ? MaterialId.Water : MaterialId.Grass, (byte)(60 + ((x + y) & 15))));
        layer.Place(3, 2, MaterialId.Fire);
        layer.Place(-9, 5, MaterialId.Fire);
        var kept = new CellRenderer();
        kept.Draw(layer, new Framebuffer(48, 32), new Camera(-24, -16), new LightList());

        foreach (var camera in new[] { new Camera(-23, -18), new Camera(-26, -14), new Camera(-24, -16) })
        {
            var (reused, reusedLights) = (new Framebuffer(48, 32), new LightList());
            var (fresh, freshLights) = (new Framebuffer(48, 32), new LightList());
            kept.Draw(layer, reused, camera, reusedLights);
            new CellRenderer().Draw(layer, fresh, camera, freshLights);

            Assert.True(reused.PixelsEqual(fresh), $"At {camera} the kept Cells draw as a fresh shade.");
            Assert.Equal(freshLights.Count, reusedLights.Count);
        }
    }

    [Fact]
    public void A_change_to_the_layer_shades_the_cells_again()
    {
        using var layer = Layers.Flat(MaterialId.Grass);
        var renderer = new CellRenderer();
        var before = new Framebuffer(32, 32);
        renderer.Draw(layer, before, new Camera(-16, -16), new LightList());

        layer.Place(0, 0, MaterialId.Water);
        var after = new Framebuffer(32, 32);
        renderer.Draw(layer, after, new Camera(-16, -16), new LightList());
        var fresh = new Framebuffer(32, 32);
        new CellRenderer().Draw(layer, fresh, new Camera(-16, -16), new LightList());

        Assert.False(after.PixelsEqual(before));
        Assert.True(after.PixelsEqual(fresh));
    }

    [Fact]
    public void A_renderer_kept_from_tick_to_tick_draws_what_a_fresh_one_draws_as_the_cells_change_and_the_view_moves()
    {
        using var layer = Layers.Create(Mixed);
        var scatter = Rng.Stream(1, "test.scatter");
        MaterialId[] dropped = [MaterialId.Water, MaterialId.Fire, MaterialId.Sand, MaterialId.Oil, MaterialId.Stone, MaterialId.Steam, MaterialId.Ash, MaterialId.Ice];
        var kept = new CellRenderer();
        for (var tick = 0; tick < 150; tick++)
        {
            layer.Place(scatter.NextInt(-48, 48), scatter.NextInt(-48, 48), dropped[scatter.NextInt(dropped.Length)]);

            // Raises or sinks a little block, so cliff faces and slopes change with the Cells.
            var (x, y) = (scatter.NextInt(-48, 48), scatter.NextInt(-48, 48));
            layer.Fill(x, y, x + scatter.NextInt(3), y + scatter.NextInt(3), Cell.Bare(scatter.NextBool() ? MaterialId.Grass : MaterialId.Stone, (byte)scatter.NextInt(20, 140)));
            layer.Step();

            // Walks a Cell a tick, holds, and now and then jumps farther than the kept Cells reach.
            var sway = tick % 40;
            var camera = new Camera(-40 + (sway < 20 ? sway : 20 - (sway - 20)) + (tick % 50 == 49 ? 17 : 0), -30 + (tick / 12));
            var (reused, reusedLights) = (new Framebuffer(64, 48), new LightList());
            var (fresh, freshLights) = (new Framebuffer(64, 48), new LightList());
            kept.Draw(layer, reused, camera, reusedLights);
            new CellRenderer().Draw(layer, fresh, camera, freshLights);

            Assert.True(reused.PixelsEqual(fresh), $"Tick {tick} at {camera}: the kept renderer draws as a fresh one.");
            Assert.Equal(freshLights.Count, reusedLights.Count);
        }
    }

    // Laid walls over a cliff, flagstone, sloping grass and moss, a pool, raised stone and ash.
    private static Cell Mixed(int x, int y) =>
        y < -24 ? Cell.Bare(MaterialId.Masonry, 120)
        : x < -24 ? Cell.Bare(MaterialId.Flagstone, 40)
        : x < 0 ? Cell.Bare((x + y) % 5 == 0 ? MaterialId.Moss : MaterialId.Grass, (byte)(40 + (((x * x) + y) & 31)))
        : x < 16 && y > 8 ? new Cell(MaterialId.Water, MaterialId.Sand, 30, 0)
        : x > 36 ? Cell.Bare(MaterialId.Stone, 90)
        : Cell.Bare(y % 12 < 4 ? MaterialId.Ash : MaterialId.Glass, 40);

    [Fact]
    public void World_render_draws_queued_sprites_once_then_clears_the_queues()
    {
        var renderer = new WorldRenderer(PlaceholderAtlas.Create());
        var empty = Framebuffer.CreateWorld();
        renderer.Render(empty, default);

        renderer.Sprites.Add(0, 240, 135);
        renderer.Lights.Add(240, 135, 10, Rgba32.White);
        var withSprite = Framebuffer.CreateWorld();
        renderer.Render(withSprite, default);
        var again = Framebuffer.CreateWorld();
        renderer.Render(again, default);

        Assert.False(withSprite.PixelsEqual(empty));
        Assert.True(again.PixelsEqual(empty));
    }

    private static Framebuffer Draw(MaterialLayer layer, Camera camera, int width, int height)
    {
        var frame = new Framebuffer(width, height);
        new CellRenderer().Draw(layer, frame, camera, new LightList());
        return frame;
    }

    private static double Brightness(Framebuffer frame, int x, int y, int width, int height) =>
        Pixels(frame, x, y, width, height).Average(p => p.R + p.G + p.B);

    private static Rgba32[] Pixels(Framebuffer frame, int x, int y, int width, int height) =>
        [.. Enumerable.Range(y, height).SelectMany(row => Enumerable.Range(x, width).Select(column => frame[column, row]))];
}
