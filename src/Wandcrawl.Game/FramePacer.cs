using System.Diagnostics;
using System.Runtime.InteropServices;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Game;

/// <summary>
/// Real time for the shell (ADR 0007): releases one 1/60 s tick slot at a time from an accumulator,
/// at most <see cref="MaxCatchUp"/> per frame (time beyond that is dropped, so a stall never
/// spirals), says how far the frame being drawn lies into the next slot, and holds each frame to
/// the frame cap. Core never sees any of this; it only gets whole ticks and a blend.
/// Dropped time plays as slow motion, so the limit is set well past a long frame on a busy machine:
/// a tick costs far less than a frame's render, which is paid once however many slots it runs.
/// </summary>
public sealed class FramePacer
{
    /// <summary>Most tick slots one frame catches up on: a quarter of a second.</summary>
    public const int MaxCatchUp = 15;

    private static readonly long Slot = Stopwatch.Frequency / SimulationHost.TicksPerSecond;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _last;
    private long _behind;
    private long _frameStart;
    private long _reportFrom;
    private long _dropped;
    private long _longest;

    /// <summary>Real ticks per frame the cap allows, or 0 for no cap of the pacer's own.</summary>
    public long FrameTicks { get; private set; }

    /// <summary>Real time since the last call, in seconds, for device input that moves by time.</summary>
    public double FrameSeconds { get; private set; }

    /// <summary>Most display frames a second the Display cap allows (ADR 0012), 2.4 renders per tick.</summary>
    public const int DisplayCapHz = 144;

    /// <summary>
    /// Sets the cap: a fixed rate, the display's refresh rate at most <see cref="DisplayCapHz"/> for Display (ADR 0012),
    /// or none. With vsync on, vsync paces Display up to that rate and the pacer holds a faster display to it.
    /// </summary>
    public void Configure(FrameCap cap, bool vsync, int displayHz)
    {
        var rate = cap switch
        {
            FrameCap.Fps60 => 60,
            FrameCap.Fps120 => 120,
            FrameCap.Fps144 => 144,
            FrameCap.Fps240 => 240,
            FrameCap.Display when !vsync => Math.Min(displayHz, DisplayCapHz),
            FrameCap.Display when displayHz > DisplayCapHz => DisplayCapHz,
            _ => 0,
        };
        FrameTicks = rate > 0 ? Stopwatch.Frequency / rate : 0;
    }

    /// <summary>Starts a frame: how many tick slots are due now, at most <see cref="MaxCatchUp"/>.</summary>
    public int SlotsDue()
    {
        var now = _clock.ElapsedTicks;
        FrameSeconds = (double)(now - _last) / Stopwatch.Frequency;
        _longest = Math.Max(_longest, now - _last);
        var owed = _behind + now - _last;
        _behind = Math.Min(owed, MaxCatchUp * Slot);
        _dropped += owed - _behind;
        _last = now;
        var due = (int)(_behind / Slot);
        _behind -= due * Slot;
        return due;
    }

    /// <summary>Once a second: how much real time the catch-up limit dropped and the longest frame, or null when under a slot was dropped.</summary>
    public string? DropReport()
    {
        if (_last - _reportFrom < Stopwatch.Frequency)
        {
            return null;
        }

        var report = _dropped >= Slot ? $"pacer: dropped {Ms(_dropped)} ms of the last {Ms(_last - _reportFrom)} ms (played as slow motion), longest frame {Ms(_longest)} ms" : null;
        (_reportFrom, _dropped, _longest) = (_last, 0, 0);
        return report;
    }

    private static long Ms(long ticks) => ticks * 1000 / Stopwatch.Frequency;

    /// <summary>How far into the next tick slot this frame is, out of <see cref="Motion.Full"/>.</summary>
    public int Fraction() => (int)(_behind * Motion.Full / Slot);

    /// <summary>Ends a frame: waits out the rest of the frame cap, sleeping while there is time and spinning the last stretch.</summary>
    public void Hold()
    {
        if (FrameTicks == 0)
        {
            return;
        }

        var until = _frameStart + FrameTicks;
        var spinFrom = Stopwatch.Frequency * 2 / 1000;
        while (until - _clock.ElapsedTicks > spinFrom)
        {
            Thread.Sleep(1);
        }

        while (_clock.ElapsedTicks < until)
        {
            Thread.SpinWait(64);
        }

        // A frame that ran long starts the next one now rather than rushing to catch up.
        _frameStart = Math.Max(until, _clock.ElapsedTicks - FrameTicks);
    }

    /// <summary>The refresh rate of the display the window is on, or 60 when it cannot be read.</summary>
    public static int DisplayHz(IntPtr window)
    {
        try
        {
            var index = Sdl.SDL_GetWindowDisplayIndex(window);
            return Sdl.SDL_GetCurrentDisplayMode(Math.Max(0, index), out var mode) == 0 && mode.RefreshRate > 0 ? mode.RefreshRate : 60;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return 60;
        }
    }

    // MonoGame's DesktopGL window is an SDL2 window; its display mode carries the refresh rate MonoGame does not expose.
    private static class Sdl
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct DisplayMode
        {
            public uint Format;
            public int Width;
            public int Height;
            public int RefreshRate;
            public IntPtr DriverData;
        }

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
        internal static extern int SDL_GetWindowDisplayIndex(IntPtr window);

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
        internal static extern int SDL_GetCurrentDisplayMode(int displayIndex, out DisplayMode mode);
    }
}
