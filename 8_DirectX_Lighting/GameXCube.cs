using DirectXDemo;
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

    public new static void Main()
    {
        var game = new GameXCube(800, 600, "DirectX Lighting");
        game.Run();
    }

    public GameXCube(int width, int height, string title) : base(width, height, title)
    {
        Load();
    }

    private unsafe void Load()
    {
        // TODO get command list
        // need to implement the get & queue setups
        // cant just use the render list, as its index/queue is tied to SwapChain->GetCurrentBackBufferIndex
        _cube = new ColorCube(Context);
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
        Context.Dispose(); // Will flush
        _depthBuffer.Dispose();
        _depthStencilViewHeap.Dispose();
        _rootSignature.Dispose();
        _pipelineState.Dispose();
        _cube.Dispose();
    }

}
