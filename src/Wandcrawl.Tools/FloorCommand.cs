using System.Globalization;
using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tools;

/// <summary>
/// Looks at a Floor. Without <c>--room</c> it writes the overview of Floor <c>--depth</c> of the seed's
/// run, every Cell as generated. With <c>--room</c> it plays the <c>floor</c> scene, walking the Wizard
/// from the start Room by the Doors to that Room of Floor <c>--depth</c> (a <see cref="FloorPilot"/> first
/// fights down to it, or the scene starts on a Floor a run never reaches; down the stairs, for the exit Room, through the Floor Cleared screen onto the next
/// Floor, or to the Victory screen on the last), and writes the lit frame half a second after it gets there
/// (a second into the next Floor, for the exit Room);
/// <c>--every</c> also writes a frame every that many ticks of the walk and of that half second, the tick in each file name;
/// <c>--deck</c> gives the Wand those places (comma-separated, each a Projectile's key, "*" and how many Sockets its place
/// grew by when any, its Modifiers after "+" and a Trigger's Payload after "/") in place of the Starting Spell chosen;
/// <c>--edit</c> presses the edit input on arrival and points at that slot, so its tooltip shows.
/// The walk does not fight, so the first guarded Room it enters locks it in until the Game Over screen
/// shows; with <c>--mode fight</c> a <see cref="FloorPilot"/> fights its way through instead.
/// <c>--log</c> writes the Input Log of the whole run, for <c>replay</c>.
/// </summary>
public sealed record FloorCommand(ulong Seed, string Out, int Depth, int Room, int Every, int Scale, IReadOnlyList<string>? Deck = null, int Edit = -1, bool Fight = false, string? Log = null)
{
    public const string Usage = "floor --seed <n> --out <png> [--depth <n>] [--room <i> [--every <ticks>] [--mode walk|fight] [--deck <keys>] [--edit <slot>] [--log <file>]] [--scale <k>]";

    // Ticks the Wand Editing Screen shows before the frame is written.
    private const int EditTicks = 10;

    // A walk that has not arrived by then is stuck.
    private const int MostTicks = 60 * 60 * 10;

    private const int ArrivalTicks = 30;

    public static FloorCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "seed", "out", "depth", "room", "every", "scale", "mode", "deck", "edit", "log");
        if (cli.Optional("log") is not null && cli.Optional("deck") is not null)
        {
            throw new UsageException("'--log' cannot be used with '--deck': an Input Log replays the Spell Choice a run opens on.");
        }

        if (cli.Optional("log") is not null && cli.Optional("room") is null)
        {
            throw new UsageException("'--log' needs '--room': the Floor overview plays nothing to log.");
        }

        var depth = cli.OptionalInt("depth", fallback: 1, min: 1);
        if (!Content.Base.HasFloor(depth))
        {
            throw new UsageException($"'--depth' {depth} has no Room kinds; a run goes down to Floor {Content.Base.LastFloor}.");
        }

        if (depth > Content.Base.LastFloor && cli.Optional("log") is not null)
        {
            throw new UsageException($"'--log' cannot be used with '--depth' {depth}: a run never reaches it, so no Input Log replays down to it.");
        }

        return new FloorCommand(
            cli.RequiredUInt64("seed"),
            cli.Required("out"),
            depth,
            cli.OptionalInt("room", fallback: -1, min: 0),
            cli.OptionalInt("every", fallback: 0, min: 1),
            cli.OptionalInt("scale", fallback: 1, min: 1),
            cli.Optional("deck")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            cli.OptionalInt("edit", fallback: -1, min: 0),
            (cli.Optional("mode") ?? "walk") switch
            {
                "walk" => false,
                "fight" => true,
                var mode => throw new UsageException($"Unknown mode '{mode}'. Known modes: walk, fight."),
            },
            cli.Optional("log"));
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
            // A Floor a run never reaches (past one with no Room kinds) is started on directly.
            made = new FloorScene(Seed, Content.Base, ArtBake.Atlas(), deck: Deck, depth: Depth > Content.Base.LastFloor ? Depth : 1);
        }
        catch (ArgumentException e)
        {
            throw new UsageException($"'--deck': {e.Message}");
        }

        using var host = new SimulationHost(made);
        var scene = (FloorScene)host.Scene;
        if (scene.Choice.IsOpen)
        {
            // Spark Bolt, highlighted as the Spell Choice opens.
            host.Step(TickInput.Idle with { Actions = InputActions.Confirm });
        }

        var down = new FloorPilot();
        while ((scene.Floor.Depth < Depth || scene.Cleared > 0) && !scene.Over)
        {
            if (host.Tick >= MostTicks * Depth)
            {
                throw new InvalidOperationException($"The fight down to Floor {Depth} stuck on Floor {scene.Floor.Depth} at {scene.WizardPosition}.");
            }

            host.Step(down.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        var plan = scene.Floor.Plan;
        if (Room >= plan.Rooms.Count)
        {
            throw new UsageException($"'--room' must be below {plan.Rooms.Count}, the Rooms of the Floor.");
        }

        var route = FloorRoute.Between(plan, plan.Start, Room);
        var pilot = new FloorPilot(Room);
        var frame = Framebuffer.CreateWorld();
        while ((Fight ? !pilot.Done : !route.Done || Locked(scene.Floor)) && scene.Cleared == 0 && !scene.Over)
        {
            if (host.Tick >= MostTicks * Depth)
            {
                throw new InvalidOperationException($"The walk to Room {Room} stuck at {scene.WizardPosition}.");
            }

            host.Step(Fight ? pilot.Next(scene.Floor, scene.World, scene.WizardPosition) : route.Next(scene.WizardPosition));
            if (Every > 0 && host.Tick % Every == 0)
            {
                host.Render(frame);
                Write(frame, Path.ChangeExtension(Out, null) + string.Create(CultureInfo.InvariantCulture, $"-{host.Tick:D5}.png"), log);
            }
        }

        log.WriteLine($"reached Room {Room} of Floor {scene.Floor.Depth}");

        // Stand a moment, drawing each tick as the game does, so the Light Field rebakes what changed
        // since the last frame (a few Chunks a tick); down the exit stairs, through the Floor Cleared
        // screen until the Wizard has landed on the next Floor, and once the Wizard dies, the Game Over
        // screen, ready for the next run.
        var stand = scene.Over ? FloorScene.GameOverTicks : scene.Cleared > 0 ? scene.Cleared + (2 * ArrivalTicks) : ArrivalTicks;
        for (var i = 0; i < stand; i++)
        {
            host.Step();
            host.Render(frame);
            if (Every > 0 && host.Tick % Every == 0)
            {
                Write(frame, Path.ChangeExtension(Out, null) + string.Create(CultureInfo.InvariantCulture, $"-{host.Tick:D5}.png"), log);
            }
        }

        if (Edit >= 0)
        {
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Edit));
            var (x, y) = WandEditor.SlotCenter(Math.Min(Edit, WandEditor.Well(made.Wand)), made.Wand);
            for (var i = 0; i < EditTicks; i++)
            {
                host.Step(TickInput.Idle with { PointerX = (short)x, PointerY = (short)y });
            }

            host.Render(frame);
        }

        Write(frame, Out, log);
        if (Log is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Log))!);
            using var writer = new StreamWriter(Log);
            new InputLog(FloorScene.Name, Seed, host.Inputs).Write(writer);
            log.WriteLine($"wrote {Log}");
        }
    }

    /// <summary>Whether the Wizard stands in a Room whose Doors are locked, which a walk that does not fight never leaves.</summary>
    private static bool Locked(Floor floor) =>
        floor.Current >= 0 && floor.Plan.Rooms[floor.Current].Doors.Any(d => floor.DoorAt(d) == DoorState.Locked);

    private void Write(Framebuffer frame, string path, TextWriter log)
    {
        PngFile.Write(Scale == 1 ? frame : frame.Scaled(Scale), path);
        log.WriteLine($"wrote {path}");
    }
}
