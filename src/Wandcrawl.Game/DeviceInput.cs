using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Game;

/// <summary>
/// Maps keyboard, mouse and gamepad to one Tick Input per display frame. Edges are detected here
/// against the previous frame; the shell carries them over frames that run no tick. The pointer follows the
/// mouse, or a pad cursor moved by the right stick once that is used, until the mouse moves again.
/// In play the Aim runs from the Wizard toward the pointer; the right stick aims by its own tilt and
/// puts the pointer, and so the Reticle, that way from the Wizard. DesktopGL reports mouse buttons
/// wherever the pointer is, so they count only while the window has focus, and not until both are up
/// again after it gains it: the click that focuses the window neither casts nor blinks.
/// </summary>
public sealed class DeviceInput
{
    private const float StickThreshold = 0.2f;

    /// <summary>Framebuffer cells per second the pad cursor moves at full tilt.</summary>
    private const float PadCursorSpeed = 240f;

    /// <summary>How far from the Wizard the right stick puts the pointer while it aims, in framebuffer cells; as far as Core's scenes draw the Reticle.</summary>
    private const float PadAimReach = 56f;

    private const float TriggerThreshold = 0.35f;

    private KeyboardState _keys;
    private MouseState _mouse;
    private GamePadState _pad;
    private bool _padCursor;
    private Vector2 _cursor = new(Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);
    private bool _held;
    private bool _mouseBlocked = true;
    private short _aim;

    /// <param name="world">Where the world framebuffer is drawn in the window, for pointer mapping.</param>
    /// <param name="seconds">Real time since the last sample, which the pad cursor moves by.</param>
    /// <param name="menu">Whether the Pause Menu is open, where the pad's B goes back as Pause does.</param>
    /// <param name="editing">Whether a screen that takes the pointer is open (`IPlayScene.Editing`), where the right stick moves the pad cursor and the pad's B closes it.</param>
    /// <param name="origin">Where the Wizard's Wand floats round on the last frame, in framebuffer cells: what the Aim is measured from.</param>
    /// <param name="active">Whether the window has focus.</param>
    public TickInput Sample(Rectangle world, double seconds, bool menu, bool editing, (int X, int Y) origin, bool active)
    {
        var keys = Keyboard.GetState();
        var mouse = Mouse.GetState();
        _mouseBlocked = !active || (_mouseBlocked && (mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed));
        if (_mouseBlocked)
        {
            mouse = new MouseState(mouse.X, mouse.Y, mouse.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        }

        var pad = GamePad.GetState(PlayerIndex.One);

        var (moveX, moveY) = Move(keys, pad);
        var actions = InputActions.None;
        if (KeyEdge(keys, Keys.Enter) || KeyEdge(keys, Keys.Space) || PadEdge(pad, Buttons.A))
        {
            actions |= InputActions.Confirm;
        }

        // Space both confirms and blinks: in play a confirm does nothing, on the menus and the editing screen no Blink can run, and the Game Over screen and a Boss Intro take Space as a Blink.
        var trigger = pad.Triggers.Left > TriggerThreshold && _pad.Triggers.Left <= TriggerThreshold;
        if (KeyEdge(keys, Keys.Space) || (mouse.RightButton == ButtonState.Pressed && _mouse.RightButton != ButtonState.Pressed) || trigger || PadEdge(pad, Buttons.LeftShoulder))
        {
            actions |= InputActions.Dodge;
        }

        if (KeyEdge(keys, Keys.Escape) || PadEdge(pad, Buttons.Start) || (menu && PadEdge(pad, Buttons.B)))
        {
            actions |= InputActions.Pause;
        }

        if (KeyEdge(keys, Keys.M) || PadEdge(pad, Buttons.Y))
        {
            actions |= InputActions.Map;
        }

        if (KeyEdge(keys, Keys.Tab) || PadEdge(pad, Buttons.Back) || (editing && !menu && PadEdge(pad, Buttons.B)))
        {
            actions |= InputActions.Edit;
        }

        var mousePointer = new Vector2(
            (mouse.X - world.X) * (float)Framebuffer.WorldWidth / Math.Max(1, world.Width),
            (mouse.Y - world.Y) * (float)Framebuffer.WorldHeight / Math.Max(1, world.Height));
        var stick = pad.ThumbSticks.Right;
        var from = new Vector2(origin.X + 0.5f, origin.Y + 0.5f);
        if (stick.Length() > StickThreshold && !menu && !editing)
        {
            // Stick up is +Y in MonoGame; the simulation's +Y is down.
            _aim = (short)IntMath.Angle((int)(stick.X * 4096), (int)(-stick.Y * 4096));
            _cursor = from + (Vector2.Normalize(new Vector2(stick.X, -stick.Y)) * PadAimReach);
            _padCursor = true;
        }
        else if (stick.Length() > StickThreshold)
        {
            _cursor = (_padCursor ? _cursor : mousePointer) + (new Vector2(stick.X, -stick.Y) * PadCursorSpeed * (float)Math.Min(seconds, 0.1));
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
        var toward = mousePointer - from;
        if (!_padCursor && toward.LengthSquared() >= 1)
        {
            _aim = (short)IntMath.Angle((int)(toward.X * 64), (int)(toward.Y * 64));
        }

        // The pad's A both confirms and presses the pointer, so it drags with the pad cursor.
        var held = mouse.LeftButton == ButtonState.Pressed || pad.IsButtonDown(Buttons.A);
        actions |= held ? InputActions.PointerHeld : InputActions.None;
        actions |= held && !_held ? InputActions.PointerPressed : InputActions.None;
        actions |= !held && _held ? InputActions.PointerReleased : InputActions.None;

        if (mouse.LeftButton == ButtonState.Pressed || pad.Triggers.Right > TriggerThreshold)
        {
            actions |= InputActions.Cast;
        }

        (_keys, _mouse, _pad, _held) = (keys, mouse, pad, held);
        return new TickInput(moveX, moveY, (short)pointerX, (short)pointerY, actions, _aim);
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
