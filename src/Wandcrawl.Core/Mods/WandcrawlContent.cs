using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Mods;

/// <summary>The base game as the Mod <see cref="NamespacedId.Base"/>.</summary>
public sealed class WandcrawlContent : IMod
{
    public void Register(ModBuilder builder)
    {
        SceneFactory.Register(builder);
        BaseSpells.Register(builder);
        RoomKind.Register(builder);
        EnemyKind.Register(builder);
        Calamity.Register(builder);
        WandUpgrade.Register(builder);
    }
}
