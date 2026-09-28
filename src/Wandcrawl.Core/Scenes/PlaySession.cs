using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The game as the shell plays it: one play scene made by name from the <see cref="Content"/>, with
/// the <see cref="Menu"/> over it and the Settings kept in a store. Pause opens the menu, which
/// freezes the scene completely: no tick runs while it is open (ADR 0006). Its Settings are saved as
/// they change; its Restart makes the scene again on the next seed, and a scene asking for another
/// (the Hub for the next run, a run over for the Hub) makes that one on the next seed.
/// </summary>
public sealed class PlaySession : IDisposable
{
    // Where the backdrop of the menu is drawn with the pointer, so the scene's own pointer stays out of it.
    private const int NoPointer = -64;

    private readonly ISettingsStore _store;
    private readonly Content _content;
    private readonly SpriteAtlas _atlas;

    public PlaySession(ISettingsStore store, Settings settings, string scene, ulong seed, Content content, SpriteAtlas? atlas = null)
    {
        if (content.Scenes.Find(scene) is null)
        {
            throw new ArgumentException($"Unknown scene '{scene}'. Known scenes: {string.Join(", ", content.SceneNames())}.", nameof(scene));
        }

        _store = store;
        _content = content;
        _atlas = atlas ?? PlaceholderAtlas.Create();
        Settings = settings;
        SceneName = scene;
        Seed = seed;
        Menu = new PauseMenu(new UiArt(_atlas));
        Host = Start();
    }

    public Settings Settings { get; private set; }

    /// <summary>The name of the current scene.</summary>
    public string SceneName { get; private set; }

    /// <summary>The seed of the current scene.</summary>
    public ulong Seed { get; private set; }

    public SimulationHost Host { get; private set; }

    public IPlayScene Scene => (IPlayScene)Host.Scene;

    public PauseMenu Menu { get; }

    /// <summary>Quit Game was chosen in the menu.</summary>
    public bool QuitRequested { get; private set; }

    /// <summary>The Input Log of the current scene.</summary>
    public InputLog Log() => new(SceneName, Seed, Host.Inputs);

    /// <summary>
    /// Runs one real frame of the scene and hands it to <paramref name="played"/>, as the shell does to
    /// play its sound cues. While the menu is open the frame goes to the menu instead, and a Pause
    /// press opens it; neither runs a tick, and the menu's sounds are raised on the scene's cues.
    /// </summary>
    public void AdvanceFrame(in TickInput input, Action<IPlayScene>? played = null)
    {
        var scene = Scene;
        if (Menu.IsOpen)
        {
            var (page, highlight, settings) = (Menu.Page, Menu.Highlight, Menu.Settings);
            var action = Menu.Step(input);
            if (action != MenuAction.None || Menu.Page != page)
            {
                scene.Cues.Raise(SoundCue.Click);
            }
            else if (Menu.Highlight != highlight || Menu.Settings != settings)
            {
                scene.Cues.Raise(SoundCue.MenuMove);
            }

            played?.Invoke(scene);
            Take(action);
            return;
        }

        if (input.Has(InputActions.Pause))
        {
            scene.Render(Menu.Backdrop, NoPointer, NoPointer);
            Menu.Open(Settings);
            scene.Cues.Raise(SoundCue.MenuOpen);
            played?.Invoke(scene);
            return;
        }

        Host.AdvanceFrame(input);
        played?.Invoke(scene);
        if (scene.NextScene is { } next)
        {
            SceneName = next;
            Restart();
        }
    }

    /// <summary>Draws the scene as <see cref="IPlayScene.Present"/> does, or the open menu over the frame it froze.</summary>
    public void Present(Framebuffer target, int pointerX, int pointerY, int blend)
    {
        if (Menu.IsOpen)
        {
            Menu.Draw(target, pointerX, pointerY);
        }
        else
        {
            Scene.Present(target, pointerX, pointerY, blend);
        }
    }

    /// <summary>Keeps <paramref name="settings"/> and saves them, when they differ from those held.</summary>
    public void ChangeSettings(Settings settings)
    {
        if (settings != Settings)
        {
            Settings = settings;
            SettingsFile.Save(_store, settings);
            Scene.Settings = settings;
        }
    }

    public void Dispose() => Host.Dispose();

    private void Take(MenuAction action)
    {
        ChangeSettings(Menu.Settings);
        switch (action)
        {
            case MenuAction.Restart:
                Restart();
                break;
            case MenuAction.QuitGame:
                QuitRequested = true;
                break;
        }
    }

    private void Restart()
    {
        Seed++;
        Host.Dispose();
        Host = Start();
    }

    private SimulationHost Start()
    {
        var scene = (IPlayScene)_content.CreateScene(SceneName, Seed, _atlas);
        scene.Settings = Settings;
        return new SimulationHost(scene);
    }
}
