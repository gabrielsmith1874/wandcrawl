using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Wandcrawl.Core.Mods;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Architecture;

// ADR 0008: content is an instance, not statics, so Mods and tests can build Content side by side.
public partial class ArchitectureTests
{
    [Fact]
    public void Simulation_never_reads_the_base_content()
    {
        var found = Sources("src/Wandcrawl.Core")
            .Where(s => IsSimulation(s.Path))
            .Where(s => BaseContent().IsMatch(VocabCheck.CodeOnly(s.Text)))
            .Select(s => s.Path)
            .ToList();

        Assert.True(found.Count == 0, "Simulation code reads Content.Base instead of the Content it was made with:\n" + string.Join('\n', found));
    }

    [Fact]
    public void No_static_field_in_core_holds_content()
    {
        var found = Core.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Select(f => (Type: t, Field: f)))
            .Where(x => !x.Type.IsDefined(typeof(CompilerGeneratedAttribute)) && !(x.Type == typeof(Content) && x.Field.FieldType == typeof(Lazy<Content>)))
            .Where(x => HoldsContent(x.Field.FieldType))
            .Select(x => $"{x.Type.FullName}.{x.Field.Name}: {x.Field.FieldType.Name}")
            .ToList();

        Assert.True(found.Count == 0, "Static fields holding content:\n" + string.Join('\n', found));
    }

    // Content itself, a Registry, a registered definition, or any array or generic of them. A delegate,
    // such as a cached lambda that builds from a Content, holds none, and nor does a type parameter.
    private static bool HoldsContent(Type type) =>
        !type.IsGenericParameter
        && !typeof(Delegate).IsAssignableFrom(type)
        && (type == typeof(Content)
        || typeof(IRegistry).IsAssignableFrom(type)
        || typeof(IDefinition).IsAssignableFrom(type)
        || (type.IsArray && HoldsContent(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(HoldsContent)));

    [GeneratedRegex(@"\bContent\.Base\b")]
    private static partial Regex BaseContent();
}
