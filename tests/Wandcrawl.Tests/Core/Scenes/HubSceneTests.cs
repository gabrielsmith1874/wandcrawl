using Arch.Core;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Scenes;

public class HubSceneTests
{
    private static readonly TickInput South = new(0, TickInput.MoveMax, 0, 0, InputActions.None);
    private static readonly TickInput Busy = new(TickInput.MoveMax, TickInput.MoveMax, 0, 0, InputActions.Cast | InputActions.Dodge);
    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile>();

    [Fact]
    public void Walking_south_from_the_throne_reaches_the_trapdoor_and_only_coming_up_to_it_starts_the_way_down()
    {
        using var host = new SimulationHost(new HubScene(1, Content.Base));
        var scene = (HubScene)host.Scene;
        Assert.False(HubScene.AtTrapdoor(scene.WizardPosition));

        WalkToTrapdoor(host, scene);
        host.Step(default);
        Assert.True(scene.Descending);
    }

    [Fact]
    public void The_way_down_holds_the_wizard_and_its_wand_then_asks_for_the_run()
    {
        using var host = new SimulationHost(new HubScene(1, Content.Base));
        var scene = (HubScene)host.Scene;
        WalkToTrapdoor(host, scene);
        host.Step(South);
        var at = scene.WizardPosition;

        for (var i = 1; i < Descent.Ticks; i++)
        {
            host.Step(Busy);
            Assert.Null(scene.NextScene);
        }

        Assert.Equal(at, scene.WizardPosition);
        Assert.Equal(0, scene.World.CountEntities(Flying));
        host.Step(Busy);
        Assert.Equal(FloorScene.Name, scene.NextScene);
    }

    [Fact]
    public void The_prologue_holds_the_wizard_until_it_ends_and_then_lets_it_walk()
    {
        using var host = new SimulationHost(new HubScene(1, Content.Base, prologue: true));
        var scene = (HubScene)host.Scene;
        var at = scene.WizardPosition;
        for (var i = 0; i < Prologue.Ticks; i++)
        {
            Assert.True(scene.InPrologue);
            host.Step(Busy with { Actions = InputActions.Cast });
        }

        Assert.False(scene.InPrologue);
        Assert.Equal(at, scene.WizardPosition);
        Assert.Equal(0, scene.World.CountEntities(Flying));
        host.Step(South);
        host.Step(South);
        Assert.NotEqual(at, scene.WizardPosition);
    }

    [Fact]
    public void Enter_or_a_click_skips_the_prologue_but_space_mashed_to_blink_does_not()
    {
        using var host = new SimulationHost(new HubScene(1, Content.Base, prologue: true));
        var scene = (HubScene)host.Scene;
        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm | InputActions.Dodge));
        Assert.True(scene.InPrologue);

        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));
        Assert.False(scene.InPrologue);

        using var clicked = new SimulationHost(new HubScene(1, Content.Base, prologue: true));
        clicked.Step(new TickInput(0, 0, 0, 0, InputActions.PointerPressed));
        Assert.False(((HubScene)clicked.Scene).InPrologue);
    }

    [Fact]
    public void The_session_goes_from_the_hub_into_a_run_on_the_next_seed()
    {
        using var session = new PlaySession(new MemorySettingsStore(), new Settings(), HubScene.Name, 4, Content.Base);
        for (var i = 0; i < 2000 && session.SceneName == HubScene.Name; i++)
        {
            session.AdvanceFrame(South);
        }

        Assert.Equal((FloorScene.Name, 5UL), (session.SceneName, session.Seed));
        Assert.Equal(0, session.Host.Tick);
        Assert.Equal(FloorScene.Name, session.Log().Scene);
    }

    [Fact]
    public void Every_floor_begins_with_the_wizard_held_while_it_falls_in_and_lands()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base));
        var scene = (FloorScene)host.Scene;
        var at = scene.WizardPosition;
        var busy = new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.Cast);
        for (var i = 0; i < Descent.ArrivalTicks; i++)
        {
            Assert.True(scene.Arriving);
            host.Step(busy);
        }

        Assert.False(scene.Arriving);
        Assert.Equal(at, scene.WizardPosition);
        Assert.Equal(0, scene.World.CountEntities(Flying));
        host.Step(busy);
        Assert.NotEqual(at, scene.WizardPosition);
    }

    private static void WalkToTrapdoor(SimulationHost host, HubScene scene)
    {
        for (var i = 0; !HubScene.AtTrapdoor(scene.WizardPosition); i++)
        {
            Assert.True(i < 1000, "The walk south never reached the Trapdoor.");
            Assert.False(scene.Descending);
            host.Step(South);
        }

        Assert.False(scene.Descending);
    }
}
