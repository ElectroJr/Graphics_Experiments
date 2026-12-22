using System.Numerics;
using DirectXLib;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace DirectXCube;

public sealed class ColorCube : IDisposable
{
    private ComPtr<ID3D12Resource> _cubeVbo;
    private ComPtr<ID3D12Resource> _cubeEbo;
    private D3D12_VERTEX_BUFFER_VIEW _cubeVboView;
    private D3D12_INDEX_BUFFER_VIEW _cubeEboView;

    private ComPtr<ID3D12Resource> _intermediateVbo;
    private ComPtr<ID3D12Resource> _intermediateEbo;

    public unsafe ColorCube(DirectXContext ctx, ComPtr<ID3D12GraphicsCommandList> cmdList)
    {
        ctx.UpdateBufferResource(cmdList, out _intermediateVbo, out _cubeVbo, Vertices);
        _cubeVboView.BufferLocation = _cubeVbo.Get()->GetGPUVirtualAddress();
        _cubeVboView.SizeInBytes = (uint) (Vertices.Length * sizeof(VertexPosColor));
        _cubeVboView.StrideInBytes = (uint) sizeof(VertexPosColor);


        ctx.UpdateBufferResource(cmdList, out _intermediateEbo, out _cubeEbo, Indicies);
        _cubeEboView.BufferLocation = _cubeEbo.Get()->GetGPUVirtualAddress();
        _cubeEboView.Format = DXGI_FORMAT.DXGI_FORMAT_R16_UINT;
        _cubeEboView.SizeInBytes = (uint) (Vertices.Length * sizeof(ushort));
    }

    public static readonly VertexPosColor[] Vertices =
    [
        new(new(-1.0f, -1.0f, -1.0f), new(0.0f, 0.0f, 0.0f)),
        new(new(-1.0f, 1.0f, -1.0f), new(0.0f, 1.0f, 0.0f)),
        new(new(1.0f, 1.0f, -1.0f), new(1.0f, 1.0f, 0.0f)),
        new(new(1.0f, -1.0f, -1.0f), new(1.0f, 0.0f, 0.0f)),
        new(new(-1.0f, -1.0f, 1.0f), new(0.0f, 0.0f, 1.0f)),
        new(new(-1.0f, 1.0f, 1.0f), new(0.0f, 1.0f, 1.0f)),
        new(new(1.0f, 1.0f, 1.0f), new(1.0f, 1.0f, 1.0f)),
        new(new(1.0f, -1.0f, 1.0f), new(1.0f, 0.0f, 1.0f)),
    ];

    public static readonly ushort[] Indicies =
    [
        0, 1, 2, 0, 2, 3,
        4, 6, 5, 4, 7, 6,
        4, 5, 1, 4, 1, 0,
        3, 2, 6, 3, 6, 7,
        1, 5, 6, 1, 6, 2,
        4, 0, 3, 4, 3, 7
    ];

    public record struct VertexPosColor(Vector3 Position, Vector3 Color);

    public void Dispose()
    {
        // TODO SAFETY
        // need to ensure render queue has been flushed before cube is destroyed.
        _cubeVbo.Dispose();
        _cubeEbo.Dispose();
        _intermediateVbo.Dispose();
        _intermediateEbo.Dispose();
    }

    ~ColorCube()
    {
        Dispose();
    }
}
