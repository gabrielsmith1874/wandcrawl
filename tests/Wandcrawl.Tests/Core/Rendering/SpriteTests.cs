using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Tests.Core.Rendering;

public class SpriteTests
{
    private static readonly Rgba32 Red = new(255, 0, 0);
    private static readonly Rgba32 Blue = new(0, 0, 255);

    [Fact]
    public void Camera_centers_the_given_cell()
    {
        var camera = Camera.CenteredOn(100, -40, 480, 270);

        Assert.Equal((240, 135), (camera.ScreenX(100), camera.ScreenY(-40)));
    }

    [Fact]
    public void Manifest_round_trips()
    {
        SpriteRect[] sprites = [new("wizard", 0, 0, 11, 16, 5, 15), new("seeker", 12, 8, 9, 8, 4, 7)];

        var parsed = SpriteAtlas.ParseManifest(SpriteAtlas.FormatManifest(sprites));

        Assert.Equal(sprites, parsed);
    }

    [Fact]
    public void Manifest_skips_comments_and_blank_lines()
    {
        var parsed = SpriteAtlas.ParseManifest("# baked\n\nsprite-atlas 1\r\n# body\nsprite a 1 2 3 4 0 -1\n");

        Assert.Equal([new SpriteRect("a", 1, 2, 3, 4, 0, -1)], parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sprite a 0 0 1 1 0 0")]
    [InlineData("sprite-atlas 2\nsprite a 0 0 1 1 0 0")]
    [InlineData("sprite-atlas 1\nsprite a 0 0 1 1 0")]
    [InlineData("sprite-atlas 1\nsprite a 0 0 one 1 0 0")]
    [InlineData("sprite-atlas 1\nregion a 0 0 1 1 0 0")]
    public void Malformed_manifests_are_rejected(string text)
    {
        Assert.Throws<FormatException>(() => SpriteAtlas.ParseManifest(text));
    }

    [Theory]
    [InlineData(-1, 0, 2, 2)]
    [InlineData(3, 0, 2, 2)]
    [InlineData(0, 3, 1, 2)]
    [InlineData(0, 0, 0, 1)]
    public void Rectangles_outside_the_atlas_are_rejected(int x, int y, int width, int height)
    {
        Assert.Throws<ArgumentException>(() => new SpriteAtlas(new Framebuffer(4, 4), [new("a", x, y, width, height, 0, 0)]));
    }

    [Fact]
    public void Duplicate_and_unknown_names_are_reported()
    {
        Assert.Throws<ArgumentException>(() => new SpriteAtlas(new Framebuffer(4, 4), [new("a", 0, 0, 1, 1, 0, 0), new("a", 1, 0, 1, 1, 0, 0)]));

        var atlas = new SpriteAtlas(new Framebuffer(4, 4), [new("a", 0, 0, 1, 1, 0, 0)]);
        var error = Assert.Throws<KeyNotFoundException>(() => atlas.IndexOf("b"));
        Assert.Contains("a", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Placeholder_sprites_are_uniquely_named_and_visible()
    {
        var atlas = PlaceholderAtlas.Create();

        Assert.Equal(atlas.Sprites.Count, atlas.Sprites.Select(r => r.Name).Distinct().Count());
        foreach (var r in atlas.Sprites)
        {
            var opaque = 0;
            for (var y = r.Y; y < r.Y + r.Height; y++)
            {
                for (var x = r.X; x < r.X + r.Width; x++)
                {
                    opaque += atlas.Pixels[x, y].A == 255 ? 1 : 0;
                }
            }

            Assert.True(opaque > 4, $"Sprite '{r.Name}' is empty.");
            Assert.InRange(r.PivotX, 0, r.Width - 1);
            Assert.InRange(r.PivotY, 0, r.Height - 1);
        }

        Assert.Equal(SpriteNames.All, atlas.Sprites.Select(r => r.Name));
    }

    [Theory]
    [InlineData(10, 0, 0)]
    [InlineData(10, 3, 0)]
    [InlineData(10, 10, 1)]
    [InlineData(0, 10, 2)]
    [InlineData(-10, 10, 3)]
    [InlineData(-10, 0, 4)]
    [InlineData(-10, -10, 5)]
    [InlineData(0, -10, 6)]
    [InlineData(10, -10, 7)]
    [InlineData(10, -5, 7)]
    [InlineData(0, 0, 0)]
    public void Projectile_directions_are_the_nearest_of_eight(int dx, int dy, int expected)
    {
        Assert.Equal(expected, SpriteNames.Direction(dx, dy));
    }

    [Fact]
    public void Sprite_names_are_unique_and_cover_what_content_draws()
    {
        Assert.Equal(SpriteNames.All.Count, SpriteNames.All.Distinct().Count());
        Assert.All(SpriteNames.Enemies, s => Assert.Contains(SpriteNames.EnemyHit(s), SpriteNames.All));
        Assert.Contains(SpriteNames.Wizard(WizardFacing.Side, true, SpriteNames.WizardWalkFrames - 1), SpriteNames.All);
        Assert.Contains(SpriteNames.BrazierLit(SpriteNames.BrazierFrames - 1), SpriteNames.All);
    }

    [Fact]
    public void Sprites_draw_with_the_pivot_on_their_cell()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(0, 13, 12);
        batch.Draw(frame, atlas, new Camera(3, 2));

        // Pivot (1, 2) of a 3x3 square lands on screen (10, 10).
        Assert.Equal(Red, frame[9, 8]);
        Assert.Equal(Red, frame[11, 10]);
        Assert.NotEqual(Red, frame[12, 10]);
        Assert.NotEqual(Red, frame[10, 11]);
    }

    [Fact]
    public void A_clipped_sprite_draws_nothing_on_or_below_its_clip_row()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(0, 10, 10, SpriteLayer.Scenery, clip: 9);
        batch.Draw(frame, atlas, default);

        Assert.Equal(Red, frame[10, 8]);
        Assert.NotEqual(Red, frame[10, 9]);
        Assert.NotEqual(Red, frame[10, 10]);
    }

    [Fact]
    public void A_standing_sprite_clipped_above_its_foot_leaves_no_shadow()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(0, 10, 16, SpriteLayer.Standing, clip: 12);
        batch.Draw(frame, atlas, default);

        Assert.All(frame.Pixels.ToArray(), p => Assert.Equal(default, p));
    }

    [Fact]
    public void A_standing_sprite_clipped_just_below_its_foot_casts_no_shadow_on_the_clip_row()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(0, 10, 11, SpriteLayer.Standing, clip: 12);
        batch.Draw(frame, atlas, default);

        Assert.NotEqual(default, frame[10, 11]);
        Assert.All(Enumerable.Range(0, 20), x => Assert.Equal(default, frame[x, 12]));
    }

    [Fact]
    public void Sprites_lower_on_screen_draw_over_those_behind_whatever_the_add_order()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(1, 10, 11);
        batch.Add(0, 10, 10);
        batch.Add(0, 4, 4);
        batch.Add(1, 4, 4);
        batch.Draw(frame, atlas, default);

        Assert.Equal(Blue, frame[10, 10]);
        Assert.Equal(Blue, frame[4, 4]);
    }

    [Fact]
    public void Flipped_sprites_mirror_around_their_pivot()
    {
        var pixels = new Framebuffer(3, 1);
        pixels[0, 0] = Red;
        var atlas = new SpriteAtlas(pixels, [new("arrow", 0, 0, 3, 1, 0, 0)]);
        var batch = new SpriteBatch();
        var frame = new Framebuffer(10, 3);

        batch.Add(0, 5, 0, flipX: true);
        batch.Draw(frame, atlas, default);

        Assert.Equal(Red, frame[5, 0]);
        Assert.Equal(default, frame[3, 0]);
    }

    [Fact]
    public void Drawing_marks_the_pixels_sprites_cover_and_skips_transparent_ones()
    {
        var pixels = new Framebuffer(3, 1);
        pixels[0, 0] = Red;
        pixels[2, 0] = Red;
        var atlas = new SpriteAtlas(pixels, [new("gap", 0, 0, 3, 1, 0, 0)]);
        var batch = new SpriteBatch();
        var frame = new Framebuffer(10, 3);
        var drawn = new byte[frame.Pixels.Length];

        batch.Add(0, 4, 1);
        batch.Draw(frame, atlas, default, drawn);

        Assert.NotEqual(0, drawn[10 + 4]);
        Assert.Equal(0, drawn[10 + 5]);
        Assert.NotEqual(0, drawn[10 + 6]);
        Assert.Equal(2, drawn.Count(d => d != 0));
    }

    [Fact]
    public void Drawing_marks_a_sprites_edge_pixels_as_its_outline()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(10, 10);
        var drawn = new byte[frame.Pixels.Length];

        batch.Add(0, 5, 5);
        batch.Draw(frame, atlas, default, drawn);

        // The 3x3 square covers (4..6, 3..5): its middle is covered, the ring around it is outline.
        Assert.Equal(SpriteBatch.Covered, drawn[(4 * 10) + 5]);
        Assert.Equal(SpriteBatch.Outline, drawn[(3 * 10) + 4]);
        Assert.Equal(SpriteBatch.Outline, drawn[(5 * 10) + 6]);
    }

    [Fact]
    public void The_wizard_shows_through_whatever_covers_it_and_its_ring_is_never_hidden()
    {
        // A 5x5 Wizard, a 9x5 enemy lower on screen covering its bottom three rows, and a 9x1 ring.
        var green = new Rgba32(0, 200, 0);
        var pixels = new Framebuffer(23, 5);
        pixels.FillRect(0, 0, 5, 5, Red);
        pixels.FillRect(5, 0, 9, 5, green);
        pixels.FillRect(14, 0, 9, 1, Blue);
        var atlas = new SpriteAtlas(pixels, [new("wizard", 0, 0, 5, 5, 2, 4), new("enemy", 5, 0, 9, 5, 4, 4), new("ring", 14, 0, 9, 1, 4, 0)]);
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.AddWizard(0, 10, 10, false, 2, 9);
        batch.Add(1, 10, 12);
        batch.Draw(frame, atlas, default);

        // The Wizard covers (8..12, 6..10) and the enemy (6..14, 8..12).
        Assert.Equal(Red, frame[10, 7]);
        Assert.Equal(SpriteBatch.WizardGold, frame[8, 9]);
        Assert.Equal(SpriteBatch.WizardGold, frame[10, 10]);
        Assert.Equal(Red, frame[9, 9]);
        Assert.Equal(green, frame[10, 9]);
        Assert.Equal(green, frame[10, 11]);

        // The ring draws over the enemy beside the Wizard, never over the Wizard itself.
        Assert.Equal(Blue, frame[6, 9]);
        Assert.Equal(Blue, frame[14, 9]);
        Assert.NotEqual(Blue, frame[10, 9]);
    }

    [Fact]
    public void A_sprite_held_with_the_wizard_floats_over_its_shadow_stays_still_and_neither_ring_nor_silhouette_covers_it()
    {
        // A 5x5 Wizard, a 3x3 Wand pivoted on its middle and a 9x1 ring.
        var green = new Rgba32(0, 200, 0);
        var pixels = new Framebuffer(17, 5);
        pixels.FillRect(0, 0, 5, 5, Red);
        pixels.FillRect(5, 0, 3, 3, green);
        pixels.FillRect(8, 0, 9, 1, Blue);
        var atlas = new SpriteAtlas(pixels, [new("wizard", 0, 0, 5, 5, 2, 4), new("wand", 5, 0, 3, 3, 1, 1), new("ring", 8, 0, 9, 1, 4, 0)]);
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);
        frame.Clear(Rgba32.White);
        var drawn = new byte[frame.Pixels.Length];

        // The Wizard covers (8..12, 6..10) and its ring row 8 from 6 to 14; the Wand sorts at row 12, in front, and floats 4 above, over (12..14, 7..9).
        batch.AddWizard(0, 10, 10, false, 2, 8);
        batch.AddWithWizard(1, 13, 12, lift: 4);
        batch.Draw(frame, atlas, default, drawn);

        Assert.All(new[] { (12, 7), (12, 8), (13, 8), (14, 8), (14, 9) }, p => Assert.Equal(green, frame[p.Item1, p.Item2]));
        Assert.Equal(Blue, frame[6, 8]);
        Assert.Equal(SpriteBatch.Still | SpriteBatch.Held, drawn[(8 * 20) + 13] & (SpriteBatch.Still | SpriteBatch.Held));
        Assert.NotEqual(Rgba32.White, frame[13, 12]);
        Assert.Equal(Rgba32.White, frame[13, 10]);
    }

    [Fact]
    public void An_uncovered_wizard_draws_as_it_is_with_its_ring_around_its_feet()
    {
        var pixels = new Framebuffer(14, 5);
        pixels.FillRect(0, 0, 5, 5, Red);
        pixels.FillRect(5, 0, 9, 1, Blue);
        var atlas = new SpriteAtlas(pixels, [new("wizard", 0, 0, 5, 5, 2, 4), new("ring", 5, 0, 9, 1, 4, 0)]);
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.AddWizard(0, 10, 10, false, 1, 10);
        batch.Draw(frame, atlas, default);

        Assert.All(Enumerable.Range(8, 5), x => Assert.Equal(Red, frame[x, 8]));
        Assert.Equal(Red, frame[10, 10]);
        Assert.Equal(Blue, frame[6, 10]);
        Assert.Equal(Blue, frame[14, 10]);
    }

    [Fact]
    public void A_stretched_sprite_keeps_its_pivot_on_its_cell_and_covers_its_scaled_size()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        // Twice as wide and half again as tall: pivot (1, 2) scales to (2, 3), so a 6x4 block ends on (10, 10).
        batch.Add(0, 10, 10, scaleX: 2 * SpriteBatch.FullScale, scaleY: SpriteBatch.FullScale * 3 / 2);
        batch.Draw(frame, atlas, default);

        var covered = Enumerable.Range(0, 400).Count(i => frame[i % 20, i / 20] == Red);
        Assert.Equal(6 * 4, covered);
        Assert.Equal(Red, frame[8, 7]);
        Assert.Equal(Red, frame[13, 10]);
        Assert.NotEqual(Red, frame[10, 11]);
    }

    [Fact]
    public void A_floor_sprite_lies_under_every_other_sprite_unshadowed_and_lit_as_the_ground()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);
        frame.Clear(Rgba32.White);
        var drawn = new byte[frame.Pixels.Length];

        batch.Add(0, 10, 10);
        batch.Add(1, 10, 12, SpriteLayer.Ground);
        batch.Add(1, 4, 16, SpriteLayer.Ground);
        batch.Draw(frame, atlas, default, drawn);

        Assert.Equal(Red, frame[10, 10]);
        Assert.Equal(Blue, frame[10, 11]);
        Assert.Equal(SpriteBatch.Matte, drawn[(15 * 20) + 4]);
        Assert.Equal(Rgba32.White, frame[4, 17]);
    }

    [Fact]
    public void Scenery_sorts_by_its_row_but_casts_no_shadow_and_is_lit_as_the_ground()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);
        frame.Clear(Rgba32.White);
        var drawn = new byte[frame.Pixels.Length];

        batch.Add(1, 10, 11, SpriteLayer.Scenery);
        batch.Add(0, 10, 10);
        batch.Draw(frame, atlas, default, drawn);

        Assert.Equal(Blue, frame[10, 10]);
        Assert.Equal(SpriteBatch.Matte, drawn[(10 * 20) + 10]);
        Assert.Equal(Rgba32.White, frame[10, 12]);
    }

    [Fact]
    public void A_lifted_sprite_draws_above_its_cell_but_sorts_by_it()
    {
        var atlas = TwoSquares();
        var batch = new SpriteBatch();
        var frame = new Framebuffer(20, 20);

        batch.Add(1, 10, 11, SpriteLayer.Scenery, lift: 6);
        batch.Add(0, 10, 5);
        batch.Draw(frame, atlas, default);

        // Lifted to row 5, over the red square standing there, since it sorts at row 11.
        Assert.Equal(Blue, frame[10, 5]);
        Assert.NotEqual(Blue, frame[10, 11]);
    }

    private static SpriteAtlas TwoSquares()
    {
        var pixels = new Framebuffer(6, 3);
        pixels.FillRect(0, 0, 3, 3, Red);
        pixels.FillRect(3, 0, 3, 3, Blue);
        return new SpriteAtlas(pixels, [new("red", 0, 0, 3, 3, 1, 2), new("blue", 3, 0, 3, 3, 1, 2)]);
    }
}
