using Wandcrawl.Core.Entities;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The world Cell drawn at the framebuffer's top-left pixel. The frame is drawn in whole Cells, so the
/// pixel grid never shimmers; <see cref="SubX"/> and <see cref="SubY"/> say how far past them, in
/// 1/<see cref="Position.SubCells"/> of a Cell, the view really stands, for the shell to shift the
/// upscaled world by (ADR 0007). Headless renders ignore them.
/// </summary>
public readonly record struct Camera(int Left, int Top, int SubX = 0, int SubY = 0)
{
    /// <summary>A camera that puts world Cell (<paramref name="x"/>, <paramref name="y"/>) at the center of a <paramref name="width"/> x <paramref name="height"/> view.</summary>
    public static Camera CenteredOn(int x, int y, int width, int height) => new(x - (width / 2), y - (height / 2));

    /// <summary>A camera centered on <paramref name="at"/>: in whole Cells as <see cref="CenteredOn(int, int, int, int)"/> puts it, with the rest in <see cref="SubX"/> and <see cref="SubY"/>.</summary>
    public static Camera CenteredOn(Position at, int width, int height) =>
        new(at.CellX - (width / 2), at.CellY - (height / 2), at.X & (Position.SubCells - 1), at.Y & (Position.SubCells - 1));

    public int ScreenX(int worldX) => worldX - Left;

    public int ScreenY(int worldY) => worldY - Top;
}
