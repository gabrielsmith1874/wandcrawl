using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Ui;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

/// <summary>ADR 0002: Settings differ from machine to machine, so they never feed the simulation.</summary>
public class SettingsDeterminismTests
{
    private static readonly Settings EveryOtherSetting = new()
    {
        MasterVolume = 0,
        SfxVolume = 10,
        MusicVolume = 0,
        Fullscreen = true,
        ScreenScale = 2,
        Post = false,
        FrameCap = FrameCap.Fps60,
        Vsync = false,
        ShakePercent = 0,
        Flashes = false,
        Lighting = LightingDetail.Low,
    };

    [Fact]
    public void State_hash_ignores_settings()
    {
        Assert.Equal(HashTrace(new Settings()), HashTrace(EveryOtherSetting));
    }

    // Renders as it plays, so a Setting read while drawing would show if it leaked into state.
    private static ulong[] HashTrace(Settings settings)
    {
        using var session = new PlaySession(new MemorySettingsStore(), settings, RoomScene.Name, 1, Content.Base, TestArt.Atlas);
        var frame = Framebuffer.CreateWorld();
        var hashes = new ulong[240];
        for (var f = 0; f < hashes.Length; f++)
        {
            session.AdvanceFrame(ScriptedInput.At(f));
            session.Present(frame, 0, 0, Motion.Full / 2);
            hashes[f] = session.Host.StateHash();
        }

        return hashes;
    }
}
