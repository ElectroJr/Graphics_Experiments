using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using DirectXDemo;
using DirectXLib;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static DirectXLib.DirectXContext;

namespace DirectXCube;

public class GameXCube : GameX
{
    // Depth buffer.
    private ComPtr<ID3D12Resource> _depthBuffer;

    private ComPtr<ID3D12RootSignature> _rootSignature;
    private ComPtr<ID3D12PipelineState> _pipelineState;
    private ColorCube _cube;
    private readonly Shader _vtxShader;
    private readonly Shader _pxlShader;
    private Matrix4x4 _projMatrix;
    private Matrix4x4 _viewMatrix;
    private Matrix4x4 _modelMatrix;

    public new static void Main()
    {
        var game = new GameXCube(800, 600, "DirectX Lighting");
        game.Run();
    }

    public unsafe GameXCube(int width, int height, string title) : base(width, height, title)
    {
        var cmd = Context.CommandQueue.GetCommandList();
        _cube = new ColorCube(Context, cmd);
        var fence = Context.CommandQueue.ExecuteCommandList(ref cmd);

        _vtxShader = new Shader(Context, "VertexShader.hlsl", "vs_5_1", Assembly.GetExecutingAssembly());
        _pxlShader = new Shader(Context, "PixelShader.hlsl", "ps_5_1", Assembly.GetExecutingAssembly());

        // TODO learn how to pre-compile root signatures
        // TODO Learn how to specifying root signatures in HLSL.
        _rootSignature = CreateRootSignature(Context.Device.Get());
        _pipelineState = CreatePipelineStream(Context.Device.Get());
        ResizeDepthBuffer(width, height);
        Context.CommandQueue.WaitForFenceValue(fence);

        Camera.Position =  new Vector3(0, 0, -10);
        Camera.LeftHanded = true;
        Camera.Yaw = -90;
        // ReSharper disable once VirtualMemberCallInConstructor
        UpdatePerspective();
    }

    protected override void Update(float elapsed)
    {
        base.Update(elapsed);

        // Update the model matrix.
        var seconds = (float) (DateTime.Now - Start).TotalSeconds;
        var angle = seconds * 90.0f;
        var rotationAxis = new Vector3(0, 1, 1);
        _modelMatrix = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(rotationAxis), DegreesToRadians(angle));
        _viewMatrix = Camera.GetViewMatrix();
    }

    protected override unsafe void RenderX(ID3D12GraphicsCommandList* commandList)
    {
        // Clear screen & depth
        base.RenderX(commandList);
        Context.ClearDepth(commandList);

        // Set pipeline & signature
        commandList->SetPipelineState(_pipelineState.Get());
        commandList->SetGraphicsRootSignature(_rootSignature.Get());

        // Set up input assembler
        var vbo = _cube.VboView;
        var ebo = _cube.EboView;
        commandList->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY.D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        commandList->IASetVertexBuffers(0, 1, &vbo);
        commandList->IASetIndexBuffer(&ebo);

        // Set up rasterizer
        var vp = Viewport;
        var rect = ScissorRect;
        commandList->RSSetViewports(1, &vp);
        commandList->RSSetScissorRects(1, &rect);

        // Bind RT
        var rtv = Context.GetCurrentRtv();
        var dsv = Context.GetDsv();
        commandList->OMSetRenderTargets(1, &rtv, false, &dsv);

        // Update the MVP matrix
        var mvpMatrix = _modelMatrix * _viewMatrix * _projMatrix;
        commandList->SetGraphicsRoot32BitConstants(0, (uint) (sizeof(Matrix4x4) / sizeof(float)), &mvpMatrix, 0);

        // Draw the cube
        commandList->DrawIndexedInstanced((uint) ColorCube.Indices.Length, 1, 0, 0, 0);
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        ResizeDepthBuffer(width, height);
    }

    private unsafe void ResizeDepthBuffer(int width, int height)
    {
        _depthBuffer.Dispose();
        _depthBuffer = CreateDepthBuff(width, height);

        // Update the depth-stencil view.
        D3D12_DEPTH_STENCIL_VIEW_DESC dsv = default;
        dsv.Format = DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT;
        dsv.ViewDimension = D3D12_DSV_DIMENSION.D3D12_DSV_DIMENSION_TEXTURE2D;
        dsv.Texture2D.MipSlice = 0;
        dsv.Flags = D3D12_DSV_FLAGS.D3D12_DSV_FLAG_NONE;
        Context.Device.Get()->CreateDepthStencilView(_depthBuffer.Get(), &dsv, Context.GetDsv());
    }

    private unsafe ComPtr<ID3D12Resource> CreateDepthBuff(int width, int height)
    {
        ComPtr<ID3D12Resource> depthBuff = default;
        D3D12_CLEAR_VALUE optimizedClearValue = default;
        optimizedClearValue.Format = DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT;
        optimizedClearValue.DepthStencil = new() { Depth = 1.0f,  Stencil = 0 };

        var heapProps = new D3D12_HEAP_PROPERTIES(D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_DEFAULT);
        var desc = D3D12_RESOURCE_DESC.Tex2D(DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT, (uint) width, (uint) height, 1, 0, 1, 0, D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL);
        ThrowIfFailed(Context.Device.Get()->CreateCommittedResource(
            &heapProps,
            D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
            &desc,
            D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_DEPTH_WRITE,
            &optimizedClearValue,
            Windows.__uuidof<ID3D12Resource>(),
            (void**) depthBuff.GetAddressOf()
        ));
        return depthBuff;
    }

    private unsafe ComPtr<ID3D12PipelineState> CreatePipelineStream(ID3D12Device2* device)
    {
        // Number and format of render targets
        D3D12_RT_FORMAT_ARRAY rtvFormats = default;
        rtvFormats.NumRenderTargets = 1;
        rtvFormats.RTFormats[0] = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM;

        PipelineStateStream stream = new()
        {
            pRootSignature = _rootSignature.Get(),
            PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE.D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE,
            VS = new D3D12_SHADER_BYTECODE(_vtxShader.Get()),
            PS = new D3D12_SHADER_BYTECODE(_pxlShader.Get()),
            DSVFormat = DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT,
            RTVFormats = rtvFormats
        };

        // Shader Input Layout
        // TODO try using a StructuredBuffer instead of input layouts
        Span<D3D12_INPUT_ELEMENT_DESC> inputLayout = stackalloc D3D12_INPUT_ELEMENT_DESC[2];
        fixed (byte* p = "POSITION"u8)
        fixed (byte* c = "COLOR"u8)
        fixed (D3D12_INPUT_ELEMENT_DESC* pInputLayout = inputLayout)
        {
            inputLayout[0] = new()
            {
                SemanticName = (sbyte*) p,
                Format = DXGI_FORMAT.DXGI_FORMAT_R32G32B32_FLOAT,
                AlignedByteOffset = D3D12.D3D12_APPEND_ALIGNED_ELEMENT,
                InputSlotClass = D3D12_INPUT_CLASSIFICATION.D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA
            };
            inputLayout[1] = new()
            {
                SemanticName = (sbyte*) c,
                Format = DXGI_FORMAT.DXGI_FORMAT_R32G32B32_FLOAT,
                AlignedByteOffset = D3D12.D3D12_APPEND_ALIGNED_ELEMENT,
                InputSlotClass = D3D12_INPUT_CLASSIFICATION.D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA
            };

            var inputLayoutDesc = new D3D12_INPUT_LAYOUT_DESC()
            {
                pInputElementDescs = pInputLayout,
                NumElements = (uint) inputLayout.Length
            };

            stream.InputLayout = inputLayoutDesc;

            D3D12_PIPELINE_STATE_STREAM_DESC pipelineStateStreamDesc = new()
            {
                SizeInBytes = (UIntPtr) sizeof(PipelineStateStream),
                pPipelineStateSubobjectStream = &stream
            };

            ComPtr<ID3D12PipelineState> state = default;
            ThrowIfFailed(device->CreatePipelineState(&pipelineStateStreamDesc, Windows.__uuidof<ID3D12PipelineState>(), (void**) state.GetAddressOf()));
            return state;
        }
    }

    private static unsafe ComPtr<ID3D12RootSignature> CreateRootSignature(ID3D12Device2* device)
    {
        D3D12_FEATURE_DATA_ROOT_SIGNATURE featureData = default;
        featureData.HighestVersion = D3D_ROOT_SIGNATURE_VERSION.D3D_ROOT_SIGNATURE_VERSION_1_1;
        if (ThrowIfFailed(device->CheckFeatureSupport(D3D12_FEATURE.D3D12_FEATURE_ROOT_SIGNATURE, &featureData, (uint) sizeof(D3D12_FEATURE_DATA_ROOT_SIGNATURE))))
            featureData.HighestVersion = D3D_ROOT_SIGNATURE_VERSION.D3D_ROOT_SIGNATURE_VERSION_1_0;

        // Allow input layout and deny unnecessary access to certain pipeline stages.
        var rootSignatureFlags = D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_ALLOW_INPUT_ASSEMBLER_INPUT_LAYOUT
                                 | D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_DENY_HULL_SHADER_ROOT_ACCESS
                                 | D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_DENY_DOMAIN_SHADER_ROOT_ACCESS
                                 | D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_DENY_GEOMETRY_SHADER_ROOT_ACCESS
                                 | D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_DENY_PIXEL_SHADER_ROOT_ACCESS;

        // A single 32-bit constant root parameter that is used by the vertex shader.
        D3D12_ROOT_PARAMETER1 rootParameters = default;
        rootParameters.InitAsConstants((uint) (sizeof(Matrix4x4) / sizeof(float)), 0, 0, D3D12_SHADER_VISIBILITY.D3D12_SHADER_VISIBILITY_VERTEX);

        using ComPtr<ID3DBlob> rootSignatureBlob = default;
        using ComPtr<ID3DBlob> errorBlob = default;

        D3D12_VERSIONED_ROOT_SIGNATURE_DESC rootSignatureDescription = default;
        rootSignatureDescription.Init_1_1(1, &rootParameters, 0, null, rootSignatureFlags);

        // Serialize the root signature.
        ThrowIfFailed(DirectX.D3DX12SerializeVersionedRootSignature(&rootSignatureDescription, featureData.HighestVersion, rootSignatureBlob.GetAddressOf(), errorBlob.GetAddressOf()));

        ComPtr<ID3D12RootSignature> sig = default;
        // Create the root signature.
        ThrowIfFailed(device->CreateRootSignature(0, rootSignatureBlob.Get()->GetBufferPointer(), rootSignatureBlob.Get()->GetBufferSize(), Windows.__uuidof<ID3D12RootSignature>(), (void**) sig.GetAddressOf()));

        return sig;
    }

    // A pipeline state stream is just a contiguous bytestream of [SubobjectType, SubobjectData] pairs
    // Creating a custom struct is just an easy way of defining this bytestream
    [StructLayout(LayoutKind.Sequential)]
    public struct PipelineStateStream
    {
        public CD3DX12_PIPELINE_STATE_STREAM_ROOT_SIGNATURE pRootSignature;
        public CD3DX12_PIPELINE_STATE_STREAM_INPUT_LAYOUT InputLayout;
        public CD3DX12_PIPELINE_STATE_STREAM_PRIMITIVE_TOPOLOGY PrimitiveTopologyType;
        public CD3DX12_PIPELINE_STATE_STREAM_VS VS;
        public CD3DX12_PIPELINE_STATE_STREAM_PS PS;
        public CD3DX12_PIPELINE_STATE_STREAM_DEPTH_STENCIL_FORMAT DSVFormat;
        public CD3DX12_PIPELINE_STATE_STREAM_RENDER_TARGET_FORMATS RTVFormats;
    }

    protected override void UpdatePerspective()
    {
        base.UpdatePerspective();
        _projMatrix = Camera.GetProjectionMatrix();
    }

    protected override void Dispose(bool disposing)
    {
        Context.CommandQueue.Flush();
        _cube.Dispose();
        _pxlShader.Dispose();
        _vtxShader.Dispose();
        _rootSignature.Dispose();
        _depthBuffer.Dispose();
        _pipelineState.Dispose();

        base.Dispose(disposing);
    }

}
