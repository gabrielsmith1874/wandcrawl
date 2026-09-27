using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Floor's interface, drawn over the world: the minimap in the top right corner, one pixel to every
/// <see cref="Scale"/> Cells, on a panel: the Rooms discovered so far and the Passages leading from them,
/// the Room the Wizard is in framed in gold, a guarded one in red with a skull, the exit's stairs once
/// found, the Spells still waiting on Pedestals in the Rooms found, locked Doors and the Wizard; the
/// Travel Map, the same drawn large with the Room highlighted; a Boss's name and Health bar at the top
/// of the screen; the letterbox and title of a Boss Intro; the Floor Cleared screen; and the Game
/// Over screen.
/// </summary>
internal sealed class FloorView(UiArt art)
{
    /// <summary>Cells to one pixel of the minimap.</summary>
    public const int Scale = 32;

    private const int Margin = 6;
    private const int Pad = 5;

    private static readonly Rgba32 Known = new(58, 50, 74);
    private static readonly Rgba32 Here = new(92, 80, 112);
    private static readonly Rgba32 Guarded = new(78, 30, 44);
    private static readonly Rgba32 Exit = new(120, 200, 255);
    private static readonly Rgba32 Way = new(46, 38, 60);

    private readonly int _stairs = art.Atlas.IndexOf(SpriteNames.MapStairs);
    private readonly int _spell = art.Atlas.IndexOf(SpriteNames.MapSpell);
    private readonly int _foe = art.Atlas.IndexOf(SpriteNames.MapFoe);
    private readonly int _wizard = art.Atlas.IndexOf(SpriteNames.MapWizard);

    // The Boss's Health bar: its width, and how far from the top of the screen its name sits.
    private const int BarWidth = 200;
    private const int BarTop = 8;

    private static readonly Rgba32 BossHealth = new(170, 70, 220);
    private static readonly Rgba32 BossLost = new(60, 24, 70);
    private static readonly Rgba32 BossShine = new(215, 150, 250);

    /// <summary>The screen rectangle the minimap covered in the last frame drawn.</summary>
    public Box Hud { get; private set; }

    /// <summary>The screen rectangle the Boss's Health bar covered in the last frame drawn; empty when none showed.</summary>
    public Box BossBar { get; private set; } = new(0, 0, -1, -1);

    /// <summary>
    /// A Boss's <paramref name="name"/> and its Health bar, centered at the top of the screen, filling as
    /// it rises through its spawn Telegraph (<paramref name="rising"/> out of 256).
    /// </summary>
    public void DrawBossBar(Framebuffer target, string name, int points, int max, int rising)
    {
        var left = (target.Width - BarWidth) / 2;
        var barTop = BarTop + 9;
        BossBar = new Box(left - 4, BarTop - 3, left + BarWidth + 3, barTop + 9);
        art.Panel(target, BossBar.Left, BossBar.Top, BossBar.Width, BossBar.Height);
        TinyFont.DrawCentered(target, name, (target.Width / 2) + 1, BarTop + 1, UiDraw.Shadow);
        TinyFont.DrawCentered(target, name, target.Width / 2, BarTop, UiDraw.Gold);
        target.FillRect(left, barTop, BarWidth, 5, UiDraw.Shadow);
        target.FillRect(left + 1, barTop + 1, BarWidth - 2, 3, BossLost);
        var shown = Math.Min(points * (BarWidth - 2) / Math.Max(1, max), (BarWidth - 2) * rising / 256);
        target.FillRect(left + 1, barTop + 1, shown, 3, BossHealth);
        target.FillRect(left + 1, barTop + 1, shown, 1, BossShine);
    }

    /// <summary>Rows of the letterbox bars of a Boss Intro in the last frame drawn, top and bottom; 0 when none showed.</summary>
    public int IntroRows { get; private set; }

    /// <summary>The screen rectangle a Boss's title covered in the last frame drawn; empty when none showed.</summary>
    public Box IntroTitle { get; private set; } = new(0, 0, -1, -1);

    /// <summary>
    /// A Boss Intro: letterbox bars <paramref name="shown"/>/256 of the way in, and the Boss's
    /// <paramref name="name"/> large over the lower bar with its <paramref name="epithet"/> in it, at
    /// <paramref name="title"/>/256, a violet rule between them drawn out as the name comes in.
    /// </summary>
    public void DrawIntro(Framebuffer target, string name, string epithet, Rgba32 rule, int shown, int title)
    {
        IntroRows = BossIntro.Bars * shown / 256;
        target.FillRect(0, 0, target.Width, IntroRows, UiDraw.Shadow);
        target.FillRect(0, target.Height - IntroRows, target.Width, IntroRows, UiDraw.Shadow);
        IntroTitle = new Box(0, 0, -1, -1);
        if (title <= 0)
        {
            return;
        }

        const int Scale = 3;
        var middle = target.Width / 2;
        var top = target.Height - BossIntro.Bars - (TinyFont.Height * Scale) - 6;
        var width = TinyFont.Width(name, Scale);
        // A dark band under the name joins the lower bar, so the Room's clutter never shows between its letters.
        for (var y = top - 4; y < target.Height - IntroRows; y++)
        {
            for (var x = middle - (width / 2) - 8; x < middle + (width / 2) + 8; x++)
            {
                target.Blend(x, y, UiDraw.Shadow, title * 200 / 256);
            }
        }

        TinyFont.Draw(target, name, middle - (width / 2) + Scale, top + Scale, UiDraw.Shadow, Scale, title);
        TinyFont.Draw(target, name, middle - (width / 2), top, UiDraw.Gold, Scale, title);
        var half = width * title / 512;
        target.FillRect(middle - half, top + (TinyFont.Height * Scale) + 3, 2 * half, 1, rule);
        TinyFont.DrawCentered(target, epithet, middle, target.Height - BossIntro.Bars + 9, UiDraw.Ink, 1, title);
        IntroTitle = new Box(middle - (width / 2) - 8, top - 4, middle + (width / 2) + 8, target.Height - 1);
    }

    /// <summary>Marks that no Boss Intro showed in this frame.</summary>
    public void HideIntro() => (IntroRows, IntroTitle) = (0, new Box(0, 0, -1, -1));

    /// <summary>Marks that no Boss's Health bar showed in this frame.</summary>
    public void HideBossBar() => BossBar = new Box(0, 0, -1, -1);

    /// <param name="spells">Where Spells still wait on Pedestals, in Cells; those in Rooms not yet found are not shown.</param>
    public void DrawMinimap(Framebuffer target, Floor floor, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        var plan = floor.Plan;
        var area = plan.Area;
        var (width, height) = (area.Width / Scale, area.Height / Scale);
        var left = target.Width - Margin - width - (2 * Pad);
        var top = Margin;
        Hud = new Box(left, top, left + width + (2 * Pad) - 1, top + height + (2 * Pad) + 7);
        art.Panel(target, Hud.Left, Hud.Top, Hud.Width, Hud.Height);
        DrawPlan(target, floor, Scale, (left + Pad - (area.Left / Scale), top + Pad - (area.Top / Scale)), -1, wizardX, wizardY, spells);
        Span<char> text = stackalloc char[16];
        UiDraw.Text(target, UiDraw.Format(text, $"FLOOR {floor.Depth}"), left + Pad, top + height + (2 * Pad) - 1, UiDraw.Faint);
    }

    /// <summary>The Travel Map over the dimmed view: the Floor at <see cref="TravelMap.Scale"/>, the Room highlighted framed in gold, and how to use it.</summary>
    public void DrawTravelMap(Framebuffer target, Floor floor, TravelMap map, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        const string Title = "MAP";
        const string Hint = "PICK A CLEARED ROOM TO TRAVEL THERE";
        var plan = floor.Plan;
        var (width, height) = (plan.Area.Width / TravelMap.Scale, plan.Area.Height / TravelMap.Scale);
        var (left, top) = ((target.Width - width) / 2, (target.Height - height) / 2);
        UiDraw.Dim(target, 1);
        art.Panel(target, left - Pad, top - Pad - 8, width + (2 * Pad), height + (2 * Pad) + 16);
        UiDraw.Text(target, Title, left, top - 10, UiDraw.Ink);
        UiDraw.Text(target, Hint, left + width - TinyFont.Width(Hint), top + height + 3, UiDraw.Faint);
        DrawPlan(target, floor, TravelMap.Scale, TravelMap.Origin(plan), map.Highlight, wizardX, wizardY, spells);
    }

    private void DrawPlan(Framebuffer target, Floor floor, int scale, (int X, int Y) origin, int highlight, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        var plan = floor.Plan;
        var (ox, oy) = origin;
        foreach (var passage in plan.Passages)
        {
            if (floor.IsDiscovered(passage.From) || floor.IsDiscovered(passage.To))
            {
                Fill(target, passage.Floor, scale, ox, oy, Way);
            }
        }

        foreach (var room in plan.Rooms)
        {
            if (!floor.IsDiscovered(room.Index))
            {
                continue;
            }

            var (here, guarded, exit) = (room.Index == floor.Current, floor.IsGuarded(room.Index), room.Index == plan.Exit);
            var picked = room.Index == highlight;
            Fill(target, room.Inside, scale, ox, oy, guarded ? Guarded : here || picked ? Here : Known);
            var box = Scaled(room.Inside, scale, ox, oy);
            UiDraw.Frame(target, box.Left, box.Top, box.Width, box.Height, here || picked ? UiDraw.Gold : guarded ? UiDraw.Danger : exit ? Exit : UiDraw.Faint);
            var (cx, cy) = room.Inside.Center;
            if (exit)
            {
                (cx, cy) = plan.ShapeOf(room.Index).Stairs.Center;
                art.DrawAt(target, _stairs, ox + (cx / scale), oy + (cy / scale));
            }
            else if (guarded)
            {
                art.DrawAt(target, _foe, ox + (cx / scale), oy + (cy / scale));
            }
        }

        foreach (var (x, y) in spells)
        {
            if (plan.RoomAt(x, y) is var room and >= 0 && floor.IsDiscovered(room))
            {
                art.DrawAt(target, _spell, ox + (x / scale), oy + (y / scale));
            }
        }

        for (var i = 0; i < plan.Doors.Count; i++)
        {
            if (floor.DoorAt(i) == DoorState.Locked)
            {
                var (dx, dy) = plan.Doors[i].Center;
                target.FillRect(ox + (dx / scale), oy + (dy / scale), 2, 2, UiDraw.Danger);
            }
        }

        art.DrawAt(target, _wizard, ox + (wizardX / scale), oy + (wizardY / scale));
    }

    public void DrawCleared(Framebuffer target, int depth)
    {
        UiDraw.Dim(target, 2);
        Span<char> text = stackalloc char[24];
        var middle = target.Width / 2;

        // In the upper third, clear of the Wizard, whom the camera keeps near the middle.
        var top = target.Height / 3;
        var line = UiDraw.Format(text, $"FLOOR {depth} CLEARED");
        UiDraw.Text(target, line, middle - (TinyFont.Width(line, 3) / 2), top - 14, UiDraw.Gold, 3);
        line = UiDraw.Format(text, $"DOWN TO FLOOR {depth + 1}");
        UiDraw.Text(target, line, middle - (TinyFont.Width(line) / 2), top + 8, UiDraw.Ink);
    }

    /// <summary>The Game Over screen: how far the run got, and once <paramref name="ready"/>, how to try again.</summary>
    public void DrawGameOver(Framebuffer target, int depth, int slain, bool ready)
    {
        Span<char> text = stackalloc char[32];
        DrawRunOver(target, "GAME OVER", UiDraw.Danger, UiDraw.Format(text, $"FLOOR {depth}   {slain} SLAIN"), "CLICK OR PRESS ENTER TO TRY AGAIN", ready);
    }

    /// <summary>The Victory screen: the Floors cleared and the enemies slain, and once <paramref name="ready"/>, how to play again.</summary>
    public void DrawVictory(Framebuffer target, int depth, int slain, bool ready)
    {
        Span<char> text = stackalloc char[32];
        DrawRunOver(target, "VICTORY", UiDraw.Gold, UiDraw.Format(text, $"{depth} FLOORS CLEARED   {slain} SLAIN"), "CLICK OR PRESS ENTER TO PLAY AGAIN", ready);
    }

    private static void DrawRunOver(Framebuffer target, string title, Rgba32 color, ReadOnlySpan<char> line, string again, bool ready)
    {
        UiDraw.Dim(target, 3);
        var middle = target.Width / 2;
        var top = target.Height / 3;
        UiDraw.Text(target, title, middle - (TinyFont.Width(title, 3) / 2), top - 14, color, 3);
        UiDraw.Text(target, line, middle - (TinyFont.Width(line) / 2), top + 8, UiDraw.Ink);
        if (ready)
        {
            UiDraw.Text(target, again, middle - (TinyFont.Width(again) / 2), top + 24, UiDraw.Faint);
        }
    }

    private static Box Scaled(Box box, int scale, int ox, int oy) =>
        new(ox + (box.Left / scale), oy + (box.Top / scale), Math.Max(ox + (box.Left / scale), ox + (box.Right / scale)), Math.Max(oy + (box.Top / scale), oy + (box.Bottom / scale)));

    private static void Fill(Framebuffer target, Box box, int scale, int ox, int oy, Rgba32 color)
    {
        var scaled = Scaled(box, scale, ox, oy);
        target.FillRect(scaled.Left, scaled.Top, scaled.Width, scaled.Height, color);
    }
}
