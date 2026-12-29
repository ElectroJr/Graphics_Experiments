using GameLib;
using StbImageSharp;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace DirectXLib;

public class Texture
{
    private bool _disposed;
    public readonly int Width;
    public readonly int Height;
    private ComPtr<ID3D12Resource> _intermediate;
    public ComPtr<ID3D12Resource> Resource;

    public unsafe Texture(string path, DirectXContext ctx, ID3D12GraphicsCommandList* cmd)
    {
        StbImage.stbi_set_flip_vertically_on_load(1);

        var fmt = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
        using var file = GetEmbeddedImage(path);
        var image = ImageResult.FromStream(file, ColorComponents.RedGreenBlueAlpha);
        Width = image.Width;
        Height = image.Height;
        Resource = ctx.CreateTextureResource(Width, Height, fmt);
        var uploadBufferSize = DirectX.GetRequiredIntermediateSize(Resource, 0, 1);
        _intermediate = ctx.CreateUploadResource(uploadBufferSize);

        fixed (byte* pData = image.Data)
        {
            var subresourceData = new D3D12_SUBRESOURCE_DATA
            {
                pData = pData,
                RowPitch = image.Width * 4, // 4 bytes per pixel (RGBA8)
                SlicePitch = image.Width * image.Height * 4
            };
            DirectX.UpdateSubresources(cmd, Resource, _intermediate, 0, 0, 1, &subresourceData);
        }

        var barrier = D3D12_RESOURCE_BARRIER.InitTransition(Resource, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);
        cmd->ResourceBarrier(1, &barrier);

        var srvDesc = D3D12_SHADER_RESOURCE_VIEW_DESC.Tex2D(fmt, 1);
        var handle = ctx.SrvDescriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();
        ctx.Device.Get()->CreateShaderResourceView(Resource, &srvDesc, handle);
    }

    private Stream GetEmbeddedImage(string file)
    {
        var assembly = typeof(Camera).Assembly;
        var name = assembly.GetName().Name;
        var stream = assembly.GetManifestResourceStream($"{name}.Textures.{file}");
        return stream ?? throw new Exception($"Embedded texture file {file} not found.");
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

        Resource.Dispose();
        _disposed = true;
        DisposeIntermediate();
    }

    public void DisposeIntermediate()
    {
        _intermediate.Dispose();
    }

    ~Texture()
    {
        if (!_disposed)
            Console.WriteLine("Texture was not properly disposed!");
    }
}
