namespace Wandcrawl.Core.Mods;

/// <summary>
/// The name of one piece of content: the Mod that registered it and its own name, such as
/// <c>wandcrawl:ember</c>. Both parts are lowercase letters, digits and hyphens.
/// </summary>
public readonly record struct NamespacedId
{
    /// <summary>The id of the base game, the Mod that always registers first.</summary>
    public const string Base = "wandcrawl";

    public NamespacedId(string mod, string name)
    {
        if (!IsName(mod))
        {
            throw new ArgumentException($"'{mod}' is not a mod id: use lowercase letters, digits and hyphens.", nameof(mod));
        }

        if (!IsName(name))
        {
            throw new ArgumentException($"'{name}' is not a content name: use lowercase letters, digits and hyphens.", nameof(name));
        }

        Mod = mod;
        Name = name;
    }

    public string Mod { get; }

    public string Name { get; }

    /// <summary>How the tools and Input Logs name it: the bare name of base content, and the whole id of a Mod's.</summary>
    public string Key => Mod == Base ? Name : ToString();

    /// <summary>The base game's <paramref name="name"/>.</summary>
    public static NamespacedId Of(string name) => new(Base, name);

    /// <summary>Reads <c>mod:name</c>; false for any other text.</summary>
    public static bool TryParse(string? text, out NamespacedId id)
    {
        id = default;
        var colon = text?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (colon < 0 || !IsName(text![..colon]) || !IsName(text[(colon + 1)..]))
        {
            return false;
        }

        id = new NamespacedId(text[..colon], text[(colon + 1)..]);
        return true;
    }

    /// <summary>Reads a <see cref="Key"/>: a bare name is the base game's, anything else a whole id.</summary>
    public static bool TryParseKey(string? key, out NamespacedId id)
    {
        if (IsName(key))
        {
            id = Of(key!);
            return true;
        }

        return TryParse(key, out id);
    }

    /// <summary>Whether <paramref name="text"/> is a valid mod id or content name.</summary>
    public static bool IsName(string? text) =>
        !string.IsNullOrEmpty(text) && text.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    public override string ToString() => Mod + ":" + Name;
}
