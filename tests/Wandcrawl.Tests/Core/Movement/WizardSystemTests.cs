using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core.Movement;

public class WizardSystemTests
{
    [Fact]
    public void The_wizard_reaches_its_speed_within_three_ticks_and_walks_at_it()
    {
        using var walker = new Walker();

        walker.Step(3, Walker.Move(TickInput.MoveMax, 0));
        var reached = walker.At.X;
        walker.Step(10, Walker.Move(TickInput.MoveMax, 0));

        Assert.InRange(reached, WizardSystem.Speed, 3 * WizardSystem.Speed);
        Assert.Equal(reached + (10 * WizardSystem.Speed), walker.At.X);
        Assert.Equal(0, walker.At.Y);
    }

    [Fact]
    public void Hasted_the_wizard_walks_at_double_speed_and_blinks_as_far()
    {
        using var walker = new Walker();
        walker.Walk.Hasted = true;
        walker.Step(10, Walker.Move(TickInput.MoveMax, 0));
        var reached = walker.At.X;
        walker.Step(10, Walker.Move(TickInput.MoveMax, 0));

        Assert.Equal(reached + (10 * 2 * WizardSystem.Speed), walker.At.X);

        using var plain = new Walker();
        using var hasted = new Walker();
        hasted.Walk.Hasted = true;
        var blink = new TickInput(0, 0, 0, 0, InputActions.Dodge);
        plain.Step(1, blink);
        hasted.Step(1, blink);
        plain.Step(WizardSystem.VanishTicks);
        hasted.Step(WizardSystem.VanishTicks);

        Assert.Equal(plain.At, hasted.At);
        Assert.Equal(-WizardSystem.BlinkCells * Position.SubCells, plain.At.Y);
    }

    [Fact]
    public void Letting_go_stops_the_wizard_within_two_ticks()
    {
        using var walker = new Walker();
        walker.Step(10, Walker.Move(TickInput.MoveMax, 0));

        walker.Step(2);
        var stopped = walker.At;
        walker.Step(5);

        Assert.Equal(stopped, walker.At);
    }

    [Fact]
    public void Turning_back_reverses_the_walk_within_four_ticks()
    {
        using var walker = new Walker();
        walker.Step(10, Walker.Move(TickInput.MoveMax, 0));

        walker.Step(4, Walker.Move(-TickInput.MoveMax, 0));
        var turned = walker.At.X;
        walker.Step(1, Walker.Move(-TickInput.MoveMax, 0));

        Assert.Equal(turned - WizardSystem.Speed, walker.At.X);
    }

    [Fact]
    public void Walking_into_a_wall_builds_no_speed()
    {
        using var walker = new Walker((x, y) => x >= 6 ? Walker.Masonry : Walker.Grass(x, y));
        walker.Step(30, Walker.Move(TickInput.MoveMax, 0));
        var pressed = walker.At.X;

        walker.Step(1, Walker.Move(-TickInput.MoveMax, 0));

        Assert.Equal(pressed - WizardSystem.Acceleration, walker.At.X);
    }

    [Fact]
    public void A_diagonal_walk_is_no_faster_than_a_straight_one()
    {
        using var walker = new Walker();

        walker.Step(1, Walker.Move(TickInput.MoveMax, TickInput.MoveMax));

        var (x, y) = ((long)walker.At.X, (long)walker.At.Y);
        Assert.True((x * x) + (y * y) <= (long)WizardSystem.Speed * WizardSystem.Speed);
        Assert.True(x > 0 && x == y);
    }

    [Fact]
    public void A_dodge_vanishes_the_wizard_then_blinks_it_along_the_move_input_and_it_rests_before_the_next()
    {
        using var walker = new Walker();
        var down = Walker.Move(0, TickInput.MoveMax);
        var dodge = down with { Actions = InputActions.Dodge };

        walker.Step(1, dodge);
        walker.Step(WizardSystem.VanishTicks - 1, down);
        Assert.Equal(default, walker.At);
        Assert.True(walker.Run.World.Get<Wizard>(walker.Wizard).Vanished);

        walker.Step(1, down);
        Assert.Equal(Position.FromCells(0, WizardSystem.BlinkCells), walker.At);
        Assert.False(walker.Run.World.Get<Wizard>(walker.Wizard).Vanished);

        walker.Step(WizardSystem.BlinkRestTicks - 1, dodge);
        Assert.False(walker.Run.World.Get<Wizard>(walker.Wizard).Vanished);
        walker.Step(1, dodge);
        Assert.True(walker.Run.World.Get<Wizard>(walker.Wizard).Vanished);
    }

    [Fact]
    public void Standing_still_the_wizard_blinks_along_the_aim_and_a_press_while_vanished_changes_nothing()
    {
        using var walker = new Walker();

        walker.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 3072));
        walker.Step(5, new TickInput(0, TickInput.MoveMax, 0, 0, InputActions.Dodge, 0));
        Assert.Equal(WizardSystem.VanishTicks - 5, walker.Run.World.Get<Wizard>(walker.Wizard).Blink);
        walker.Step(WizardSystem.VanishTicks - 5);

        Assert.Equal(Position.FromCells(-WizardSystem.BlinkCells, 0), walker.At);
    }

    [Fact]
    public void A_blink_never_crosses_a_wall()
    {
        using var walker = new Walker((x, y) => x >= 20 ? Walker.Masonry : Walker.Grass(x, y));

        walker.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        walker.Step(WizardSystem.VanishTicks);

        Assert.InRange(walker.At.CellX, 20 - WizardSystem.Radius - 2, 20 - WizardSystem.Radius - 1);
    }

    [Fact]
    public void A_blink_crosses_a_chasm_it_does_not_end_over()
    {
        using var walker = new Walker((x, y) => x is >= 10 and < 20 ? Cell.Bare(MaterialId.Stone, 0) : Walker.Grass(x, y));

        walker.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        walker.Step(WizardSystem.VanishTicks);

        Assert.Equal(Position.FromCells(WizardSystem.BlinkCells, 0), walker.At);
    }

    [Fact]
    public void A_blink_that_would_end_over_a_chasm_stops_at_its_brink()
    {
        using var walker = new Walker((x, y) => x >= 20 ? Cell.Bare(MaterialId.Stone, 0) : Walker.Grass(x, y));

        walker.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        walker.Step(WizardSystem.VanishTicks);

        Assert.InRange(walker.At.CellX, 20 - WizardSystem.Radius - 2, 20 - WizardSystem.Radius - 1);
    }

    [Fact]
    public void The_wizard_never_walks_into_a_chasm()
    {
        using var walker = new Walker((x, y) => x >= 20 ? Cell.Bare(MaterialId.Stone, 0) : Walker.Grass(x, y));

        walker.Step(60, Walker.Move(TickInput.MoveMax, 0));

        Assert.InRange(walker.At.CellX, 20 - WizardSystem.Radius - 2, 20 - WizardSystem.Radius - 1);
    }

    [Fact]
    public void Footing_slows_the_wizard_in_water()
    {
        using var dry = new Walker();
        using var wet = new Walker((x, y) => new Cell(MaterialId.Water, MaterialId.Sand, 50, 0));

        dry.Step(20, Walker.Move(TickInput.MoveMax, 0));
        wet.Step(20, Walker.Move(TickInput.MoveMax, 0));

        Assert.Equal(dry.At.X * FootingCatalog.Of(MaterialId.Water).SpeedPercent / 100, wet.At.X, tolerance: Position.SubCells);
    }

    [Fact]
    public void The_wizard_faces_the_way_it_last_walked()
    {
        using var walker = new Walker();

        walker.Step(1, Walker.Move(-TickInput.MoveMax, 0));
        walker.Step(5);

        var wizard = walker.Run.World.Get<Wizard>(walker.Wizard);
        Assert.True(wizard.FacingLeft);
        Assert.Equal((-TickInput.MoveMax, 0), ((int)wizard.Heading.X, (int)wizard.Heading.Y));
    }

    [Fact]
    public void The_wizard_slips_round_a_doorway_edge_that_catches_only_its_side()
    {
        // The doorway's top edge lies two Cells inside the Wizard's body as it walks straight at it.
        using var walker = new Walker((x, y) => x is >= 10 and < 14 && (y < -1 || y > 12) ? Walker.Masonry : Walker.Grass(x, y));

        walker.Step(60, Walker.Move(TickInput.MoveMax, 0));

        Assert.True(walker.At.CellX > 20, $"The Wizard stuck at x = {walker.At.CellX}.");
    }

    [Fact]
    public void The_same_inputs_walk_the_same_path()
    {
        using var a = new Walker((x, y) => (x * 7) % 23 == 0 && y > 4 ? Walker.Masonry : Walker.Grass(x, y));
        using var b = new Walker((x, y) => (x * 7) % 23 == 0 && y > 4 ? Walker.Masonry : Walker.Grass(x, y));
        for (var i = 0; i < 90; i++)
        {
            var input = Walker.Move((i * 37 % 255) - 127, (i * 91 % 255) - 127);
            a.Step(1, input);
            b.Step(1, input);
        }

        Assert.Equal(a.Hash(), b.Hash());
    }
}
