using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Floor's interface, drawn over the world: the minimap in the top right corner, one pixel to every
/// <see cref="Scale"/> Cells, showing the Rooms discovered so far, the Passages leading from them, the
/// Room the Wizard is in, the exit once found and where the Wizard stands; the Floor Cleared screen;
/// and the Game Over screen.
/// </summary>
internal sealed class FloorView
{
    /// <summary>Cells to one pixel of the minimap.</summary>
    public const int Scale = 32;

    private const int Margin = 6;
    private const int Pad = 3;

    private static readonly Rgba32 Known = new(58, 50, 74);
    private static readonly Rgba32 Exit = new(120, 200, 255);

    /// <summary>The screen rectangle the minimap covered in the last frame drawn.</summary>
    public Box Hud { get; private set; }

    public void DrawMinimap(Framebuffer target, Floor floor, int wizardX, int wizardY)
    {
        var plan = floor.Plan;
        var area = plan.Area;
        var (width, height) = (area.Width / Scale, area.Height / Scale);
        var left = target.Width - Margin - width - (2 * Pad);
        var top = Margin;
        Hud = new Box(left, top, left + width + (2 * Pad) - 1, top + height + (2 * Pad) + 8);
        for (var y = Hud.Top; y <= Hud.Bottom; y++)
        {
            for (var x = Hud.Left; x <= Hud.Right; x++)
            {
                target.Blend(x, y, UiDraw.Fill, 200);
            }
        }

        UiDraw.Frame(target, Hud.Left, Hud.Top, Hud.Width, Hud.Height, UiDraw.Edge);
        var (ox, oy) = (left + Pad - (area.Left / Scale), top + Pad - (area.Top / Scale));
        foreach (var passage in plan.Passages)
        {
            if (floor.IsDiscovered(passage.From) || floor.IsDiscovered(passage.To))
            {
                Fill(target, passage.Floor, ox, oy, UiDraw.Edge);
            }
        }

        foreach (var room in plan.Rooms)
        {
            if (!floor.IsDiscovered(room.Index))
            {
                continue;
            }

            Fill(target, room.Inside, ox, oy, Known);
            var box = Scaled(room.Inside, ox, oy);
            UiDraw.Frame(target, box.Left, box.Top, box.Width, box.Height, room.Index == floor.Current ? UiDraw.Gold : UiDraw.Faint);
            if (room.Index == plan.Exit)
            {
                var (sx, sy) = plan.ShapeOf(room.Index).Stairs.Center;
                target.FillRect(ox + (sx / Scale) - 1, oy + (sy / Scale) - 1, 3, 3, Exit);
            }
        }

        for (var i = 0; i < plan.Doors.Count; i++)
        {
            if (floor.DoorAt(i) == DoorState.Locked)
            {
                var (dx, dy) = plan.Doors[i].Center;
                target.Plot(ox + (dx / Scale), oy + (dy / Scale), UiDraw.Danger);
            }
        }

        target.FillRect(ox + (wizardX / Scale) - 1, oy + (wizardY / Scale) - 1, 2, 2, UiDraw.Ink);
        Span<char> text = stackalloc char[16];
        UiDraw.Text(target, UiDraw.Format(text, $"FLOOR {floor.Depth}"), left + Pad, top + height + (2 * Pad), UiDraw.Faint);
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
        UiDraw.Dim(target, 3);
        Span<char> text = stackalloc char[32];
        var middle = target.Width / 2;
        var top = target.Height / 3;
        const string Title = "GAME OVER";
        const string Again = "CLICK OR PRESS ENTER TO TRY AGAIN";
        UiDraw.Text(target, Title, middle - (TinyFont.Width(Title, 3) / 2), top - 14, UiDraw.Danger, 3);
        var line = UiDraw.Format(text, $"FLOOR {depth}   {slain} SLAIN");
        UiDraw.Text(target, line, middle - (TinyFont.Width(line) / 2), top + 8, UiDraw.Ink);
        if (ready)
        {
            UiDraw.Text(target, Again, middle - (TinyFont.Width(Again) / 2), top + 24, UiDraw.Faint);
        }
    }

    private static Box Scaled(Box box, int ox, int oy) =>
        new(ox + (box.Left / Scale), oy + (box.Top / Scale), Math.Max(ox + (box.Left / Scale), ox + (box.Right / Scale)), Math.Max(oy + (box.Top / Scale), oy + (box.Bottom / Scale)));

    private static void Fill(Framebuffer target, Box box, int ox, int oy, Rgba32 color)
    {
        var scaled = Scaled(box, ox, oy);
        target.FillRect(scaled.Left, scaled.Top, scaled.Width, scaled.Height, color);
    }
}
