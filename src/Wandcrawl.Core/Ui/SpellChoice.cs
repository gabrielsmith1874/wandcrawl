using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// The Spell Choice's state, stepped by Tick Inputs: a panel for each Starting Spell side by side, the
/// middle one highlighted. The move keys step the highlight and Confirm chooses it; the pointer
/// highlights the panel under it and a click chooses that panel. A confirm that comes with a dodge is
/// Space, mashed from the fight just lost, so it chooses nothing. Once chosen it closes for good.
/// Simulation state, hashed; its scene holds the world still while it is open (a Standstill).
/// </summary>
/// <param name="open">Whether it opens at once; a run given its Deck makes no choice.</param>
public sealed class SpellChoice(int count, bool open = true) : IStateHashed
{
    public const int PanelWidth = 120;
    public const int PanelHeight = 120;
    public const int Gap = 12;
    public const int Top = 72;

    private const int StickThreshold = TickInput.MoveMax / 2;

    private int _lastMove;
    private (int X, int Y) _pointer;

    public int Count => count;

    public bool IsOpen { get; private set; } = open;

    /// <summary>The panel highlighted.</summary>
    public int Highlight { get; private set; } = count / 2;

    /// <summary>The panel chosen on this tick, or -1.</summary>
    public int Chosen { get; private set; } = -1;

    /// <summary>The Sound Cue of this tick's change, if any.</summary>
    public SoundCue? Sound { get; private set; }

    /// <summary>Panel <paramref name="index"/> of <paramref name="count"/> on screen, the row centered in the view.</summary>
    public static Box Panel(int index, int count)
    {
        var left = ((Framebuffer.WorldWidth - (count * PanelWidth) - ((count - 1) * Gap)) / 2) + (index * (PanelWidth + Gap));
        return new Box(left, Top, left + PanelWidth - 1, Top + PanelHeight - 1);
    }

    /// <summary>The panel of <paramref name="count"/> under screen pixel (<paramref name="x"/>, <paramref name="y"/>), or -1.</summary>
    public static int PanelUnder(int count, int x, int y)
    {
        for (var i = 0; i < count; i++)
        {
            if (Panel(i, count).Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    public void Step(in TickInput input)
    {
        (Chosen, Sound) = (-1, null);
        if (!IsOpen)
        {
            return;
        }

        var move = input.MoveX >= StickThreshold ? 1 : input.MoveX <= -StickThreshold ? -1 : 0;
        if (move != _lastMove && move != 0 && Highlight + move is var next && next >= 0 && next < count)
        {
            (Highlight, Sound) = (next, SoundCue.MenuMove);
        }

        _lastMove = move;
        var pointer = ((int)input.PointerX, (int)input.PointerY);
        var under = PanelUnder(count, pointer.Item1, pointer.Item2);
        if (pointer != _pointer && under >= 0 && under != Highlight)
        {
            (Highlight, Sound) = (under, SoundCue.MenuMove);
        }

        _pointer = pointer;

        // The pad's A presses the pointer and confirms at once; off the highlight its resting cursor must not win.
        var confirm = input.Has(InputActions.Confirm) && !input.Has(InputActions.Dodge);
        var chosen = input.Has(InputActions.PointerPressed) && under >= 0 && (under == Highlight || !confirm) ? under
            : confirm ? Highlight
            : -1;
        if (chosen >= 0)
        {
            (IsOpen, Highlight, Chosen, Sound) = (false, chosen, chosen, SoundCue.Click);
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(IsOpen ? 1 : 0);
        hasher.Add(Highlight);
        hasher.Add(_lastMove);
        hasher.Add(_pointer.X);
        hasher.Add(_pointer.Y);
    }
}
