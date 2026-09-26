using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Ui;

public class PauseMenuTests
{
    private static readonly TickInput Down = new(0, TickInput.MoveMax, 0, 0, InputActions.None);
    private static readonly TickInput Up = new(0, -TickInput.MoveMax, 0, 0, InputActions.None);
    private static readonly TickInput Right = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Left = new(-TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);
    private static readonly TickInput Pause = new(0, 0, 0, 0, InputActions.Pause);

    [Fact]
    public void The_main_page_offers_resume_settings_restart_and_quit()
    {
        var menu = Menu();
        menu.Open(new Settings());

        Assert.Equal(["RESUME", "SETTINGS", "RESTART", "QUIT GAME"], menu.Entries);
    }

    [Fact]
    public void Up_and_down_move_the_highlight_once_per_press_and_wrap()
    {
        var menu = Opened();

        Press(menu, Down);
        Press(menu, Down);
        Assert.Equal(2, menu.Highlight);
        menu.Step(Down);
        menu.Step(Down);
        Assert.Equal(3, menu.Highlight);
        menu.Step(default);
        Press(menu, Down);
        Assert.Equal(0, menu.Highlight);
        Press(menu, Up);
        Assert.Equal(3, menu.Highlight);
    }

    [Fact]
    public void Pause_goes_back_one_level_and_closes_the_main_page()
    {
        var menu = Opened();
        Press(menu, Down);
        Assert.Equal(MenuAction.None, menu.Step(Confirm));
        Assert.Equal(MenuPage.Settings, menu.Page);

        Assert.Equal(MenuAction.None, menu.Step(Pause));
        Assert.Equal(MenuPage.Main, menu.Page);
        Assert.Equal(1, menu.Highlight);
        Assert.True(menu.IsOpen);

        Assert.Equal(MenuAction.Resume, menu.Step(Pause));
        Assert.False(menu.IsOpen);
        Assert.Equal(MenuAction.None, menu.Step(Confirm));
    }

    [Fact]
    public void Restart_asks_once_with_no_highlighted()
    {
        var menu = Opened();
        Press(menu, Down);
        Press(menu, Down);
        menu.Step(Confirm);
        Assert.Equal(MenuPage.ConfirmRestart, menu.Page);
        Assert.Equal(["YES", "NO"], menu.Entries);

        Assert.Equal(MenuAction.None, menu.Step(Confirm));
        Assert.Equal(MenuPage.Main, menu.Page);
        Assert.Equal(2, menu.Highlight);

        menu.Step(Confirm);
        Press(menu, Up);
        Assert.Equal(MenuAction.Restart, menu.Step(Confirm));
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void Quit_game_is_asked_for_without_a_confirmation()
    {
        var menu = Opened();
        Press(menu, Up);

        Assert.Equal(MenuAction.QuitGame, menu.Step(Confirm));
    }

    [Fact]
    public void Left_and_right_change_a_setting_within_its_range_and_confirm_steps_it_round()
    {
        var menu = Menu();
        menu.Open(new Settings { MasterVolume = 90 }, MenuPage.Settings);

        Press(menu, Right);
        Press(menu, Right);
        Assert.Equal(100, menu.Settings.MasterVolume);
        Press(menu, Left);
        Assert.Equal(90, menu.Settings.MasterVolume);
        menu.Step(Confirm);
        menu.Step(Confirm);
        Assert.Equal(0, menu.Settings.MasterVolume);

        Press(menu, Down);
        Press(menu, Down);
        Press(menu, Down);
        Press(menu, Right);
        Assert.True(menu.Settings.Fullscreen);
        Press(menu, Down);
        Press(menu, Left);
        Assert.Equal(Settings.MaxScreenScale, menu.Settings.ScreenScale);
        Press(menu, Down);
        Press(menu, Down);
        Press(menu, Left);
        Assert.Equal(FrameCap.Uncapped, menu.Settings.FrameCap);
    }

    [Fact]
    public void The_lighting_setting_steps_between_high_and_low_only()
    {
        var menu = Menu();
        menu.Open(new Settings(), MenuPage.Settings);
        while (!menu.Entries.ElementAt(menu.Highlight).Equals("LIGHTING", StringComparison.Ordinal))
        {
            Press(menu, Down);
        }

        Press(menu, Right);
        Assert.Equal(LightingDetail.Low, menu.Settings.Lighting);
        Press(menu, Right);
        Assert.Equal(LightingDetail.High, menu.Settings.Lighting);
        Press(menu, Left);
        Assert.Equal(LightingDetail.Low, menu.Settings.Lighting);
    }

    [Fact]
    public void The_pointer_highlights_what_it_hovers_and_a_click_takes_it()
    {
        var menu = Opened();
        var settings = Find(menu, 1);

        menu.Step(new TickInput(0, 0, (short)settings.X, (short)settings.Y, InputActions.None));
        Assert.Equal(1, menu.Highlight);
        menu.Step(new TickInput(0, 0, (short)settings.X, (short)settings.Y, InputActions.PointerPressed));
        Assert.Equal(MenuPage.Settings, menu.Page);
    }

    [Fact]
    public void Controls_list_the_bindings_and_go_back_to_settings()
    {
        var menu = Menu();
        menu.Open(new Settings(), MenuPage.Settings);
        Press(menu, Up);
        Press(menu, Up);
        menu.Step(Confirm);
        Assert.Equal(MenuPage.Controls, menu.Page);
        Assert.Contains(PauseMenu.Controls, c => c.Action == "MENU");
        Assert.DoesNotContain(PauseMenu.Controls, c => c.Action == "QUIT");

        menu.Step(Confirm);
        Assert.Equal(MenuPage.Settings, menu.Page);
        Assert.Equal("CONTROLS", menu.Entries.ElementAt(menu.Highlight));
    }

    [Fact]
    public void Drawing_shows_the_dimmed_backdrop_under_the_panel()
    {
        var menu = Menu();
        menu.Backdrop.Clear(new Rgba32(200, 200, 200));
        menu.Open(new Settings());
        var frame = Framebuffer.CreateWorld();

        menu.Draw(frame, -64, -64);

        Assert.Equal(new Rgba32(80, 80, 90), frame[2, 2]);
        Assert.NotEqual(frame[2, 2], frame[frame.Width / 2, frame.Height / 2]);
    }

    private static PauseMenu Menu() => new(new UiArt(PlaceholderAtlas.Create()));

    private static PauseMenu Opened()
    {
        var menu = Menu();
        menu.Open(new Settings());
        return menu;
    }

    /// <summary>A stick or key press and its release, so each press is one edge.</summary>
    private static void Press(PauseMenu menu, TickInput input)
    {
        menu.Step(input);
        menu.Step(default);
    }

    /// <summary>A framebuffer point the menu takes for entry <paramref name="index"/>, found by hovering.</summary>
    private static (int X, int Y) Find(PauseMenu menu, int index)
    {
        for (var y = 0; y < Framebuffer.WorldHeight; y++)
        {
            menu.Step(new TickInput(0, 0, (short)(Framebuffer.WorldWidth / 2), (short)y, InputActions.None));
            if (menu.Highlight == index)
            {
                menu.Step(new TickInput(0, 0, 0, 0, InputActions.None));
                Press(menu, Up);
                Assert.NotEqual(index, menu.Highlight);
                return (Framebuffer.WorldWidth / 2, y);
            }
        }

        throw new InvalidOperationException("no entry there");
    }
}
