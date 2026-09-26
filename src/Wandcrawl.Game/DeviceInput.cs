using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Game;

/// <summary>
/// Maps keyboard, mouse and gamepad to one Tick Input per display frame. Edges are detected here
/// against the previous frame; the shell carries them over frames that run no tick. The pointer follows the
/// mouse, or a pad cursor moved by the right stick once that is used, until the mouse moves again.
/// </summary>
public sealed class DeviceInput
{
    private const float StickThreshold = 0.2f;

    /// <summary>Framebuffer cells per second the pad cursor moves at full tilt.</summary>
    private const float PadCursorSpeed = 240f;

    private KeyboardState _keys;
    private MouseState _mouse;
    private GamePadState _pad;
    private bool _padCursor;
    private Vector2 _cursor = new(Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);
    private bool _held;

    /// <param name="world">Where the world framebuffer is drawn in the window, for pointer mapping.</param>
    /// <param name="seconds">Real time since the last sample, which the pad cursor moves by.</param>
    /// <param name="menu">Whether the Pause Menu is open, where the pad's B goes back as Pause does.</param>
    public TickInput Sample(Rectangle world, double seconds, bool menu)
    {
        var keys = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var pad = GamePad.GetState(PlayerIndex.One);

        var (moveX, moveY) = Move(keys, pad);
        var actions = InputActions.None;
        if (KeyEdge(keys, Keys.Enter) || KeyEdge(keys, Keys.Space) || PadEdge(pad, Buttons.A))
        {
            actions |= InputActions.Confirm;
        }

        if (KeyEdge(keys, Keys.Escape) || PadEdge(pad, Buttons.Start) || (menu && PadEdge(pad, Buttons.B)))
        {
            actions |= InputActions.Pause;
        }

        var mousePointer = new Vector2(
            (mouse.X - world.X) * (float)Framebuffer.WorldWidth / Math.Max(1, world.Width),
            (mouse.Y - world.Y) * (float)Framebuffer.WorldHeight / Math.Max(1, world.Height));
        var aim = pad.ThumbSticks.Right;
        if (aim.Length() > StickThreshold)
        {
            _cursor = (_padCursor ? _cursor : mousePointer) + (new Vector2(aim.X, -aim.Y) * PadCursorSpeed * (float)Math.Min(seconds, 0.1));
            _padCursor = true;
        }
        else if (mouse.Position != _mouse.Position)
        {
            _padCursor = false;
        }

        var pointer = _padCursor ? _cursor : mousePointer;
        var pointerX = Math.Clamp((int)pointer.X, 0, Framebuffer.WorldWidth - 1);
        var pointerY = Math.Clamp((int)pointer.Y, 0, Framebuffer.WorldHeight - 1);
        _cursor = new Vector2(pointerX, pointerY);

        // The pad's A both confirms and presses the pointer, so it drags with the pad cursor.
        var held = mouse.LeftButton == ButtonState.Pressed || pad.IsButtonDown(Buttons.A);
        actions |= held ? InputActions.PointerHeld : InputActions.None;
        actions |= held && !_held ? InputActions.PointerPressed : InputActions.None;
        actions |= !held && _held ? InputActions.PointerReleased : InputActions.None;

        (_keys, _mouse, _pad, _held) = (keys, mouse, pad, held);
        return new TickInput(moveX, moveY, (short)pointerX, (short)pointerY, actions);
    }

    private static (sbyte X, sbyte Y) Move(KeyboardState keys, GamePadState pad)
    {
        var stick = pad.ThumbSticks.Left;
        if (stick.Length() > StickThreshold)
        {
            // Stick up is +Y in MonoGame; the simulation's +Y is down.
            return (ToAxis(stick.X), ToAxis(-stick.Y));
        }

        var x = (Down(keys, pad, Keys.D, Keys.Right, Buttons.DPadRight) ? 1 : 0) - (Down(keys, pad, Keys.A, Keys.Left, Buttons.DPadLeft) ? 1 : 0);
        var y = (Down(keys, pad, Keys.S, Keys.Down, Buttons.DPadDown) ? 1 : 0) - (Down(keys, pad, Keys.W, Keys.Up, Buttons.DPadUp) ? 1 : 0);
        return ((sbyte)(x * TickInput.MoveMax), (sbyte)(y * TickInput.MoveMax));
    }

    private static sbyte ToAxis(float value) => (sbyte)Math.Clamp((int)MathF.Round(value * TickInput.MoveMax), -TickInput.MoveMax, TickInput.MoveMax);

    private static bool Down(KeyboardState keys, GamePadState pad, Keys a, Keys b, Buttons button) =>
        keys.IsKeyDown(a) || keys.IsKeyDown(b) || pad.IsButtonDown(button);

    private bool KeyEdge(KeyboardState keys, Keys key) => keys.IsKeyDown(key) && !_keys.IsKeyDown(key);

    private bool PadEdge(GamePadState pad, Buttons button) => pad.IsButtonDown(button) && !_pad.IsButtonDown(button);
}
