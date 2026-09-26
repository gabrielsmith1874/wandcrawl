using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How the Floor's Doors look: an iron gate over every shut Door's slab, across its doorway or along it,
/// and on a locked one the red sigil that seals it, glowing and pulsing. An open Door shows only its
/// doorway. Presentation only.
/// </summary>
internal sealed class DoorView(SpriteAtlas atlas)
{
    // Doors this far outside the view are skipped.
    private const int Reach = 64;
    private const int GateDeep = 12;

    private static readonly Rgba32 SealLight = new(230, 60, 60);

    private readonly int _across = atlas.IndexOf(SpriteNames.DoorAcross);
    private readonly int _along = atlas.IndexOf(SpriteNames.DoorAlong);
    private readonly int _seal = atlas.IndexOf(SpriteNames.DoorSeal);

    /// <summary>Queues the gates and seals of <paramref name="floor"/>'s shut Doors near the view of <paramref name="camera"/>.</summary>
    public void Queue(WorldRenderer renderer, Floor floor, Camera camera, int width, int height, long tick)
    {
        var plan = floor.Plan;
        for (var i = 0; i < plan.Doors.Count; i++)
        {
            var state = floor.DoorAt(i);
            var door = plan.Doors[i];
            var (cx, cy) = door.Center;
            if (state == DoorState.Open || cx < camera.Left - Reach || cx > camera.Left + width + Reach || cy < camera.Top - Reach || cy > camera.Top + height + Reach)
            {
                continue;
            }

            var across = door.Side is Side.North or Side.South;
            var (x, y) = across ? (door.Opening.Left, cy - (GateDeep / 2)) : (cx - (GateDeep / 2), door.Opening.Top);
            renderer.Sprites.Add(across ? _across : _along, x, y, SpriteLayer.Scenery);
            if (state == DoorState.Locked)
            {
                renderer.Sprites.Add(_seal, cx, cy, SpriteLayer.Scenery);
                renderer.Lights.Add(cx, cy, 18, SealLight, 130 + (4 * Math.Abs((int)(tick % 40) - 20)));
            }
        }
    }
}
