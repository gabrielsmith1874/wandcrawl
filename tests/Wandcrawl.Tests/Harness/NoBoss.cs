using Wandcrawl.Core.Mods;

namespace Wandcrawl.Tests.Harness;

/// <summary>A Mod taking the Boss off Floor <paramref name="depth"/>, so that Floor ends in a plain exit Room.</summary>
internal sealed class NoBoss(int depth) : IMod
{
    /// <summary>The base game with no Boss on Floor <paramref name="depth"/>.</summary>
    public static Content On(int depth) => new ContentBuilder().Add("no-boss", new NoBoss(depth)).Build();

    public void Register(ModBuilder builder)
    {
        var enemies = builder.Content.Enemies;
        enemies.Replace(enemies.All.Single(k => k.BossOf == depth) with { BossOf = null });
    }
}
