using System.Reflection;
using OpenTK.Graphics.OpenGL4;
using StbImageSharp;

namespace PhongDemo;

public class Texture
{
    public readonly int Handle;
    private bool _disposed;

    public Texture(string path)
    {
        Handle = GL.GenTexture();
        StbImage.stbi_set_flip_vertically_on_load(1);

        using var file = GetEmbeddedImage(path);
        var image = ImageResult.FromStream(file, ColorComponents.RedGreenBlueAlpha);
        Use();
        GL.TexImage2D(TextureTarget.Texture2D,
            0,
            PixelInternalFormat.Rgba,
            image.Width,
            image.Height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            image.Data);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int) TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int) TextureMinFilter.Nearest);

        Game.CheckErrors();
    }

    private Stream GetEmbeddedImage(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetName().Name;
        var stream = assembly.GetManifestResourceStream($"{name}.Textures.{file}");
        return stream ?? throw new Exception($"Embedded texture file {file} not found.");
    }

    public void Use()
    {
        GL.BindTexture(TextureTarget.Texture2D, Handle);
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

        GL.DeleteTexture(Handle);
        _disposed = true;
    }

    ~Texture()
    {
        if (!_disposed)
            Console.WriteLine("Texture was not properly disposed!");
    }
}
