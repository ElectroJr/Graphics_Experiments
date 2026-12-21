using System.Reflection;
using GameLib;
using Silk.NET.OpenGL;
using StbImageSharp;

namespace SDL3SilkDemo;

public class Texture
{
    public readonly uint Handle;
    private bool _disposed;

    public TextureUnit Unit = TextureUnit.Texture0;

    public Texture(string path, InternalFormat fmt = InternalFormat.SrgbAlpha)
    {
        Handle = Game._gl.GenTexture();
        StbImage.stbi_set_flip_vertically_on_load(1);

        using var file = GetEmbeddedImage(path);
        var image = ImageResult.FromStream(file, ColorComponents.RedGreenBlueAlpha);
        Use();
        Game._gl.TexImage2D(TextureTarget.Texture2D,
            0,
            fmt,
            (uint) image.Width,
            (uint) image.Height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            image.Data);

        Game._gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int) TextureWrapMode.Repeat);
        Game._gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int) TextureMinFilter.Nearest);

        Game.CheckErrors();
    }

    private Stream GetEmbeddedImage(string file)
    {
        var assembly = typeof(Camera).Assembly;
        var name = assembly.GetName().Name;
        var stream = assembly.GetManifestResourceStream($"{name}.Textures.{file}");
        return stream ?? throw new Exception($"Embedded texture file {file} not found.");
    }

    public void Use()
    {
        Game._gl.ActiveTexture(Unit);
        Game._gl.BindTexture(TextureTarget.Texture2D, Handle);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        Game._gl.DeleteTexture(Handle);
        _disposed = true;
    }

    ~Texture()
    {
        if (!_disposed)
            Console.WriteLine("Texture was not properly disposed!");
    }
}
