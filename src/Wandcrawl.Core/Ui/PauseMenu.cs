using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Ui;

/// <summary>The page of the <see cref="PauseMenu"/> on show.</summary>
public enum MenuPage : byte
{
    Main,
    Settings,
    Controls,
    ConfirmRestart,
}

/// <summary>What a step of the <see cref="PauseMenu"/> asks of the shell.</summary>
public enum MenuAction : byte
{
    None,
    Resume,
    Restart,
    QuitGame,
}

/// <summary>
/// The Pause Menu and its Settings, drawn over a still, dimmed copy of the frame it opened on. It
/// lies outside the simulation (ADR 0006): while it is open no tick runs, so nothing it does reaches
/// the Input Log or the State Hash. It reads Tick Inputs as the menu's own input: up and down or a
/// hovering pointer move the highlight, left and right change a Setting, Confirm or a click takes
/// the highlighted entry, and Pause goes back one level. Settings changes are kept in
/// <see cref="Settings"/> for the caller to save and apply.
/// </summary>
public sealed class PauseMenu(UiArt art)
{
    private enum Item : byte
    {
        Resume,
        Settings,
        Restart,
        QuitGame,
        Master,
        Sfx,
        Music,
        Fullscreen,
        Scale,
        Post,
        FrameCap,
        Vsync,
        Shake,
        Flashes,
        Lighting,
        Controls,
        Back,
        Yes,
        No,
    }

    private const int RowHeight = 12;
    private const int StickThreshold = TickInput.MoveMax / 2;
    private const int VolumeStep = 10;
    private const int ShakeStep = 25;

    private static readonly Item[] MainItems = [Item.Resume, Item.Settings, Item.Restart, Item.QuitGame];

    private static readonly Item[] SettingsItems =
        [Item.Master, Item.Sfx, Item.Music, Item.Fullscreen, Item.Scale, Item.Post, Item.FrameCap, Item.Vsync, Item.Shake, Item.Flashes, Item.Lighting, Item.Controls, Item.Back];

    private static readonly Item[] BackOnly = [Item.Back];
    private static readonly Item[] YesNo = [Item.Yes, Item.No];
    private static readonly string[] FrameCapNames = ["DISPLAY", "60", "120", "144", "240", "UNCAPPED"];

    // Players choose between the two qualities; Off is for benching.
    private static readonly string[] LightingNames = ["HIGH", "LOW"];

    private (int X, int Y) _pointer;
    private (int X, int Y) _stick;

    public bool IsOpen { get; private set; }

    public MenuPage Page { get; private set; }

    /// <summary>The highlighted entry of the page, from the top.</summary>
    public int Highlight { get; private set; }

    /// <summary>The Settings as the menu has left them.</summary>
    public Settings Settings { get; private set; } = new();

    /// <summary>The frame the menu is drawn over. Fill it with the frame to freeze, then <see cref="Open"/>; opening dims it.</summary>
    public Framebuffer Backdrop { get; } = Framebuffer.CreateWorld();

    /// <summary>The entries of the page on show, top first, by their labels.</summary>
    public IEnumerable<string> Entries => Items().Select(Label);

    /// <summary>The controls, as the Controls page lists them.</summary>
    public static IReadOnlyList<(string Action, string Keys)> Controls { get; } =
    [
        ("MOVE", "WASD / ARROWS / LEFT STICK"),
        ("AIM", "MOUSE / RIGHT STICK"),
        ("CAST", "LEFT MOUSE / PAD RT"),
        ("DODGE ROLL", "SPACE / RIGHT MOUSE / PAD LT"),
        ("CONFIRM", "ENTER / SPACE / PAD A"),
        ("EDIT WAND", "TAB / PAD BACK"),
        ("TRAVEL MAP", "M / PAD Y"),
        ("MENU", "ESC / PAD START"),
        ("POST EFFECTS", "F2"),
    ];

    /// <summary>Opens the menu on <paramref name="page"/> over <see cref="Backdrop"/>.</summary>
    public void Open(Settings settings, MenuPage page = MenuPage.Main)
    {
        (IsOpen, Settings) = (true, settings);
        Show(page);
        (_pointer, _stick) = ((-1, -1), (0, 0));
        foreach (ref var pixel in Backdrop.Pixels)
        {
            pixel = new Rgba32((byte)(pixel.R * 2 / 5), (byte)(pixel.G * 2 / 5), (byte)((pixel.B * 2 / 5) + 10));
        }
    }

    /// <summary>Draws <paramref name="page"/> at the default Settings over <paramref name="frame"/>, without a pointer, as a headless render shows it.</summary>
    public static void DrawOver(Framebuffer frame, UiArt art, MenuPage page)
    {
        var menu = new PauseMenu(art);
        frame.Pixels.CopyTo(menu.Backdrop.Pixels);
        menu.Open(new Settings(), page);
        menu.Draw(frame, -64, -64);
    }

    /// <summary>Applies one input to the open menu and says what it asks for. Resume and a confirmed Restart close it.</summary>
    public MenuAction Step(in TickInput input)
    {
        if (!IsOpen)
        {
            return MenuAction.None;
        }

        var items = Items();
        var pointer = (X: (int)input.PointerX, Y: (int)input.PointerY);
        var pointed = ItemAt(pointer.X, pointer.Y);
        if (pointer != _pointer && pointed >= 0)
        {
            Highlight = pointed;
        }

        _pointer = pointer;
        var stickX = Edge(input.MoveX, ref _stick.X);
        var stickY = Edge(input.MoveY, ref _stick.Y);
        if (input.Has(InputActions.Pause))
        {
            return Back();
        }

        Highlight = (Highlight + stickY + items.Length) % items.Length;
        if (stickX != 0)
        {
            Change(items[Highlight], stickX, wrap: false);
        }

        // Confirm before the pointer: the pad's A sends both, and takes the highlight wherever its cursor is.
        if (input.Has(InputActions.Confirm))
        {
            return Take(items[Highlight], 1, wrap: true);
        }

        if (input.Has(InputActions.PointerPressed) && pointed >= 0)
        {
            Highlight = pointed;
            return Take(items[pointed], pointer.X < ValueCenter ? -1 : 1, wrap: false);
        }

        return MenuAction.None;
    }

    /// <summary>Draws the menu over its backdrop into <paramref name="target"/>, with the pointer at (<paramref name="pointerX"/>, <paramref name="pointerY"/>).</summary>
    public void Draw(Framebuffer target, int pointerX, int pointerY)
    {
        Backdrop.Pixels.CopyTo(target.Pixels);
        var items = Items();
        var (left, top, width, height) = Bounds(items.Length);
        var center = left + (width / 2);
        art.Panel(target, left, top, width, height, gold: Page == MenuPage.ConfirmRestart);
        TinyFont.DrawCentered(target, Heading(), center, top + 9, UiDraw.Gold, 2);
        if (Page == MenuPage.ConfirmRestart)
        {
            TinyFont.DrawCentered(target, "THE ROOM STARTS OVER", center, top + 26, UiDraw.Faint);
        }

        if (Page == MenuPage.Controls)
        {
            for (var i = 0; i < Controls.Count; i++)
            {
                var y = top + 30 + (i * 10);
                UiDraw.Text(target, Controls[i].Action, left + 14, y, UiDraw.Faint);
                UiDraw.TextRight(target, Controls[i].Keys, left + width - 14, y, UiDraw.Ink);
            }
        }

        Span<char> text = stackalloc char[16];
        var rowsTop = RowsTop(top);
        for (var i = 0; i < items.Length; i++)
        {
            var y = rowsTop + (i * RowHeight);
            var chosen = i == Highlight;
            if (chosen)
            {
                target.FillRect(left + 6, y - 3, width - 12, RowHeight - 1, Rgba32.Lerp(UiDraw.Fill, UiDraw.Edge, 150));
            }

            var color = chosen ? UiDraw.Gold : UiDraw.Ink;
            var value = Value(items[i], text);
            if (value.IsEmpty)
            {
                TinyFont.DrawCentered(target, Label(items[i]), center, y, color);
                continue;
            }

            UiDraw.Text(target, Label(items[i]), left + 14, y, color);
            TinyFont.DrawCentered(target, value, ValueCenter, y, color);
            if (chosen)
            {
                UiDraw.Text(target, "<", ValueCenter - 34, y, UiDraw.Gold);
                UiDraw.Text(target, ">", ValueCenter + 32, y, UiDraw.Gold);
            }
        }

        TinyFont.DrawCentered(target, "ENTER / PAD A: CHOOSE   ESC / PAD B: BACK", center, top + height - 11, UiDraw.Faint);
        art.Cursor(target, pointerX, pointerY);
    }

    // The column the values of the Settings are centered on, left of which a click lowers a value.
    private static int ValueCenter => (Framebuffer.WorldWidth / 2) + 90;

    private static int Edge(int move, ref int last)
    {
        var now = move >= StickThreshold ? 1 : move <= -StickThreshold ? -1 : 0;
        var edge = now != last ? now : 0;
        last = now;
        return edge;
    }

    private static string Label(Item item) => item switch
    {
        Item.Resume => "RESUME",
        Item.Settings => "SETTINGS",
        Item.Restart => "RESTART",
        Item.QuitGame => "QUIT GAME",
        Item.Master => "MASTER VOLUME",
        Item.Sfx => "SOUND EFFECTS",
        Item.Music => "MUSIC",
        Item.Fullscreen => "FULLSCREEN",
        Item.Scale => "SCREEN SCALE",
        Item.Post => "POST EFFECTS",
        Item.FrameCap => "FRAME CAP",
        Item.Vsync => "VSYNC",
        Item.Shake => "SCREEN SHAKE",
        Item.Flashes => "FLASHES",
        Item.Lighting => "LIGHTING",
        Item.Controls => "CONTROLS",
        Item.Back => "BACK",
        Item.Yes => "YES",
        _ => "NO",
    };

    private static ReadOnlySpan<char> OnOff(bool on) => on ? "ON" : "OFF";

    private static ReadOnlySpan<char> Number(Span<char> into, int value, char unit)
    {
        value.TryFormat(into, out var written, provider: System.Globalization.CultureInfo.InvariantCulture);
        into[written] = unit;
        return into[..(written + 1)];
    }

    private Item[] Items() => Page switch
    {
        MenuPage.Main => MainItems,
        MenuPage.Settings => SettingsItems,
        MenuPage.Controls => BackOnly,
        _ => YesNo,
    };

    private string Heading() => Page switch
    {
        MenuPage.Main => "PAUSED",
        MenuPage.Settings => "SETTINGS",
        MenuPage.Controls => "CONTROLS",
        _ => "RESTART?",
    };

    private (int Left, int Top, int Width, int Height) Bounds(int rows)
    {
        var width = Page switch
        {
            MenuPage.Main or MenuPage.ConfirmRestart => 220,
            _ => 300,
        };
        var height = RowsTop(0) + (rows * RowHeight) + 16;
        return ((Framebuffer.WorldWidth - width) / 2, (Framebuffer.WorldHeight - height) / 2, width, height);
    }

    private int RowsTop(int top) => top + Page switch
    {
        MenuPage.Controls => 36 + (Controls.Count * 10),
        MenuPage.ConfirmRestart => 44,
        _ => 34,
    };

    private int ItemAt(int x, int y)
    {
        var items = Items();
        var (left, top, width, _) = Bounds(items.Length);
        var row = y - RowsTop(top) + 3;
        return x >= left + 6 && x < left + width - 6 && row >= 0 && row < items.Length * RowHeight ? row / RowHeight : -1;
    }

    private ReadOnlySpan<char> Value(Item item, Span<char> into)
    {
        var s = Settings;
        return item switch
        {
            Item.Master => Number(into, s.MasterVolume, '%'),
            Item.Sfx => Number(into, s.SfxVolume, '%'),
            Item.Music => Number(into, s.MusicVolume, '%'),
            Item.Fullscreen => OnOff(s.Fullscreen),
            Item.Scale => s.ScreenScale == 0 ? "FIT" : Number(into, s.ScreenScale, 'X'),
            Item.Post => OnOff(s.Post),
            Item.FrameCap => FrameCapNames[(int)s.FrameCap],
            Item.Vsync => OnOff(s.Vsync),
            Item.Shake => Number(into, s.ShakePercent, '%'),
            Item.Flashes => OnOff(s.Flashes),
            Item.Lighting => LightingNames[Math.Min((int)s.Lighting, LightingNames.Length - 1)],
            _ => [],
        };
    }

    private MenuAction Take(Item item, int direction, bool wrap)
    {
        switch (item)
        {
            case Item.Resume:
                IsOpen = false;
                return MenuAction.Resume;
            case Item.Settings:
                Show(MenuPage.Settings);
                break;
            case Item.Restart:
                Show(MenuPage.ConfirmRestart);
                break;
            case Item.QuitGame:
                return MenuAction.QuitGame;
            case Item.Controls:
                Show(MenuPage.Controls);
                break;
            case Item.Back:
                return Back();
            case Item.Yes:
                IsOpen = false;
                return MenuAction.Restart;
            case Item.No:
                return Back();
            default:
                Change(item, direction, wrap);
                break;
        }

        return MenuAction.None;
    }

    /// <summary>One level up: Settings and the confirmations to the main page, the controls to Settings, the main page closes.</summary>
    private MenuAction Back()
    {
        switch (Page)
        {
            case MenuPage.Main:
                IsOpen = false;
                return MenuAction.Resume;
            case MenuPage.Controls:
                Show(MenuPage.Settings);
                Highlight = Array.IndexOf(SettingsItems, Item.Controls);
                break;
            default:
                var from = Page == MenuPage.ConfirmRestart ? Item.Restart : Item.Settings;
                Show(MenuPage.Main);
                Highlight = Math.Max(0, Array.IndexOf(Items(), from));
                break;
        }

        return MenuAction.None;
    }

    /// <summary>Shows <paramref name="page"/> from its top entry, but for a confirmation, which starts on No.</summary>
    private void Show(MenuPage page) => (Page, Highlight) = (page, page == MenuPage.ConfirmRestart ? 1 : 0);

    /// <summary>
    /// Steps a Setting up or down. Percentages stop at their ends unless <paramref name="wrap"/>, so
    /// Confirm alone can reach every value; choices of a few wrap and switches flip either way.
    /// </summary>
    private void Change(Item item, int direction, bool wrap)
    {
        int Percent(int value, int step) => wrap && value + (direction * step) > 100 ? 0 : Math.Clamp(value + (direction * step), 0, 100);
        int Cycle(int value, int count) => (value + direction + count) % count;
        var s = Settings;
        Settings = item switch
        {
            Item.Master => s with { MasterVolume = Percent(s.MasterVolume, VolumeStep) },
            Item.Sfx => s with { SfxVolume = Percent(s.SfxVolume, VolumeStep) },
            Item.Music => s with { MusicVolume = Percent(s.MusicVolume, VolumeStep) },
            Item.Fullscreen => s with { Fullscreen = !s.Fullscreen },
            Item.Scale => s with { ScreenScale = Cycle(s.ScreenScale, Settings.MaxScreenScale + 1) },
            Item.Post => s with { Post = !s.Post },
            Item.FrameCap => s with { FrameCap = (FrameCap)Cycle((int)s.FrameCap, FrameCapNames.Length) },
            Item.Vsync => s with { Vsync = !s.Vsync },
            Item.Shake => s with { ShakePercent = Percent(s.ShakePercent, ShakeStep) },
            Item.Flashes => s with { Flashes = !s.Flashes },
            Item.Lighting => s with { Lighting = (LightingDetail)Cycle(Math.Min((int)s.Lighting, LightingNames.Length - 1), LightingNames.Length) },
            _ => s,
        };
    }
}
