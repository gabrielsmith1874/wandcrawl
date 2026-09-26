using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Game;

/// <summary>
/// Optional, cosmetic GPU post over the upscaled world (ADR 0003): a soft bloom of the brightest
/// pixels and a faint darkening toward the window corners. The bloom is built on the GPU from the
/// uploaded world texture without shaders: halved twice with linear filtering, a threshold taken off
/// with a subtracting blend, strengthened by adding it onto itself, then stretched and added over the
/// world. Nothing here is gameplay-relevant, and the Core framebuffer is never changed.
/// </summary>
public sealed class GpuPost : IDisposable
{
    private const int Threshold = 150;
    private const int Gain = 4;
    private const int VignetteWidth = 128;
    private const int VignetteHeight = 72;

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    // Destination minus source: takes the threshold off every channel, stopping at black.
    private static readonly BlendState Subtract = new()
    {
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private static readonly BlendState Add = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private readonly GraphicsDevice _device;
    private readonly RenderTarget2D _half;
    private readonly RenderTarget2D _quarter;
    private readonly RenderTarget2D _bloom;
    private readonly Texture2D _white;
    private readonly Texture2D _vignette;

    public GpuPost(GraphicsDevice device)
    {
        _device = device;
        _half = Target(device, 2);
        _quarter = Target(device, 4);
        _bloom = Target(device, 4);
        _white = new Texture2D(device, 1, 1);
        _white.SetData([Color.White]);
        _vignette = new Texture2D(device, VignetteWidth, VignetteHeight, false, SurfaceFormat.Color);
        _vignette.SetData(VignettePixels());
    }

    public bool Enabled { get; set; } = true;

    /// <summary>Builds this frame's bloom from the uploaded world. Call before drawing to the window, since it draws to its own targets.</summary>
    public void Prepare(SpriteBatch batch, Texture2D world)
    {
        if (!Enabled)
        {
            return;
        }

        DrawInto(batch, _half, world);
        DrawInto(batch, _quarter, _half);
        batch.Begin(blendState: Subtract);
        batch.Draw(_white, new Rectangle(0, 0, _quarter.Width, _quarter.Height), new Color(Threshold, Threshold, Threshold));
        batch.End();

        _device.SetRenderTarget(_bloom);
        _device.Clear(Color.Black);
        batch.Begin(blendState: Add, samplerState: SamplerState.PointClamp);
        for (var i = 0; i < Gain; i++)
        {
            batch.Draw(_quarter, Vector2.Zero, Color.White);
        }

        batch.End();
        _device.SetRenderTarget(null);
    }

    /// <summary>Draws the post over the world drawn at <paramref name="world"/>.</summary>
    public void Draw(SpriteBatch batch, Rectangle world)
    {
        if (!Enabled)
        {
            return;
        }

        var spread = world.Width / Framebuffer.WorldWidth * 3;
        batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp);
        batch.Draw(_bloom, world, new Color(255, 255, 255, 110));
        batch.Draw(_bloom, new Rectangle(world.X - spread, world.Y - spread, world.Width + (2 * spread), world.Height + (2 * spread)), new Color(255, 255, 255, 70));
        batch.End();

        batch.Begin(blendState: Multiply, samplerState: SamplerState.LinearClamp);
        batch.Draw(_vignette, world, Color.White);
        batch.End();
    }

    public void Dispose()
    {
        _half.Dispose();
        _quarter.Dispose();
        _bloom.Dispose();
        _white.Dispose();
        _vignette.Dispose();
    }

    private static RenderTarget2D Target(GraphicsDevice device, int down) =>
        new(device, (Framebuffer.WorldWidth + down - 1) / down, (Framebuffer.WorldHeight + down - 1) / down, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

    private void DrawInto(SpriteBatch batch, RenderTarget2D target, Texture2D source)
    {
        _device.SetRenderTarget(target);
        batch.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.LinearClamp);
        batch.Draw(source, new Rectangle(0, 0, target.Width, target.Height), Color.White);
        batch.End();
    }

    private static Color[] VignettePixels()
    {
        var pixels = new Color[VignetteWidth * VignetteHeight];
        for (var y = 0; y < VignetteHeight; y++)
        {
            for (var x = 0; x < VignetteWidth; x++)
            {
                var dx = ((x + 0.5f) / VignetteWidth) - 0.5f;
                var dy = ((y + 0.5f) / VignetteHeight) - 0.5f;
                var edge = Math.Clamp(((dx * dx) + (dy * dy) - 0.12f) / 0.38f, 0f, 1f);
                var shade = (byte)(255 - (int)(edge * edge * 60));
                pixels[(y * VignetteWidth) + x] = new Color(shade, shade, shade);
            }
        }

        return pixels;
    }
}
