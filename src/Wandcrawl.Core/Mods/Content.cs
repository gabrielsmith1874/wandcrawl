using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Mods;

/// <summary>
/// Every Registry of one Mod Set, frozen: what a Run, a scene and every system read content from
/// (ADR 0008). Built by a <see cref="ContentBuilder"/>; several may live side by side in one process.
/// </summary>
public sealed class Content
{
    private static readonly Lazy<Content> BaseContent = new(() => new ContentBuilder().Build());

    internal Content()
    {
    }

    /// <summary>
    /// The base game alone, built on first use, for the tools, the shell and tests. Simulation code
    /// never reads it; it is handed the <see cref="Content"/> its scene was made with.
    /// </summary>
    public static Content Base => BaseContent.Value;

    /// <summary>The Mods that registered, in Load Order: <see cref="NamespacedId.Base"/> first.</summary>
    public IReadOnlyList<string> Mods => ModList;

    internal List<string> ModList { get; } = [];

    public Registry<SceneId, SceneDef> Scenes { get; } = new("Scene");

    public Registry<SpellId, SpellDef> Spells { get; } = new("Spell");

    /// <summary>The kinds of Room a Floor is built from.</summary>
    public Registry<RoomKindId, RoomKind> RoomKinds { get; } = new("Room kind");

    /// <summary>The Enemy Kinds Rooms are fought against.</summary>
    public Registry<EnemyKindId, EnemyKind> Enemies { get; } = new("Enemy Kind");

    /// <summary>The Calamities that may strike a guarded Room.</summary>
    public Registry<CalamityId, Calamity> Calamities { get; } = new("Calamity");

    /// <summary>The Wand Upgrades the Shop sells and a Boss leaves.</summary>
    public Registry<WandUpgradeId, WandUpgrade> WandUpgrades { get; } = new("Wand Upgrade");

    /// <summary>The Boss of Floor <paramref name="depth"/>, the first Enemy Kind that names it; null for a Floor without one.</summary>
    public EnemyKindId? BossOf(int depth) => Enemies.Handles.Where(h => Enemies[h].BossOf == depth).Select(h => (EnemyKindId?)h).FirstOrDefault();

    /// <summary>Every Floor some Room kind is rolled on, so a Floor can be built there, shallowest first.</summary>
    public IEnumerable<int> Floors => RoomKinds.Handles.Where(h => !RoomKinds.IsExcluded(h)).Select(h => RoomKinds[h].Floor).Distinct().Order();

    /// <summary>Whether some Room kind is rolled on Floor <paramref name="depth"/>, so a Floor can be built there.</summary>
    public bool HasFloor(int depth) => Floors.Contains(depth);

    /// <summary>
    /// The deepest Floor a run reaches going down from Floor 1 through Floors that all have Room kinds: the run is
    /// won at the foot of its exit stairs. A Floor past one with none is built only when asked for by depth.
    /// </summary>
    public int LastFloor
    {
        get
        {
            var depth = 1;
            while (HasFloor(depth + 1))
            {
                depth++;
            }

            return depth;
        }
    }

    /// <summary>Every Registry, in a fixed order.</summary>
    public IReadOnlyList<IRegistry> Registries => [Scenes, Spells, RoomKinds, Enemies, Calamities, WandUpgrades];
}
