using System.Diagnostics;
using System.Reflection;
using System.Text;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace OpenTkLib;

public class OpenTkShader : IDisposable
{
    public int Handle;
    private int _modelLoc;
    private int _viewLoc;
    private int _projLoc;
    private bool _disposed;

    public OpenTkShader(string vertexFile, string fragmentFile, Assembly? assembly)
    {
        // Create vertex shader
        var vertexSource = GetEmbeddedSource(vertexFile, assembly);
        var vertexShader = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vertexShader, vertexSource);
        GL.CompileShader(vertexShader);
        GL.GetShader(vertexShader, ShaderParameter.CompileStatus, out int success);
        if (success == 0)
            Console.WriteLine($"Vertex shader failed to compile: {GL.GetShaderInfoLog(vertexShader)}");

        // Create fragment shader
        var fragmentSource = GetEmbeddedSource(fragmentFile, assembly);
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

        // Get uniform locations
        Use();
        _modelLoc = GetLoc("model", ignoreMissing: true);
        _viewLoc = GetLoc("view", ignoreMissing: true);
        _projLoc = GetLoc("proj", ignoreMissing: true);
    }

    public OpenTkShader(string computeFile, Assembly? assembly)
    {
        var computeSource = GetEmbeddedSource(computeFile, assembly);
        var computeShader = GL.CreateShader(ShaderType.ComputeShader);
        GL.ShaderSource(computeShader, computeSource);
        GL.CompileShader(computeShader);
        GL.GetShader(computeShader, ShaderParameter.CompileStatus, out var success);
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

    public void SetModel(ref Matrix4 matrix)
    {
        GL.UniformMatrix4(_modelLoc, false, ref matrix);
    }

    public void SetView(ref Matrix4 matrix)
    {
        GL.UniformMatrix4(_viewLoc, false, ref matrix);
    }

    public void SetProj(ref Matrix4 matrix)
    {
        GL.UniformMatrix4(_projLoc, false, ref matrix);
    }

    public void SetModel(ref System.Numerics.Matrix4x4 matrix)
    {
        GL.UniformMatrix4(_modelLoc, 1, false, ref matrix.M11);
    }

    public void SetView(ref System.Numerics.Matrix4x4 matrix)
    {
        GL.UniformMatrix4(_viewLoc, 1, false, ref matrix.M11);
    }

    public void SetProj(ref System.Numerics.Matrix4x4 matrix)
    {
        GL.UniformMatrix4(_projLoc, 1, false, ref matrix.M11);
    }

    private string GetEmbeddedSource(string file, Assembly? assembly)
    {
        assembly ??= Assembly.GetExecutingAssembly();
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

    ~OpenTkShader()
    {
        if (!_disposed)
            Console.WriteLine("Shader was not properly disposed!");
    }

    public void Set(string name, int data)
    {
        GL.Uniform1(GetLoc(name), data);
        Helper.CheckErrors();
    }

    public void Set(string name, float data)
    {
        GL.Uniform1(GetLoc(name), data);
        Helper.CheckErrors();
    }

    public void Set(string name, Vector2 data)
    {
        GL.Uniform2(GetLoc(name), data);
        Helper.CheckErrors();
    }

    public void Set(string name, System.Numerics.Vector2 data)
    {
        GL.Uniform2(GetLoc(name), data.X, data.Y);
        Helper.CheckErrors();
    }

    public void Set(string name, float x, float y)
    {
        GL.Uniform2(GetLoc(name), x, y);
        Helper.CheckErrors();
    }

    public void Set(string name, Vector3 data)
    {
        GL.Uniform3(GetLoc(name), data);
        Helper.CheckErrors();
    }

    public void Set(string name, System.Numerics.Vector3 data)
    {
        GL.Uniform3(GetLoc(name), data.X, data.Y, data.Z);
        Helper.CheckErrors();
    }


    public void Set(string name, float x, float y, float z)
    {
        GL.Uniform3(GetLoc(name), x, y, z);
        Helper.CheckErrors();
    }

    public void Set(string name, Vector4 data)
    {
        GL.Uniform4(GetLoc(name), data);
        Helper.CheckErrors();
    }

    public void Set(string name, float x, float y, float z, float w)
    {
        GL.Uniform4(GetLoc(name), x, y, z, w);
        Helper.CheckErrors();
    }

    public void Set(string name, Matrix4 data)
    {
        GL.UniformMatrix4(GetLoc(name), false, ref data);
        Helper.CheckErrors();
    }

    public int GetLoc(string name, bool ignoreMissing = false)
    {
        Debug.Assert(GL.GetInteger(GetPName.CurrentProgram) == Handle, "Program not currently in use");
        var loc = GL.GetUniformLocation(Handle, name);
        if (loc == -1 && !ignoreMissing)
            Console.WriteLine($"unknown uniform: {name}");
        return loc;
    }
}
