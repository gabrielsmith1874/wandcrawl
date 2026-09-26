using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Scripts;

/// <summary>One Sprite drawn by an Art Script: its name, pixels and pivot (the pixel placed on the Entity's Cell).</summary>
public sealed record Sprite(string Name, Framebuffer Pixels, int PivotX, int PivotY)
{
    public Sprite(string name, Canvas canvas, int pivotX, int pivotY)
        : this(name, canvas.Pixels, pivotX, pivotY)
    {
    }
}
