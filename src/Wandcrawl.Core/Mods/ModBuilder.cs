namespace Wandcrawl.Core.Mods;

/// <summary>
/// What one Mod registers through: every Registry of the <see cref="Content"/> being built. Entries it
/// registers must carry its id (<see cref="Mod"/>); it may replace or exclude anyone's.
/// </summary>
public sealed class ModBuilder
{
    internal ModBuilder(Content content, string mod)
    {
        Content = content;
        Mod = mod;
    }

    /// <summary>The id of the Mod registering, the namespace of what it adds.</summary>
    public string Mod { get; }

    /// <summary>The Content being built, not yet frozen; what earlier Mods registered can be read from it.</summary>
    public Content Content { get; }

    /// <summary><paramref name="name"/> in this Mod's namespace.</summary>
    public NamespacedId Id(string name) => new(Mod, name);
}
