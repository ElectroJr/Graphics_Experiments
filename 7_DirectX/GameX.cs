using System.Diagnostics;
using System.Numerics;
using SdlLib;
using TerraFX.Interop.Windows;
using static SDL3.SDL;
using DirectXLib;
using GameLib;
using TerraFX.Interop.DirectX;
using static DirectXLib.DirectXContext;

namespace DirectXDemo;

public class GameX : SdlGame
{
    public const int NumBuffers = 2;
    protected readonly HWND Hwnd;
    protected DirectXContext Context;

    private ulong _frameCounter;
    private float _elapsed;
    protected readonly DateTime Start;
    private bool _disposed;
    public D3D12_VIEWPORT Viewport;
    public RECT ScissorRect;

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
        Start = DateTime.Now;
        Viewport = new D3D12_VIEWPORT(0.0f, 0.0f, width, height);
        ScissorRect = new RECT
        {
            left = D3D12.D3D12_VIEWPORT_BOUNDS_MIN,
            top = D3D12.D3D12_VIEWPORT_BOUNDS_MIN,
            right = D3D12.D3D12_VIEWPORT_BOUNDS_MAX,
            bottom = D3D12.D3D12_VIEWPORT_BOUNDS_MAX
        };
    }

    protected override void Update(float elapsed)
    {
        _elapsed += elapsed;
        _frameCounter++;
        if (_elapsed > 1.0)
        {
            Console.WriteLine($"FPS: {_frameCounter / _elapsed}");
            _frameCounter = 0;
            _elapsed = 0;
        }
    }

    protected override void Render(float elapsed)
    {
        unsafe
        {
            var backBuffer = Context.BackBuffers[Context.CurrentBackBufferIndex].Get();
            Debug.Assert(Context.RenderCommandList.Get() == null);
            Context.RenderCommandList = Context.CommandQueue.GetCommandList();
            TransitionResource(Context.RenderCommandList.Get(), backBuffer, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_PRESENT, D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_RENDER_TARGET);
            RenderX(Context.RenderCommandList.Get());
        }
    }

    protected virtual unsafe void RenderX(ID3D12GraphicsCommandList* cmd)
    {
        // Clear screen
        var seconds = (float)(DateTime.Now - Start).TotalSeconds;
        var hue = seconds * 36;
        var c = Utilities.FromHsv(hue, 1, 1);
        var color = new Vector4(c.R, c.G, c.B, c.A)/255f;
        Context.Clear(cmd, color);
    }

    protected override void Swap()
    {
        base.Swap();
        Context.Present();
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        Viewport = new D3D12_VIEWPORT(0.0f, 0.0f, width, height);
        Context.Resize(width, height);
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
