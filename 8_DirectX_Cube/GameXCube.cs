using System.Reflection;
using DirectXDemo;
using DirectXLib;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace DirectXCube;

public class GameXCube : GameX, IDisposable
{
    // Depth buffer.
    private ComPtr<ID3D12Resource> _depthBuffer;
    private ComPtr<ID3D12DescriptorHeap> _depthStencilViewHeap;

    private ComPtr<ID3D12RootSignature> _rootSignature;
    private ComPtr<ID3D12PipelineState> _pipelineState;
    private ColorCube _cube;
    private readonly Shader _vtxShader;
    private readonly Shader _pxlShader;

    public new static void Main()
    {
        var game = new GameXCube(800, 600, "DirectX Lighting");
        game.Run();
    }

    public GameXCube(int width, int height, string title) : base(width, height, title)
    {
        var cmd = Context.CommandQueue.GetCommandList();
        _cube = new ColorCube(Context, cmd);
        var fence = Context.CommandQueue.ExecuteCommandList(ref cmd);
        Context.CommandQueue.WaitForFenceValue(fence);

        _vtxShader = new Shader(Context, "VertexShader.hlsl", "vs_5_1", Assembly.GetExecutingAssembly());
        _pxlShader = new Shader(Context, "PixelShader.hlsl", "ps_5_1", Assembly.GetExecutingAssembly());
    }

    protected override void UpdatePerspective()
    {
        base.UpdatePerspective();
        var proj = Camera.GetProjectionMatrix();
    }

    ~GameXCube()
    {
        Dispose();
    }

    public void Dispose()
    {
        Context.CommandQueue.Flush();
        _depthBuffer.Dispose();
        _depthStencilViewHeap.Dispose();
        _rootSignature.Dispose();
        _pipelineState.Dispose();
        _cube.Dispose();
        _pxlShader.Dispose();
        _vtxShader.Dispose();
        Context.Dispose();
    }

}
