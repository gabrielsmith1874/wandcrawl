using Wandcrawl.Core.Audio;

namespace Wandcrawl.Tests.Harness;

public static class CueLog
{
    /// <summary>Takes the pending cues, keeping only which cues they were.</summary>
    public static void TakeInto(this SoundCues cues, List<SoundCue> into)
    {
        var events = new List<CueEvent>();
        cues.TakeInto(events);
        into.AddRange(events.Select(e => e.Cue));
    }
}
