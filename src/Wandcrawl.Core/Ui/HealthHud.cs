using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Ui;

/// <summary>The Wizard's Health in the top left corner: one Heart for every two points, full, half or empty.</summary>
public sealed class HealthHud(UiArt art)
{
    public const int Margin = 6;

    /// <summary>Health points in one Heart; a half Heart shows one.</summary>
    public const int PointsPerHeart = 2;

    private const int Step = 10;

    /// <summary>The screen rectangle the Hearts of <paramref name="max"/> Health cover.</summary>
    public static Box Covers(int max) => new(0, 0, (2 * Margin) + (((max + PointsPerHeart - 1) / PointsPerHeart) * Step), (2 * Margin) + 8);

    private readonly int[] _hearts = [art.Atlas.IndexOf(SpriteNames.HeartEmpty), art.Atlas.IndexOf(SpriteNames.HeartHalf), art.Atlas.IndexOf(SpriteNames.HeartFull)];

    public void Draw(Framebuffer target, Health health)
    {
        for (var i = 0; i < (health.Max + PointsPerHeart - 1) / PointsPerHeart; i++)
        {
            art.DrawAt(target, _hearts[Math.Clamp(health.Points - (PointsPerHeart * i), 0, 2)], Margin + 4 + (i * Step), Margin + 4);
        }
    }
}
