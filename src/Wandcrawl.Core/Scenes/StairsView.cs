using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How the exit stairs look, and the Wizard going down them and coming onto the next Floor. The
/// Stairwell is laid over the stairs' Cells with a stone post at each top corner, only its rim while
/// fire burns on the steps or Materials cover much of them, so what burns or pools there shows; while the stairs lead
/// down, the sigils round its rim pulse and the posts' crystals burn, and while the Boss of its Room
/// lives a red ward bars it, which shatters when the Boss falls. On the Descent the Wizard walks down
/// the steps and out of sight under the front rim as the view closes on the well; on the Arrival the
/// view opens on the Wizard dropping into the start Room, landing in a burst of frost. The view closes and
/// opens as a circle, black outside it. Presentation only.
/// </summary>
internal sealed class StairsView(SpriteAtlas atlas, Effects effects)
{
    /// <summary>Ticks of the Descent, at the start of the Floor Cleared screen's hold, before its words show.</summary>
    public const int DescentTicks = 72;

    /// <summary>Ticks of the Descent the Wizard walks, from where it stepped on the landing to out of sight.</summary>
    public const int WalkTicks = 48;

    /// <summary>Ticks after the Descent starts that the view begins to close, and after the Arrival starts that it is open.</summary>
    public const int CloseFrom = 24;

    public const int OpenTicks = 28;

    /// <summary>Ticks the Wizard falls on the Arrival, and Cells above the ground it falls from.</summary>
    public const int DropTicks = 16;

    // Half the square of the drop's ticks, so the Cells fallen each tick, whole, never shrink.
    public const int DropHeight = DropTicks * DropTicks / 2;

    /// <summary>Cells past the landing the Wizard walks on the Descent: under the front rim, far enough to be gone.</summary>
    public const int WalkBeyond = 30;

    /// <summary>Radius of the view fully open, in pixels: past every corner of the view from anywhere in it.</summary>
    public const int OpenRadius = 560;

    // Ticks each frame of the sigils holds.
    private const int SigilTicks = 8;

    // The posts stand this far out from the well's top corners, on its rim.
    private const int PostOut = 3;

    // Stairs this far outside the view are skipped.
    private const int Reach = 64;
    private const int Sub = Position.SubCells;

    private static readonly Rgba32 GlowLight = LightColors.Dimmed(LightColors.Crystal, 150);
    private static readonly Rgba32 PostLight = LightColors.Dimmed(LightColors.Crystal, 110);

    private readonly int _well = atlas.IndexOf(SpriteNames.StairWell);
    private readonly int _rim = atlas.IndexOf(SpriteNames.StairRim);
    private readonly Cell[] _steps = new Cell[RoomShape.StairsWidth * RoomShape.Steps * RoomShape.StepRows];
    private readonly int _ward = atlas.IndexOf(SpriteNames.StairWard);
    private readonly int _post = atlas.IndexOf(SpriteNames.StairPost);
    private readonly int _postDark = atlas.IndexOf(SpriteNames.StairPostDark);
    private readonly int[] _sigils = [.. Enumerable.Range(0, SpriteNames.StairSigilFrames).Select(f => atlas.IndexOf(SpriteNames.StairSigils(f)))];

    // The Floor followed, and whether its stairs were sealed on the last tick.
    private Floor? _floor;
    private bool _sealed;

    /// <summary>Where the Wizard is drawn <paramref name="elapsed"/> ticks into the Descent from (<paramref name="x"/>, <paramref name="y"/>) on the landing of <paramref name="stairs"/>: walking to the middle and on down past the front rim.</summary>
    public static (int X, int Y) Walked(int elapsed, int x, int y, Box stairs)
    {
        var t = Math.Clamp(elapsed, 0, WalkTicks);
        var (tx, ty) = ((stairs.Left + stairs.Right + 1) / 2, stairs.Bottom + WalkBeyond);
        return (x + ((tx - x) * t / WalkTicks), y + ((ty - y) * t / WalkTicks));
    }

    /// <summary>How far open the view is, out of 256, <paramref name="elapsed"/> ticks into the Descent: open, then closing to nothing by its end.</summary>
    public static int Closing(int elapsed) =>
        256 - (Math.Clamp(elapsed - CloseFrom, 0, DescentTicks - CloseFrom) * 256 / (DescentTicks - CloseFrom));

    /// <summary>How far open the view is, out of 256, <paramref name="age"/> ticks into the Arrival.</summary>
    public static int Opening(long age) => (int)(Math.Clamp(age, 0, OpenTicks) * 256 / OpenTicks);

    /// <summary>Cells above the ground the Wizard is drawn <paramref name="age"/> ticks into the Arrival: falling faster and faster, then down.</summary>
    public static int Drop(long age)
    {
        var fallen = Math.Clamp(age, 0, DropTicks);
        return (int)(DropHeight - (DropHeight * fallen * fallen / (DropTicks * DropTicks)));
    }

    /// <summary>
    /// Follows <paramref name="floor"/> for the tick just stepped: the ward shatters where the exit stairs come
    /// unsealed, and the Wizard at (<paramref name="x"/>, <paramref name="y"/>) lands on the tick
    /// <paramref name="arrival"/> ticks into the Arrival that its drop ends. Returns whether it landed.
    /// </summary>
    public bool Step(Floor floor, long arrival, int x, int y)
    {
        var plan = floor.Plan;
        var shut = floor.IsGuarded(plan.Exit);
        if (floor == _floor && _sealed && !shut)
        {
            var (cx, cy) = plan.ShapeOf(plan.Exit).Stairs.Center;
            effects.Spray(MoteKind.Debris, EffectLook.Of(new Rgba32(200, 50, 60)), cx * Sub, cy * Sub, Sub * 4, 28, 150, 0, Turns.Whole, 40, lift: 70, size: 2);
            effects.Spray(MoteKind.Glint, EffectLook.Crystal, cx * Sub, cy * Sub, Sub * 2, 20, 50, 0, Turns.Whole, 50, lift: 40);
            effects.Burst(EffectLook.Crystal, cx * Sub, cy * Sub, Sub * 4, 26, 16, BurstParts.Ring | BurstParts.Flat, 48, 200);
        }

        (_floor, _sealed) = (floor, shut);
        if (arrival < DropTicks)
        {
            // A trail of frost behind the Wizard as it falls.
            effects.Spray(MoteKind.Glint, EffectLook.Crystal, x * Sub, y * Sub, Drop(arrival) * Sub, 2, 20, 0, Turns.Whole, 24, lift: 20);
        }

        if (arrival != DropTicks)
        {
            return false;
        }

        effects.Burst(EffectLook.Crystal, x * Sub, y * Sub, 0, 18, 14, BurstParts.Ring | BurstParts.Flat, 40, 180);
        effects.Spray(MoteKind.Smoke, EffectLook.Dust, x * Sub, y * Sub, Sub * 2, 12, 70, 0, Turns.Whole, 30, lift: 20, size: 3);
        effects.Spray(MoteKind.Glint, EffectLook.Crystal, x * Sub, y * Sub, Sub * 4, 14, 40, 0, Turns.Whole, 40, lift: 50);
        return true;
    }

    /// <summary>
    /// Queues the Stairwell of <paramref name="floor"/>'s exit Room near the view of <paramref name="camera"/> at
    /// <paramref name="tick"/>: only its rim while <see cref="Covered"/> by <paramref name="layer"/>.
    /// </summary>
    public void Queue(WorldRenderer renderer, Floor floor, Camera camera, int width, int height, long tick, MaterialLayer layer)
    {
        var plan = floor.Plan;
        var stairs = plan.ShapeOf(plan.Exit).Stairs;
        if (stairs.Right < camera.Left - Reach || stairs.Left > camera.Left + width + Reach || stairs.Bottom < camera.Top - Reach || stairs.Top > camera.Top + height + Reach)
        {
            return;
        }

        var shut = floor.IsGuarded(plan.Exit);
        var sprites = renderer.Sprites;
        layer.CopyCells(stairs.Left, stairs.Top, stairs.Width, stairs.Height, _steps);
        sprites.Add(Covered(_steps) ? _rim : _well, stairs.Left, stairs.Top, SpriteLayer.Ground);
        sprites.Add(shut ? _ward : _sigils[tick / SigilTicks % SpriteNames.StairSigilFrames], stairs.Left, stairs.Top, SpriteLayer.Ground);
        sprites.Add(shut ? _postDark : _post, stairs.Left - PostOut, stairs.Top - 1, SpriteLayer.Standing);
        sprites.Add(shut ? _postDark : _post, stairs.Right + PostOut, stairs.Top - 1, SpriteLayer.Standing);
    }

    /// <summary>
    /// Whether the Cells of the steps must show through the Stairwell: fire burns on one, or Materials cover a
    /// quarter of them. A few splashes stay under it, so the steps do not come and go with every drop of oil.
    /// </summary>
    public static bool Covered(ReadOnlySpan<Cell> steps)
    {
        var covered = 0;
        foreach (var cell in steps)
        {
            if (cell.Material == MaterialId.Fire)
            {
                return true;
            }

            covered += cell.IsBare ? 0 : 1;
        }

        return covered * 4 >= steps.Length;
    }

    /// <summary>The glow over the open exit stairs and their posts' crystals: lights that stand still, so the Light Field bakes them.</summary>
    public static void QueueLights(LightList lights, Floor floor)
    {
        var plan = floor.Plan;
        if (floor.IsGuarded(plan.Exit))
        {
            return;
        }

        var stairs = plan.ShapeOf(plan.Exit).Stairs;
        var (x, y) = stairs.Center;
        lights.Field.AddPoint(x, y, 56, GlowLight, 170);
        lights.Field.AddPoint(stairs.Left - PostOut, stairs.Top - 1, 24, PostLight, 130);
        lights.Field.AddPoint(stairs.Right + PostOut, stairs.Top - 1, 24, PostLight, 130);
    }

    /// <summary>A few motes of frost rising from the well of <paramref name="stairs"/>, for a tick of the Descent.</summary>
    public void Mist(Box stairs)
    {
        var (x, y) = ((stairs.Left + stairs.Right + 1) / 2, stairs.Bottom - 2);
        effects.Spray(MoteKind.Glint, EffectLook.Crystal, x * Sub, y * Sub, 0, 2, 30, 0, Turns.Whole / 8, 50, lift: 30);
    }

    /// <summary>
    /// Leaves the view open <paramref name="open"/>/256 round screen pixel (<paramref name="cx"/>, <paramref name="cy"/>):
    /// black outside the circle, dithered at its edge. Nothing at 256.
    /// </summary>
    public static void CloseView(Framebuffer target, int cx, int cy, int open)
    {
        if (open >= 256)
        {
            return;
        }

        var radius = OpenRadius * Math.Max(0, open) / 256;
        var (inner, outer) = ((long)Math.Max(0, radius - 2) * Math.Max(0, radius - 2), (long)radius * radius);
        for (var y = 0; y < target.Height; y++)
        {
            var row = target.Row(y);
            var dy = (long)(y - cy) * (y - cy);
            for (var x = 0; x < row.Length; x++)
            {
                var d = dy + ((long)(x - cx) * (x - cx));
                if (d >= outer || (d >= inner && ((x + y) & 1) == 0))
                {
                    row[x] = Rgba32.Black;
                }
            }
        }
    }
}
