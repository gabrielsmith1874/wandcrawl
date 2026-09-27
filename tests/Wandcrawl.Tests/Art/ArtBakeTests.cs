using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Scripts;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Art;

public class ArtBakeTests
{
    [Fact]
    public void Breakable_shards_are_the_ramps_their_sprites_are_painted_in()
    {
        static List<Rgba32> Colors(Ramp ramp) => [.. Enumerable.Range(0, ramp.Count).Select(i => ramp[i])];

        Assert.Equal(Colors(Palette.Rust)[..^1], Colors(EffectLook.Clay.Colors));
        Assert.Equal(Colors(Palette.Wood), Colors(EffectLook.Wood.Colors));
    }

    [Fact]
    public void The_same_seed_bakes_identical_bytes()
    {
        var first = Folder();
        var second = Folder();
        try
        {
            var written = ArtBake.Write(first, seed: 3);
            ArtBake.Write(second, seed: 3);

            Assert.Contains(written, p => p.EndsWith(ArtBake.AtlasFile, StringComparison.Ordinal));
            foreach (var path in written)
            {
                var relative = Path.GetRelativePath(first, path);
                Assert.True(File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(second, relative))), $"{relative} differs between bakes");
            }
        }
        finally
        {
            Directory.Delete(first, true);
            Directory.Delete(second, true);
        }
    }

    [Fact]
    public void The_seed_varies_the_art()
    {
        Assert.False(ArtBake.Atlas(1).Pixels.PixelsEqual(ArtBake.Atlas(2).Pixels));
    }

    [Fact]
    public void The_manifest_holds_every_sprite_content_draws_and_nothing_else()
    {
        var names = TestArt.Atlas.Sprites.Select(r => r.Name).ToList();

        Assert.Equal(SpriteNames.All.Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));
        Assert.All(SpriteNames.Enemies, s => Assert.True(TestArt.Atlas.Contains(SpriteNames.Enemy(s, 0)), s));
    }

    [Fact]
    public void Every_sprite_is_visible_with_its_pivot_inside_and_none_overlap()
    {
        var atlas = TestArt.Atlas;
        var owner = new string?[atlas.Pixels.Width, atlas.Pixels.Height];
        foreach (var r in atlas.Sprites)
        {
            Assert.InRange(r.PivotX, 0, r.Width - 1);
            Assert.InRange(r.PivotY, 0, r.Height - 1);
            var opaque = 0;
            for (var y = r.Y; y < r.Y + r.Height; y++)
            {
                for (var x = r.X; x < r.X + r.Width; x++)
                {
                    Assert.True(owner[x, y] is null, $"'{r.Name}' overlaps '{owner[x, y]}'");
                    owner[x, y] = r.Name;
                    opaque += atlas.Pixels[x, y].A > 0 ? 1 : 0;
                }
            }

            Assert.True(opaque >= 6, $"Sprite '{r.Name}' is nearly empty.");
        }
    }

    [Fact]
    public void Art_uses_only_opaque_or_empty_pixels_from_the_palette()
    {
        var allowed = Palette.Colors.ToHashSet();
        foreach (var pixel in TestArt.Atlas.Pixels.Pixels)
        {
            Assert.True(pixel.A is 0 or 255, "Sprites are hard-edged: no partial alpha.");
            Assert.True(pixel.A == 0 || allowed.Contains(pixel), $"{pixel} is not a palette color.");
        }
    }

    [Fact]
    public void A_hit_flash_keeps_its_sprites_silhouette()
    {
        var atlas = TestArt.Atlas;
        foreach (var (name, hit) in HitFlashes())
        {
            var body = atlas[atlas.IndexOf(name)];
            var flash = atlas[atlas.IndexOf(hit)];
            Assert.Equal((body.Width, body.Height, body.PivotX, body.PivotY), (flash.Width, flash.Height, flash.PivotX, flash.PivotY));
            for (var y = 0; y < body.Height; y++)
            {
                for (var x = 0; x < body.Width; x++)
                {
                    Assert.Equal(atlas.Pixels[body.X + x, body.Y + y].A, atlas.Pixels[flash.X + x, flash.Y + y].A);
                }
            }
        }
    }

    [Fact]
    public void Hit_flashes_are_tinted_so_pure_white_stays_for_sparks()
    {
        foreach (var (_, hit) in HitFlashes())
        {
            Assert.DoesNotContain(Rgba32.White, Crop(TestArt.Atlas, hit).Pixels.ToArray());
        }
    }

    [Fact]
    public void Wizard_frames_share_one_size_and_pivot_and_move_when_walking()
    {
        var atlas = TestArt.Atlas;
        var frames = SpriteNames.All.Where(n => n.StartsWith("wizard-", StringComparison.Ordinal)).Select(n => atlas[atlas.IndexOf(n)]).ToList();

        Assert.Single(frames.Select(r => (r.Width, r.Height, r.PivotX, r.PivotY)).Distinct());
        var walk0 = Crop(atlas, SpriteNames.Wizard(WizardFacing.Side, true, 0));
        var walk1 = Crop(atlas, SpriteNames.Wizard(WizardFacing.Side, true, 1));
        Assert.False(walk0.PixelsEqual(walk1));
    }

    [Fact]
    public void The_wand_is_drawn_every_way_with_its_orb_on_its_pivot_and_its_rod_trailing_back()
    {
        (int X, int Y)[] headings = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
        Assert.Equal(SpriteNames.WandDirections, headings.Length);
        for (var d = 0; d < SpriteNames.WandDirections; d++)
        {
            var r = TestArt.Atlas[TestArt.Atlas.IndexOf(SpriteNames.Wand(d))];
            var wand = Crop(TestArt.Atlas, SpriteNames.Wand(d));
            Assert.Equal(255, wand[r.PivotX, r.PivotY].A);

            // Every drawn pixel, weighed from the orb: the rod runs back from it, against the way the Wand points.
            var (along, count) = (0, 0);
            for (var y = 0; y < r.Height; y++)
            {
                for (var x = 0; x < r.Width; x++)
                {
                    if (wand[x, y].A != 0)
                    {
                        along += ((x - r.PivotX) * headings[d].X) + ((y - r.PivotY) * headings[d].Y);
                        count++;
                    }
                }
            }

            Assert.True(count > 6 && along < -count, $"The Wand facing {d} draws {count} pixels, {along} along its heading.");
        }
    }

    [Fact]
    public void Interface_frames_are_large_enough_to_repeat_their_middles()
    {
        var atlas = TestArt.Atlas;
        foreach (var (name, inset) in new[]
        {
            (SpriteNames.Panel, UiArt.PanelInset), (SpriteNames.PanelGold, UiArt.PanelInset), (SpriteNames.BarWell, UiArt.BarInset),
        })
        {
            var r = atlas[atlas.IndexOf(name)];
            Assert.True(r.Width > 2 * inset && r.Height > 2 * inset, $"{name} is too small for a {inset}-pixel frame.");
        }
    }

    [Fact]
    public void A_bake_loads_back_as_the_same_atlas_and_a_missing_or_stale_one_is_refused()
    {
        var folder = Folder();
        try
        {
            Assert.Null(ArtBake.TryLoad(folder, out var missing));
            Assert.Contains("no baked atlas", missing, StringComparison.Ordinal);

            ArtBake.Write(folder);
            var loaded = ArtBake.TryLoad(folder, out var none);
            Assert.NotNull(loaded);
            Assert.Equal("", none);
            Assert.True(loaded.Pixels.PixelsEqual(TestArt.Atlas.Pixels));
            Assert.Equal(TestArt.Atlas.Sprites, loaded.Sprites);

            var manifest = Path.Combine(folder, ArtBake.ManifestFile);
            File.WriteAllLines(manifest, File.ReadAllLines(manifest).Where(l => !l.Contains(" cursor ", StringComparison.Ordinal)));
            Assert.Null(ArtBake.TryLoad(folder, out var stale));
            Assert.Contains("cursor", stale, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void The_contact_sheet_shows_every_sprite_enlarged()
    {
        var sprites = ArtScripts.All();
        var sheet = ContactSheet.Draw(sprites);

        var enlarged = sprites.Sum(s => s.Pixels.Width * s.Pixels.Height * ContactSheet.Scale * ContactSheet.Scale);
        Assert.True((long)sheet.Width * sheet.Height > enlarged);
    }

    // Every Sprite with a hit flash, and its flash: each enemy, and every Wizard pose.
    private static IEnumerable<(string Name, string Hit)> HitFlashes() =>
        SpriteNames.Enemies.Select(s => (SpriteNames.Enemy(s, 0), SpriteNames.EnemyHit(s)))
            .Concat(SpriteNames.WizardPoses().Select(pose => (pose, pose + "-hit")));

    private static Framebuffer Crop(SpriteAtlas atlas, string name)
    {
        var r = atlas[atlas.IndexOf(name)];
        var result = new Framebuffer(r.Width, r.Height);
        result.Blit(atlas.Pixels, r.X, r.Y, r.Width, r.Height, 0, 0);
        return result;
    }

    private static string Folder() => Path.Combine(Path.GetTempPath(), "wandcrawl-bake-" + Path.GetRandomFileName());
}
