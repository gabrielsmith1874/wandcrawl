using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Wandcrawl.Art.Bake;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Game;

/// <summary>
/// The MonoGame window. Renders once per display frame, decoupled from the simulation (ADR 0007):
/// a <see cref="FramePacer"/> releases the 60 Hz tick slots due, each advancing the simulation at
/// the scene's Time Scale with the devices sampled this frame, and the scene is drawn between its last
/// two ticks. The CPU-composited world framebuffer (ADR 0003) is uploaded and drawn at the largest
/// integer scale that fits (or the Settings' screen scale, if smaller), shifted by the camera's
/// sub-Cell offset except where the scene marks pixels still, then the optional post. It plays the
/// scene's sound cues, leaves restarts and the Pause Menu to a <see cref="PlaySession"/> over the
/// Settings' file, applies the Settings whenever they change, and on exit writes the Input Log of
/// the current scene. A smoke run plays <see cref="SmokeInput"/> one tick slot per frame instead of
/// devices, with Settings kept in memory, and then exits.
/// </summary>
public sealed class WandcrawlShell : Microsoft.Xna.Framework.Game
{
    private const int StartScale = 3;
    private static readonly string LogPath = Path.Combine("artifacts", "replays", "latest.log");

    private static readonly RasterizerState Clipped = new() { ScissorTestEnable = true, CullMode = CullMode.None };

    private readonly ShellOptions _options;
    private readonly GraphicsDeviceManager _graphics;
    private readonly ISettingsStore _store;
    private readonly PlaySession _session;
    private readonly Wandcrawl.Core.Rendering.SpriteAtlas _atlas = LoadAtlas();
    private readonly DeviceInput _input = new();
    private readonly FramePacer _pacer = new();
    private readonly Framebuffer _frame = Framebuffer.CreateWorld();
    private readonly Rgba32[] _pixels;
    private readonly Action<IPlayScene> _play;
    private Settings? _applied;
    private SpriteBatch? _spriteBatch;
    private Texture2D? _worldTexture;
    private GpuPost? _post;
    private ShellAudio? _audio;
    private TickInput _latest;
    private InputActions _pendingEdges;
    private long _frames;
    private bool _postKeyDown;
    private bool _shotSaved;

    public WandcrawlShell(ShellOptions options)
    {
        _options = options;
        _store = options.Smoke ? new MemorySettingsStore() : FileSettingsStore.InAppData();
        var settings = LoadSettings();
        _session = new PlaySession(_store, settings, options.Scene, options.Seed, Wandcrawl.Core.Mods.Content.Base, _atlas);
        _pixels = MemoryMarshal.TryGetArray(_frame.Memory, out var array) ? array.Array! : throw new InvalidOperationException("The framebuffer is not array-backed.");
        _play = scene => _audio!.Play(scene.Cues);
        var (width, height) = WindowSize(settings);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = width,
            PreferredBackBufferHeight = height,
            SynchronizeWithVerticalRetrace = settings.Vsync || options.Smoke,
            IsFullScreen = Fullscreen(settings),
            HardwareModeSwitch = false,
        };
        IsFixedTimeStep = false;
        IsMouseVisible = false;
        Window.AllowUserResizing = true;
        Window.Title = "Wandcrawl";
        if (typeof(WandcrawlShell).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true)
        {
            Console.WriteLine("build: Debug, which plays slowly; play with: dotnet run -c Release --project src/Wandcrawl.Game");
        }
    }

    /// <summary>The baked atlas, or placeholders with a message saying why and how to bake.</summary>
    private static Wandcrawl.Core.Rendering.SpriteAtlas LoadAtlas()
    {
        if (ArtBake.TryLoad(ArtBake.DefaultFolder, out var problem) is { } atlas)
        {
            Console.WriteLine($"art: {atlas.Sprites.Count} sprites from {Path.Combine(ArtBake.DefaultFolder, ArtBake.AtlasFile)}");
            return atlas;
        }

        Console.WriteLine($"art: {problem}; drawing placeholder sprites. Bake the art with: dotnet run --project src/Wandcrawl.Tools -- bake");
        return Wandcrawl.Core.Rendering.PlaceholderAtlas.Create();
    }

    /// <summary>The State Hash when the shell stopped, for smoke runs to report.</summary>
    public ulong FinalHash { get; private set; }

    public long FinalTick { get; private set; }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _worldTexture = new Texture2D(GraphicsDevice, Framebuffer.WorldWidth, Framebuffer.WorldHeight, false, SurfaceFormat.Color);
        _post = new GpuPost(GraphicsDevice);
        _audio = new ShellAudio(_session.Settings, _options.Mute, _options.Seed);
        Console.WriteLine($"audio: {_audio.Status}");
        Apply(_session.Settings);
    }

    /// <summary>Applies Settings that changed since the last call: volumes, post, the window and the frame pacing.</summary>
    private void Apply(Settings settings)
    {
        _post!.Enabled = _options.Post && settings.Post;
        _audio!.Apply(settings);
        if (_applied is { } before && (Fullscreen(before) != Fullscreen(settings) || before.ScreenScale != settings.ScreenScale))
        {
            (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = WindowSize(settings);
            _graphics.IsFullScreen = Fullscreen(settings);
            _graphics.ApplyChanges();
        }

        if (_applied is null || _applied.FrameCap != settings.FrameCap || _applied.Vsync != settings.Vsync)
        {
            ApplyDisplay(settings);
        }

        _applied = settings;
    }

    /// <summary>Fullscreen as the Settings ask, never in a smoke run.</summary>
    private bool Fullscreen(Settings settings) => settings.Fullscreen && !_options.Smoke;

    /// <summary>The back buffer size: the display's in fullscreen, else the world at the Settings' screen scale, or the start scale to fit.</summary>
    private (int Width, int Height) WindowSize(Settings settings)
    {
        if (Fullscreen(settings))
        {
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            return (mode.Width, mode.Height);
        }

        var scale = settings.ScreenScale > 0 && !_options.Smoke ? settings.ScreenScale : StartScale;
        return (Framebuffer.WorldWidth * scale, Framebuffer.WorldHeight * scale);
    }

    /// <summary>Applies the Settings' frame cap and vsync; a smoke run always waits for vsync with no cap of its own.</summary>
    private void ApplyDisplay(Settings settings)
    {
        var vsync = settings.Vsync || _options.Smoke;
        if (_graphics.SynchronizeWithVerticalRetrace != vsync)
        {
            _graphics.SynchronizeWithVerticalRetrace = vsync;
            _graphics.ApplyChanges();
        }

        var hz = FramePacer.DisplayHz(Window.Handle);
        var cap = _options.Smoke ? FrameCap.Display : settings.FrameCap;
        _pacer.Configure(cap, vsync, hz);
        Console.WriteLine($"display: {hz} Hz, vsync {(vsync ? "on" : "off")}, frame cap {cap}");
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        if (keys.IsKeyDown(Keys.F2) && !_postKeyDown)
        {
            _session.ChangeSettings(_session.Settings with { Post = !_session.Settings.Post });
        }

        _postKeyDown = keys.IsKeyDown(Keys.F2);
        var due = _pacer.SlotsDue();
        if (_options.Smoke)
        {
            // One slot per frame, so a smoke run is the same run whatever the display does.
            _latest = SmokeInput.At(_frames);
            _session.AdvanceFrame(_latest, _play);
        }
        else
        {
            _latest = _input.Sample(WorldRectangle(), _pacer.FrameSeconds, _session.Menu.IsOpen, _session.Scene.Editing, _session.Scene.AimOrigin, IsActive);
            _pendingEdges |= _latest.Actions & TickInput.Edges;
            for (var slot = 0; slot < due; slot++)
            {
                // Edges sampled on frames that ran no slot go to the next one; later slots of a frame get none.
                _session.AdvanceFrame(slot == 0 ? _latest with { Actions = _latest.Actions | _pendingEdges } : _latest.WithoutEdges(), _play);
                _pendingEdges = InputActions.None;
            }

            if (_pacer.DropReport() is { } report)
            {
                Console.WriteLine(report);
            }
        }

        _frames++;
        _audio!.Update(_session.Scene.Mood with { Paused = _session.Menu.IsOpen });
        if (_session.Settings != _applied)
        {
            Apply(_session.Settings);
        }

        if (_session.QuitRequested)
        {
            Exit();
        }

        // Past the script, and only once its last frame was drawn and saved if asked.
        if (_options.Smoke && _frames > _options.SmokeFrames && (_options.Screenshot is null || _shotSaved))
        {
            Exit();
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        // The pointer is drawn where the devices are now, not where the last tick saw it (ADR 0006).
        var scene = _session.Scene;
        var blend = _options.Smoke ? Wandcrawl.Core.Rendering.Motion.Full : _session.Host.BlendAt(_pacer.Fraction());
        _session.Present(_frame, _latest.PointerX, _latest.PointerY, blend);
        _worldTexture!.SetData(_pixels);
        _post!.Prepare(_spriteBatch!, _worldTexture);

        var world = WorldRectangle();
        var scale = world.Width / Framebuffer.WorldWidth;
        var view = scene.View;
        var shifted = new Vector2(world.X - (view.SubX * scale / (float)Wandcrawl.Core.Entities.Position.SubCells), world.Y - (view.SubY * scale / (float)Wandcrawl.Core.Entities.Position.SubCells));
        GraphicsDevice.Clear(Color.Black);
        GraphicsDevice.ScissorRectangle = world;

        // The world shifted by the camera's sub-Cell offset over an unshifted copy that fills the edge it
        // uncovers, then the pixels the scene keeps still (the interface, the Wizard) on top, unshifted.
        _spriteBatch!.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.PointClamp, rasterizerState: Clipped);
        _spriteBatch.Draw(_worldTexture, world, Color.White);
        _spriteBatch.Draw(_worldTexture, new Vector2(MathF.Round(shifted.X), MathF.Round(shifted.Y)), null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        _spriteBatch.End();
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied, samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_worldTexture, world, Color.White);
        _spriteBatch.End();
        _post.Draw(_spriteBatch, world);
        base.Draw(gameTime);
        if (_options.Screenshot is { } path && !_shotSaved && _frames >= _options.SmokeFrames)
        {
            SaveScreenshot(path);
            _shotSaved = true;
        }
    }

    protected override void EndDraw()
    {
        base.EndDraw();
        _pacer.Hold();
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        var host = _session.Host;
        FinalHash = host.StateHash();
        FinalTick = host.Tick;
        if (!_options.Smoke)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            using (var writer = new StreamWriter(LogPath) { NewLine = "\n" })
            {
                _session.Log().Write(writer);
            }

            Console.WriteLine($"wrote {LogPath} ({host.Tick} ticks)");
        }

        base.OnExiting(sender, args);
    }

    private void SaveScreenshot(string path)
    {
        var (width, height) = (GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var pixels = new Color[width * height];
        GraphicsDevice.GetBackBufferData(pixels);
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i].A = 255;
        }

        using var shot = new Texture2D(GraphicsDevice, width, height);
        shot.SetData(pixels);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var file = File.Create(path);
        shot.SaveAsPng(file, width, height);
        Console.WriteLine($"wrote {path}");
    }

    private Settings LoadSettings()
    {
        try
        {
            return SettingsFile.Load(_store);
        }
        catch (FormatException e)
        {
            (_store as FileSettingsStore)?.MoveAside();
            Console.WriteLine($"settings are unreadable and were moved aside: {e.Message}");
            return new Settings();
        }
    }

    private Rectangle WorldRectangle()
    {
        var viewport = GraphicsDevice.Viewport;
        var fit = Math.Min(viewport.Width / Framebuffer.WorldWidth, viewport.Height / Framebuffer.WorldHeight);
        var chosen = _session.Settings.ScreenScale;
        var scale = Math.Max(1, chosen > 0 ? Math.Min(fit, chosen) : fit);
        var width = Framebuffer.WorldWidth * scale;
        var height = Framebuffer.WorldHeight * scale;
        return new Rectangle((viewport.Width - width) / 2, (viewport.Height - height) / 2, width, height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _session.Dispose();
            _audio?.Dispose();
            _post?.Dispose();
            _worldTexture?.Dispose();
            _spriteBatch?.Dispose();
            _graphics.Dispose();
        }

        base.Dispose(disposing);
    }
}
