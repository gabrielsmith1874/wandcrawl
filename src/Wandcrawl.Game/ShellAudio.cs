using System.Buffers.Binary;
using Microsoft.Xna.Framework.Audio;
using Wandcrawl.Art.Bake;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Ui;
using SoundBank = Wandcrawl.Core.Audio.SoundBank;

namespace Wandcrawl.Game;

/// <summary>
/// Sound out of the shell: loads the baked sounds from <see cref="ArtBake.DefaultFolder"/> into Core's
/// <see cref="Mixer"/>, hands it every Sound Cue the Run raises and the Run's <see cref="MusicMood"/>,
/// and streams its stereo frames to the audio device a few short buffers ahead. A missing sound only
/// silences that sound; no audio device silences everything. Muted, nothing is even loaded.
/// </summary>
public sealed class ShellAudio : IDisposable
{
    // 20 ms a buffer, three queued: about 40 to 60 ms from a cue to the speaker.
    private const int Frames = SoundBank.SampleRate / 50;
    private const int Ahead = 3;

    private readonly Mixer? _mixer;
    private readonly DynamicSoundEffectInstance? _out;
    private readonly List<CueEvent> _cues = [];
    private readonly float[] _mix = new float[Frames * 2];
    private readonly byte[] _bytes = new byte[Frames * 4];

    public ShellAudio(Settings settings, bool mute, ulong seed)
    {
        if (mute)
        {
            Status = "muted";
            return;
        }

        var bank = ArtBake.LoadSounds(ArtBake.DefaultFolder, out var problem);
        Status = problem.Length == 0 ? $"every sound from {ArtBake.DefaultFolder}" : $"{problem}; bake the sounds with: dotnet run --project src/Wandcrawl.Tools -- bake";
        try
        {
            _out = new DynamicSoundEffectInstance(SoundBank.SampleRate, AudioChannels.Stereo);
        }
        catch (Exception e) when (e is NoAudioHardwareException or InvalidOperationException or DllNotFoundException)
        {
            Status = $"no audio device ({e.Message})";
            return;
        }

        _mixer = new Mixer(bank, seed);
        Apply(settings);
        Pump();
    }

    /// <summary>What was loaded, or why it is silent.</summary>
    public string Status { get; }

    /// <summary>Sets the Mixer's volumes from the Settings, each under the master volume.</summary>
    public void Apply(Settings settings) =>
        _mixer?.SetVolumes(Math.Clamp(settings.MasterVolume, 0, 100) / 100f, Math.Clamp(settings.SfxVolume, 0, 100) / 100f, Math.Clamp(settings.MusicVolume, 0, 100) / 100f);

    /// <summary>Plays every cue <paramref name="cues"/> raised since the last call.</summary>
    public void Play(SoundCues cues)
    {
        _cues.Clear();
        cues.TakeInto(_cues);
        if (_mixer is null)
        {
            return;
        }

        foreach (var cue in _cues)
        {
            _mixer.Play(cue);
        }
    }

    /// <summary>Follows <paramref name="mood"/> and tops the device's queue up; call once a display frame.</summary>
    public void Update(in MusicMood mood)
    {
        if (_mixer is null)
        {
            return;
        }

        _mixer.SetMood(mood);
        Pump();
    }

    public void Dispose() => _out?.Dispose();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Audio is optional; any failure only silences it.")]
    private void Pump()
    {
        try
        {
            while (_out!.PendingBufferCount < Ahead)
            {
                _mixer!.Mix(_mix);
                for (var i = 0; i < _mix.Length; i++)
                {
                    BinaryPrimitives.WriteInt16LittleEndian(_bytes.AsSpan(i * 2), (short)(_mix[i] * short.MaxValue));
                }

                _out.SubmitBuffer(_bytes);
            }

            // A stall longer than the queue lets the device run dry and stop; start it again.
            if (_out.State != SoundState.Playing)
            {
                _out.Play();
            }
        }
        catch (Exception e)
        {
            Console.WriteLine($"audio: {e.Message}");
        }
    }
}
