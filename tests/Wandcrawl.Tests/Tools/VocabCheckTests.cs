using Wandcrawl.Tests.Harness;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class VocabCheckTests
{
    private const string Glossary = """
        **Cell**:
        The smallest unit.
        _Avoid_: Tile, pixel (when meaning a world unit)

        **Contact Sheet**:
        One labeled image.
        _Avoid_: Sprite sheet (that is the packed runtime image), preview

        **Entity**:
        Anything that is not a cell.
        _Avoid_: Actor, object, map
        """;

    private static readonly IReadOnlyList<AvoidedTerm> Terms = VocabCheck.ParseAvoidedTerms(Glossary);

    [Fact]
    public void Parse_strips_qualifiers_and_keeps_the_glossary_term()
    {
        Assert.Equal(["Tile", "pixel", "Sprite sheet", "preview", "Actor", "object", "map"], Terms.Select(t => t.Phrase));
        Assert.Equal("Contact Sheet", Terms[2].GlossaryTerm);
        Assert.Equal(["sprite", "sheet"], Terms[2].Words);
    }

    [Fact]
    public void Real_glossary_yields_avoided_terms()
    {
        var terms = VocabCheck.ParseAvoidedTerms(File.ReadAllText(Path.Combine(RepoPaths.Root, "CONTEXT.md")));

        Assert.Contains(terms, t => t.Phrase == "Tile" && t.GlossaryTerm == "Cell");
        Assert.All(terms, t => Assert.NotEmpty(t.Words));
    }

    [Theory]
    [InlineData("var tileSize = 1;", "tileSize", "Tile")]
    [InlineData("class TileGrid {}", "TileGrid", "Tile")]
    [InlineData("int[] Tiles;", "Tiles", "Tile")]
    [InlineData("void Draw(SpriteSheet s) {}", "SpriteSheet", "Sprite sheet")]
    [InlineData("var world_map = 0;", "world_map", "map")]
    [InlineData("ActorCount = 2;", "ActorCount", "Actor")]
    public void Flags_identifiers_containing_an_avoided_word(string source, string identifier, string phrase)
    {
        var finding = Assert.Single(Scan(source));

        Assert.Equal(identifier, finding.Identifier);
        Assert.Equal(phrase, finding.Term.Phrase);
    }

    [Theory]
    [InlineData("var bitmap = 0;")]
    [InlineData("var sheet = 0; var sprite = 1;")]
    [InlineData("// a tile comment")]
    [InlineData("/* tile\n map */")]
    [InlineData("var s = \"tile map\";")]
    [InlineData("var s = @\"tile \"\" map\";")]
    [InlineData("object o = null;")]
    [InlineData("var tilt = 'm';")]
    public void Ignores_partial_words_comments_literals_and_keywords(string source)
    {
        Assert.Empty(Scan(source));
    }

    [Fact]
    public void Allow_list_entries_cover_only_their_own_words()
    {
        var allowed = VocabCheck.ParseAllowList("# reason\nTileGrid\n\n");

        var findings = VocabCheck.Scan("f.cs", "TileGrid a; OldTileGrids b; TileRow c; TileGridActor d;", Terms, allowed).ToList();

        Assert.Equal(["TileRow", "TileGridActor"], findings.Select(f => f.Identifier));
        Assert.Equal("Actor", findings[1].Term.Phrase);
    }

    [Fact]
    public void Allow_list_entries_with_a_path_prefix_apply_only_under_it()
    {
        var allowed = VocabCheck.ParseAllowList("src/Shell/ Actor");

        Assert.Empty(VocabCheck.Scan("src/Shell/A.cs", "Actor a;", Terms, allowed));
        Assert.Single(VocabCheck.Scan("src/Other/A.cs", "Actor a;", Terms, allowed));
    }

    [Fact]
    public void Reports_the_source_line()
    {
        var finding = Assert.Single(Scan("/* one\ntwo */\nvar ok = 1;\nvar tile = 2;"));

        Assert.Equal(4, finding.Line);
    }

    [Fact]
    public void SplitWords_handles_pascal_camel_snake_and_acronyms()
    {
        Assert.Equal(["html", "tile", "map", "2", "x"], VocabCheck.SplitWords("HTMLTile_map2X"));
    }

    private static List<VocabFinding> Scan(string source) =>
        [.. VocabCheck.Scan("f.cs", source, Terms, [])];
}
