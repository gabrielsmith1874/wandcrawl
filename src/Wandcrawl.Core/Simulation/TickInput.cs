namespace Wandcrawl.Core.Simulation;

/// <summary>Discrete actions in one Tick Input. Edges fire once; <see cref="PointerHeld"/> holds while the button is down.</summary>
[Flags]
public enum InputActions : ushort
{
    None = 0,
    PointerPressed = 1 << 0,
    PointerReleased = 1 << 1,
    PointerHeld = 1 << 2,

    /// <summary>Accepts what is on screen, such as the highlighted entry of a menu.</summary>
    Confirm = 1 << 3,

    /// <summary>Opens the Pause Menu, or goes back one level in it. The menu takes it; no tick ever sees it (ADR 0006).</summary>
    Pause = 1 << 4,

    /// <summary>The cast input, held: the Wand casts on every tick it is ready.</summary>
    Cast = 1 << 5,

    /// <summary>Opens the Wand editing screen, or closes it.</summary>
    Edit = 1 << 6,

    /// <summary>Starts a Dodge Roll.</summary>
    Dodge = 1 << 7,

    /// <summary>Opens the Travel Map, or closes it.</summary>
    Map = 1 << 8,
}

/// <summary>
/// The abstract player intent for one tick. The simulation sees only this, never devices, so every
/// run can be recorded as an Input Log and replayed exactly.
/// </summary>
/// <param name="MoveX">Horizontal move intent in [-<see cref="MoveMax"/>, <see cref="MoveMax"/>]; positive is right.</param>
/// <param name="MoveY">Vertical move intent in [-<see cref="MoveMax"/>, <see cref="MoveMax"/>]; positive is down.</param>
/// <param name="PointerX">Pointer column in the 480x270 world framebuffer.</param>
/// <param name="PointerY">Pointer row in the 480x270 world framebuffer.</param>
/// <param name="Actions">Edges and held state; a drag is <see cref="InputActions.PointerHeld"/> across ticks while the pointer moves.</param>
/// <param name="Aim">The Aim, in 1/<see cref="Raster.Turns.Whole"/> of a turn: 0 straight up, growing clockwise, so a quarter turn is east.</param>
public readonly record struct TickInput(sbyte MoveX, sbyte MoveY, short PointerX, short PointerY, InputActions Actions, short Aim = 0)
{
    public const int MoveMax = 127;

    /// <summary>No movement and no actions, with the pointer resting at the center of the framebuffer.</summary>
    public static readonly TickInput Idle = new(0, 0, Raster.Framebuffer.WorldWidth / 2, Raster.Framebuffer.WorldHeight / 2, InputActions.None);

    /// <summary>Actions that fire once and must not repeat when one input covers several ticks.</summary>
    public const InputActions Edges = InputActions.PointerPressed | InputActions.PointerReleased | InputActions.Confirm | InputActions.Pause | InputActions.Edit | InputActions.Dodge | InputActions.Map;

    public bool Has(InputActions action) => (Actions & action) == action;

    public TickInput WithoutEdges() => this with { Actions = Actions & ~Edges };
}
