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
/// The Wand editing screen's state, stepped by Tick Inputs: whether it is open, the slot highlighted
/// (a place, a Socket, an open Payload Socket, or the drop well), the Spell picked up, and why it last
/// refused to open. Keys or the stick move the highlight to the nearest slot that way, and Confirm picks
/// a Spell up and puts it down, combining it with the same Spell there, else swapping it with what was there when each fits; the pointer drags a
/// Spell, or clicks it up and clicks it down. A Spell put in the drop well leaves the Wand, and a Projectile leaving a place drops the
/// Modifiers of the Sockets its Rank opened. One staff holds <see cref="PerRow"/> places, each with at most <see cref="Wand.MaxSockets"/>
/// Sockets in two columns of two; the screen has room for one staff, so a larger Capacity needs a new layout. Simulation
/// state: its changes reach the Wand, so it is hashed, and its scene holds the world still while it is
/// open (a Standstill, ADR 0006).
/// </summary>
public sealed class WandEditor : IStateHashed
{
    /// <summary>Ticks a refusal stays on screen.</summary>
    public const int RefusalTicks = 120;

    public const int PanelWidth = 456;
    public const int PanelLeft = (Framebuffer.WorldWidth - PanelWidth) / 2;

    /// <summary>The side of a place's gem setting and of a Socket.</summary>
    public const int Gem = 22;

    public const int Socket = 16;

    /// <summary>The step from a Socket to what hangs next below it: another Socket or its Payload Socket.</summary>
    public const int SocketPitch = 24;

    /// <summary>The step from a place's first column of Sockets to its second: close, so it reads as the same place's and not the next.</summary>
    public const int ColumnStep = 21;

    /// <summary>The Sockets in each column under a gem.</summary>
    public const int PerColumn = 2;

    /// <summary>The step from one place to the next along the staff, and the places on one staff.</summary>
    public const int Pitch = 46;

    public const int PerRow = 8;

    /// <summary>The height of the band under the staves where the tooltip shows.</summary>
    public const int TooltipBand = 76;

    /// <summary>Where the first staff's gems start: under the title and the Wand Stats.</summary>
    public const int StaffOffset = 76;

    private const int StickThreshold = TickInput.MoveMax / 2;

    private (int X, int Y) _last;
    private (int X, int Y) _pointer = (-1, -1);

    public bool IsOpen { get; private set; }

    /// <summary>The slot highlighted; <see cref="Well"/> for the drop well.</summary>
    public int Highlight { get; private set; }

    /// <summary>The slot whose Spell is picked up, or -1.</summary>
    public int Held { get; private set; } = -1;

    /// <summary>Whether the Spell held is dragged by the pointer, to be put down where it is released.</summary>
    public bool Dragging { get; private set; }

    /// <summary>Why the screen last refused to open, shown for <see cref="RefusedTicks"/> more ticks.</summary>
    public EditRefusal Refused { get; private set; }

    public int RefusedTicks { get; private set; }

    /// <summary>The Spells the last tick dropped from the Wand, with their Ranks, for the scene to lay at the Wizard's feet.</summary>
    public IReadOnlyList<RankedSpell> Dropped { get; private set; } = [];

    /// <summary>The sound the last tick made, if any. Output only, never read back.</summary>
    public SoundCue? Sound { get; private set; }

    /// <summary>The index of the drop well: one past the Wand's last slot.</summary>
    public static int Well(Wand wand) => wand.Slots.Count;

    /// <summary>The height of the panel for <paramref name="wand"/>: a staff per row of places, and the band for the tooltip.</summary>
    public static int PanelHeight(Wand wand) => StaffOffset + (Rows(wand) * RowHeight) + TooltipBand + 18;

    public static int PanelTop(Wand wand) => (Framebuffer.WorldHeight - PanelHeight(wand)) / 2;

    /// <summary>The top of staff <paramref name="row"/>'s gems.</summary>
    public static int StaffTop(Wand wand, int row) => PanelTop(wand) + StaffOffset + (row * RowHeight);

    /// <summary>The top of the band under the staves where the tooltip shows.</summary>
    public static int TooltipTop(Wand wand) => StaffTop(wand, Rows(wand)) + 2;

    /// <summary>The left of the first gem of a staff: the staves are centered, the drop well to their right.</summary>
    public static int StaffLeft(Wand wand) => PanelLeft + 20 + Math.Max(0, (PanelWidth - 96 - (Math.Min(PerRow, wand.Places.Count) * Pitch)) / 2);

    /// <summary>The box of slot <paramref name="slot"/> of <paramref name="wand"/> (or of the drop well), its top-left corner and side.</summary>
    public static (int X, int Y, int Size) SlotBox(int slot, Wand wand)
    {
        if (slot >= wand.Slots.Count)
        {
            return (PanelLeft + PanelWidth - 16 - Gem, StaffTop(wand, 0), Gem);
        }

        var place = wand.PlaceOf(slot);
        var (x, y) = (StaffLeft(wand) + (place % PerRow * Pitch), StaffTop(wand, place / PerRow));
        if (wand.KindOf(slot) == SlotKind.Place)
        {
            return (x, y, Gem);
        }

        var (column, row) = Hang(slot, wand);
        return (x + ((Gem - Socket) / 2) + (column * ColumnStep), y + Gem + 8 + (row * SocketPitch), Socket);
    }

    /// <summary>
    /// Where a Socket or Payload Socket hangs under its place: in the column under the gem (0) for its first
    /// <see cref="PerColumn"/> Sockets, or beside it (1) for the rest, and its row down. A Trigger's Payload Socket hangs
    /// just below it, and the Socket below it in its column one row lower.
    /// </summary>
    public static (int Column, int Row) Hang(int slot, Wand wand)
    {
        var (place, socket) = (wand.PlaceOf(slot), wand.SocketIndex(slot));
        var column = socket / PerColumn;
        var row = socket % PerColumn;
        for (var above = socket - row; above < socket; above++)
        {
            row += wand.IsOpen(wand.PayloadSlot(place, above)) ? 1 : 0;
        }

        return (column, row + (wand.KindOf(slot) == SlotKind.Payload ? 1 : 0));
    }

    public static (int X, int Y) SlotCenter(int slot, Wand wand)
    {
        var (x, y, size) = SlotBox(slot, wand);
        return (x + (size / 2), y + (size / 2));
    }

    /// <summary>Whether slot <paramref name="slot"/> (or the drop well) shows: a Payload Socket only while its Socket holds a Trigger.</summary>
    public static bool Shows(int slot, Wand wand) => slot >= wand.Slots.Count || wand.IsOpen(slot);

    /// <summary>The slot shown (or the drop well) under framebuffer Cell (x, y), or -1.</summary>
    public static int SlotUnder(int x, int y, Wand wand)
    {
        for (var slot = 0; slot <= wand.Slots.Count; slot++)
        {
            var (left, top, size) = SlotBox(slot, wand);
            if (Shows(slot, wand) && x >= left && x < left + size && y >= top && y < top + size)
            {
                return slot;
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
        (Dropped, Sound) = ([], null);
        RefusedTicks = Math.Max(0, RefusedTicks - 1);
        var move = (Axis(input.MoveX), Axis(input.MoveY));
        var stepped = (move.Item1 != _last.X ? move.Item1 : 0, move.Item2 != _last.Y ? move.Item2 : 0);
        _last = move;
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

        if (!Shows(Highlight, wand))
        {
            Highlight = wand.OwnerOf(Highlight);
        }

        if (stepped != (0, 0) && Nearest(wand, Highlight, stepped) is var next and >= 0)
        {
            (Highlight, Sound) = (next, SoundCue.MenuMove);
        }

        var pointer = ((int)input.PointerX, (int)input.PointerY);
        var under = SlotUnder(pointer.Item1, pointer.Item2, wand);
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

            // Released where it was picked up, it was a click: the Spell stays held for a click to put it down.
            if (under != Held && (under < 0 || !PutDown(wand, under)))
            {
                (Held, Sound) = (-1, Sound ?? SoundCue.Click);
            }
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add((IsOpen ? 1 : 0) | (Dragging ? 2 : 0));
        hasher.Add(Highlight);
        hasher.Add(Held);
        hasher.Add(_last.X);
        hasher.Add(_last.Y);
        hasher.Add(_pointer.X);
        hasher.Add(_pointer.Y);
        hasher.Add((int)Refused);
        hasher.Add(RefusedTicks);
    }

    private static int Axis(int value) => value >= StickThreshold ? 1 : value <= -StickThreshold ? -1 : 0;

    private static int Rows(Wand wand) => Math.Max(1, (wand.Places.Count + PerRow - 1) / PerRow);

    /// <summary>A staff's height: its gems and the tallest column any place can have, its Sockets and a Payload Socket, so no edit moves the screen.</summary>
    private const int RowHeight = Gem + 6 + ((PerColumn + 1) * SocketPitch);

    /// <summary>The slot shown nearest <paramref name="from"/> in direction <paramref name="way"/>, straying sideways costing double, or -1.</summary>
    private static int Nearest(Wand wand, int from, (int X, int Y) way)
    {
        var (fx, fy) = SlotCenter(from, wand);
        var (best, bestScore) = (-1, int.MaxValue);
        for (var slot = 0; slot <= wand.Slots.Count; slot++)
        {
            if (slot == from || !Shows(slot, wand))
            {
                continue;
            }

            var (x, y) = SlotCenter(slot, wand);
            var (along, across) = (((x - fx) * way.X) + ((y - fy) * way.Y), Math.Abs(((x - fx) * way.Y) - ((y - fy) * way.X)));
            if (along > 0 && along + (2 * across) < bestScore)
            {
                (best, bestScore) = (slot, along + (2 * across));
            }
        }

        return best;
    }

    /// <summary>Picks up the Spell at <paramref name="slot"/>, if there is one; the drop well and empty slots hold nothing.</summary>
    private bool PickUp(Wand wand, int slot)
    {
        if (slot >= wand.Slots.Count || wand.Slots[slot] is null)
        {
            return false;
        }

        (Held, Sound) = (slot, SoundCue.Click);
        return true;
    }

    /// <summary>
    /// Puts the Spell held down at <paramref name="slot"/>: onto the same Spell of the same Rank it combines them, else it swaps
    /// with what is there, or it drops in the drop well. When either would not fit where it goes, nothing moves, the Spell stays
    /// held and the refusal sounds. Modifiers in Sockets a Projectile closed as it left drop too.
    /// </summary>
    private bool PutDown(Wand wand, int slot)
    {
        var combined = false;
        if (slot >= wand.Slots.Count)
        {
            Dropped = wand.Take(Held);
        }
        else if (slot != Held && !(combined = wand.Combine(Held, slot)) && !wand.Swap(Held, slot))
        {
            Sound = SoundCue.Refused;
            return false;
        }
        else if (combined)
        {
            Dropped = [.. wand.Spilled];
        }

        (Held, Dragging, Highlight, Sound) = (-1, false, slot, combined ? SoundCue.SpellFound : SoundCue.Click);
        return true;
    }
}
