using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Art.Scripts;
using Wandcrawl.Art.Synth;
using Wandcrawl.Core.Audio;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class BakeCommandTests
{
    [Fact]
    public void Parse_defaults_to_the_bake_folder_and_the_art_seed()
    {
        Assert.Equal(new BakeCommand(ArtBake.DefaultFolder, ArtScripts.DefaultSeed, false), BakeCommand.Parse([]));
        Assert.Equal(new BakeCommand("out", 4, true), BakeCommand.Parse(["--out", "out", "--sheet", "--seed", "4"]));
        Assert.Equal(new SheetCommand(Path.Combine(ArtBake.DefaultFolder, ArtBake.SheetFile), ArtScripts.DefaultSeed), SheetCommand.Parse([]));
        Assert.Throws<UsageException>(() => BakeCommand.Parse(["--bogus", "1"]));
    }

    [Fact]
    public void Bake_writes_the_atlas_its_manifest_the_sounds_the_mixer_loads_and_the_sheet()
    {
        var folder = Path.Combine(Path.GetTempPath(), "wandcrawl-bake-" + Path.GetRandomFileName());
        try
        {
            var log = new StringWriter();
            new BakeCommand(folder, ArtScripts.DefaultSeed, Sheet: true).Run(log);

            Assert.True(File.Exists(Path.Combine(folder, ArtBake.AtlasFile)));
            Assert.True(File.Exists(Path.Combine(folder, ArtBake.ManifestFile)));
            Assert.All(Enum.GetValues<SoundCue>(), cue => Assert.True(File.Exists(ArtBake.SoundPath(folder, cue, 0)), cue.ToString()));
            var bank = ArtBake.LoadSounds(folder, out var problem);
            Assert.Equal("", problem);
            Assert.All(Enum.GetValues<SoundCue>(), cue => Assert.Equal(SoundScripts.Variations(cue), bank.Variations(cue).Count));
            Assert.All(Enum.GetValues<MusicStem>(), stem => Assert.Equal(MusicScripts.Variations(stem), bank.Variations(stem).Count));
            Assert.All(Enum.GetValues<MusicStem>(), stem => Assert.Equal(MusicScripts.LoopFrames * 2, bank.Variations(stem)[0].Length));
            var sheet = PngFile.Read(Path.Combine(folder, ArtBake.SheetFile));
            Assert.True(sheet.Width > 0 && sheet.Height > 0);
            Assert.Contains("wrote", log.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
