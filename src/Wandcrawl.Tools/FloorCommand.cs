using System.Globalization;
using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tools;

/// <summary>
/// Looks at a Floor. Without <c>--room</c> it writes the overview of Floor <c>--depth</c> of the seed's
/// run, every Cell as generated. With <c>--room</c> it plays the <c>floor</c> scene, walking the Wizard
/// from the start Room by the Doors to that Room of the first Floor (down the stairs, for the exit Room,
/// to the Floor Cleared screen), and writes the lit frame half a second after arrival;
/// <c>--every</c> also writes a frame every that many ticks of the walk, the tick in each file name;
/// <c>--guard</c> marks a Room as holding enemies, so its Doors lock once the Wizard is inside;
/// <c>--deck</c> gives the Wand those Spells (keys, comma-separated) in place of the starting Deck;
/// <c>--edit</c> presses the edit input on arrival and steps the highlight to that place.
/// </summary>
public sealed record FloorCommand(ulong Seed, string Out, int Depth, int Room, int Every, int Scale, int Guard = -1, IReadOnlyList<string>? Deck = null, int Edit = -1)
{
    public const string Usage = "floor --seed <n> --out <png> [--depth <n>] [--room <i> [--every <ticks>] [--guard <i>] [--deck <keys>] [--edit <place>]] [--scale <k>]";

    // Ticks the Wand Editing Screen shows before the frame is written.
    private const int EditTicks = 10;

    // A walk that has not arrived by then is stuck.
    private const int MostTicks = 60 * 60 * 10;

    private const int ArrivalTicks = 30;

    public static FloorCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "seed", "out", "depth", "room", "every", "scale", "guard", "deck", "edit");
        return new FloorCommand(
            cli.RequiredUInt64("seed"),
            cli.Required("out"),
            cli.OptionalInt("depth", fallback: 1, min: 1),
            cli.OptionalInt("room", fallback: -1, min: 0),
            cli.OptionalInt("every", fallback: 0, min: 1),
            cli.OptionalInt("scale", fallback: 1, min: 1),
            cli.OptionalInt("guard", fallback: -1, min: 0),
            cli.Optional("deck")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            cli.OptionalInt("edit", fallback: -1, min: 0));
    }

    public void Run(TextWriter log)
    {
        if (Room < 0)
        {
            var chunks = new FloorChunks(Seed, Content.Base);
            Write(FloorMap.Draw(chunks.Plan(Depth), chunks, chunks.Structures(Depth), Content.Base), Out, log);
            return;
        }

        FloorScene made;
        try
        {
            made = new FloorScene(Seed, Content.Base, ArtBake.Atlas(), deck: Deck);
        }
        catch (ArgumentException e)
        {
            throw new UsageException($"'--deck': {e.Message}");
        }

        using var host = new SimulationHost(made);
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        if (Room >= plan.Rooms.Count || Guard >= plan.Rooms.Count)
        {
            throw new UsageException($"'--room' and '--guard' must be below {plan.Rooms.Count}, the Rooms of the Floor.");
        }

        if (Guard >= 0)
        {
            scene.Floor.Guard(Guard);
        }

        var route = FloorRoute.Between(plan, plan.Start, Room);
        var frame = Framebuffer.CreateWorld();
        while (!route.Done && scene.Cleared == 0)
        {
            if (host.Tick >= MostTicks)
            {
                throw new InvalidOperationException($"The walk to Room {Room} stuck at {scene.WizardPosition}.");
            }

            host.Step(route.Next(scene.WizardPosition));
            if (Every > 0 && host.Tick % Every == 0)
            {
                host.Render(frame);
                Write(frame, Path.ChangeExtension(Out, null) + string.Create(CultureInfo.InvariantCulture, $"-{host.Tick:D5}.png"), log);
            }
        }

        // Stand a moment, drawing each tick as the game does, so the Light Field rebakes what changed
        // since the last frame (a few Chunks a tick); down the exit stairs, the Floor Cleared screen shows.
        for (var i = 0; i < ArrivalTicks; i++)
        {
            host.Step();
            host.Render(frame);
        }

        if (Edit >= 0)
        {
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Edit));
            for (var i = 0; i < Edit; i++)
            {
                host.Step(new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.None));
                host.Step();
            }

            host.Run(EditTicks);
            host.Render(frame);
        }

        Write(frame, Out, log);
    }

    private void Write(Framebuffer frame, string path, TextWriter log)
    {
        PngFile.Write(Scale == 1 ? frame : frame.Scaled(Scale), path);
        log.WriteLine($"wrote {path}");
    }
}
