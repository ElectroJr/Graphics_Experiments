using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static DirectXLib.DirectXContext;

namespace DirectXLib;

public class CommandQueue : IDisposable
{
    public ComPtr<ID3D12CommandQueue> Queue;
    private ComPtr<ID3D12Fence> _fence;
    public D3D12_COMMAND_LIST_TYPE Type;

    private readonly Queue<ComPtr<ID3D12GraphicsCommandList>>_listQueue = new();
    private readonly Queue<(ComPtr<ID3D12CommandAllocator> Alloc, ulong FenceValue)> _allocQueue = new();
    private Dictionary<IntPtr, ComPtr<ID3D12CommandAllocator>> _inUse = new();
    private ulong _fenceValue;
    private bool _disposed;

    public CommandQueue(ComPtr<ID3D12Device2> device, D3D12_COMMAND_LIST_TYPE type)
    {
        Type = type;
        Queue = CreateCommandQueue(device);
        _fence = CreateFence(device);
    }

    public unsafe ID3D12CommandQueue* Get() => Queue.Get();

    private unsafe ComPtr<ID3D12CommandQueue> CreateCommandQueue(ComPtr<ID3D12Device2> device)
    {
        ComPtr<ID3D12CommandQueue> queue = default;
        D3D12_COMMAND_QUEUE_DESC desc = default;
        desc.Type = Type;
        desc.Priority = (int) D3D12_COMMAND_QUEUE_PRIORITY.D3D12_COMMAND_QUEUE_PRIORITY_NORMAL;
        desc.Flags = D3D12_COMMAND_QUEUE_FLAGS.D3D12_COMMAND_QUEUE_FLAG_NONE;
        desc.NodeMask = 0;
        ThrowIfFailed(device.Get()->CreateCommandQueue(&desc, Windows.__uuidof<ID3D12CommandQueue>(), (void**) queue.GetAddressOf()));
        return queue;
    }

    private unsafe ComPtr<ID3D12GraphicsCommandList> CreateCommandList(ComPtr<ID3D12Device2> device, ComPtr<ID3D12CommandAllocator> commandAllocator)
    {
        ComPtr<ID3D12GraphicsCommandList> commandList = default;
        ThrowIfFailed(device.Get()->CreateCommandList(0, Type, commandAllocator.Get(), null, Windows.__uuidof<ID3D12GraphicsCommandList>(), (void**) commandList.GetAddressOf()));
        return commandList;
    }

    private unsafe ComPtr<ID3D12CommandAllocator> CreateCommandAllocator(ComPtr<ID3D12Device2> device)
    {
        ComPtr<ID3D12CommandAllocator> commandAllocator = default;
        ThrowIfFailed(device.Get()->CreateCommandAllocator(Type, Windows.__uuidof<ID3D12CommandAllocator>(), (void**) commandAllocator.GetAddressOf()));
        return commandAllocator;
    }

    public unsafe ComPtr<ID3D12GraphicsCommandList> GetCommandList(ComPtr<ID3D12Device2> device)
    {
        var alloc = GetCommandAllocator(device);
        if (!_listQueue.TryDequeue(out var next))
        {
            var list = CreateCommandList(device, alloc);
            _inUse.Add((IntPtr) list.Get(), alloc);
            return list;
        }

        ThrowIfFailed(next.Get()->Reset(alloc.Get(), null));
        _inUse.Add((IntPtr) next.Get(), alloc);
        return next;
    }

    private unsafe ComPtr<ID3D12CommandAllocator> GetCommandAllocator(ComPtr<ID3D12Device2> device)
    {
        if (!_allocQueue.TryPeek(out var next) || !IsFenceComplete(next.FenceValue))
            return CreateCommandAllocator(device);

        _allocQueue.Dequeue();
        ThrowIfFailed(next.Alloc.Get()->Reset());
        return next.Alloc;
    }

    public unsafe ulong Signal()
    {
        var fenceValueForSignal = ++_fenceValue;
        ThrowIfFailed(Queue.Get()->Signal(_fence.Get(), fenceValueForSignal));
        return fenceValueForSignal;
    }

    public unsafe void WaitForFenceValue(ulong value, HANDLE fenceEvent, uint miliseconds = uint.MaxValue)
    {
        if (IsFenceComplete(value))
            return;

        ThrowIfFailed(_fence.Get()->SetEventOnCompletion(value, fenceEvent));
        Windows.WaitForSingleObject(fenceEvent, miliseconds);
    }

    public unsafe bool IsFenceComplete(ulong value) => _fence.Get()->GetCompletedValue() >= value;

    public void Flush(HANDLE fenceEvent)
    {
        var fenceValueForSignal = Signal();
        WaitForFenceValue(fenceValueForSignal, fenceEvent);
    }

    private static unsafe ComPtr<ID3D12Fence> CreateFence(ComPtr<ID3D12Device2> device)
    {
        ComPtr<ID3D12Fence> fence = default;
        ThrowIfFailed(device.Get()->CreateFence(0, D3D12_FENCE_FLAGS.D3D12_FENCE_FLAG_NONE, Windows.__uuidof<ID3D12Fence>(), (void**) fence.GetAddressOf()));
        return fence;
    }

    public unsafe ulong ExecuteCommandList(ComPtr<ID3D12GraphicsCommandList> list)
    {
        if (!_inUse.Remove((IntPtr) list.Get(), out var alloc))
            throw new Exception("List not in use?");

        ThrowIfFailed(list.Get()->Close());
        var commandListCast = (ID3D12CommandList*) list.Get();
        Get()->ExecuteCommandLists(1, &commandListCast);
        var fenceValue = Signal();
        _allocQueue.Enqueue((alloc, fenceValue));
        _listQueue.Enqueue(list);
        return fenceValue;
    }

    public static implicit operator ComPtr<ID3D12CommandQueue>(CommandQueue q) => q.Queue;


    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    ~CommandQueue()
    {
        Dispose(false);
    }

    public void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (!disposing)
            throw new Exception("Command queue not properly disposed!");

        if (_inUse.Count != 0)
            throw new Exception("Attempted to dispose without first flushing the queue!");

        foreach (var p in _listQueue)
        {
            p.Dispose();
        }

        foreach (var p in _allocQueue)
        {
            if (!IsFenceComplete(p.FenceValue))
                throw new Exception("Attempted to dispose without first flushing the queue!");
            // ReSharper disable once PossiblyImpureMethodCallOnReadonlyVariable
            p.Alloc.Dispose();
        }

        Queue.Dispose();
        _fence.Dispose();

        _disposed = true;
    }
}
