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
    private readonly unsafe ID3D12Device2* _device;
    private HANDLE _fenceEvent;

    public unsafe CommandQueue(ID3D12Device2* device, D3D12_COMMAND_LIST_TYPE type)
    {
        Type = type;
        _device = device;
        Queue = CreateCommandQueue();
        _fence = CreateFence();
        _fenceEvent = Windows.CreateEventW(null, false, false, null);
    }

    public unsafe ID3D12CommandQueue* Get() => Queue.Get();

    private unsafe ComPtr<ID3D12CommandQueue> CreateCommandQueue()
    {
        ComPtr<ID3D12CommandQueue> queue = default;
        D3D12_COMMAND_QUEUE_DESC desc = default;
        desc.Type = Type;
        desc.Priority = (int) D3D12_COMMAND_QUEUE_PRIORITY.D3D12_COMMAND_QUEUE_PRIORITY_NORMAL;
        desc.Flags = D3D12_COMMAND_QUEUE_FLAGS.D3D12_COMMAND_QUEUE_FLAG_NONE;
        desc.NodeMask = 0;
        ThrowIfFailed(_device->CreateCommandQueue(&desc, Windows.__uuidof<ID3D12CommandQueue>(), (void**) queue.GetAddressOf()));
        return queue;
    }

    private unsafe ComPtr<ID3D12GraphicsCommandList> CreateCommandList(ID3D12CommandAllocator* commandAllocator)
    {
        ComPtr<ID3D12GraphicsCommandList> commandList = default;
        ThrowIfFailed(_device->CreateCommandList(0, Type, commandAllocator, null, Windows.__uuidof<ID3D12GraphicsCommandList>(), (void**) commandList.GetAddressOf()));
        return commandList;
    }

    private unsafe ComPtr<ID3D12CommandAllocator> CreateCommandAllocator()
    {
        ComPtr<ID3D12CommandAllocator> commandAllocator = default;
        ThrowIfFailed(_device->CreateCommandAllocator(Type, Windows.__uuidof<ID3D12CommandAllocator>(), (void**) commandAllocator.GetAddressOf()));
        return commandAllocator;
    }

    public unsafe ComPtr<ID3D12GraphicsCommandList> GetCommandList()
    {
        var alloc = GetCommandAllocator();
        if (!_listQueue.TryDequeue(out var next))
        {
            var list = CreateCommandList(alloc);
            _inUse.Add((IntPtr) list.Get(), alloc);
            return list;
        }

        ThrowIfFailed(next.Get()->Reset(alloc.Get(), null));
        _inUse.Add((IntPtr) next.Get(), alloc);
        return next;
    }

    private unsafe ComPtr<ID3D12CommandAllocator> GetCommandAllocator()
    {
        if (!_allocQueue.TryPeek(out var next) || !IsFenceComplete(next.FenceValue))
            return CreateCommandAllocator();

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

    public unsafe void WaitForFenceValue(ulong value, uint milli = uint.MaxValue)
    {
        if (IsFenceComplete(value))
            return;

        ThrowIfFailed(_fence.Get()->SetEventOnCompletion(value, _fenceEvent));
        Windows.WaitForSingleObject(_fenceEvent, milli);
    }

    public unsafe bool IsFenceComplete(ulong value) => _fence.Get()->GetCompletedValue() >= value;

    public void Flush()
    {
        var fenceValueForSignal = Signal();
        WaitForFenceValue(fenceValueForSignal);
    }

    private unsafe ComPtr<ID3D12Fence> CreateFence()
    {
        ComPtr<ID3D12Fence> fence = default;
        ThrowIfFailed(_device->CreateFence(0, D3D12_FENCE_FLAGS.D3D12_FENCE_FLAG_NONE, Windows.__uuidof<ID3D12Fence>(), (void**) fence.GetAddressOf()));
        return fence;
    }

    public unsafe ulong ExecuteCommandList(ref ComPtr<ID3D12GraphicsCommandList> list)
    {
        if (!_inUse.Remove((IntPtr) list.Get(), out var alloc))
            throw new Exception("List not in use?");

        ThrowIfFailed(list.Get()->Close());
        var commandListCast = (ID3D12CommandList*) list.Get();
        Get()->ExecuteCommandLists(1, &commandListCast);
        var fenceValue = Signal();
        _allocQueue.Enqueue((alloc, fenceValue));
        _listQueue.Enqueue(list);
        list = default;
        return fenceValue;
    }

    public static implicit operator ComPtr<ID3D12CommandQueue>(CommandQueue q) => q.Queue;
    public static unsafe implicit operator ID3D12CommandQueue*(CommandQueue q) => q.Queue.Get();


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
        {
            Console.WriteLine("Improperly disposed!");
            throw new Exception("Improperly disposed!");
        }

        Flush();

        if (_inUse.Count != 0)
        {

            Console.WriteLine("Attempted to dispose without first flushing the queue!");
            throw new Exception("Attempted to dispose without first flushing the queue!");
        }

        foreach (var p in _listQueue)
        {
            p.Dispose();
        }

        _listQueue.Clear();

        foreach (var p in _allocQueue)
        {
            if (!IsFenceComplete(p.FenceValue))
                throw new Exception("Attempted to dispose without first flushing the queue!");
            // ReSharper disable once PossiblyImpureMethodCallOnReadonlyVariable
            p.Alloc.Dispose();
        }
        _allocQueue.Clear();

        Queue.Dispose();
        Queue = default!;

        _fence.Dispose();
        _fence = default!;

        if (_fenceEvent != HANDLE.NULL)
            Windows.CloseHandle(_fenceEvent);
        _fenceEvent = default;

        _disposed = true;
    }
}
