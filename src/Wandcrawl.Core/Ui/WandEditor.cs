using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Ui;

/// <summary>Why the Wand editing screen did not open.</summary>
public enum EditRefusal : byte
{
    None,

    /// <summary>The Room the Wizard stands in still holds enemies.</summary>
    Enemies,

    /// <summary>The Wizard is not in a Room, such as in a Passage.</summary>
    NotInRoom,
}

/// <summary>
/// The Wand editing screen's state, stepped by Tick Inputs: whether it is open, the place highlighted
/// (the places of the Wand, then the drop well), the Spell picked up, and why it last refused to open.
/// Keys move the highlight left and right and Confirm picks a Spell up and puts it down, swapping it
/// with what was there; the pointer drags a Spell, or clicks it up and clicks it down. A Spell put in
/// the drop well leaves the Wand. Simulation state: its changes reach the Wand, so it is hashed, and
/// its scene holds the world still while it is open (a Standstill, ADR 0006).
/// </summary>
public sealed class WandEditor : IStateHashed
{
    /// <summary>Ticks a refusal stays on screen.</summary>
    public const int RefusalTicks = 120;

    public const int PanelWidth = 320;
    public const int PanelHeight = 172;
    public const int PanelLeft = (Framebuffer.WorldWidth - PanelWidth) / 2;
    public const int PanelTop = (Framebuffer.WorldHeight - PanelHeight) / 2;

    /// <summary>The side of a place's square, and the step from one to the next.</summary>
    public const int Slot = 22;

    public const int Pitch = 24;

    /// <summary>Places on one row; a larger Wand goes on to the next.</summary>
    public const int PerRow = 10;

    public const int SlotsLeft = PanelLeft + 12;
    public const int SlotsTop = PanelTop + 78;

    private const int StickThreshold = TickInput.MoveMax / 2;

    private int _lastX;
    private (int X, int Y) _pointer = (-1, -1);
    public bool IsOpen { get; private set; }

    /// <summary>The place highlighted; <see cref="Well"/> for the drop well.</summary>
    public int Highlight { get; private set; }

    /// <summary>The place whose Spell is picked up, or -1.</summary>
    public int Held { get; private set; } = -1;

    /// <summary>Whether the Spell held is dragged by the pointer, to be put down where it is released.</summary>
    public bool Dragging { get; private set; }

    /// <summary>Why the screen last refused to open, shown for <see cref="RefusedTicks"/> more ticks.</summary>
    public EditRefusal Refused { get; private set; }

    public int RefusedTicks { get; private set; }

    /// <summary>The Spell the last tick dropped from the Wand, for the scene to lay at the Wizard's feet.</summary>
    public SpellId? Dropped { get; private set; }

    /// <summary>The sound the last tick made, if any. Output only, never read back.</summary>
    public SoundCue? Sound { get; private set; }

    /// <summary>The index of the drop well: one past the Wand's last place.</summary>
    public static int Well(Wand wand) => wand.Places.Count;

    /// <summary>The top-left corner of place <paramref name="place"/> of a Wand of <paramref name="capacity"/>, or of the drop well when it is <paramref name="capacity"/>.</summary>
    public static (int X, int Y) SlotAt(int place, int capacity) =>
        place >= capacity
            ? (PanelLeft + PanelWidth - 12 - Slot, SlotsTop)
            : (SlotsLeft + (place % PerRow * Pitch), SlotsTop + (place / PerRow * (Slot + 4)));

    public static (int X, int Y) SlotCenter(int place, int capacity)
    {
        var (x, y) = SlotAt(place, capacity);
        return (x + (Slot / 2), y + (Slot / 2));
    }

    /// <summary>The place (or the drop well) under framebuffer Cell (x, y), or -1.</summary>
    public static int SlotUnder(int x, int y, int capacity)
    {
        for (var place = 0; place <= capacity; place++)
        {
            var (left, top) = SlotAt(place, capacity);
            if (x >= left && x < left + Slot && y >= top && y < top + Slot)
            {
                return place;
            }
        }

        return -1;
    }

    /// <summary>
    /// One tick. Closed, an Edit press opens the screen unless <paramref name="refusal"/> says why not;
    /// open, it takes the keys and the pointer, and an Edit press closes it, putting back any Spell held.
    /// </summary>
    public void Step(in TickInput input, Wand wand, EditRefusal refusal)
    {
        (Dropped, Sound) = (null, null);
        RefusedTicks = Math.Max(0, RefusedTicks - 1);
        var move = input.MoveX >= StickThreshold ? 1 : input.MoveX <= -StickThreshold ? -1 : 0;
        var stepped = move != _lastX ? move : 0;
        _lastX = move;
        var edit = input.Has(InputActions.Edit);
        if (!IsOpen)
        {
            if (edit && refusal != EditRefusal.None)
            {
                (Refused, RefusedTicks, Sound) = (refusal, RefusalTicks, SoundCue.Refused);
            }
            else if (edit)
            {
                (IsOpen, Highlight, Held, Dragging, Sound) = (true, 0, -1, false, SoundCue.MenuOpen);
                (Refused, RefusedTicks, _pointer) = (EditRefusal.None, 0, (input.PointerX, input.PointerY));
            }

            return;
        }

        if (edit)
        {
            (IsOpen, Held, Dragging, Sound) = (false, -1, false, SoundCue.Click);
            return;
        }

        var count = wand.Places.Count + 1;
        if (stepped != 0)
        {
            Highlight = (Highlight + stepped + count) % count;
            Sound = SoundCue.MenuMove;
        }

        var pointer = ((int)input.PointerX, (int)input.PointerY);
        var under = SlotUnder(pointer.Item1, pointer.Item2, wand.Places.Count);
        if (pointer != _pointer && under >= 0)
        {
            Highlight = under;
        }

        _pointer = pointer;

        // The pad's A presses the pointer and confirms at once; off the highlight its resting cursor must not win.
        if (input.Has(InputActions.PointerPressed) && under >= 0 && (under == Highlight || !input.Has(InputActions.Confirm)))
        {
            Highlight = under;
            if (Held >= 0)
            {
                PutDown(wand, under);
            }
            else
            {
                Dragging = PickUp(wand, under);
            }
        }
        else if (input.Has(InputActions.Confirm))
        {
            if (Held >= 0)
            {
                PutDown(wand, Highlight);
            }
            else
            {
                PickUp(wand, Highlight);
            }
        }
        else if (input.Has(InputActions.PointerReleased) && Dragging)
        {
            Dragging = false;
            if (under >= 0 && under != Held)
            {
                PutDown(wand, under);
            }
            else if (under < 0)
            {
                (Held, Sound) = (-1, SoundCue.Click);
            }
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add((IsOpen ? 1 : 0) | (Dragging ? 2 : 0));
        hasher.Add(Highlight);
        hasher.Add(Held);
        hasher.Add(_lastX);
        hasher.Add(_pointer.X);
        hasher.Add(_pointer.Y);
        hasher.Add((int)Refused);
        hasher.Add(RefusedTicks);
    }

    /// <summary>Picks up the Spell at <paramref name="place"/>, if there is one; the drop well and empty places hold nothing.</summary>
    private bool PickUp(Wand wand, int place)
    {
        if (place >= wand.Places.Count || wand.Places[place] is null)
        {
            return false;
        }

        (Held, Sound) = (place, SoundCue.Click);
        return true;
    }

    /// <summary>Puts the Spell held down at <paramref name="place"/>, swapping it with what is there, or drops it in the drop well.</summary>
    private void PutDown(Wand wand, int place)
    {
        if (place >= wand.Places.Count)
        {
            Dropped = wand.Take(Held);
        }
        else
        {
            wand.Swap(Held, place);
        }

        (Held, Dragging, Highlight, Sound) = (-1, false, place, SoundCue.Click);
    }
}
