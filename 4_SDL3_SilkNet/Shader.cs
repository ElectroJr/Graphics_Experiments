using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Text;
using GameLib;
using Silk.NET.OpenGL;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace SDL3SilkDemo;

public class Shader : IDisposable
{
    public uint Handle;
    private int _modelLoc;
    private int _viewLoc;
    private int _projLoc;
    private bool _disposed;

    private const bool Transpose = false;

    public Shader(string vertexFile, string fragmentFile)
    {
        // Create vertex shader
        var vertexSource = GetEmbeddedSource(vertexFile);
        var vertexShader = Game._gl.CreateShader(ShaderType.VertexShader);
        Game._gl.ShaderSource(vertexShader, vertexSource);
        Game._gl.CompileShader(vertexShader);
        Game._gl.GetShader(vertexShader, ShaderParameterName.CompileStatus, out int success);
        if (success == 0)
            Console.WriteLine($"Vertex shader failed to compile: {Game._gl.GetShaderInfoLog(vertexShader)}");

        // Create fragment shader
        var fragmentSource = GetEmbeddedSource(fragmentFile);
        var fragmentShader = Game._gl.CreateShader(ShaderType.FragmentShader);
        Game._gl.ShaderSource(fragmentShader, fragmentSource);
        Game._gl.CompileShader(fragmentShader);
        Game._gl.GetShader(fragmentShader, ShaderParameterName.CompileStatus, out success);
        if (success == 0)
            Console.WriteLine($"Fragment shader failed to compile: {Game._gl.GetShaderInfoLog(fragmentShader)}");

        // Link shaders & get program
        Handle = Game._gl.CreateProgram();
        Game._gl.AttachShader(Handle, vertexShader);
        Game._gl.AttachShader(Handle, fragmentShader);
        Game._gl.LinkProgram(Handle);
        Game._gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out success);
        if (success == 0)
            Console.WriteLine($"Program failed to compile: {Game._gl.GetProgramInfoLog(Handle)}");

        // Cleanup
        Game._gl.DetachShader(Handle, vertexShader);
        Game._gl.DetachShader(Handle, fragmentShader);
        Game._gl.DeleteShader(fragmentShader);
        Game._gl.DeleteShader(vertexShader);

        // Get uniform locations
        Use();
        _modelLoc = GetLoc("model");
        _viewLoc = GetLoc("view");
        _projLoc = GetLoc("proj");
    }

    public void SetModel(ref Matrix4x4 matrix)
    {
        Game._gl.UniformMatrix4(_modelLoc, 1, Transpose, ref matrix.M11);
    }

    public void SetView(ref Matrix4x4 matrix)
    {
        Game._gl.UniformMatrix4(_viewLoc, 1, Transpose, ref matrix.M11);
    }

    public void SetProj(ref Matrix4x4 matrix)
    {
        Game._gl.UniformMatrix4(_projLoc, 1, Transpose, ref matrix.M11);
    }

    private string GetEmbeddedSource(string file)
    {
        var assembly = typeof(Camera).Assembly;
        var name = assembly.GetName().Name;
        using var stream = assembly.GetManifestResourceStream($"{name}.Shaders.{file}");
        if (stream == null)
            throw new Exception($"Embedded shader file {file} not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public void Use()
    {
        Game._gl.UseProgram(Handle);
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

        Game._gl.DeleteProgram(Handle);
        _disposed = true;
    }

    ~Shader()
    {
        if (!_disposed)
            Console.WriteLine("Shader was not properly disposed!");
    }

    public void Set(string name, int data)
    {
        Game._gl.Uniform1(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float data)
    {
        Game._gl.Uniform1(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, Vector2 data)
    {
        Game._gl.Uniform2(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y)
    {
        Game._gl.Uniform2(GetLoc(name), x, y);
        Game.CheckErrors();
    }

    public void Set(string name, Vector3 data)
    {
        Game._gl.Uniform3(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y, float z)
    {
        Game._gl.Uniform3(GetLoc(name), x, y, z);
        Game.CheckErrors();
    }

    public void Set(string name, Vector4 data)
    {
        Game._gl.Uniform4(GetLoc(name), data);
        Game.CheckErrors();
    }

    public void Set(string name, float x, float y, float z, float w)
    {
        Game._gl.Uniform4(GetLoc(name), x, y, z, w);
        Game.CheckErrors();
    }

    public void Set(string name, Matrix4x4 data)
    {
        Game._gl.UniformMatrix4(GetLoc(name), 1, Transpose, ref data.M11);
        Game.CheckErrors();
    }

    public int GetLoc(string name)
    {
        Debug.Assert(Game._gl.GetInteger(GetPName.CurrentProgram) == Handle, "Program not currently in use");
        var loc = Game._gl.GetUniformLocation(Handle, name);
        return loc == -1 ? throw new Exception($"unknown uniform: {name}") : loc;
    }
}
