using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Rendering;

public class LightFieldTests
{
    private const int Width = 80;
    private const int Height = 60;
    private static readonly Rgba32 Warm = new(200, 120, 60);
    private static readonly Camera View = new(-40, -30);

    [Fact]
    public void A_wall_between_a_light_and_a_cell_leaves_it_in_shadow()
    {
        using var walled = Grass((x, y) => x == 10 && Math.Abs(y) <= 10);
        using var plain = Grass((_, _) => false);

        var shadowed = Lit(walled, f => f.AddPoint(4, 0, 20, Warm, 256));
        var open = Lit(plain, f => f.AddPoint(4, 0, 20, Warm, 256));

        Assert.Equal(0, shadowed.At(14, 0).R);
        Assert.True(open.At(14, 0).R > 0);
        Assert.Equal(open.At(6, 0).R, shadowed.At(6, 0).R);
    }

    [Fact]
    public void The_face_a_light_strikes_is_lit_and_the_footprint_it_stands_in_does_not_hold_it()
    {
        using var walled = Grass((x, _) => x == 10);

        // The light stands inside its own desk, and the wall's near face catches it.
        var field = Lit(walled, f =>
        {
            f.AddFootprint(new CellBox(2, -1, 4, 1), Shade.Tall);
            f.AddPoint(3, 0, 20, Warm, 256);
        });

        Assert.True(field.At(10, 0).R > 0);
        Assert.True(field.At(7, 0).R > 0);
        Assert.Equal(0, field.At(11, 0).R);
    }

    [Fact]
    public void A_low_footprint_casts_a_short_shadow_that_light_passes_beyond()
    {
        using var layer = Grass((_, _) => false);

        var low = Lit(layer, f =>
        {
            f.AddFootprint(new CellBox(8, -2, 8, 2), Shade.Low);
            f.AddPoint(2, 0, 30, Warm, 256);
        });
        var open = Lit(layer, f => f.AddPoint(2, 0, 30, Warm, 256));

        Assert.True(low.At(10, 0).R < open.At(10, 0).R);
        Assert.True(low.At(20, 0).R > 0);
        Assert.Equal(open.At(20, 0).R, low.At(20, 0).R);
    }

    [Fact]
    public void Moonlight_through_a_window_stops_at_a_wall()
    {
        using var layer = Grass((x, y) => y == 14 && x < 20);

        var field = Lit(layer, f => f.AddShaft(4, 8, 0, 0, 30, Warm, 256), roofed: true);

        Assert.True(field.At(6, 5).R > 0);
        Assert.Equal(0, field.At(6, 20).R);
    }

    [Fact]
    public void Under_a_roof_only_the_open_sky_boxes_see_the_sky()
    {
        using var layer = Grass((_, _) => false);

        var field = Lit(layer, f => f.AddSky(new CellBox(-20, -20, -1, 20)), roofed: true);

        Assert.Equal(LightField.SkySteps, field.At(-10, 0).Sky);
        Assert.Equal(0, field.At(10, 0).Sky);
        Assert.Equal(LightField.SkySteps, Lit(layer, _ => { }).At(10, 0).Sky);
    }

    [Fact]
    public void A_rock_shadows_the_ground_below_and_right_of_it_from_the_moon_and_not_above_and_left()
    {
        using var layer = Layers.Create((x, y) => Cell.Bare(x is >= 0 and <= 5 && y is >= 0 and <= 5 ? MaterialId.Stone : MaterialId.Grass, 50));

        var field = Lit(layer, _ => { });

        Assert.True(Sky(field, 7, 7) < LightField.SkySteps - 1, $"Down and right lies in shadow, sky {Sky(field, 7, 7)}.");
        Assert.Equal(LightField.SkySteps, Sky(field, -4, -4));
        Assert.Equal(LightField.SkySteps, Sky(field, 20, 20));
        Assert.Equal(LightField.SkySteps, field.At(2, 2).Sky);
    }

    [Fact]
    public void A_cliff_shadows_the_low_ground_at_its_foot()
    {
        using var layer = Layers.Create((_, y) => Cell.Bare(MaterialId.Sand, (byte)(y < 0 ? 140 : 60)));

        var field = Lit(layer, _ => { });

        Assert.True(Sky(field, 0, 2) < Sky(field, 0, 25));
        Assert.Equal(LightField.SkySteps, Sky(field, 0, -10));
    }

    [Fact]
    public void Open_cells_by_what_blocks_are_occluded_and_those_far_from_it_are_not()
    {
        using var layer = Grass((x, _) => x < -5);

        var field = Lit(layer, _ => { });

        Assert.InRange(field.At(-5, 0).Occlusion, 1, LightField.OcclusionSteps);
        Assert.Equal(0, field.At(20, 0).Occlusion);
        Assert.Equal(0, field.At(-8, 0).Occlusion);
    }

    [Fact]
    public void A_light_across_a_chunk_border_lights_as_one_inside_a_chunk_does()
    {
        using var layer = Grass((_, _) => false);

        var corner = Lit(layer, f => f.AddPoint(0, 0, 20, Warm, 256));
        var middle = Lit(layer, f => f.AddPoint(-32, -12, 20, Warm, 256));

        for (var dy = -20; dy <= 20; dy++)
        {
            for (var dx = -20; dx <= 20; dx++)
            {
                Assert.Equal(corner.At(dx, dy), middle.At(dx - 32, dy - 12));
            }
        }
    }

    [Fact]
    public void A_bake_is_kept_while_nothing_changes_and_redone_when_the_cells_do()
    {
        using var layer = Grass((_, _) => false);
        var field = new LightField();
        void Update()
        {
            field.AddPoint(0, 0, 20, Warm, 256);
            field.Update(layer, View, Width, Height);
            field.Clear();
        }

        // The first frames bake the view, then the ring round it a few Chunks a frame.
        for (var i = 0; i < 40; i++)
        {
            Update();
        }

        var bakes = field.Bakes;
        Update();
        Assert.Equal(bakes, field.Bakes);
        Assert.True(field.At(8, 0).R > 0);

        for (var y = -6; y <= 6; y++)
        {
            layer.Place(5, y, MaterialId.Masonry);
        }

        Update();
        Assert.True(field.Bakes > bakes);
        Assert.Equal(0, field.At(8, 0).R);
    }

    [Fact]
    public void The_light_of_a_view_is_the_same_however_the_camera_came_there()
    {
        using var layer = Layers.Create((x, y) => Cell.Bare(((x * 7) + (y * 3)) % 11 == 0 ? MaterialId.Stone : MaterialId.Grass, (byte)(50 + (y / 8))));
        void Queue(LightField f)
        {
            f.AddPoint(10, 10, 24, Warm, 200);
            f.AddShaft(2, 9, -20, 0.4, 25, Warm, 150);
            f.AddFootprint(new CellBox(-12, 4, -6, 8), Shade.Tall);
        }

        var direct = Lit(layer, Queue);
        var moved = new LightField();
        foreach (var camera in (Camera[])[new(-200, -150), new(30, 10), View])
        {
            Queue(moved);
            moved.Update(layer, camera, Width, Height);
            moved.Clear();
        }

        for (var y = -30; y < 30; y++)
        {
            for (var x = -40; x < 40; x++)
            {
                Assert.Equal(direct.At(x, y), moved.At(x, y));
            }
        }
    }

    [Fact]
    public void A_shadowed_light_lights_nothing_behind_a_wall_where_a_plain_one_would()
    {
        using var layer = Grass((x, _) => x == 12);

        var shadowed = Render(layer, l => l.AddShadowed(6, 0, 16, Warm));
        var plain = Render(layer, l => l.Add(6, 0, 16, Warm));

        Assert.Equal(plain[40 + 4, 30], shadowed[40 + 4, 30]);
        Assert.True(shadowed[40 + 16, 30].R < plain[40 + 16, 30].R);
    }

    [Fact]
    public void Past_the_strongest_few_a_shadowed_light_lights_as_a_plain_one()
    {
        using var layer = Grass((x, _) => x == 12);
        void Crowd(LightList lights)
        {
            // Stronger lights far off take every shadow before the one by the wall.
            for (var i = 0; i < LightList.MostShadowed; i++)
            {
                lights.AddShadowed(-20, -20 + (i * 3), 30, Rgba32.Black);
            }
        }

        var over = Render(layer, l =>
        {
            Crowd(l);
            l.AddShadowed(6, 0, 16, Warm);
        });
        var plain = Render(layer, l =>
        {
            Crowd(l);
            l.Add(6, 0, 16, Warm);
        });

        Assert.Equal(plain[40 + 16, 30], over[40 + 16, 30]);
    }

    [Fact]
    public void A_light_shown_only_shadowed_lights_nothing_past_the_strongest_few_and_as_a_shadowed_one_within_them()
    {
        using var layer = Grass((x, _) => x == 12);
        void Crowd(LightList lights)
        {
            // Plain shadowed lights take none of its shadows; stronger ones like it take them all. All stand in bins it never touches.
            for (var i = 0; i < LightList.MostShadowed; i++)
            {
                lights.AddShadowed(32, -24 + (i * 3), 6, Rgba32.Black, 4000);
            }

            for (var i = 0; i < LightList.MostShadowedOnly; i++)
            {
                lights.AddShadowedOnly(33, -24 + (i * 3), 6, Rgba32.Black, 4000, (33, -24 + (i * 3)));
            }
        }

        var over = Render(layer, l =>
        {
            Crowd(l);
            l.AddShadowedOnly(6, 0, 16, Warm, 256, (6, 0));
        });

        Assert.Equal(Render(layer, Crowd).Pixels.ToArray(), over.Pixels.ToArray());
        Assert.Equal(Render(layer, l => l.AddShadowed(6, 0, 16, Warm)).Pixels.ToArray(), Render(layer, l => l.AddShadowedOnly(6, 0, 16, Warm, 256, (6, 0))).Pixels.ToArray());
    }

    [Fact]
    public void A_light_shown_only_shadowed_lights_nothing_where_a_full_bin_has_no_room_for_it()
    {
        using var layer = Grass((x, _) => x == 12);
        void Crowd(LightList lights)
        {
            // Stronger narrow lights fill every bin it touches.
            for (var i = 0; i < LightList.BinCap(LightingDetail.High); i++)
            {
                lights.Add(6, 0, 18, Rgba32.Black, 4000);
            }
        }

        var crowd = Render(layer, Crowd).Pixels.ToArray();
        var only = Render(layer, l =>
        {
            Crowd(l);
            l.AddShadowedOnly(6, 0, 16, Warm, 256, (6, 0));
        });
        var shadowed = Render(layer, l =>
        {
            Crowd(l);
            l.AddShadowed(6, 0, 16, Warm);
        });

        Assert.Equal(crowd, only.Pixels.ToArray());
        Assert.NotEqual(crowd, shadowed.Pixels.ToArray());
    }

    [Fact]
    public void A_light_shown_only_shadowed_leaves_the_exposure_of_the_rest_of_a_crowded_frame_alone()
    {
        using var layer = Grass((_, _) => false);
        void Bursts(LightList lights)
        {
            for (var i = 0; i < 4; i++)
            {
                lights.AddShadowed(-30 + (i * 4), -20, 30, Warm, 300);
            }
        }

        var waver = Render(layer, l =>
        {
            Bursts(l);
            l.AddShadowedOnly(30, 20, 12, Warm, 400, (30, 20));
        });

        Assert.Equal(Render(layer, Bursts)[15, 15], waver[15, 15]);
    }

    [Fact]
    public void A_shadowed_light_draws_the_same_whatever_it_ranked_in_earlier_frames()
    {
        using var layer = Grass((x, y) => x == 12 && Math.Abs(y) <= 4);
        void Lamp(LightList lights) => lights.AddShadowed(0, 0, 48, Warm);
        var renderer = new WorldRenderer(PlaceholderAtlas.Create()) { Weather = Weather.Clear };
        var frame = new Framebuffer(Width, Height);

        // First two stronger lights outrank it, so it casts from its middle alone; then it is the strongest.
        renderer.Lights.AddShadowed(-30, -25, 30, Warm, 1200);
        renderer.Lights.AddShadowed(-30, 25, 30, Warm, 1200);
        Lamp(renderer.Lights);
        renderer.Render(frame, View, layer);
        Lamp(renderer.Lights);
        renderer.Render(frame, View, layer);

        Assert.Equal(Render(layer, Lamp).Pixels.ToArray(), frame.Pixels.ToArray());
    }

    [Fact]
    public void A_wet_sprite_under_light_glints_and_never_darkens()
    {
        var atlas = PlaceholderAtlas.Create();
        Framebuffer Draw(bool wet)
        {
            var renderer = new WorldRenderer(atlas) { Weather = Weather.Clear };
            var frame = new Framebuffer(Width, Height);
            renderer.Sprites.Add(0, 0, 0, SpriteLayer.Ground, wet: wet);
            renderer.Lights.Add(0, -2, 20, new Rgba32(255, 230, 190));
            renderer.Render(frame, View);
            return frame;
        }

        var (matte, wet) = (Draw(false), Draw(true));

        var brighter = 0;
        for (var i = 0; i < matte.Pixels.Length; i++)
        {
            var (a, b) = (matte.Pixels[i], wet.Pixels[i]);
            Assert.True(b.R >= a.R && b.G >= a.G && b.B >= a.B);
            brighter += b.R + b.G + b.B > a.R + a.G + a.B ? 1 : 0;
        }

        Assert.True(brighter > 0);
    }

    [Fact]
    public void A_shadow_is_hard_where_it_meets_what_casts_it_and_softens_with_distance()
    {
        using var posted = Grass((x, y) => x == -24 && Math.Abs(y) <= 3);
        using var plain = Grass((_, _) => false);
        var shadowed = Lit(posted, f => f.AddPoint(-30, 0, 48, Warm, 256));
        var open = Lit(plain, f => f.AddPoint(-30, 0, 48, Warm, 256));

        // Cells lit, but less than with nothing in the way, lie in the penumbra.
        int Penumbra(int x) => Enumerable.Range(-25, 51).Count(y => shadowed.At(x, y).R > 0 && shadowed.At(x, y).R * 10 < open.At(x, y).R * 9);

        Assert.True(Penumbra(-8) > Penumbra(-21), $"penumbra {Penumbra(-21)} Cells wide by the post, {Penumbra(-8)} far off");
        Assert.Equal(0, shadowed.At(-20, 0).R);
    }

    [Fact]
    public void Ground_sloping_toward_a_light_takes_more_of_it_than_flat_ground_and_ground_sloping_away_less()
    {
        using var flat = Layers.Create((_, _) => Cell.Bare(MaterialId.Grass, 60));
        using var bank = Layers.Create((x, _) => Cell.Bare(MaterialId.Grass, (byte)(60 + Math.Max(0, x))));
        using var fall = Layers.Create((x, _) => Cell.Bare(MaterialId.Grass, (byte)(120 - Math.Max(0, x))));
        void Lamp(LightField field) => field.AddPoint(0, 0, 40, Warm, 256);

        // East of the lamp the bank rises away from it, so it faces the lamp, and the fall drops away from it; west of it the ground is flat in all.
        double Mean(LightField field, int x) => Enumerable.Range(-2, 5).Average(dy => field.At(x, dy).R);
        var (level, banked, falling) = (Lit(flat, Lamp), Lit(bank, Lamp), Lit(fall, Lamp));

        Assert.True(Mean(banked, 15) > Mean(level, 15) + 4, $"the bank facing the lamp takes {Mean(banked, 15)}, flat ground {Mean(level, 15)}");
        Assert.True(Mean(falling, 15) < Mean(level, 15) - 4, $"the fall turned away takes {Mean(falling, 15)}, flat ground {Mean(level, 15)}");
        Assert.Equal(Mean(level, -15), Mean(banked, -15));
    }

    [Fact]
    public void Light_falls_off_like_an_inverse_square_closed_at_the_radius()
    {
        Assert.Equal(1, GlowMask.Falloff(0));
        Assert.Equal(0, GlowMask.Falloff(1));
        Assert.True(GlowMask.Falloff(0.5) < 0.3);
        Assert.True(GlowMask.Falloff(0.9) > 0);
    }

    private static MaterialLayer Grass(Func<int, int, bool> wall) =>
        Layers.Create((x, y) => Cell.Bare(wall(x, y) ? MaterialId.Masonry : MaterialId.Grass, 50));

    private static LightField Lit(MaterialLayer layer, Action<LightField> queue, bool roofed = false)
    {
        var field = new LightField { Roofed = roofed };
        queue(field);
        field.Update(layer, View, Width, Height);
        return field;
    }

    // The mean sky step over the three by three Cells round (x, y), so the dither does not decide a comparison.
    private static double Sky(LightField field, int x, int y) =>
        Enumerable.Range(-1, 3).SelectMany(dy => Enumerable.Range(-1, 3).Select(dx => field.At(x + dx, y + dy).Sky)).Average();

    private static Framebuffer Render(MaterialLayer layer, Action<LightList> queue)
    {
        var renderer = new WorldRenderer(PlaceholderAtlas.Create()) { Weather = Weather.Clear };
        var frame = new Framebuffer(Width, Height);
        queue(renderer.Lights);
        renderer.Render(frame, View, layer);
        return frame;
    }
}
