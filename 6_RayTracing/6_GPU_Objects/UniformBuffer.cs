using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;

namespace GpuRays;

public class UniformBuffer<T> where T : unmanaged
{
    public readonly T[] Data;
    public readonly int Handle;
    private readonly int _numBytes;

    public UniformBuffer(int size) : this(new T[size])
    {
    }

    public UniformBuffer(T[] data)
    {
        Data = data;
        Handle = GL.GenBuffer();
        _numBytes = Marshal.SizeOf<T>();
        GL.BindBuffer(BufferTarget.UniformBuffer, Handle);
        GL.BufferData(BufferTarget.UniformBuffer, _numBytes * data.Length, data, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.UniformBuffer, 0);
    }

    public void Upload()
    {
        GL.BindBuffer(BufferTarget.UniformBuffer, Handle);
        GL.BufferSubData(BufferTarget.UniformBuffer, IntPtr.Zero, Data.Length * _numBytes, Data);
        GL.BindBuffer(BufferTarget.UniformBuffer, 0);
    }

    public unsafe void Upload(int index, int num)
    {
        var data = Data.AsSpan().Slice(index, num);

        GL.BindBuffer(BufferTarget.UniformBuffer, Handle);
        fixed (T* ptr = data)
        {
            GL.BufferSubData(BufferTarget.UniformBuffer, (IntPtr) index * _numBytes, num * _numBytes,
                (IntPtr) ptr);
        }

        GL.BindBuffer(BufferTarget.UniformBuffer, 0);
    }

    public void Use()
    {
        GL.BindBufferBase(BufferRangeTarget.UniformBuffer, 0, Handle);
    }
}
