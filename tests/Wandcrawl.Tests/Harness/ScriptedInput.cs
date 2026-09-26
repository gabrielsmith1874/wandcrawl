using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Harness;

/// <summary>A fixed input script that exercises every kind of Tick Input: movement, a confirm, a pointer drag and casting with the Aim sweeping round.</summary>
public static class ScriptedInput
{
    public const int ConfirmFrame = 200;

    /// <summary>The device state a shell would sample on real frame <paramref name="frame"/>.</summary>
    public static TickInput At(int frame)
    {
        var (mx, my) = (frame / 60 % 4) switch
        {
            0 => (127, 0),
            1 => (0, 127),
            2 => (-90, -90),
            _ => (0, -127),
        };

        var actions = frame == ConfirmFrame ? InputActions.Confirm : InputActions.None;
        var dragging = frame is >= 320 and < 400;
        if (dragging)
        {
            actions |= InputActions.PointerHeld;
        }

        actions |= frame == 320 ? InputActions.PointerPressed : frame == 400 ? InputActions.PointerReleased : InputActions.None;
        actions |= frame is >= 100 and < 300 ? InputActions.Cast : InputActions.None;
        var pointerX = (short)(dragging ? 60 + ((frame - 320) * 4) : 0);
        var pointerY = (short)(dragging ? 200 : 0);
        return new TickInput((sbyte)mx, (sbyte)my, pointerX, pointerY, actions, (short)(frame * 23 % 4096));
    }

    public static TickInput[] Ticks(int count) => [.. Enumerable.Range(0, count).Select(At)];
}
