using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Scenes;

/// <summary>A scene the shell plays. It raises sound, sets the music and is drawn between its last two ticks.</summary>
public interface IPlayScene : IScene
{
    /// <summary>Sound cues raised by the ticks since the shell last took them.</summary>
    SoundCues Cues { get; }

    /// <summary>The play state the Mixer's music follows. Presentation only.</summary>
    MusicMood Mood { get; }

    /// <summary>The camera of the last frame drawn; its sub-Cell offset is how far the shell shifts the upscaled world.</summary>
    Camera View { get; }

    /// <summary>
    /// Where on the last frame drawn the Wizard's Wand floats round, at its chest, in framebuffer Cells: what the shell measures the mouse's Aim from.
    /// The Wand's orb, where Projectiles leave from, lies on the line from it to the pointer. Presentation only.
    /// </summary>
    (int X, int Y) AimOrigin => (Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);

    /// <summary>Whether a screen that takes the pointer is open, the Wand Editing Screen, the Travel Map or the Spell Choice, where the pad's right stick moves the pointer instead of aiming. Presentation only.</summary>
    bool Editing => false;

    /// <summary>
    /// The scene the player has asked to go to, such as the Hub once a run is over or the next run from the Hub, which
    /// the session starts on the next seed; null while this one plays on.
    /// </summary>
    string? NextScene => null;

    /// <summary>The Settings the game feel is drawn by. Presentation only.</summary>
    Settings Settings { get; set; }

    /// <summary>Draws the latest tick with the pointer at framebuffer (<paramref name="pointerX"/>, <paramref name="pointerY"/>).</summary>
    void Render(Framebuffer target, int pointerX, int pointerY);

    /// <summary>
    /// Draws the scene as the shell shows it, <paramref name="blend"/>/<see cref="Motion.Full"/> of the way
    /// from the tick before the latest to it (ADR 0007), marking in each pixel's alpha whether it stays
    /// still (255) or shifts with the world by <see cref="View"/>'s sub-Cell offset (0).
    /// </summary>
    void Present(Framebuffer target, int pointerX, int pointerY, int blend);
}
