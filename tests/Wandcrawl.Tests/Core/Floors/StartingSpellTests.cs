using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Floors;

public class StartingSpellTests
{
    private static readonly TickInput East = new(TickInput.MoveMax, 0, 0, 0, InputActions.Cast);

    private static IReadOnlyList<string> Spelled(FloorScene scene) => BaseSpells.Spell(Content.Base.Spells, scene.Wand);

    [Fact]
    public void The_run_opens_on_the_spell_choice_with_an_empty_wand_and_the_world_held()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1));
        var scene = (FloorScene)host.Scene;
        var stood = scene.WizardPosition;

        for (var i = 0; i < 30; i++)
        {
            host.Step(East);
        }

        Assert.True(scene.Choice.IsOpen);
        Assert.True(scene.Editing);
        Assert.Empty(Spelled(scene));
        Assert.Equal(stood, scene.WizardPosition);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_click_on_a_panel_starts_the_run_with_that_one_spell_in_the_wand(int panel)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1));
        var scene = (FloorScene)host.Scene;
        var (x, y) = SpellChoice.Panel(panel, BaseSpells.StartingSpells.Count).Center;

        host.Step(new TickInput(0, 0, (short)x, (short)y, InputActions.PointerPressed | InputActions.PointerHeld));

        Assert.False(scene.Choice.IsOpen);
        Assert.Equal([BaseSpells.StartingSpells[panel]], Spelled(scene));
        var stood = scene.WizardPosition;
        for (var i = 0; i < 10; i++)
        {
            host.Step(East);
        }

        Assert.True(scene.WizardPosition.X > stood.X);
    }

    [Fact]
    public void The_starting_spells_are_fireball_spark_bolt_and_lightning_with_spark_bolt_first_highlighted()
    {
        Assert.Equal([BaseSpells.Fireball, BaseSpells.SparkBolt, BaseSpells.Lightning], BaseSpells.StartingSpells);
        Assert.Equal(BaseSpells.SparkBolt, BaseSpells.StartingSpells[new SpellChoice(BaseSpells.StartingSpells.Count).Highlight]);
        Assert.Equal([BaseSpells.SparkBolt], BaseSpells.StartingDeck);
    }

    [Fact]
    public void A_scene_given_a_deck_skips_the_choice()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: TestDecks.Fighting));
        var scene = (FloorScene)host.Scene;

        Assert.False(scene.Choice.IsOpen);
        Assert.Equal(TestDecks.Fighting, Spelled(scene));
    }

    [Fact]
    public void A_confirm_as_the_run_opens_chooses_the_highlighted_spark_bolt()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1));
        var scene = (FloorScene)host.Scene;

        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));

        Assert.False(scene.Choice.IsOpen);
        Assert.Equal([BaseSpells.SparkBolt], Spelled(scene));
    }

    [Fact]
    public void The_choice_replays_the_same_with_one_worker_or_four()
    {
        using var one = new SimulationHost(new FloorScene(2, Content.Base, workers: 1));
        using var four = new SimulationHost(new FloorScene(2, Content.Base, workers: 4));
        TickInput[] inputs = [new(TickInput.MoveMax, 0, 0, 0, InputActions.None), default, new(0, 0, 0, 0, InputActions.Confirm), .. Enumerable.Repeat(East, 60)];
        foreach (var input in inputs)
        {
            one.Step(input);
            four.Step(input);
        }

        Assert.Equal([BaseSpells.Lightning], Spelled((FloorScene)one.Scene));
        Assert.Equal(one.StateHash(), four.StateHash());
    }
}
