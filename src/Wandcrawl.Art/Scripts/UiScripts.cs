using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The interface: beveled night-dark panels with gold rivets (plain and gold-rimmed), the sunken
/// well of a bar and the pointer. Frames are drawn so their middles repeat seamlessly
/// (<see cref="UiArt.Frame"/>).
/// </summary>
internal static class UiScripts
{
    public static IEnumerable<Sprite> Draw()
    {
        yield return new Sprite(SpriteNames.Panel, Panel(Palette.Panel, Palette.Gold), 0, 0);
        yield return new Sprite(SpriteNames.PanelGold, Panel(Palette.Panel, Palette.Gold, goldRim: true), 0, 0);
        yield return new Sprite(SpriteNames.BarWell, Well(), 0, 0);
        yield return new Sprite(SpriteNames.Cursor, Cursor(), 0, 0);
    }

    // A tileable 4x4 grain: which pixels of a surface take the next ramp color.
    private static bool Grain(int x, int y) => Bayer.Threshold(x, y) == 3;

    private static Canvas Panel(Ramp fill, Ramp gold, bool goldRim = false)
    {
        const int Size = 16;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var edge = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y));
                Rgba32 color = edge switch
                {
                    0 => Palette.Outline,
                    1 when goldRim => x == 1 || y == 1 ? gold[3] : gold[1],
                    1 => x == 1 || y == 1 ? fill[5] : fill[3],
                    2 => x == 2 || y == 2 ? fill[1] : fill[3],
                    _ => Grain(x, y) ? fill[3] : fill[2],
                };
                c.Set(x, y, color);
            }
        }

        // Gold rivets in the corners.
        foreach (var (x, y) in ((int, int)[])[(2, 2), (Size - 3, 2), (2, Size - 3), (Size - 3, Size - 3)])
        {
            c.Set(x, y, gold[goldRim ? 4 : 2]);
        }

        return c;
    }

    private static Canvas Well()
    {
        const int Size = 6;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var edge = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y));
                c.Set(x, y, edge == 0 ? Palette.Outline : y == Size - 2 || x == Size - 2 ? Palette.Panel[3] : Palette.Panel[0]);
            }
        }

        return c;
    }

    private static Canvas Cursor()
    {
        var c = new Canvas(9, 12);
        string[] rows =
        [
            "h......",
            "hh.....",
            "hLh....",
            "hLLh...",
            "hLLLh..",
            "hLLLMh.",
            "hLLMMMh",
            "hLMhhhh",
            "hMh....",
            "hh.....",
        ];
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => Palette.Bone[4],
            'L' => Palette.Bone[3],
            _ => Palette.Bone[2],
        });
        c.Outline(Palette.Outline);
        return c;
    }
}
