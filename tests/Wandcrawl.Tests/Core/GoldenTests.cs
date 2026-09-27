using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

/// <summary>Approved State Hashes and world renders. Update with WANDCRAWL_APPROVE=1 only for intended changes.</summary>
public class GoldenTests
{
    [Theory]
    [InlineData(TestPatternScene.Name, 1UL, 600)]
    [InlineData(MaterialScene.Name, 1UL, 600)]
    [InlineData(RoomScene.Name, 1UL, 600)]
    [InlineData(CryptScene.Name, 1UL, 600)]
    [InlineData(FloorScene.Name, 1UL, 600)]
    [InlineData(HubScene.Name, 1UL, 600)]
    public void State_hash_matches_golden(string scene, ulong seed, int ticks)
    {
        var hash = DeterminismAssert.Stable(scene, seed, Idle(scene, ticks));

        DeterminismAssert.MatchesGolden(hash, DeterminismAssert.GoldenName(scene, seed, ticks));
    }

    [Fact]
    public void State_hash_of_a_walk_round_the_room_matches_golden()
    {
        var hash = DeterminismAssert.Stable(RoomScene.Name, 1, Walk(600));

        DeterminismAssert.MatchesGolden(hash, "room-walk-seed1-t600");
    }

    [Theory]
    [InlineData(TestPatternScene.Name, 1UL, 120)]
    [InlineData(MaterialScene.Name, 1UL, 600)]
    [InlineData(RoomScene.Name, 1UL, 120)]
    [InlineData(CryptScene.Name, 1UL, 120)]
    [InlineData(FloorScene.Name, 1UL, 120)]
    [InlineData(EffectsScene.Name, 1UL, 132)]
    [InlineData(HubScene.Name, 1UL, 120)]
    [InlineData(HubScene.PrologueName, 1UL, 165)]
    public void World_render_matches_golden(string scene, ulong seed, int ticks)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(scene, seed, TestArt.Atlas));
        foreach (var input in Idle(scene, ticks))
        {
            host.Step(input);
        }

        var frame = Framebuffer.CreateWorld();
        host.Render(frame);

        SnapshotAssert.Matches(frame, DeterminismAssert.GoldenName(scene, seed, ticks));
    }

    [Fact]
    public void Render_of_the_spell_choice_a_run_opens_on_matches_golden()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1, TestArt.Atlas));
        host.Run(120);
        var frame = Framebuffer.CreateWorld();
        host.Render(frame);

        SnapshotAssert.Matches(frame, "floor-choice-seed1-t120");
    }

    [Fact]
    public void Render_of_the_wizard_walking_toward_the_burning_oil_matches_golden()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1, TestArt.Atlas));
        foreach (var input in Walk(150))
        {
            host.Step(input);
        }

        var frame = Framebuffer.CreateWorld();
        host.Render(frame);

        SnapshotAssert.Matches(frame, "room-walk-seed1-t150");
    }

    [Theory]
    [InlineData(MenuPage.Main)]
    [InlineData(MenuPage.Settings)]
    public void Pause_menu_render_matches_golden(MenuPage page)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1, TestArt.Atlas));
        host.Run(120);
        var frame = Framebuffer.CreateWorld();
        host.Render(frame);

        PauseMenu.DrawOver(frame, new UiArt(TestArt.Atlas), page);

        SnapshotAssert.Matches(frame, $"menu-{page.ToString().ToLowerInvariant()}-{DeterminismAssert.GoldenName(RoomScene.Name, 1, 120)}");
    }

    /// <summary>East toward the burning oil, then south, then back west and a little north: a walk that crosses Footings and faces every way.</summary>
    /// <summary>Idle ticks; on <c>floor</c> the first confirms the Spell Choice, so the run plays.</summary>
    private static TickInput[] Idle(string scene, int ticks) =>
        [.. Enumerable.Range(0, ticks).Select(i => i == 0 && scene == FloorScene.Name ? TickInput.Idle with { Actions = InputActions.Confirm } : TickInput.Idle)];

    private static TickInput[] Walk(int ticks) =>
    [
        .. Enumerable.Range(0, ticks).Select(i => (i / 50 % 3) switch
        {
            0 => TickInput.Idle with { MoveX = TickInput.MoveMax },
            1 => TickInput.Idle with { MoveY = TickInput.MoveMax },
            _ => TickInput.Idle with { MoveX = -TickInput.MoveMax, MoveY = -40 },
        }),
    ];
}
