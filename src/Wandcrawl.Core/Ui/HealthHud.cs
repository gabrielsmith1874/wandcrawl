using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Ui;

/// <summary>The Wizard's Health in the top left corner, one Heart for every two points, full, half or empty, and its Gold under the Hearts.</summary>
public sealed class HealthHud(UiArt art)
{
    public const int Margin = 6;

    /// <summary>Health points in one Heart; a half Heart shows one.</summary>
    public const int PointsPerHeart = 2;

    private const int Step = 10;

    // The row the Gold shows on, under the Hearts.
    private const int GoldRow = Margin + 14;

    /// <summary>The screen rectangle the Hearts of <paramref name="max"/> Health and the Gold under them cover.</summary>
    public static Box Covers(int max) => new(0, 0, (2 * Margin) + (((max + PointsPerHeart - 1) / PointsPerHeart) * Step), GoldRow + 8 + Margin);

    private readonly int[] _hearts = [art.Atlas.IndexOf(SpriteNames.HeartEmpty), art.Atlas.IndexOf(SpriteNames.HeartHalf), art.Atlas.IndexOf(SpriteNames.HeartFull)];
    private readonly int _coin = art.Atlas.IndexOf(SpriteNames.Coin(0));

    public void Draw(Framebuffer target, Health health, int gold)
    {
        for (var i = 0; i < (health.Max + PointsPerHeart - 1) / PointsPerHeart; i++)
        {
            art.DrawAt(target, _hearts[Math.Clamp(health.Points - (PointsPerHeart * i), 0, 2)], Margin + 4 + (i * Step), Margin + 4);
        }

        art.DrawAt(target, _coin, Margin + 4, GoldRow + 4);
        Span<char> text = stackalloc char[12];
        var line = UiDraw.Format(text, $"{gold}");
        UiDraw.Text(target, line, Margin + 11, GoldRow + 2, UiDraw.Gold);
    }
}
