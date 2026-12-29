using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace DirectXLib;

public sealed class DirectXContext : IDisposable
{
    public HWND Hwnd;
    public int NumFrames;
    public uint Width;
    public uint Height;
    public ComPtr<ID3D12Device2> Device;
    public CommandQueue CommandQueue;
    public ComPtr<IDXGISwapChain4> SwapChain;

    /// <summary>
    /// Render Target View (RTV) descriptor heap
    /// </summary>
    public ComPtr<ID3D12DescriptorHeap> RtvDescriptorHeap;

    /// <summary>
    /// Depth/Stencil View (DSV) descriptor heap
    /// </summary>
    public ComPtr<ID3D12DescriptorHeap> DsvDescriptorHeap;

    /// <summary>
    /// Shader Resource View (SRV) descriptor heap
    /// </summary>
    public ComPtr<ID3D12DescriptorHeap> SrvDescriptorHeap;

    public ComPtr<ID3D12GraphicsCommandList> RenderCommandList;
    public ComPtr<ID3D12Resource>[] BackBuffers;
    public uint CurrentBackBufferIndex;
    public uint RtvDescriptorSize;
    public ulong[] FrameFenceValues;
    private bool _disposed;
    public readonly bool TearingSupported;
    public bool Vsync = true;

    public unsafe DirectXContext(HWND hwnd, uint width, uint height, int numFrames)
    {
        Hwnd = hwnd;
        NumFrames = numFrames;
        Width = width;
        Height = height;
        EnableDebugLayer();

        TearingSupported = CheckTearingSupport();
        Console.WriteLine(TearingSupported ? "Tearing is supported" : "Tearing is not supported");

        using var adapter = GetAdapter();
        Device = CreateDevice(adapter);
        CommandQueue = new CommandQueue(Device, D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT);
        SwapChain = CreateSwapChain(Hwnd, CommandQueue, Width, Height, NumFrames);
        CurrentBackBufferIndex = SwapChain.Get()->GetCurrentBackBufferIndex();
        RtvDescriptorHeap = CreateDescriptorHeap(Device, D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV, numFrames);
        SrvDescriptorHeap = CreateDescriptorHeap(Device, D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV, 1, flags:D3D12_DESCRIPTOR_HEAP_FLAGS.D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE);
        DsvDescriptorHeap = CreateDescriptorHeap(Device, D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_DSV, 1);
        RtvDescriptorSize = Device.Get()->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        BackBuffers = new ComPtr<ID3D12Resource>[numFrames];
        UpdateRenderTargetViews(Device, SwapChain, RtvDescriptorHeap, BackBuffers);
        FrameFenceValues = new ulong[numFrames];
    }

    [Conditional("DEBUG")]
    public unsafe void EnableDebugLayer()
    {
        using ComPtr<ID3D12Debug> dbg = default;
        ThrowIfFailed(DirectX.D3D12GetDebugInterface(Windows.__uuidof<ID3D12Debug>(), (void**) dbg.GetAddressOf()));
        dbg.Get()->EnableDebugLayer();
    }

    [Conditional("DEBUG")]
    public unsafe void ReportLive()
    {
        using ComPtr<IDXGIDebug1> dbg = default;
        ThrowIfFailed(DirectX.DXGIGetDebugInterface1(0, Windows.__uuidof<IDXGIDebug1>(), (void**) dbg.GetAddressOf()));
        dbg.Get()->ReportLiveObjects(DXGI.DXGI_DEBUG_ALL, DXGI_DEBUG_RLO_FLAGS.DXGI_DEBUG_RLO_ALL);
    }

    private static unsafe ComPtr<IDXGIAdapter4> GetAdapter()
    {
        using ComPtr<IDXGIFactory4> dxgiFactory = default;
        uint createFactoryFlags = 0;
#if DEBUG
        createFactoryFlags = DXGI.DXGI_CREATE_FACTORY_DEBUG;
#endif
        ThrowIfFailed(DirectX.CreateDXGIFactory2(createFactoryFlags, Windows.__uuidof<IDXGIFactory4>(), (void**) dxgiFactory.GetAddressOf()));
        ComPtr<IDXGIAdapter1> dxgiAdapter1 = default;
        ComPtr<IDXGIAdapter4> dxgiAdapter4 = default;

        // Find the graphics device with the largest dedicated vram
        nuint maxVram = 0;
        for (uint i = 0; dxgiFactory.Get()->EnumAdapters1(i, dxgiAdapter1.GetAddressOf()) != DXGI.DXGI_ERROR_NOT_FOUND; ++i)
        {
            DXGI_ADAPTER_DESC1 desc = default;
            dxgiAdapter1.Get()->GetDesc1(&desc);

            // Skip software renderer
            if ((desc.Flags & (uint) DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE) != 0)
            {
                dxgiAdapter1.Dispose();
                continue;
            }

            var gpuName = new string(desc.Description);
            Console.WriteLine($"Found GPU: {gpuName}");

            // Check to see if the adapter can create a D3D12 device without actually creating it.
            if (!Succeeded(DirectX.D3D12CreateDevice((IUnknown*) dxgiAdapter1.Get(), D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0, Windows.__uuidof<ID3D12Device>(), null)))
            {
                dxgiAdapter1.Dispose();
                continue;
            }

            if (desc.DedicatedVideoMemory <= maxVram)
            {
                dxgiAdapter1.Dispose();
                continue;
            }

            maxVram = desc.DedicatedVideoMemory;
            ThrowIfFailed(dxgiAdapter1.As(&dxgiAdapter4));
            dxgiAdapter1.Dispose();
        }

        return dxgiAdapter4;
    }

    private static unsafe ComPtr<ID3D12Device2> CreateDevice(IDXGIAdapter4* adapter)
    {
        ComPtr<ID3D12Device2> device = default;
        ThrowIfFailed(DirectX.D3D12CreateDevice((IUnknown*) adapter, D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0, Windows.__uuidof<ID3D12Device2>(),
            (void**) device.GetAddressOf()));

#if DEBUG
        using ComPtr<ID3D12InfoQueue> infoQueue = default;
        ThrowIfFailed(device.As(&infoQueue));
        infoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_CORRUPTION, true);
        infoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_ERROR, true);
        infoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_WARNING, true);
        Span<D3D12_MESSAGE_SEVERITY> severities = [D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_INFO];

        // Suppress individual messages by their ID
        Span<D3D12_MESSAGE_ID> denyIds =
        [
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_CLEARRENDERTARGETVIEW_MISMATCHINGCLEARVALUE,
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_MAP_INVALID_NULLRANGE,
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_UNMAP_INVALID_NULLRANGE
        ];

        fixed (D3D12_MESSAGE_SEVERITY* pSeverities = severities)
        fixed (D3D12_MESSAGE_ID* pDenyIds = denyIds)
        {
            D3D12_INFO_QUEUE_FILTER filter = default;
            filter.DenyList.NumSeverities = (uint) severities.Length;
            filter.DenyList.pSeverityList = pSeverities;
            filter.DenyList.NumIDs = (uint) denyIds.Length;
            filter.DenyList.pIDList = pDenyIds;
            ThrowIfFailed(infoQueue.Get()->PushStorageFilter(&filter));
        }
#endif

        return device;
    }

    private static unsafe bool CheckTearingSupport()
    {
        BOOL allowTearing = false;

        using ComPtr<IDXGIFactory4> factory4 = default;
        if (!Succeeded(DirectX.CreateDXGIFactory1(Windows.__uuidof<IDXGIFactory4>(), (void**) factory4.GetAddressOf())))
            return allowTearing;

        using ComPtr<IDXGIFactory5> factory5 = default;
        if (!Succeeded(factory4.As(&factory5)))
            return allowTearing;

        if (Failed(factory5.Get()->CheckFeatureSupport(
                DXGI_FEATURE.DXGI_FEATURE_PRESENT_ALLOW_TEARING,
                &allowTearing, (uint) sizeof(BOOL))))
        {
            allowTearing = false;
        }

        return allowTearing;
    }

    private static unsafe ComPtr<IDXGISwapChain4> CreateSwapChain(HWND hWnd, ID3D12CommandQueue* commandQueue, uint width, uint height, int bufferCount)
    {
        ComPtr<IDXGISwapChain4> dxgiSwapChain4 = default;
        using ComPtr<IDXGIFactory4> dxgiFactory4 = default;
        uint createFactoryFlags = 0;
#if DEBUG
        createFactoryFlags = DXGI.DXGI_CREATE_FACTORY_DEBUG;
#endif
        ThrowIfFailed(DirectX.CreateDXGIFactory2(createFactoryFlags, Windows.__uuidof<IDXGIFactory4>(), (void**) dxgiFactory4.GetAddressOf()));

        DXGI_SWAP_CHAIN_DESC1 swapChainDesc = default;
        swapChainDesc.Width = width;
        swapChainDesc.Height = height;
        swapChainDesc.Format = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM;
        swapChainDesc.Stereo = false;
        swapChainDesc.SampleDesc = new DXGI_SAMPLE_DESC(1, 0);
        swapChainDesc.BufferUsage = DXGI.DXGI_USAGE_RENDER_TARGET_OUTPUT;
        swapChainDesc.BufferCount = (uint) bufferCount;
        swapChainDesc.Scaling = DXGI_SCALING.DXGI_SCALING_STRETCH;
        swapChainDesc.SwapEffect = DXGI_SWAP_EFFECT.DXGI_SWAP_EFFECT_FLIP_DISCARD;
        swapChainDesc.AlphaMode = DXGI_ALPHA_MODE.DXGI_ALPHA_MODE_UNSPECIFIED;
        swapChainDesc.Flags = (uint) (CheckTearingSupport() ? DXGI_SWAP_CHAIN_FLAG.DXGI_SWAP_CHAIN_FLAG_ALLOW_TEARING : 0);
        using ComPtr<IDXGISwapChain1> swapChain1 = default;
        ThrowIfFailed(dxgiFactory4.Get()->CreateSwapChainForHwnd(
            (IUnknown*) commandQueue,
            hWnd,
            &swapChainDesc,
            null,
            null,
            swapChain1.GetAddressOf()));

        // Disable the Alt+Enter fullscreen toggle feature.
        ThrowIfFailed(dxgiFactory4.Get()->MakeWindowAssociation(hWnd, DXGI.DXGI_MWA_NO_ALT_ENTER));

        ThrowIfFailed(swapChain1.As(&dxgiSwapChain4));
        return dxgiSwapChain4;
    }

    public unsafe ComPtr<ID3D12Resource> CreateTextureResource(int width, int height, DXGI_FORMAT fmt)
    {
        var textureDesc = D3D12_RESOURCE_DESC.Tex2D(
            fmt,
            (uint) width,
            (uint) height,
            mipLevels: 1
        );

        return CreateResource(&textureDesc);
    }

    public unsafe ComPtr<ID3D12Resource> CreateBufferResource(ulong size, D3D12_RESOURCE_FLAGS flags = D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_NONE)
    {
        var desc = D3D12_RESOURCE_DESC.Buffer(size, flags);
        return CreateResource(&desc);
    }

    public unsafe ComPtr<ID3D12Resource> CreateResource(D3D12_RESOURCE_DESC* desc, D3D12_RESOURCE_STATES state = D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COMMON)
    {
        ComPtr<ID3D12Resource> pDestinationResource = default;
        var heapProps = new D3D12_HEAP_PROPERTIES(D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_DEFAULT);
        ThrowIfFailed(Device.Get()->CreateCommittedResource(
            &heapProps,
            D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
            desc,
            state,
            null,
            Windows.__uuidof<ID3D12Resource>(),
            (void**) pDestinationResource.GetAddressOf()));
        return pDestinationResource;
    }

    public unsafe ComPtr<ID3D12Resource> CreateUploadResource(ulong size)
    {
        ComPtr<ID3D12Resource> uploadBuffer = default;
        var heapProps = new D3D12_HEAP_PROPERTIES(D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_UPLOAD);
        var desc = D3D12_RESOURCE_DESC.Buffer(size);
        ThrowIfFailed(Device.Get()->CreateCommittedResource(
            &heapProps,
            D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
            &desc,
            D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_GENERIC_READ,
            null,
            Windows.__uuidof<ID3D12Resource>(),
            (void**) uploadBuffer.GetAddressOf()));
        return uploadBuffer;
    }

    public static unsafe ComPtr<ID3D12DescriptorHeap> CreateDescriptorHeap(ID3D12Device2* device, D3D12_DESCRIPTOR_HEAP_TYPE type, int numDescriptors,
        D3D12_DESCRIPTOR_HEAP_FLAGS flags = D3D12_DESCRIPTOR_HEAP_FLAGS.D3D12_DESCRIPTOR_HEAP_FLAG_NONE)
    {
        ComPtr<ID3D12DescriptorHeap> heap =  default;
        D3D12_DESCRIPTOR_HEAP_DESC desc = default;
        desc.NumDescriptors = (uint) numDescriptors;
        desc.Type = type;
        desc.Flags = flags;
        ThrowIfFailed(device->CreateDescriptorHeap(&desc, Windows.__uuidof<ID3D12DescriptorHeap>(), (void**) heap.GetAddressOf()));
        return heap;
    }

    public static unsafe void UpdateRenderTargetViews(ID3D12Device2* device, IDXGISwapChain4* chain, ID3D12DescriptorHeap* descriptorHeap, ComPtr<ID3D12Resource>[] buffers)
    {
        var rtvDescriptorSize = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        var rtvHandle = descriptorHeap->GetCPUDescriptorHandleForHeapStart();

        for (uint i = 0; i < buffers.Length; ++i)
        {
            ComPtr<ID3D12Resource> backBuffer = default;
            ThrowIfFailed(chain->GetBuffer(i, Windows.__uuidof<ID3D12Resource>(), (void**) backBuffer.GetAddressOf()));
            device->CreateRenderTargetView(backBuffer.Get(), null, rtvHandle);
            buffers[i] = backBuffer;
            rtvHandle.Offset((int)rtvDescriptorSize);
        }
    }

    public unsafe void Present()
    {
        if (RenderCommandList.Get() == null)
            return;

        var backBuffer = BackBuffers[CurrentBackBufferIndex].Get();
        var commandList = RenderCommandList.Get();

        TransitionResource(commandList, backBuffer, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_RENDER_TARGET, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PRESENT);

        var fenceValue = CommandQueue.ExecuteCommandList(ref RenderCommandList);
        Debug.Assert(RenderCommandList.Get() == null);

        var syncInterval = (uint) (Vsync ? 1 : 0);
        var presentFlags = TearingSupported && !Vsync ? DXGI.DXGI_PRESENT_ALLOW_TEARING : 0;
        ThrowIfFailed(SwapChain.Get()->Present(syncInterval, presentFlags));

        // Set up the fence for the current frame
        FrameFenceValues[CurrentBackBufferIndex] = fenceValue;

        // Move to the next back buffer, and wait for the fence in case that previous frame has not finished yet.
        CurrentBackBufferIndex = SwapChain.Get()->GetCurrentBackBufferIndex();
        CommandQueue.WaitForFenceValue(FrameFenceValues[CurrentBackBufferIndex]);
    }

    public unsafe void UpdateBufferResource<T>(
        ID3D12GraphicsCommandList* commandList,
        out ComPtr<ID3D12Resource> pDestinationResource,
        out ComPtr<ID3D12Resource> pIntermediateResource,
        Span<T> bufferData,
        D3D12_RESOURCE_FLAGS flags = D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_NONE)
        where T : unmanaged
    {
        var size = (ulong)(bufferData.Length * sizeof(T));
        pDestinationResource = CreateBufferResource(size, flags);
        pIntermediateResource = CreateUploadResource(size);

        // Immediately copies managed data to intermediate unmanaged cpu memory, which will eventually be copied to the gpu when the command list is executed.
        fixed (T* bufferDataPtr = bufferData)
        {
            D3D12_SUBRESOURCE_DATA subresourceData = default;
            subresourceData.pData = bufferDataPtr;
            subresourceData.RowPitch = bufferData.Length;
            subresourceData.SlicePitch = subresourceData.RowPitch;

            DirectX.UpdateSubresources(commandList, pDestinationResource.Get(), pIntermediateResource.Get(), 0, 0, 1, &subresourceData);
        }
    }

    public static unsafe void TransitionResource(ID3D12GraphicsCommandList* commandList, ID3D12Resource* resource, D3D12_RESOURCE_STATES before, D3D12_RESOURCE_STATES after)
    {
        var barrier = D3D12_RESOURCE_BARRIER.InitTransition(resource, before, after);
        commandList->ResourceBarrier(1, &barrier);
    }

    public unsafe void Clear(ID3D12GraphicsCommandList* cmd, Vector4 color)
    {
        Clear(cmd, GetCurrentRtv(), color);
    }

    public unsafe void ClearDepth(ID3D12GraphicsCommandList* cmd, float depth = 1)
    {
        cmd->ClearDepthStencilView(GetDsv(), D3D12_CLEAR_FLAGS.D3D12_CLEAR_FLAG_DEPTH, depth, 0, 0, null);
    }

    public static unsafe void ClearDepth(ID3D12GraphicsCommandList* cmd, D3D12_CPU_DESCRIPTOR_HANDLE dsv, float depth = 1)
    {
        cmd->ClearDepthStencilView(dsv, D3D12_CLEAR_FLAGS.D3D12_CLEAR_FLAG_DEPTH, depth, 0, 0, null);
    }

    public unsafe D3D12_CPU_DESCRIPTOR_HANDLE GetCurrentRtv()
    {
        var rtv = RtvDescriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();
        rtv.Offset((int) (CurrentBackBufferIndex * RtvDescriptorSize));
        return rtv;
    }

    public unsafe D3D12_CPU_DESCRIPTOR_HANDLE GetDsv() => DsvDescriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();

    public static unsafe void Clear(ID3D12GraphicsCommandList* commandList, D3D12_CPU_DESCRIPTOR_HANDLE rtv, Vector4 color)
    {
        var clearColor = stackalloc float[] {color.X, color.Y, color.Z, color.W};
        commandList->ClearRenderTargetView(rtv, clearColor, 0, null);
    }

    public static bool ThrowIfFailed(HRESULT hr)
    {
        if (Succeeded(hr))
            return true;

        Marshal.ThrowExceptionForHR(hr);
        throw new Exception();
    }

    public unsafe void Resize(int width, int height)
    {
        Console.WriteLine($"Resizing: {width}x{height}");
        CommandQueue.Flush();
        for (var i = 0; i < NumFrames; ++i)
        {
            // Any references to the back buffers must be released
            // before the swap chain can be resized.
            BackBuffers[i].Reset();
            FrameFenceValues[i] = FrameFenceValues[CurrentBackBufferIndex];
        }

        DXGI_SWAP_CHAIN_DESC swapChainDesc = default;
        ThrowIfFailed(SwapChain.Get()->GetDesc(&swapChainDesc));
        ThrowIfFailed(SwapChain.Get()->ResizeBuffers((uint) NumFrames, (uint) width, (uint) height, swapChainDesc.BufferDesc.Format, swapChainDesc.Flags));

        CurrentBackBufferIndex = SwapChain.Get()->GetCurrentBackBufferIndex();
        UpdateRenderTargetViews(Device, SwapChain, RtvDescriptorHeap, BackBuffers);
    }

    public static bool Succeeded(HRESULT hr) => hr.SUCCEEDED && !hr.FAILED;
    public static bool Failed(HRESULT hr) => hr.FAILED;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    ~DirectXContext()
    {
        Dispose(false);
    }

    public unsafe void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (!disposing)
        {
            Console.WriteLine("Improperly disposed!");
            throw new Exception("Improperly disposed!");
        }

        CommandQueue.Flush();

        SwapChain.Dispose();
        SwapChain = default;

        Debug.Assert(RenderCommandList.Get() == null);
        RenderCommandList.Dispose();
        RenderCommandList = default;

        RtvDescriptorHeap.Dispose();
        RtvDescriptorHeap = default;

        DsvDescriptorHeap.Dispose();
        DsvDescriptorHeap = default;

        SrvDescriptorHeap.Dispose();
        SrvDescriptorHeap = default;

        foreach (var com in BackBuffers)
        {
            com.Dispose();
        }

        BackBuffers = default!;

        CommandQueue.Dispose(disposing);
        CommandQueue = default!;

        Device.Dispose();
        Device = default;

        ReportLive();

        _disposed = true;
    }
}
