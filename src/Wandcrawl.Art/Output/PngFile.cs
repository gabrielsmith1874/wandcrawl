using System.Runtime.InteropServices;
using StbImageSharp;
using StbImageWriteSharp;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Output;

/// <summary>Headless PNG encode and decode for framebuffers (render tool, bakes, snapshot tests).</summary>
public static class PngFile
{
    public static void Write(Framebuffer source, string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(path);
        new ImageWriter().WritePng(
            source.AsBytes().ToArray(),
            source.Width,
            source.Height,
            StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha,
            stream);
    }

    public static Framebuffer Read(string path)
    {
        using var stream = File.OpenRead(path);
        var decoded = ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        var result = new Framebuffer(decoded.Width, decoded.Height);
        decoded.Data.AsSpan().CopyTo(MemoryMarshal.AsBytes(result.Pixels));
        return result;
    }
}
