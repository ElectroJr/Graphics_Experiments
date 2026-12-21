using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static DirectXDemo.Game;

namespace DirectXDemo;

public sealed class DirectXContext : IDisposable
{
    public HWND Hwnd;
    public int NumBuffers;
    public uint Width;
    public uint Height;
#if DEBUG
    public ComPtr<ID3D12Debug> DebugInterface;
#endif
    public ComPtr<ID3D12Device2> Device;
    public ComPtr<ID3D12CommandQueue> CommandQueue;
    public ComPtr<IDXGISwapChain4> SwapChain;
    public ComPtr<ID3D12Fence> Fence;
    public ComPtr<ID3D12DescriptorHeap> RtvDescriptorHeap;
    public ComPtr<ID3D12GraphicsCommandList> CommandList;
    public ComPtr<ID3D12Resource>[] BackBuffers;
    public ComPtr<ID3D12CommandAllocator>[] CommandAllocators;
    public uint CurrentBackBufferIndex;
    public uint RtvDescriptorSize;
    public ulong FenceValue;
    public ulong[] FrameFenceValues;
    public HANDLE FenceEvent;
    private bool _disposed;
    public readonly bool TearingSupported;
    public bool Vsync = true;

    public unsafe DirectXContext(HWND hwnd, uint width, uint height, int numBuffers)
    {
        Hwnd = hwnd;
        NumBuffers = numBuffers;
        Width = width;
        Height = height;

#if DEBUG
        DebugInterface = default;
        var result = DirectX.D3D12GetDebugInterface(Windows.__uuidof<ID3D12Debug>(), (void**) DebugInterface.GetAddressOf());
        ThrowIfFailed(result);
        DebugInterface.Get()->EnableDebugLayer();
#endif

        TearingSupported = CheckTearingSupport();
        Console.WriteLine(TearingSupported ? "Tearing is supported" : "Tearing is not supported");

        using var adapter = GetAdapter();
        Device = CreateDevice(adapter);
        CommandQueue = CreateCommandQueue(Device, D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT);
        SwapChain = CreateSwapChain(Hwnd, CommandQueue, Width, Height, NumBuffers);
        CurrentBackBufferIndex = SwapChain.Get()->GetCurrentBackBufferIndex();
        RtvDescriptorHeap = CreateDescriptorHeap(Device, D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV, numBuffers);
        RtvDescriptorSize = Device.Get()->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        BackBuffers = new ComPtr<ID3D12Resource>[numBuffers];
        UpdateRenderTargetViews(Device, SwapChain, RtvDescriptorHeap, BackBuffers);

        CommandAllocators = new ComPtr<ID3D12CommandAllocator>[numBuffers];
        for (var i = 0; i < numBuffers; ++i)
        {
            CommandAllocators[i] = CreateCommandAllocator(Device, D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT);
        }

        CommandList = CreateCommandList(Device, CommandAllocators[CurrentBackBufferIndex], D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT);
        Fence = CreateFence(Device);
        FrameFenceValues = new ulong[numBuffers];
        FenceEvent = CreateEventHandle();
    }

    private static unsafe ComPtr<IDXGIAdapter4> GetAdapter()
    {
        using ComPtr<IDXGIFactory4> dxgiFactory = default;
        uint createFactoryFlags = 0;
#if DEBUG
        createFactoryFlags = DXGI.DXGI_CREATE_FACTORY_DEBUG;
#endif
        ThrowIfFailed(DirectX.CreateDXGIFactory2(createFactoryFlags, Windows.__uuidof<IDXGIFactory4>(), (void**) dxgiFactory.GetAddressOf()));
        using ComPtr<IDXGIAdapter1> dxgiAdapter1 = default;
        ComPtr<IDXGIAdapter4> dxgiAdapter4 = default;

        // Find the graphics device with the largest dedicated vram
        nuint maxVram = 0;
        for (uint i = 0; dxgiFactory.Get()->EnumAdapters1(i, dxgiAdapter1.GetAddressOf()) != DXGI.DXGI_ERROR_NOT_FOUND; ++i)
        {
            DXGI_ADAPTER_DESC1 desc = default;
            dxgiAdapter1.Get()->GetDesc1(&desc);

            // Skip software renderer
            if ((desc.Flags & (uint) DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE) != 0)
                continue;

            var gpuName = new string(desc.Description);
            Console.WriteLine($"Found GPU: {gpuName}");

            // Check to see if the adapter can create a D3D12 device without actually creating it.
            if (!Succeeded(DirectX.D3D12CreateDevice((IUnknown*) dxgiAdapter1.Get(), D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0, Windows.__uuidof<ID3D12Device>(), null)))
                continue;

            if (desc.DedicatedVideoMemory <= maxVram)
                continue;

            maxVram = desc.DedicatedVideoMemory;
            ThrowIfFailed(dxgiAdapter1.As(&dxgiAdapter4));
        }

        return dxgiAdapter4;
    }

    private static unsafe ComPtr<ID3D12Device2> CreateDevice(ComPtr<IDXGIAdapter4> adapter)
    {
        ComPtr<ID3D12Device2> device = default;
        ThrowIfFailed(DirectX.D3D12CreateDevice((IUnknown*) adapter.Get(), D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0, Windows.__uuidof<ID3D12Device2>(),
            (void**) device.GetAddressOf()));

#if DEBUG
        using ComPtr<ID3D12InfoQueue> pInfoQueue = default;
        ThrowIfFailed(device.As(&pInfoQueue));
        pInfoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_CORRUPTION, true);
        pInfoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_ERROR, true);
        pInfoQueue.Get()->SetBreakOnSeverity(D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_WARNING, true);
        Span<D3D12_MESSAGE_SEVERITY> severities = [D3D12_MESSAGE_SEVERITY.D3D12_MESSAGE_SEVERITY_INFO];

        // Suppress individual messages by their ID
        Span<D3D12_MESSAGE_ID> denyIds =
        [
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_CLEARRENDERTARGETVIEW_MISMATCHINGCLEARVALUE,
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_MAP_INVALID_NULLRANGE,
            D3D12_MESSAGE_ID.D3D12_MESSAGE_ID_UNMAP_INVALID_NULLRANGE
        ];

        D3D12_INFO_QUEUE_FILTER filter = default;
        filter.DenyList.NumSeverities = (uint) severities.Length;
        filter.DenyList.pSeverityList = (D3D12_MESSAGE_SEVERITY*) Unsafe.AsPointer(ref MemoryMarshal.GetReference(severities));
        filter.DenyList.NumIDs = (uint) denyIds.Length;
        filter.DenyList.pIDList = (D3D12_MESSAGE_ID*) Unsafe.AsPointer(ref MemoryMarshal.GetReference(denyIds));

        ThrowIfFailed(pInfoQueue.Get()->PushStorageFilter(&filter));
#endif

        return device;
    }

    private static unsafe ComPtr<ID3D12CommandQueue> CreateCommandQueue(ComPtr<ID3D12Device2> device, D3D12_COMMAND_LIST_TYPE type)
    {
        ComPtr<ID3D12CommandQueue> queue = default;
        D3D12_COMMAND_QUEUE_DESC desc = default;
        desc.Type = type;
        desc.Priority = (int) D3D12_COMMAND_QUEUE_PRIORITY.D3D12_COMMAND_QUEUE_PRIORITY_NORMAL;
        desc.Flags = D3D12_COMMAND_QUEUE_FLAGS.D3D12_COMMAND_QUEUE_FLAG_NONE;
        desc.NodeMask = 0;
        ThrowIfFailed(device.Get()->CreateCommandQueue(&desc, Windows.__uuidof<ID3D12CommandQueue>(), (void**) queue.GetAddressOf()));
        return queue;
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

    private static unsafe ComPtr<IDXGISwapChain4> CreateSwapChain(HWND hWnd, ComPtr<ID3D12CommandQueue> commandQueue, uint width, uint height, int bufferCount)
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
            (IUnknown*) commandQueue.Get(),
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

    public static unsafe ComPtr<ID3D12DescriptorHeap> CreateDescriptorHeap(ComPtr<ID3D12Device2> device, D3D12_DESCRIPTOR_HEAP_TYPE type, int numDescriptors)
    {
        ComPtr<ID3D12DescriptorHeap> heap =  default;
        D3D12_DESCRIPTOR_HEAP_DESC desc = default;
        desc.NumDescriptors = (uint) numDescriptors;
        desc.Type = type;
        ThrowIfFailed(device.Get()->CreateDescriptorHeap(&desc, Windows.__uuidof<ID3D12DescriptorHeap>(), (void**) heap.GetAddressOf()));
        return heap;
    }

    public static unsafe void UpdateRenderTargetViews(ComPtr<ID3D12Device2> d, ComPtr<IDXGISwapChain4> c, ComPtr<ID3D12DescriptorHeap> descriptorHeap, ComPtr<ID3D12Resource>[] buffers)
    {
        var device = d.Get();
        var chain = c.Get();

        var rtvDescriptorSize = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        var rtvHandle = descriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();

        for (uint i = 0; i < buffers.Length; ++i)
        {
            ComPtr<ID3D12Resource> backBuffer = default;
            ThrowIfFailed(chain->GetBuffer(i, Windows.__uuidof<ID3D12Resource>(), (void**) backBuffer.GetAddressOf()));
            device->CreateRenderTargetView(backBuffer.Get(), null, rtvHandle);
            buffers[i] = backBuffer;
            rtvHandle.Offset((int)rtvDescriptorSize);
        }
    }

    public static unsafe ComPtr<ID3D12CommandAllocator> CreateCommandAllocator(ComPtr<ID3D12Device2> device, D3D12_COMMAND_LIST_TYPE type)
    {
        ComPtr<ID3D12CommandAllocator> commandAllocator = default;
        ThrowIfFailed(device.Get()->CreateCommandAllocator(type, Windows.__uuidof<ID3D12CommandAllocator>(), (void**) commandAllocator.GetAddressOf()));
        return commandAllocator;
    }

    public static unsafe ComPtr<ID3D12GraphicsCommandList> CreateCommandList(ComPtr<ID3D12Device2> device, ComPtr<ID3D12CommandAllocator> commandAllocator, D3D12_COMMAND_LIST_TYPE type)
    {
        ComPtr<ID3D12GraphicsCommandList> commandList = default;
        ThrowIfFailed(device.Get()->CreateCommandList(0, type, commandAllocator.Get(), null, Windows.__uuidof<ID3D12GraphicsCommandList>(), (void**) commandList.GetAddressOf()));
        ThrowIfFailed(commandList.Get()->Close());
        return commandList;
    }

    public static unsafe ComPtr<ID3D12Fence> CreateFence(ComPtr<ID3D12Device2> device)
    {
        ComPtr<ID3D12Fence> fence = default;
        ThrowIfFailed(device.Get()->CreateFence(0, D3D12_FENCE_FLAGS.D3D12_FENCE_FLAG_NONE, Windows.__uuidof<ID3D12Fence>(), (void**) fence.GetAddressOf()));
        return fence;
    }

    public static unsafe HANDLE CreateEventHandle()
    {
        HANDLE fenceEvent = default;
        fenceEvent = Windows.CreateEventW(null, false, false, null);
        return fenceEvent;
    }

    public static unsafe ulong Signal(ComPtr<ID3D12CommandQueue> commandQueue, ComPtr<ID3D12Fence> fence, ref ulong fenceValue)
    {
        var fenceValueForSignal = ++fenceValue;
        ThrowIfFailed(commandQueue.Get()->Signal(fence.Get(), fenceValueForSignal));
        return fenceValueForSignal;
    }

    public static unsafe void WaitForFenceValue(ComPtr<ID3D12Fence> fence, ulong fenceValue, HANDLE fenceEvent, uint miliseconds = uint.MaxValue)
    {
        if (fence.Get()->GetCompletedValue() >= fenceValue)
            return;

        ThrowIfFailed(fence.Get()->SetEventOnCompletion(fenceValue, fenceEvent));
        Windows.WaitForSingleObject(fenceEvent, miliseconds);
    }

    public static void Flush(ComPtr<ID3D12CommandQueue> commandQueue, ComPtr<ID3D12Fence> fence, ref ulong fenceValue, HANDLE fenceEvent)
    {
        var fenceValueForSignal = Signal(commandQueue, fence, ref fenceValue);
        WaitForFenceValue(fence, fenceValueForSignal, fenceEvent);
    }

    public unsafe void Present()
    {
        var backBuffer = BackBuffers[CurrentBackBufferIndex].Get();
        var commandList = CommandList.Get();

        var barrier = D3D12_RESOURCE_BARRIER.InitTransition(backBuffer, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_RENDER_TARGET,
            D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PRESENT);
        commandList->ResourceBarrier(1, &barrier);

        ThrowIfFailed(commandList->Close());
        var commandListCast = (ID3D12CommandList*) commandList;
        CommandQueue.Get()->ExecuteCommandLists(1, &commandListCast);

        var syncInterval = (uint) (Vsync ? 1 : 0);
        var presentFlags = TearingSupported && !Vsync ? DXGI.DXGI_PRESENT_ALLOW_TEARING : 0;
        ThrowIfFailed(SwapChain.Get()->Present(syncInterval, presentFlags));

        // Set up the fence for the current frame
        FrameFenceValues[CurrentBackBufferIndex] = Signal(CommandQueue, Fence, ref FenceValue);

        // Move to the next back buffer, and wait for the fence in case that previous frame has not finished yet.
        CurrentBackBufferIndex = SwapChain.Get()->GetCurrentBackBufferIndex();
        WaitForFenceValue(Fence, FrameFenceValues[CurrentBackBufferIndex], FenceEvent);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    ~DirectXContext()
    {
        Dispose(false);
    }

    public void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (FenceEvent != HANDLE.NULL)
            Windows.CloseHandle(FenceEvent);

        DebugInterface.Dispose();
        Device.Dispose();
        CommandQueue.Dispose();
        SwapChain.Dispose();
        CommandList.Dispose();
        RtvDescriptorHeap.Dispose();
        Fence.Dispose();

        foreach (var com in CommandAllocators)
        {
            com.Dispose();
        }

        foreach (var com in BackBuffers)
        {
            com.Dispose();
        }

        _disposed = true;
    }
}
