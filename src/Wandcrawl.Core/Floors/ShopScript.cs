using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Shop: a small, dry, swept hall of flagstone, its Wares in a row on the Stall north of the middle
/// and the Shopkeeper cowering behind it; banners on the north wall between the torches, crates and
/// barrels stacked along the side walls, candles by them and braziers in the corners. It holds no hazard.
/// The Stall and the Shopkeeper are props, standing in the middle as the Shop's centerpiece; like every
/// prop, they stop no one.
/// </summary>
public sealed class ShopScript : RoomScript
{
    /// <summary>The size of the Shop's Inside, in Cells.</summary>
    public static readonly (int Width, int Height) Size = (288, 176);

    // How far crates, barrels and candles keep from a doorway.
    private const int DoorGap = 12;

    // Where the Shopkeeper cowers from the middle of the Stall: in the gap between the middle two Wares (or beside the middle one), and far enough behind it that its head shows over the counter.
    private const int KeeperAside = Shop.Wares % 2 == 0 ? 0 : Shop.Span / (Shop.Wares - 1);
    private const int KeeperBehind = 14;

    public ShopScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;

        Props.Add(new Prop(PropKind.Stall, cx, cy - Shop.North));
        Props.Add(new Prop(PropKind.Shopkeeper, cx + KeeperAside, cy - Shop.North - KeeperBehind));
        AddCornerBraziers(20);
        AlongNorthWall(PropKind.Torch, 2, 0);
        AlongNorthWall(PropKind.Banner, 4, 0);
        Scatter(PropKind.Crates, 40, 26, 70, 7, (x, y) => ByWall(x, y, 22));
        Scatter(PropKind.Barrel, 43, 22, 55, 5, (x, y) => ByWall(x, y, 22));
        Scatter(PropKind.Candles, 46, 40, 35, 3, (x, y) => ByWall(x, y, 30));
    }

    // Stacked by a wall, but never across a doorway, where it would block the way in.
    private bool ByWall(int x, int y, int reach) =>
        NearWall(x, y, reach) && Shape.Doors.All(d => !Overlap(Box.Around(x, y, x, y, DoorGap), d.Opening.Inset(-DoorGap)));

    protected override Cell Interior(int x, int y) => Cell.Bare(MaterialId.Flagstone, Base);
}
