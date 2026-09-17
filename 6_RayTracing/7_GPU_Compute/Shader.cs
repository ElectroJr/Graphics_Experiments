using System.Diagnostics;
using System.Reflection;
using System.Text;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Cube;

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

        Use();
    }

    public Shader(string computeFile)
    {
        var computeSource = GetEmbeddedSource(computeFile);
        var computeShader = GL.CreateShader(ShaderType.ComputeShader);
        GL.ShaderSource(computeShader, computeSource);
        GL.CompileShader(computeShader);
        GL.GetShader(computeShader, ShaderParameter.CompileStatus, out int success);
        if (success == 0)
            Console.WriteLine($"Compute shader failed to compile: {GL.GetShaderInfoLog(computeShader)}");

        Handle = GL.CreateProgram();
        GL.AttachShader(Handle, computeShader);
        GL.LinkProgram(Handle);
        GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out success);
        if (success == 0)
            Console.WriteLine($"Program failed to compile: {GL.GetProgramInfoLog(Handle)}");

        GL.DetachShader(Handle, computeShader);
        GL.DeleteShader(computeShader);
    }

    private string GetEmbeddedSource(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetName().Name;
        using var stream = assembly.GetManifestResourceStream($"{name}.Shaders.{file}");
        if (stream == null)
            throw new Exception($"Embedded shader file {file} not found.");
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

    protected void Dispose(bool disposing)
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

    public void TrySet(string name, bool data)
    {
        if (TryGetLoc(name, out var loc))
            GL.Uniform1(loc, data ? 1 : 0);
        Game.CheckErrors();
    }

    public void Set(string name, bool data)
    {
        GL.Uniform1(GetLoc(name), data ? 1 : 0);
        Game.CheckErrors();
    }

    public void Set(string name, int data)
    {
        GL.Uniform1(GetLoc(name), data);
        Game.CheckErrors();
    }


    public void Set(string name, float data)
    {
        GL.Uniform1(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, Vector2 data)
    {
        GL.Uniform2(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y)
    {
        GL.Uniform2(GetLoc(name), x, y);
        Game.CheckErrors();
    }

    public void Set(string name, Vector3 data)
    {
        GL.Uniform3(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y, float z)
    {
        GL.Uniform3(GetLoc(name), x, y, z);
        Game.CheckErrors();
    }

    public void Set(string name, Vector4 data)
    {
        GL.Uniform4(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y, float z, float w)
    {
        GL.Uniform4(GetLoc(name), x, y, z, w);
        Game.CheckErrors();
    }

    public void Set(string name, Matrix4 data)
    {
        GL.UniformMatrix4(GetLoc(name), false, ref data);
        Game.CheckErrors();
    }

    public int GetLoc(string name)
    {
        Debug.Assert(GL.GetInteger(GetPName.CurrentProgram) == Handle, "Program not currently in use");
        var loc = GL.GetUniformLocation(Handle, name);
        return loc == -1 ? throw new Exception($"unknown uniform: {name}") : loc;
    }

    private bool TryGetLoc(string name, out int loc)
    {
        Debug.Assert(GL.GetInteger(GetPName.CurrentProgram) == Handle, "Program not currently in use");
        loc = GL.GetUniformLocation(Handle, name);
        return loc != -1;
    }
}
