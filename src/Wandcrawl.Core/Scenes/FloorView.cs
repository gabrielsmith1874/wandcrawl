using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Floor's interface, drawn over the world: the minimap in the top right corner, a window one pixel
/// to every <see cref="Scale"/> Cells that follows the Wizard over the Rooms found so far and the
/// Passages leading from them (dimmed toward Rooms not yet found), with the Floor and the Room the
/// Wizard is in named under it; each Room lit from the top left, the Wizard's framed in gold, a guarded
/// one in red with a skull, the exit in blue with its stairs, the Shop with its coin; the Spells still waiting on Pedestals,
/// locked Doors in red and the Wizard; the Travel Map, the same drawn large, the Room highlighted framed
/// in white and named; a Boss's name and Health bar at the top of the screen; the letterbox and title
/// of a Boss Intro; a Calamity's banner; the Floor Cleared screen; and the Game Over screen.
/// </summary>
internal sealed class FloorView(UiArt art, Registry<RoomKindId, RoomKind> kinds)
{
    /// <summary>Cells to one pixel of the minimap.</summary>
    public const int Scale = 16;

    // The minimap's window onto the Floor, in pixels.
    private const int MiniWidth = 96;
    private const int MiniHeight = 54;

    private const int Margin = 6;
    private const int Pad = 5;

    // Rows of the Travel Map's panel above and below the Rooms.
    private const int Header = 10;
    private const int Footer = 22;

    // A Room's floor, with its lit top-left and shaded bottom-right edges.
    private static readonly (Rgba32 Fill, Rgba32 Lit, Rgba32 Shade) Known = (new(58, 50, 74), new(78, 70, 96), new(38, 32, 50));
    private static readonly (Rgba32 Fill, Rgba32 Lit, Rgba32 Shade) Here = (new(92, 80, 112), new(116, 104, 136), new(64, 54, 80));
    private static readonly (Rgba32 Fill, Rgba32 Lit, Rgba32 Shade) Picked = (new(110, 100, 136), new(140, 130, 164), new(78, 70, 100));
    private static readonly (Rgba32 Fill, Rgba32 Lit, Rgba32 Shade) Guarded = (new(78, 30, 44), new(104, 46, 60), new(52, 18, 30));

    // The dark behind both maps, so Passages stand off the panel.
    private static readonly Rgba32 Well = new(14, 10, 22);
    private static readonly Rgba32 Exit = new(120, 200, 255);
    private static readonly Rgba32 Way = new(46, 38, 60);

    // A Passage toward a Room not yet found.
    private static readonly Rgba32 Unknown = new(32, 26, 44);

    private readonly int _stairs = art.Atlas.IndexOf(SpriteNames.MapStairs);
    private readonly int _spell = art.Atlas.IndexOf(SpriteNames.MapSpell);
    private readonly int _foe = art.Atlas.IndexOf(SpriteNames.MapFoe);
    private readonly int _shop = art.Atlas.IndexOf(SpriteNames.MapShop);
    private readonly int _wizard = art.Atlas.IndexOf(SpriteNames.MapWizard);
    private readonly Framebuffer _mini = new(MiniWidth, MiniHeight);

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
    /// A Boss Intro: letterbox bars <paramref name="bars"/> rows deep, <paramref name="shown"/>/256 of the way in, and the
    /// Boss's <paramref name="name"/> large over the lower bar with its <paramref name="epithet"/> in it, typed out to
    /// <paramref name="title"/>/256 of their letters at full value (a dither would break the small letters up), a
    /// violet rule between them drawn out as the name comes in.
    /// </summary>
    public void DrawIntro(Framebuffer target, string name, string epithet, Rgba32 rule, int shown, int title, int bars = BossIntro.Bars)
    {
        IntroRows = bars * shown / 256;
        target.FillRect(0, 0, target.Width, IntroRows, UiDraw.Shadow);
        target.FillRect(0, target.Height - IntroRows, target.Width, IntroRows, UiDraw.Shadow);
        IntroTitle = new Box(0, 0, -1, -1);
        if (title <= 0)
        {
            return;
        }

        const int Scale = 3;
        var middle = target.Width / 2;
        var top = target.Height - bars - (TinyFont.Height * Scale) - 6;
        var width = TinyFont.Width(name, Scale);
        // A dark band under the name joins the lower bar, so the Room's clutter never shows between its letters.
        // Dark at once, so no letter ever floats without its plate.
        for (var y = top - 10; y < target.Height - IntroRows; y++)
        {
            for (var x = middle - (width / 2) - 8; x < middle + (width / 2) + 8; x++)
            {
                target.Blend(x, y, UiDraw.Shadow, Math.Min(200, title * 4 * 200 / 256));
            }
        }

        var typed = name.AsSpan(0, (name.Length * title + 255) / 256);
        TinyFont.Draw(target, typed, middle - (width / 2) + Scale, top + Scale, UiDraw.Shadow, Scale);
        TinyFont.Draw(target, typed, middle - (width / 2), top, UiDraw.Gold, Scale);
        var half = width * title / 512;
        target.FillRect(middle - half, top + (TinyFont.Height * Scale) + 3, 2 * half, 1, rule);
        var line = TinyFont.Width(epithet);
        TinyFont.Draw(target, epithet.AsSpan(0, (epithet.Length * title + 255) / 256), middle - (line / 2), target.Height - bars + ((bars - TinyFont.Height) / 2), UiDraw.Ink);
        IntroTitle = new Box(middle - (width / 2) - 8, top - 10, middle + (width / 2) + 8, target.Height - 1);
    }

    /// <summary>
    /// A Calamity's banner in the upper third of the screen, clear of the Wizard: its <paramref name="name"/>
    /// large in red on a dark band, a rule of <paramref name="rule"/> under it and its <paramref name="epithet"/>
    /// below, all <paramref name="shown"/>/256 of the way in.
    /// </summary>
    public void DrawCalamity(Framebuffer target, string name, string epithet, Rgba32 rule, int shown)
    {
        const int Scale = 3;
        var middle = target.Width / 2;
        var top = (target.Height / 3) - 20;
        var half = (Math.Max(TinyFont.Width(name, Scale), TinyFont.Width(epithet)) / 2) + 8;
        var bottom = top + (TinyFont.Height * Scale) + 18;
        CalamityBanner = new Box(middle - half, top - 5, middle + half - 1, bottom - 1);
        for (var y = top - 5; y < bottom; y++)
        {
            for (var x = middle - half; x < middle + half; x++)
            {
                target.Blend(x, y, UiDraw.Shadow, shown * 180 / 256);
            }
        }

        var width = TinyFont.Width(name, Scale);
        TinyFont.Draw(target, name, middle - (width / 2) + Scale, top + Scale, UiDraw.Shadow, Scale, shown);
        TinyFont.Draw(target, name, middle - (width / 2), top, UiDraw.Danger, Scale, shown);
        var drawn = width * shown / 512;
        target.FillRect(middle - drawn, top + (TinyFont.Height * Scale) + 3, 2 * drawn, 1, rule);
        TinyFont.DrawCentered(target, epithet, middle, top + (TinyFont.Height * Scale) + 8, UiDraw.Ink, 1, shown);
    }

    /// <summary>The screen rectangle a Calamity's banner covered in the last frame drawn; empty when none showed.</summary>
    public Box CalamityBanner { get; private set; } = new(0, 0, -1, -1);

    /// <summary>Marks that no Calamity's banner showed in this frame.</summary>
    public void HideCalamity() => CalamityBanner = new Box(0, 0, -1, -1);

    /// <summary>Marks that no Boss Intro showed in this frame.</summary>
    public void HideIntro() => (IntroRows, IntroTitle) = (0, new Box(0, 0, -1, -1));

    /// <summary>Marks that no Boss's Health bar showed in this frame.</summary>
    public void HideBossBar() => BossBar = new Box(0, 0, -1, -1);

    /// <param name="spells">Where Spells still wait on Pedestals, in Cells; those in Rooms not yet found are not shown.</param>
    public void DrawMinimap(Framebuffer target, Floor floor, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        var left = target.Width - Margin - MiniWidth - (2 * Pad);
        var top = Margin;
        Hud = new Box(left, top, left + MiniWidth + (2 * Pad) - 1, top + MiniHeight + (2 * Pad) + 7);
        art.Panel(target, Hud.Left, Hud.Top, Hud.Width, Hud.Height);

        // The window follows the Wizard but keeps within the Rooms found and the Wizard, so no side of it shows only the dark.
        var shown = TravelMap.Shown(floor);
        var viewX = Keep(wizardX, Math.Min(shown.Left, wizardX - TravelMap.Stub), Math.Max(shown.Right, wizardX + TravelMap.Stub), MiniWidth * Scale);
        var viewY = Keep(wizardY, Math.Min(shown.Top, wizardY - TravelMap.Stub), Math.Max(shown.Bottom, wizardY + TravelMap.Stub), MiniHeight * Scale);
        _mini.Clear(Well);
        DrawPlan(_mini, floor, Scale, (-(viewX / Scale), -(viewY / Scale)), -1, wizardX, wizardY, spells);
        target.Blit(_mini, 0, 0, MiniWidth, MiniHeight, left + Pad, top + Pad);
        UiDraw.Frame(target, left + Pad - 1, top + Pad - 1, MiniWidth + 2, MiniHeight + 2, UiDraw.Shadow);

        Span<char> text = stackalloc char[16];
        var labelY = top + MiniHeight + (2 * Pad) - 1;
        var depth = UiDraw.Format(text, $"FLOOR {floor.Depth}");
        UiDraw.Text(target, depth, left + Pad, labelY, UiDraw.Gold);
        if (floor.Current >= 0 && kinds[floor.Plan.Rooms[floor.Current].Kind].Name is var name && TinyFont.Width(depth) + TinyFont.Width(name) + 6 <= MiniWidth)
        {
            UiDraw.TextRight(target, name, left + Pad + MiniWidth, labelY, UiDraw.Faint);
        }
    }

    /// <summary>
    /// The Travel Map over the dimmed view: the Rooms found at <see cref="TravelMap.Scale"/>, the Room
    /// highlighted framed in white, what is known of it (or of the Room the Wizard is in), and how to use it.
    /// </summary>
    public void DrawTravelMap(Framebuffer target, Floor floor, TravelMap map, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        const string Hint = "PICK A CLEARED ROOM TO TRAVEL THERE";
        const string None = "NO CLEARED ROOM YET";
        var origin = TravelMap.Origin(floor);
        var content = TravelMap.OnScreen(origin, TravelMap.Shown(floor));

        // What is known of the Room highlighted, or of the Wizard's; the panel widens to hold it.
        Span<char> text = stackalloc char[32];
        var room = map.Highlight >= 0 ? map.Highlight : floor.Current;
        var name = room >= 0 ? kinds[floor.Plan.Rooms[room].Kind].Name : "";
        var about = room < 0 ? "" : room == map.Highlight ? "TRAVEL HERE" : "YOU ARE HERE";
        var waiting = room < 0 ? 0 : SpellsIn(floor.Plan, room, spells);
        var line = waiting > 0 ? UiDraw.Format(text, $"{about}  {waiting} {(waiting == 1 ? "SPELL" : "SPELLS")}")
            : room >= 0 && room == floor.Plan.Exit ? UiDraw.Format(text, $"{about}  STAIRS")
            : room >= 0 && room == floor.Plan.Shop ? UiDraw.Format(text, $"{about}  WARES FOR GOLD")
            : about;

        var width = Math.Max(content.Width, Math.Max(TinyFont.Width(Hint), TinyFont.Width(name) + 8 + TinyFont.Width(line)) + 8);
        var (left, top) = ((target.Width - width) / 2, content.Top - Header);
        UiDraw.Dim(target, 1);
        art.Panel(target, left - Pad, top - Pad, width + (2 * Pad), content.Height + Header + Footer + (2 * Pad));
        Span<char> title = stackalloc char[16];
        UiDraw.Text(target, UiDraw.Format(title, $"FLOOR {floor.Depth}"), left, top, UiDraw.Gold);
        UiDraw.TextRight(target, "MAP", left + width, top, UiDraw.Faint);
        target.FillRect(left, content.Top, width, content.Height, Well);
        UiDraw.Frame(target, left - 1, content.Top - 1, width + 2, content.Height + 2, UiDraw.Shadow);
        DrawPlan(target, floor, TravelMap.Scale, origin, map.Highlight, wizardX, wizardY, spells);

        var infoY = content.Bottom + 7;
        if (room >= 0)
        {
            UiDraw.Text(target, name, left, infoY, room == map.Highlight ? UiDraw.Ink : UiDraw.Gold);
            UiDraw.Text(target, line, left + TinyFont.Width(name) + 8, infoY, UiDraw.Faint);
        }

        if (!AnyReachable(floor))
        {
            UiDraw.Text(target, None, left, infoY + 9, UiDraw.Faint);
        }
        else if (map.Highlight < 0)
        {
            UiDraw.Text(target, Hint, left, infoY + 9, UiDraw.Faint);
        }
    }

    private static bool AnyReachable(Floor floor)
    {
        for (var i = 0; i < floor.Plan.Rooms.Count; i++)
        {
            if (TravelMap.CanReach(floor, i))
            {
                return true;
            }
        }

        return false;
    }

    private void DrawPlan(Framebuffer target, Floor floor, int scale, (int X, int Y) origin, int highlight, int wizardX, int wizardY, IReadOnlyList<(int X, int Y)> spells)
    {
        var plan = floor.Plan;
        var (ox, oy) = origin;

        // Dark outlines first, then the floors over them, so Passages run into their Rooms without a seam.
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < plan.Passages.Count; i++)
            {
                var passage = plan.Passages[i];
                if (Reach(floor, passage) is { } way)
                {
                    var box = Scaled(way, scale, ox, oy);
                    if (pass == 0)
                    {
                        target.FillRect(box.Left - 1, box.Top - 1, box.Width + 2, box.Height + 2, UiDraw.Shadow);
                    }
                    else
                    {
                        DrawWay(target, box, floor.IsDiscovered(passage.From), floor.IsDiscovered(passage.To), passage.Across);
                    }
                }
            }

            for (var i = 0; i < plan.Rooms.Count; i++)
            {
                if (floor.IsDiscovered(i))
                {
                    var box = Scaled(plan.Rooms[i].Inside, scale, ox, oy);
                    if (pass == 0)
                    {
                        target.FillRect(box.Left - 1, box.Top - 1, box.Width + 2, box.Height + 2, UiDraw.Shadow);
                    }
                    else
                    {
                        DrawRoom(target, floor, i, box, i == highlight);
                    }
                }
            }
        }

        // Each Door of a Room found opens its rim onto its Passage; a locked one shows red and thick.
        for (var i = 0; i < plan.Doors.Count; i++)
        {
            var door = plan.Doors[i];
            if (floor.IsDiscovered(door.Room))
            {
                var locked = floor.DoorAt(i) == DoorState.Locked;
                var rim = Rim(Scaled(plan.Rooms[door.Room].Inside, scale, ox, oy), Scaled(door.Opening, scale, ox, oy), door.Side, locked ? 2 : 1);
                target.FillRect(rim.Left, rim.Top, rim.Width, rim.Height, locked ? UiDraw.Danger : Way);
            }
        }

        for (var i = 0; i < plan.Rooms.Count; i++)
        {
            if (!floor.IsDiscovered(i))
            {
                continue;
            }

            if (i == plan.Exit)
            {
                var (sx, sy) = plan.ShapeOf(i).Stairs.Center;
                art.DrawAt(target, _stairs, ox + (sx / scale), oy + (sy / scale));
            }
            else if (floor.IsGuarded(i) || i == plan.Shop)
            {
                var (cx, cy) = plan.Rooms[i].Inside.Center;
                art.DrawAt(target, i == plan.Shop ? _shop : _foe, ox + (cx / scale), oy + (cy / scale));
            }
        }

        for (var i = 0; i < spells.Count; i++)
        {
            var (x, y) = spells[i];
            if (plan.RoomAt(x, y) is var room and >= 0 && floor.IsDiscovered(room))
            {
                art.DrawAt(target, _spell, ox + (x / scale), oy + (y / scale));
            }
        }

        art.DrawAt(target, _wizard, ox + (wizardX / scale), oy + (wizardY / scale));
    }

    /// <summary>A Room found: its floor lit from the top left, and a rim that tells the Room highlighted (white), the Wizard's (gold), a guarded one (red) and the exit (blue).</summary>
    private static void DrawRoom(Framebuffer target, Floor floor, int room, Box box, bool picked)
    {
        var (here, guarded, exit) = (room == floor.Current, floor.IsGuarded(room), room == floor.Plan.Exit);
        var (fill, lit, shade) = guarded ? Guarded : picked ? Picked : here ? Here : Known;
        target.FillRect(box.Left, box.Top, box.Width, box.Height, fill);
        target.FillRect(box.Left, box.Top, box.Width, 1, lit);
        target.FillRect(box.Left, box.Top, 1, box.Height, lit);
        target.FillRect(box.Left, box.Bottom, box.Width, 1, shade);
        target.FillRect(box.Right, box.Top, 1, box.Height, shade);
        Rgba32? rim = picked ? UiDraw.Ink : here ? UiDraw.Gold : guarded ? UiDraw.Danger : exit ? Exit : null;
        if (rim is { } color)
        {
            UiDraw.Frame(target, box.Left, box.Top, box.Width, box.Height, color);
        }
    }

    /// <summary>A Passage on screen; one toward a Room not yet found is dimmed, and its far half dithered into the dark.</summary>
    private static void DrawWay(Framebuffer target, Box box, bool from, bool to, bool across)
    {
        if (from && to)
        {
            target.FillRect(box.Left, box.Top, box.Width, box.Height, Way);
            return;
        }

        target.FillRect(box.Left, box.Top, box.Width, box.Height, Unknown);
        var far = across
            ? from ? box with { Left = (box.Left + box.Right + 1) / 2 } : box with { Right = (box.Left + box.Right) / 2 }
            : from ? box with { Top = (box.Top + box.Bottom + 1) / 2 } : box with { Bottom = (box.Top + box.Bottom) / 2 };
        for (var y = far.Top; y <= far.Bottom; y++)
        {
            for (var x = far.Left + ((far.Left + y) & 1); x <= far.Right; x += 2)
            {
                target.Plot(x, y, Well);
            }
        }
    }

    /// <summary>The Cells a Passage shows: Inside to Inside through both Doors, cut short past a Room found toward one not yet found; null when neither end is found.</summary>
    private static Box? Reach(Floor floor, PassagePlan passage)
    {
        var (from, to) = (floor.IsDiscovered(passage.From), floor.IsDiscovered(passage.To));
        if (!from && !to)
        {
            return null;
        }

        var (a, b) = (floor.Plan.Rooms[passage.From], floor.Plan.Rooms[passage.To]);
        var f = passage.Floor;
        return passage.Across
            ? new Box(from ? a.Inside.Right : b.Bounds.Left - TravelMap.Stub, f.Top, to ? b.Inside.Left : a.Bounds.Right + TravelMap.Stub, f.Bottom)
            : new Box(f.Left, from ? a.Inside.Bottom : b.Bounds.Top - TravelMap.Stub, f.Right, to ? b.Inside.Top : a.Bounds.Bottom + TravelMap.Stub);
    }

    /// <summary>The pixels of a Room's rim <paramref name="box"/> that its Door <paramref name="opening"/> spans on <paramref name="side"/>, <paramref name="depth"/> deep.</summary>
    private static Box Rim(Box box, Box opening, Side side, int depth) => side switch
    {
        Side.North => new Box(opening.Left, box.Top, opening.Right, box.Top + depth - 1),
        Side.South => new Box(opening.Left, box.Bottom - depth + 1, opening.Right, box.Bottom),
        Side.West => new Box(box.Left, opening.Top, box.Left + depth - 1, opening.Bottom),
        _ => new Box(box.Right - depth + 1, opening.Top, box.Right, opening.Bottom),
    };

    /// <summary>The start of a <paramref name="span"/>-Cell window centered on <paramref name="at"/> and kept within [<paramref name="low"/>, <paramref name="high"/>], or centered on them when they are narrower.</summary>
    private static int Keep(int at, int low, int high, int span) =>
        high - low + 1 <= span ? ((low + high + 1) / 2) - (span / 2) : Math.Clamp(at - (span / 2), low, high + 1 - span);

    private static int SpellsIn(FloorPlan plan, int room, IReadOnlyList<(int X, int Y)> spells)
    {
        var count = 0;
        for (var i = 0; i < spells.Count; i++)
        {
            count += plan.RoomAt(spells[i].X, spells[i].Y) == room ? 1 : 0;
        }

        return count;
    }

    public void DrawCleared(Framebuffer target, int depth, int next)
    {
        UiDraw.Dim(target, 2);
        Span<char> text = stackalloc char[24];
        var middle = target.Width / 2;

        // In the upper third, clear of the Wizard, whom the camera keeps near the middle.
        var top = target.Height / 3;
        var line = UiDraw.Format(text, $"FLOOR {depth} CLEARED");
        UiDraw.Text(target, line, middle - (TinyFont.Width(line, 3) / 2), top - 14, UiDraw.Gold, 3);
        line = UiDraw.Format(text, $"DOWN TO FLOOR {next}");
        UiDraw.Text(target, line, middle - (TinyFont.Width(line) / 2), top + 8, UiDraw.Ink);
    }

    /// <summary>The Game Over screen: how far the run got, and once <paramref name="ready"/>, how to try again.</summary>
    public void DrawGameOver(Framebuffer target, int depth, int slain, bool ready)
    {
        Span<char> text = stackalloc char[32];
        DrawRunOver(target, "GAME OVER", UiDraw.Danger, UiDraw.Format(text, $"FLOOR {depth}   {slain} SLAIN"), "CLICK OR PRESS ENTER TO TRY AGAIN", ready);
    }

    /// <summary>The Victory screen: the Floors cleared and the enemies slain, and once <paramref name="ready"/>, how to play again.</summary>
    public void DrawVictory(Framebuffer target, int cleared, int slain, bool ready)
    {
        Span<char> text = stackalloc char[32];
        DrawRunOver(target, "VICTORY", UiDraw.Gold, UiDraw.Format(text, $"{cleared} FLOORS CLEARED   {slain} SLAIN"), "CLICK OR PRESS ENTER TO PLAY AGAIN", ready);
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

}
