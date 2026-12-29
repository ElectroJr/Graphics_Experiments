using System.Numerics;
using DirectXCube;
using DirectXLib;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static DirectXLib.DirectXContext;

namespace DirectXTexture;

public class GameXTexture : GameXCube
{
    private ComPtr<ID3D12RootSignature> _rootSignature;
    private ComPtr<ID3D12PipelineState> _pipelineState;
    private TextureQuad _quad;
    private Texture _texture;
    private Shader _vtxShader;
    private Shader _pxlShader;

    public new static void Main()
    {
        var game = new GameXTexture(800, 600, "DirectX Texture");
        game.Load();
        game.Run();
    }

    public GameXTexture(int width, int height, string title) : base(width, height, title)
    {
        Camera.Position =  new Vector3(0, 0, -1.2f);
    }

    protected override unsafe void Load()
    {
        var cmd = Context.CommandQueue.GetCommandList();
        _quad = new TextureQuad(Context, cmd);
        _texture = new Texture("test.jpg", Context, cmd);
        var fence = Context.CommandQueue.ExecuteCommandList(ref cmd);

        _vtxShader = new Shader(Context, "VertexShader.hlsl", "vs_5_1", typeof(GameXTexture).Assembly);
        _pxlShader = new Shader(Context, "PixelShader.hlsl", "ps_5_1", typeof(GameXTexture).Assembly);
        _rootSignature = CreateRootSignature(Context.Device.Get());
        _pipelineState = CreatePipelineState(Context.Device.Get());


        Context.CommandQueue.WaitForFenceValue(fence);
        _quad.DisposeIntermediate();
        _texture.DisposeIntermediate();
    }


    protected override void Update(float elapsed)
    {
        ProjMatrix = Camera.GetProjectionMatrix();

        // Update the model matrix.
        var seconds = (float) (DateTime.Now - Start).TotalSeconds;
        var angle = 0;//seconds * 90.0f;
        var rotationAxis = new Vector3(0, 1, 1);
        ModelMatrix = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(rotationAxis), DegreesToRadians(angle));
        ViewMatrix = Camera.GetViewMatrix();
    }

    protected override unsafe void RenderX(ID3D12GraphicsCommandList* commandList)
    {
        // Clear screen & depth
        Context.Clear(commandList, default);
        Context.ClearDepth(commandList);

        // Set pipeline & signature
        commandList->SetPipelineState(_pipelineState.Get());
        commandList->SetGraphicsRootSignature(_rootSignature.Get());

        // Set up input assembler
        var vbo = _quad.VboView;
        commandList->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY.D3D_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        commandList->IASetVertexBuffers(0, 1, &vbo);

        // Set up rasterizer
        var vp = Viewport;
        var rect = ScissorRect;
        commandList->RSSetViewports(1, &vp);
        commandList->RSSetScissorRects(1, &rect);

        // Bind RT
        var rtv = Context.GetCurrentRtv();
        var dsv = Context.GetDsv();
        commandList->OMSetRenderTargets(1, &rtv, false, &dsv);

        // Update the texture quad's mvp matrix
        var model = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(0, 0, 1);
        var mvpMatrix = model * ViewMatrix * ProjMatrix;
        commandList->SetGraphicsRoot32BitConstants(0, (uint) (sizeof(Matrix4x4) / sizeof(float)), &mvpMatrix, 0);

        // Bind SRV
        var srvHeap = Context.SrvDescriptorHeap.Get();
        commandList->SetDescriptorHeaps(1, &srvHeap);
        commandList->SetGraphicsRootDescriptorTable(1, srvHeap->GetGPUDescriptorHandleForHeapStart());

        // Draw the texture
        commandList->DrawInstanced((uint) TextureQuad.Vertices.Length/5, 1, 0, 0);
    }

    private unsafe ComPtr<ID3D12PipelineState> CreatePipelineState(ID3D12Device2* device)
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
        fixed (byte* c = "UV"u8)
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
                Format = DXGI_FORMAT.DXGI_FORMAT_R32G32_FLOAT,
                AlignedByteOffset = D3D12.D3D12_APPEND_ALIGNED_ELEMENT,
                InputSlotClass = D3D12_INPUT_CLASSIFICATION.D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA
            };

            var inputLayoutDesc = new D3D12_INPUT_LAYOUT_DESC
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
                                 | D3D12_ROOT_SIGNATURE_FLAGS.D3D12_ROOT_SIGNATURE_FLAG_DENY_GEOMETRY_SHADER_ROOT_ACCESS;

        D3D12_DESCRIPTOR_RANGE1 range = default;
        range.Init(D3D12_DESCRIPTOR_RANGE_TYPE.D3D12_DESCRIPTOR_RANGE_TYPE_SRV, 1, 0, 0, D3D12_DESCRIPTOR_RANGE_FLAGS.D3D12_DESCRIPTOR_RANGE_FLAG_DATA_STATIC);

        // A 32-bit constant root parameter and a texture range
        Span<D3D12_ROOT_PARAMETER1> rootParameters = stackalloc D3D12_ROOT_PARAMETER1[2];
        rootParameters[0].InitAsConstants((uint) (sizeof(Matrix4x4) / sizeof(float)), 0, 0, D3D12_SHADER_VISIBILITY.D3D12_SHADER_VISIBILITY_VERTEX);
        rootParameters[1].InitAsDescriptorTable(1, &range, D3D12_SHADER_VISIBILITY.D3D12_SHADER_VISIBILITY_PIXEL);

        D3D12_STATIC_SAMPLER_DESC sampler = default;
        sampler.Filter = D3D12_FILTER.D3D12_FILTER_MIN_MAG_MIP_POINT;
        sampler.AddressU = D3D12_TEXTURE_ADDRESS_MODE.D3D12_TEXTURE_ADDRESS_MODE_BORDER;
        sampler.AddressV = D3D12_TEXTURE_ADDRESS_MODE.D3D12_TEXTURE_ADDRESS_MODE_BORDER;
        sampler.AddressW = D3D12_TEXTURE_ADDRESS_MODE.D3D12_TEXTURE_ADDRESS_MODE_BORDER;
        sampler.MipLODBias = 0;
        sampler.MaxAnisotropy = 0;
        sampler.ComparisonFunc = D3D12_COMPARISON_FUNC.D3D12_COMPARISON_FUNC_NEVER;
        sampler.BorderColor = D3D12_STATIC_BORDER_COLOR.D3D12_STATIC_BORDER_COLOR_TRANSPARENT_BLACK;
        sampler.MinLOD = 0.0f;
        sampler.MaxLOD = D3D12.D3D12_FLOAT32_MAX;
        sampler.ShaderRegister = 0;
        sampler.RegisterSpace = 0;
        sampler.ShaderVisibility = D3D12_SHADER_VISIBILITY.D3D12_SHADER_VISIBILITY_PIXEL;

        using ComPtr<ID3DBlob> rootSignatureBlob = default;
        using ComPtr<ID3DBlob> errorBlob = default;

        D3D12_VERSIONED_ROOT_SIGNATURE_DESC rootSignatureDescription = default;
        fixed (D3D12_ROOT_PARAMETER1* pRootParameters = &rootParameters[0])
        {
            rootSignatureDescription.Init_1_1((uint) rootParameters.Length, pRootParameters, 1, &sampler, rootSignatureFlags);
        }

        // Serialize the root signature.
        ThrowIfFailed(DirectX.D3DX12SerializeVersionedRootSignature(&rootSignatureDescription, featureData.HighestVersion, rootSignatureBlob.GetAddressOf(), errorBlob.GetAddressOf()));

        ComPtr<ID3D12RootSignature> sig = default;
        // Create the root signature.
        ThrowIfFailed(device->CreateRootSignature(0, rootSignatureBlob.Get()->GetBufferPointer(), rootSignatureBlob.Get()->GetBufferSize(), Windows.__uuidof<ID3D12RootSignature>(), (void**) sig.GetAddressOf()));

        return sig;
    }

    protected override void Dispose(bool disposing)
    {
        Context.CommandQueue.Flush();
        _quad?.Dispose();
        _pxlShader?.Dispose();
        _vtxShader?.Dispose();
        _rootSignature.Dispose();
        _pipelineState.Dispose();
        _texture?.Dispose();

        base.Dispose(disposing);
    }

}
