using System.Globalization;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The example Structure Script at the seed: a <see cref="FloodedCryptScript"/> stamped over
/// generated land, seen from the middle of its first vault at night, its braziers lit. Tick Input pans the view.
/// </summary>
public sealed class CryptScene : IScene, IDisposable
{
    public const string Name = "crypt";

    public const int HalfWidth = 600;
    public const int HalfHeight = 450;

    private const byte GroundHeight = 72;

    private readonly FloodedCryptScript _crypt;
    private readonly MaterialLayer _layer;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private long _ticks;
    private int _x;
    private int _y;

    public CryptScene(ulong seed, SpriteAtlas? atlas = null)
    {
        atlas ??= PlaceholderAtlas.Create();
        _crypt = new FloodedCryptScript(new StructureSite(0, 0, HalfWidth, HalfHeight, GroundHeight, seed, 1));
        (_x, _y) = _crypt.Graph.Vaults[0].Center;
        _layer = new MaterialLayer(seed, source: new StructureLayout(new NoiseChunks(), [_crypt]));
        _layer.SetFocus(_x, _y);
        _renderer = new WorldRenderer(atlas) { AmbientLight = AmbientLight.Night, Weather = Weather.Clear };
        _props = new StructureView(atlas);
    }

    public FloodedCryptScript Crypt => _crypt;

    public void Step(long tick, in TickInput input)
    {
        _x += input.MoveX / 64;
        _y += input.MoveY / 64;
        _layer.SetFocus(_x, _y);
        _layer.Step();
        _ticks++;
    }

    public void Render(Framebuffer target)
    {
        var camera = Camera.CenteredOn(_x, _y, target.Width, target.Height);
        _renderer.Begin(target, camera, _layer);
        _props.Queue(_renderer, camera, target.Width, target.Height, _crypt, lit: true, _ticks);
        _renderer.Render(target, camera, _layer);
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(_x);
        hasher.Add(_y);
        _crypt.Site.AddTo(hasher);
        _layer.HashState(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"focus: x={_x} y={_y}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"crypt: vaults={_crypt.Graph.Vaults.Count} props={_crypt.Props.Count} entrances={_crypt.Entrances.Count}"));
        _layer.DumpState(writer);
    }

    public void Dispose() => _layer.Dispose();
}
