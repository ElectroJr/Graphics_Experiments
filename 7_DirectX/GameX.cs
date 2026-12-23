using System.Diagnostics;
using System.Numerics;
using SdlLib;
using TerraFX.Interop.Windows;
using static SDL3.SDL;
using DirectXLib;
using GameLib;
using TerraFX.Interop.DirectX;

namespace DirectXDemo;

public class GameX : SdlGame, IDisposable
{
    public const int NumBuffers = 2;
    protected readonly HWND Hwnd;
    protected DirectXContext Context;

    private ulong _frameCounter;
    private float _elapsed;
    private readonly DateTime _start;
    private bool _disposed;

    public static void Main()
    {
        var game = new GameX(800, 600, "DirectX Demo");
        game.Run();
    }

    public unsafe GameX(int width, int height, string title) : base(width, height, title, openGl: false)
    {
        var props = SDL_GetWindowProperties(WindowPtr);

        var hwndPtr = SDL_GetPointerProperty(props, "SDL.window.win32.hwnd", default);
        Hwnd = new HWND((void*) hwndPtr);
        if (Hwnd.Value == null)
            throw new Exception("Failed to retrieve Win32 HWND from SDL3 window.");

        Context = new DirectXContext(Hwnd, Width, Height, NumBuffers);

        // ReSharper disable once VirtualMemberCallInConstructor
        UpdatePerspective();
        _start = DateTime.Now;
    }

    protected override void Render(float elapsed)
    {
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
            var backBuffer = Context.BackBuffers[Context.CurrentBackBufferIndex].Get();
            Debug.Assert(Context.RenderCommandList.Get() == null);
            Context.RenderCommandList = Context.CommandQueue.GetCommandList();

            // Barrier, buffer must be moved back to render state.
            var barrier = D3D12_RESOURCE_BARRIER.InitTransition(backBuffer, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PRESENT, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_RENDER_TARGET);
            Context.RenderCommandList.Get()->ResourceBarrier(1, &barrier);

            RenderX(Context.RenderCommandList.Get());
        }
    }

    protected virtual unsafe void RenderX(ID3D12GraphicsCommandList* cmd)
    {
        // Clear screen
        var seconds = (float)(DateTime.Now - _start).TotalSeconds;
        var hue = seconds * 36;
        var c = Utilities.FromHsv(hue, 1, 1);
        var color = new Vector4(c.R, c.G, c.B, c.A)/255f;
        Clear(cmd, color);
    }

    protected unsafe void Clear(ID3D12GraphicsCommandList* cmd, Vector4 color)
    {
        var clearColor = stackalloc float[] {color.X, color.Y, color.Z, color.W};
        var rtv = Context.RtvDescriptorHeap.Get()->GetCPUDescriptorHandleForHeapStart();
        rtv.Offset((int) (Context.CurrentBackBufferIndex * Context.RtvDescriptorSize));
        cmd->ClearRenderTargetView(rtv, clearColor, 0, null);
    }

    protected override void Swap()
    {
        base.Swap();
        Context.Present();
    }

    protected sealed override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        Resize(width, height);
    }

    protected virtual void Resize(int width, int height)
    {
        throw new NotImplementedException();
    }

    protected override void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (!disposing)
        {
            Console.WriteLine("Improperly disposed!");
            throw new Exception("Improperly disposed!");
        }

        Context.Dispose(disposing);
        _disposed = true;
    }
}
