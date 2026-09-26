namespace Wandcrawl.Core.Mods;

/// <summary>A Mod's code: what it registers, called once in Load Order. The base game is one too (<see cref="WandcrawlContent"/>).</summary>
public interface IMod
{
    void Register(ModBuilder builder);
}
