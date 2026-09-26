using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;

namespace Wandcrawl.Core.Movement;

/// <summary>Integer fixed-point movement shared by everything that walks or flies.</summary>
internal static class Steering
{
    public const int Sub = Position.SubCells;

    public static int Length(long dx, long dy) => (int)IntMath.Sqrt((dx * dx) + (dy * dy));

    /// <summary>A step of at most <paramref name="speed"/> along (dx, dy); the whole offset when it is shorter.</summary>
    public static (int X, int Y) Toward(long dx, long dy, int speed)
    {
        // Rounding the length up keeps the step within the speed on diagonals.
        var squared = (dx * dx) + (dy * dy);
        var length = IntMath.Sqrt(squared);
        length += length * length < squared ? 1 : 0;
        return length <= speed ? ((int)dx, (int)dy) : ((int)(dx * speed / length), (int)(dy * speed / length));
    }

    /// <summary>Velocity <paramref name="i"/> of a fan of <paramref name="count"/> around (vx, vy), each step one sixth of the speed sideways.</summary>
    public static (int X, int Y) Fan(int vx, int vy, int i, int count, int speed)
    {
        var side = i - ((count - 1) / 2);
        return Toward(vx - (vy * side / 6), vy + (vx * side / 6), speed);
    }

    /// <summary>
    /// A step of exactly <paramref name="speed"/> along (dx, dy), however short, turned by about
    /// <paramref name="degrees"/> (positive turns from +X toward +Y). Integer only: the turn takes
    /// tan(a) as a, close within 30 degrees.
    /// </summary>
    public static (int X, int Y) Turn(long dx, long dy, int degrees, int speed)
    {
        const int Unit = 4096;
        var (ux, uy) = Toward(dx * Unit, dy * Unit, Unit);

        // 17.453 thousandths of a radian per degree.
        var k = degrees * 17_453L / 1000;
        return Toward((ux * 1000L) - (uy * k), (uy * 1000L) + (ux * k), speed);
    }

    public static bool Within(Position a, Position b, int cells)
    {
        long dx = a.X - b.X, dy = a.Y - b.Y, r = (long)cells * Sub;
        return (dx * dx) + (dy * dy) <= r * r;
    }
}
