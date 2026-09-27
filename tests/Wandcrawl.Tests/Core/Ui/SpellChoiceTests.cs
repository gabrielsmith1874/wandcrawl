using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Ui;

public class SpellChoiceTests
{
    private static readonly TickInput Right = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Left = new(-TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);

    private static TickInput At(int panel, InputActions actions)
    {
        var (x, y) = SpellChoice.Panel(panel, 3).Center;
        return new TickInput(0, 0, (short)x, (short)y, actions);
    }

    /// <summary>A press of <paramref name="input"/>, then a tick with nothing held, so the next press is an edge.</summary>
    private static void Press(SpellChoice choice, TickInput input)
    {
        choice.Step(input);
        choice.Step(default);
    }

    [Fact]
    public void It_opens_on_the_middle_panel_and_confirm_chooses_it_and_closes()
    {
        var choice = new SpellChoice(3);
        Assert.True(choice.IsOpen);
        Assert.Equal(1, choice.Highlight);

        choice.Step(Confirm);

        Assert.Equal(1, choice.Chosen);
        Assert.False(choice.IsOpen);
        choice.Step(default);
        Assert.Equal(-1, choice.Chosen);
    }

    [Fact]
    public void The_move_keys_step_the_highlight_once_a_press_and_stop_at_either_end()
    {
        var choice = new SpellChoice(3);
        choice.Step(Right);
        choice.Step(Right);
        Assert.Equal(2, choice.Highlight);
        choice.Step(default);
        choice.Step(Right);
        Assert.Equal(2, choice.Highlight);

        for (var i = 0; i < 4; i++)
        {
            Press(choice, Left);
        }

        Assert.Equal(0, choice.Highlight);
        Assert.True(choice.IsOpen);
    }

    [Fact]
    public void A_confirm_that_comes_with_a_dodge_chooses_nothing()
    {
        var choice = new SpellChoice(3);
        choice.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm | InputActions.Dodge));

        Assert.True(choice.IsOpen);
        Assert.Equal(-1, choice.Chosen);
    }

    [Fact]
    public void The_pointer_highlights_the_panel_under_it_and_a_click_chooses_that_panel()
    {
        var choice = new SpellChoice(3);
        choice.Step(At(2, InputActions.None));
        Assert.Equal(2, choice.Highlight);

        choice.Step(At(0, InputActions.PointerPressed | InputActions.PointerHeld));

        Assert.Equal(0, choice.Chosen);
        Assert.False(choice.IsOpen);
    }

    [Fact]
    public void A_click_off_every_panel_chooses_nothing()
    {
        var choice = new SpellChoice(3);
        choice.Step(new TickInput(0, 0, 1, 1, InputActions.PointerPressed | InputActions.PointerHeld));

        Assert.True(choice.IsOpen);
        Assert.Equal(-1, SpellChoice.PanelUnder(3, 1, 1));
    }

    [Fact]
    public void Once_chosen_it_takes_no_more_input()
    {
        var choice = new SpellChoice(3);
        Press(choice, Confirm);
        Press(choice, Confirm);
        choice.Step(Right);

        Assert.False(choice.IsOpen);
        Assert.Equal(-1, choice.Chosen);
    }

    [Fact]
    public void The_panels_lie_side_by_side_inside_the_view_without_overlapping()
    {
        for (var i = 0; i < 3; i++)
        {
            var panel = SpellChoice.Panel(i, 3);
            Assert.InRange(panel.Left, 0, Wandcrawl.Core.Raster.Framebuffer.WorldWidth - 1);
            Assert.InRange(panel.Right, 0, Wandcrawl.Core.Raster.Framebuffer.WorldWidth - 1);
            Assert.Equal(i, SpellChoice.PanelUnder(3, panel.Center.X, panel.Center.Y));
            if (i > 0)
            {
                Assert.True(SpellChoice.Panel(i - 1, 3).Right < panel.Left);
            }
        }
    }
}
