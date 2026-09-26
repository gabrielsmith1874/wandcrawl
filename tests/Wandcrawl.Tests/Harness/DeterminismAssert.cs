using System.Globalization;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Harness;

/// <summary>ADR 0002 checks: same seed means same State Hash, run to run and against the approved golden.</summary>
public static class DeterminismAssert
{
    /// <summary>Runs the scene twice and fails at the first tick whose State Hash differs. Returns the final hash.</summary>
    public static ulong Stable(string scene, ulong seed, int ticks) => Stable(scene, seed, new TickInput[ticks]);

    /// <summary>Runs the scene twice with the same Tick Inputs and fails at the first tick whose State Hash differs.</summary>
    public static ulong Stable(string scene, ulong seed, IReadOnlyList<TickInput> inputs)
    {
        var first = HashTrace(scene, seed, inputs);
        var second = HashTrace(scene, seed, inputs);
        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] != second[i])
            {
                Assert.Fail($"'{scene}' seed {seed} diverged between two runs after tick {i}: 0x{first[i]:X16} vs 0x{second[i]:X16}.");
            }
        }

        return first[^1];
    }

    /// <summary>Compares a State Hash against tests/Snapshots/Golden/{name}.hash.</summary>
    public static void MatchesGolden(ulong hash, string name)
    {
        var path = Path.Combine(RepoPaths.Golden, name + ".hash");
        var text = $"0x{hash:X16}";
        if (Approval.Enabled)
        {
            Directory.CreateDirectory(RepoPaths.Golden);
            File.WriteAllText(path, text + "\n");
            return;
        }

        if (!File.Exists(path))
        {
            Assert.Fail($"No golden State Hash '{name}' (current {text}). {Approval.Hint}");
        }

        var expected = File.ReadAllText(path).Trim();
        Assert.True(
            expected == text,
            $"State Hash '{name}' changed from {expected} to {text}. Simulation behavior changed. {Approval.Hint}");
    }

    /// <summary>State Hash after each tick; index 0 is the initial state.</summary>
    public static ulong[] HashTrace(string scene, ulong seed, int ticks) => HashTrace(scene, seed, new TickInput[ticks]);

    /// <summary>State Hash after each tick of <paramref name="inputs"/>; index 0 is the initial state.</summary>
    public static ulong[] HashTrace(string scene, ulong seed, IReadOnlyList<TickInput> inputs)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(scene, seed));
        var hashes = new ulong[inputs.Count + 1];
        hashes[0] = host.StateHash();
        for (var i = 0; i < inputs.Count; i++)
        {
            host.Step(inputs[i]);
            hashes[i + 1] = host.StateHash();
        }

        return hashes;
    }

    public static string GoldenName(string scene, ulong seed, int ticks) =>
        string.Create(CultureInfo.InvariantCulture, $"{scene}-seed{seed}-t{ticks}");
}
