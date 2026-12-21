using SdlLib;
using TerraFX.Interop.Windows;
using static SDL3.SDL;
using System.Runtime.InteropServices;
using GameLib;
using TerraFX.Interop.DirectX;

namespace DirectXDemo;

public class Game : SdlGame
{
    public const int NumBuffers = 2;
    protected readonly HWND Hwnd;
    protected DirectXContext Context;

    private ulong _frameCounter = 0;
    private float _elapsed;
    private readonly DateTime _start;

    public static void Main()
    {
        var game = new Game(800, 600, "DirectX Demo");
        game.Run();
    }

    public unsafe Game(int width, int height, string title) : base(width, height, title, openGl: false)
    {
        var props = SDL_GetWindowProperties(WindowPtr);

        var hwndPtr = SDL_GetPointerProperty(props, "SDL.window.win32.hwnd", default);
        Hwnd = new HWND((void*) hwndPtr);
        if (Hwnd.Value == null)
            throw new Exception("Failed to retrieve Win32 HWND from SDL3 window.");

        InitDirectX();
        // ReSharper disable once VirtualMemberCallInConstructor
        UpdatePerspective();
        _start = DateTime.Now;
    }

    private void InitDirectX()
    {
        Context = new DirectXContext(Hwnd, Width, Height, NumBuffers);
    }

    protected override void UpdatePerspective()
    {
        base.UpdatePerspective();
        var proj = Camera.GetProjectionMatrix();

    }

    protected override void Render(float elapsed)
    {
        var view = Camera.GetViewMatrix();

        _elapsed += elapsed;
        _frameCounter++;
        if (_elapsed > 1.0)
        {
            Console.WriteLine($"FPS: {_frameCounter / _elapsed}");
            _frameCounter = 0;
            _elapsed = 0;
        }

        unsafe
        {
            var allocator = Context.CommandAllocators[Context.CurrentBackBufferIndex].Get();
            var backBuffer = Context.BackBuffers[Context.CurrentBackBufferIndex].Get();
            var commandList = Context.CommandList.Get();

            allocator->Reset();
            commandList->Reset(allocator, null);

            // Barrier, buffer must be moved back to render state.
            var barrier = D3D12_RESOURCE_BARRIER.InitTransition(backBuffer, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PRESENT, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_RENDER_TARGET);
            commandList->ResourceBarrier(1, &barrier);

            // Clear screen
            var seconds = (float)(DateTime.Now - _start).TotalSeconds;
            var hue = seconds * 36;
            var color = Utilities.FromHsv(hue, 1, 1);
            var clearColor = stackalloc float[] {color.R / 255f, color.G / 255f, color.B / 255f, 1.0f};
            var rtv = Context.RtvDescriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();
            rtv.Offset((int) (Context.CurrentBackBufferIndex * Context.RtvDescriptorSize));
            commandList->ClearRenderTargetView(rtv, clearColor, 0, null);
        }
    }

    protected override void Swap()
    {
        Context.Present();
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        throw new NotImplementedException();
    }

    protected override void OnClose()
    {
        DirectXContext.Flush(Context.CommandQueue, Context.Fence, ref Context.FenceValue, Context.FenceEvent);
        Context.Dispose();
    }

    public static bool ThrowIfFailed(HRESULT hr)
    {
        if (Succeeded(hr))
            return true;

        Marshal.ThrowExceptionForHR(hr);
        throw new Exception();

    }

    public static bool Succeeded(HRESULT hr) => hr.SUCCEEDED && !hr.FAILED;
    public static bool Failed(HRESULT hr) => hr.FAILED;
}
