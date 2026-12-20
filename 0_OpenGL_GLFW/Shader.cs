using System.Reflection;
using System.Text;
using OpenTK.Graphics.OpenGL4;

namespace TriangleDemo;

public class Shader : IDisposable
{
    public int Handle;
    private bool _disposed;

    public Shader(string vertexFile, string fragmentFile)
    {
        // Create vertex shader
        var vertexSource = GetEmbeddedSource(vertexFile);
        var vertexShader = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vertexShader, vertexSource);
        GL.CompileShader(vertexShader);
        GL.GetShader(vertexShader, ShaderParameter.CompileStatus, out int success);
        if (success == 0)
            Console.WriteLine($"Vertex shader failed to compile: {GL.GetShaderInfoLog(vertexShader)}");

        // Create fragment shader
        var fragmentSource = GetEmbeddedSource(fragmentFile);
        var fragmentShader = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fragmentShader, fragmentSource);
        GL.CompileShader(fragmentShader);
        GL.GetShader(fragmentShader, ShaderParameter.CompileStatus, out success);
        if (success == 0)
            Console.WriteLine($"Fragment shader failed to compile: {GL.GetShaderInfoLog(fragmentShader)}");

        // Link shaders & get program
        Handle = GL.CreateProgram();
        GL.AttachShader(Handle, vertexShader);
        GL.AttachShader(Handle, fragmentShader);
        GL.LinkProgram(Handle);
        GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out success);
        if (success == 0)
            Console.WriteLine($"Program failed to compile: {GL.GetProgramInfoLog(Handle)}");

        // Cleanup
        GL.DetachShader(Handle, vertexShader);
        GL.DetachShader(Handle, fragmentShader);
        GL.DeleteShader(fragmentShader);
        GL.DeleteShader(vertexShader);
    }

    private string GetEmbeddedSource(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetName().Name;
        using var stream = assembly.GetManifestResourceStream($"{name}.{file}")!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public void Use()
    {
        GL.UseProgram(Handle);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        GL.DeleteProgram(Handle);
        _disposed = true;
    }

    ~Shader()
    {
        if (!_disposed)
            Console.WriteLine("Shader was not properly disposed!");
    }
}
