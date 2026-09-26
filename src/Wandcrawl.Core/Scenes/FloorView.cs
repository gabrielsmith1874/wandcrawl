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
/// found, the Spells still waiting on Pedestals in the Rooms found, locked Doors and the Wizard; a
/// Boss's name and Health bar at the top of the screen; the Floor Cleared screen; and the Game Over screen.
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
        var (ox, oy) = (left + Pad - (area.Left / Scale), top + Pad - (area.Top / Scale));
        foreach (var passage in plan.Passages)
        {
            if (floor.IsDiscovered(passage.From) || floor.IsDiscovered(passage.To))
            {
                Fill(target, passage.Floor, ox, oy, Way);
            }
        }

        foreach (var room in plan.Rooms)
        {
            if (!floor.IsDiscovered(room.Index))
            {
                continue;
            }

            var (here, guarded, exit) = (room.Index == floor.Current, floor.IsGuarded(room.Index), room.Index == plan.Exit);
            Fill(target, room.Inside, ox, oy, guarded ? Guarded : here ? Here : Known);
            var box = Scaled(room.Inside, ox, oy);
            UiDraw.Frame(target, box.Left, box.Top, box.Width, box.Height, here ? UiDraw.Gold : guarded ? UiDraw.Danger : exit ? Exit : UiDraw.Faint);
            var (cx, cy) = room.Inside.Center;
            if (exit)
            {
                (cx, cy) = plan.ShapeOf(room.Index).Stairs.Center;
                art.DrawAt(target, _stairs, ox + (cx / Scale), oy + (cy / Scale));
            }
            else if (guarded)
            {
                art.DrawAt(target, _foe, ox + (cx / Scale), oy + (cy / Scale));
            }
        }

        foreach (var (x, y) in spells)
        {
            if (plan.RoomAt(x, y) is var room and >= 0 && floor.IsDiscovered(room))
            {
                art.DrawAt(target, _spell, ox + (x / Scale), oy + (y / Scale));
            }
        }

        for (var i = 0; i < plan.Doors.Count; i++)
        {
            if (floor.DoorAt(i) == DoorState.Locked)
            {
                var (dx, dy) = plan.Doors[i].Center;
                target.FillRect(ox + (dx / Scale), oy + (dy / Scale), 2, 2, UiDraw.Danger);
            }
        }

        art.DrawAt(target, _wizard, ox + (wizardX / Scale), oy + (wizardY / Scale));
        Span<char> text = stackalloc char[16];
        UiDraw.Text(target, UiDraw.Format(text, $"FLOOR {floor.Depth}"), left + Pad, top + height + (2 * Pad) - 1, UiDraw.Faint);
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
