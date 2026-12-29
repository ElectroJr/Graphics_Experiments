using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace DirectXLib;

public sealed class TextureQuad : IDisposable
{
    public static readonly float[] Vertices =
    [
        //    Position         Texture coordinates
         0.5f,  0.5f,  0.0f,    1.0f, 1.0f,   // top right
         0.5f, -0.5f,  0.0f,    1.0f, 0.0f,   // bottom right
        -0.5f,  0.5f,  0.0f,    0.0f, 1.0f,   // top left
        -0.5f, -0.5f,  0.0f,    0.0f, 0.0f,   // bottom left
    ];

    private ComPtr<ID3D12Resource> _vbo;
    public readonly D3D12_VERTEX_BUFFER_VIEW VboView;

    private ComPtr<ID3D12Resource> _intermediateVbo;

    public unsafe TextureQuad(DirectXContext ctx, ID3D12GraphicsCommandList* cmdList)
    {
        ctx.UpdateBufferResource(cmdList, out _intermediateVbo, out _vbo, Vertices);
        VboView.BufferLocation = _vbo.Get()->GetGPUVirtualAddress();
        VboView.SizeInBytes = (uint) (Vertices.Length * sizeof(float));
        VboView.StrideInBytes = (uint) sizeof(float) * 5;
    }

    public void Dispose()
    {
        _vbo.Dispose();
        DisposeIntermediate();
    }

    public void DisposeIntermediate()
    {
        _intermediateVbo.Dispose();
    }

    ~TextureQuad()
    {
        Dispose();
    }
}
