using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Movement;

public class BodyTests
{
    private const int Sub = Position.SubCells;
    private const int Speed = WizardSystem.Speed;

    private static Cell Stone => Cell.Bare(MaterialId.Stone, 50);

    [Fact]
    public void A_fast_body_never_passes_through_a_thin_wall()
    {
        using var layer = Layers.Create((x, y) => x is 10 or 11 ? Walker.Masonry : Walker.Grass(x, y), Walker.Wide);
        var p = Position.FromCells(0, 0);

        for (var i = 0; i < 10; i++)
        {
            p = Body.Walk(layer, p, 7 * Sub, Sub / 3, 3);
        }

        Assert.InRange(p.CellX, 5, 6);
        Assert.True(Body.Fits(layer, p, 3));
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(-5)]
    [InlineData(4)]
    [InlineData(6)]
    public void A_body_walking_straight_at_a_boulder_off_center_slides_round_it(int offset)
    {
        // A round outcrop of radius 6 at (20, 0); the body (radius 3) meets it off its center line.
        using var layer = Layers.Create((x, y) => ((x - 20) * (x - 20)) + (y * y) <= 36 ? Stone : Walker.Grass(x, y), Walker.Wide);
        var p = Position.FromCells(0, offset);

        for (var tick = 0; tick < 120; tick++)
        {
            p = Body.Walk(layer, p, Speed, 0, 3);
            Assert.True(Body.Fits(layer, p, 3), $"The body entered the boulder on tick {tick}.");
        }

        Assert.True(p.CellX > 32, $"The body stuck at ({p.CellX}, {p.CellY}).");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(2, 1)]
    public void A_body_pressing_along_a_rough_wall_slides_past_its_bumps(int along, int into)
    {
        // A wall below y = 6 with knobs one and two Cells high, as decayed masonry and outcrop edges have.
        using var layer = Layers.Create(
            (x, y) => y >= 6 || (x % 7 == 0 && y >= 5) || (x % 11 == 0 && y >= 4) ? Stone : Walker.Grass(x, y),
            Walker.Wide);
        var p = Position.FromCells(3, 1);
        var (dx, dy) = (Speed, Speed * into / along);
        Assert.True(Body.Fits(layer, p, 3));

        for (var tick = 0; tick < 120; tick++)
        {
            p = Body.Walk(layer, p, dx, dy, 3);
            Assert.True(Body.Fits(layer, p, 3), $"The body entered the wall on tick {tick}.");
        }

        Assert.True(p.CellX > 50, $"The body stuck at ({p.CellX}, {p.CellY}).");
    }

    [Fact]
    public void A_body_walking_head_on_into_a_flat_wall_stays_put()
    {
        using var layer = Layers.Create((x, y) => x >= 10 ? Stone : Walker.Grass(x, y), Walker.Wide);
        var p = new Position(Sub * 3 / 2, 77);

        for (var tick = 0; tick < 120; tick++)
        {
            p = Body.Walk(layer, p, Speed, 0, 3);
        }

        Assert.InRange(p.CellX, 5, 6);
        Assert.Equal(77, p.Y);
    }

    [Fact]
    public void Nearest_fit_finds_open_ground_beside_a_wall()
    {
        using var layer = Layers.Create((x, y) => x is >= -4 and <= 4 ? Stone : Walker.Grass(x, y), Walker.Wide);

        var (x, y) = Body.NearestFit(layer, 0, 0, 3);

        Assert.True(Body.Fits(layer, x, y, 3));
        Assert.InRange(Math.Abs(x), 8, 10);
    }
}
