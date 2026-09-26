
namespace Wandcrawl.Core.Mods;

/// <summary>
/// Builds a <see cref="Content"/>: the base game registers first (<see cref="WandcrawlContent"/>), then
/// each Mod added, in the order added, which is the Load Order. <see cref="Build"/> freezes it.
/// </summary>
public sealed class ContentBuilder
{
    private readonly Content _content = new();
    private bool _built;

    public ContentBuilder() => Load(NamespacedId.Base, new WandcrawlContent());

    /// <summary>Registers what <paramref name="registrar"/> adds, as the Mod <paramref name="mod"/>.</summary>
    public ContentBuilder Add(string mod, IMod registrar)
    {
        if (mod == NamespacedId.Base)
        {
            throw new ArgumentException($"'{mod}' is the base game's id; a Mod needs its own.", nameof(mod));
        }

        return Load(mod, registrar);
    }

    /// <summary>Freezes every Registry and gives the Content. Nothing registers after this.</summary>
    public Content Build()
    {
        EnsureOpen();
        _built = true;
        foreach (var registry in _content.Registries)
        {
            registry.Freeze();
        }

        return _content;
    }

    private ContentBuilder Load(string mod, IMod registrar)
    {
        EnsureOpen();
        if (!NamespacedId.IsName(mod))
        {
            throw new ArgumentException($"'{mod}' is not a mod id: use lowercase letters, digits and hyphens.", nameof(mod));
        }

        if (_content.ModList.Contains(mod))
        {
            throw new ArgumentException($"Mod '{mod}' is already loaded.", nameof(mod));
        }

        SetRegistering(mod);
        try
        {
            registrar.Register(new ModBuilder(_content, mod));
        }
        finally
        {
            SetRegistering(null);
        }

        _content.ModList.Add(mod);
        return this;
    }

    private void SetRegistering(string? mod)
    {
        foreach (var registry in _content.Registries)
        {
            registry.Registering = mod;
        }
    }

    private void EnsureOpen()
    {
        if (_built)
        {
            throw new InvalidOperationException("This Content is built; start a new ContentBuilder to load other Mods.");
        }
    }
}
