using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Game;

/// <summary>The fixed device script of a smoke run, one Tick Input per frame: walk a square round the Room, wobbling.</summary>
internal static class SmokeInput
{
    private const int SideFrames = 75;

    private static readonly (sbyte X, sbyte Y)[] Sides = [(TickInput.MoveMax, 0), (0, TickInput.MoveMax), (-TickInput.MoveMax, 0), (0, -TickInput.MoveMax)];

    public static TickInput At(long frame)
    {
        var (x, y) = Sides[(int)(frame / SideFrames % Sides.Length)];
        var wobble = (sbyte)(frame / 15 % 2 == 0 ? 30 : -30);
        return new TickInput(x == 0 ? wobble : x, y == 0 ? wobble : y, 240, 135, InputActions.None);
    }
}
