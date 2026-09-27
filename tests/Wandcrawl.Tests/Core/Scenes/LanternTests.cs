using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Scenes;

/// <summary>How the Wizard's lantern swings: back when the Wizard sets off, ahead when it stops, never far, and still at rest.</summary>
public class LanternTests
{
    private const int Speed = WizardSystem.Speed;

    [Fact]
    public void A_lantern_hangs_back_as_the_wizard_sets_off_and_swings_ahead_as_it_stops()
    {
        var lantern = new Lantern();
        var x = 0;
        lantern.Follow(new Position(x, 0));
        var least = 0;
        for (var t = 0; t < 8; t++)
        {
            lantern.Follow(new Position(x += Speed, 0));
            least = Math.Min(least, lantern.Swing.X);
        }

        Assert.True(least < -Position.SubCells / 2, $"Setting off east, the lantern hangs back only {least}.");

        var most = 0;
        for (var t = 0; t < 60; t++)
        {
            lantern.Follow(new Position(x += Speed, 0));
        }

        for (var t = 0; t < 8; t++)
        {
            lantern.Follow(new Position(x, 0));
            most = Math.Max(most, lantern.Swing.X);
        }

        Assert.True(most > Position.SubCells / 2, $"Stopping, the lantern swings ahead only {most}.");
        Assert.Equal(0, lantern.Swing.Y);
    }

    [Fact]
    public void A_lantern_never_swings_far_and_comes_to_rest_where_the_wizard_stands()
    {
        var lantern = new Lantern();
        var at = new Position(0, 0);
        lantern.Follow(at);
        for (var t = 0; t < 120; t++)
        {
            // Turning about every few ticks, as hard as the Wizard can.
            var sign = t / 3 % 2 == 0 ? 1 : -1;
            lantern.Follow(at = at with { X = at.X + (2 * sign * Speed), Y = at.Y - (2 * sign * Speed) });
            Assert.InRange(Math.Max(Math.Abs(lantern.Swing.X), Math.Abs(lantern.Swing.Y)), 0, Lantern.MostSwing);
        }

        for (var t = 0; t < 180; t++)
        {
            lantern.Follow(at);
        }

        Assert.Equal((0, 0), lantern.Swing);
    }

    [Fact]
    public void A_lantern_carried_off_in_a_blink_hangs_still_where_the_wizard_appears()
    {
        var lantern = new Lantern();
        lantern.Follow(new Position(0, 0));
        lantern.Follow(new Position(WizardSystem.BlinkCells * Position.SubCells, 0));

        Assert.Equal((0, 0), lantern.Swing);
    }
}
