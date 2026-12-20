using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;

namespace GpuRays;

public class StorageBuffer<T> where T : unmanaged
{
    public readonly T[] Data;
    public readonly int Handle;
    private readonly int _numBytes;

    public StorageBuffer(int size) : this(new T[size])
    {
    }

    public StorageBuffer(T[] data)
    {
        Data = data;
        Handle = GL.GenBuffer();
        _numBytes = Marshal.SizeOf<T>();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, Handle);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, _numBytes * data.Length, data, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    public void Upload()
    {
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, Handle);
        GL.BufferSubData(BufferTarget.ShaderStorageBuffer, IntPtr.Zero, Data.Length * _numBytes, Data);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    public unsafe void Upload(int index, int num)
    {
        var data = Data.AsSpan().Slice(index, num);

        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, Handle);
        fixed (T* ptr = data)
        {
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer, (IntPtr) index * _numBytes, num * _numBytes, (IntPtr) ptr);
        }

        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, 0);
    }

    public void Use()
    {
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, Handle);
    }
}
