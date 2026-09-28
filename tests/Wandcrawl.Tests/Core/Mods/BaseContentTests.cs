using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core.Mods;

public class BaseContentTests
{
    [Fact]
    public void The_base_game_registers_its_scenes_in_a_fixed_order()
    {
        Assert.Equal([TestPatternScene.Name, MaterialScene.Name, RoomScene.Name, CryptScene.Name, FloorScene.Name, EffectsScene.Name, HubScene.Name, HubScene.PrologueName], Content.Base.SceneNames());
        Assert.All(Content.Base.Scenes.Ids, id => Assert.Equal(NamespacedId.Base, id.Mod));
    }

    [Fact]
    public void The_base_game_registers_its_room_kinds_in_a_fixed_order()
    {
        Assert.Equal(["sunken-bath", "oil-cistern", "frost-hall", "colonnade", "overgrown-court", "gas-bog", "glassworks", "chasm", "steam-baths", "burning-moat", "ossuary", "forge", "cloister", "buried-temple", "collapsed-mine", "conduits", "slag-lakes", "cinder-vault", "brimstone-fissures", "glass-furnace", "sinkholes", "ember-terraces", "firedamp-shaft", "cooled-flows", "basalt-steps", "geyser-field", "slag-channels", "ember-crypt", "frozen-lake", "crystal-grotto", "icefall", "galvanic-pools", "crevasse", "thaw-hearths", "frost-shrine", "steam-springs", "glacier-crypt", "frozen-marsh", "mirror-hall", "meltwater-falls", "dune-sea", "glazing-field", "embalming-hall", "obelisk-court", "burial-pits", "oasis", "collapsed-gallery", "processional", "censer-hall", "canopic-vault", "sun-lenses", "pyre-yard", "switchyard", "quench-pits", "fuel-depot", "anvil-hall", "flooded-dynamo", "glass-kilns", "conductor-hall", "gas-condenser", "cooling-channels", "scrap-heaps", "arc-gallery", "cistern-vault", "spore-marsh", "overgrown-nave", "root-maze", "compost-pits", "fungus-terraces", "drowned-greenhouse", "bloom-fields", "hollow-trunk", "rot-cellar", "mire-pools", "smoldering-thicket", "sinkroot-chasm", "brood-nest", "crucible", "rime-sanctum", "pharaohs-vault", "shop", "dynamo-hall", "blight-garden"], Content.Base.RoomKinds.All.Select(k => k.Id.Key));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.BroodNest))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.Crucible))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.RimeSanctum))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.PharaohsVault))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.Shop))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.DynamoHall))));
        Assert.True(Content.Base.RoomKinds.IsExcluded(Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.BlightGarden))));
        Assert.Contains(Content.Base.RoomKinds.All, k => k.Quiet);
    }

    [Fact]
    public void Every_play_scene_the_shell_can_start_is_registered()
    {
        foreach (var scene in (string[])[RoomScene.Name, FloorScene.Name, HubScene.Name, HubScene.PrologueName])
        {
            using var host = new SimulationHost(Content.Base.CreateScene(scene, 1));

            Assert.IsAssignableFrom<IPlayScene>(host.Scene);
        }
    }
}
