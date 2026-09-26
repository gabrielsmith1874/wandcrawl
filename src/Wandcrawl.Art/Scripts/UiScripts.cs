using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The interface: beveled night-dark panels with gold rivets (plain and gold-rimmed), the sunken
/// well of a bar, the pointer and the minimap's marks (the exit stairs, a Spell on a Pedestal, a
/// guarded Room's skull and the Wizard). Frames are drawn so their middles repeat seamlessly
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
        yield return new Sprite(SpriteNames.MapStairs, Mark(["hhh..", "LLhhh", "MLLLh", "MMMLL"], Palette.Frost), 3, 3);
        yield return new Sprite(SpriteNames.MapSpell, Mark([".h.", "hLh", ".M."], Palette.Arcane), 2, 2);
        yield return new Sprite(SpriteNames.MapFoe, Mark([".hhh.", "hMhMh", ".hhh.", ".L.L."], Palette.Blood), 3, 3);
        yield return new Sprite(SpriteNames.ManaGem, ManaGem(), 3, 3);
        yield return new Sprite(SpriteNames.MapWizard, Mark(["..h..", ".hLh.", "hLMLh", ".hLh.", "..h.."], Palette.Bone), 3, 3);
    }

    /// <summary>A cut blue gem, lit from the top left, a glint on its crown.</summary>
    private static Canvas ManaGem()
    {
        var c = new Canvas(7, 7);
        c.Fill((x, y) => Math.Abs(x - 3) + Math.Abs(y - 3) <= 3, Palette.Frost, (x, y) => 0.85 - (0.09 * (x + y - 3)));
        c.Put(2, 2, Palette.Frost, 1);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A minimap mark stamped from <paramref name="rows"/> in the top three colors of <paramref name="ramp"/> (h lightest), outlined.</summary>
    private static Canvas Mark(string[] rows, Ramp ramp)
    {
        var c = new Canvas(rows[0].Length + 2, rows.Length + 2);
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => ramp[ramp.Count - 1],
            'L' => ramp[ramp.Count - 2],
            _ => ramp[ramp.Count - 3],
        });
        c.Outline(Palette.Outline);
        return c;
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
