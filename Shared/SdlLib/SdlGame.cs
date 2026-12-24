using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GameLib;
using static SDL3.SDL;
using static SDL3.SDL.SDL_EventType;
using static SDL3.SDL.SDL_GLAttr;
using static SDL3.SDL.SDL_Scancode;
using static SDL3.SDL.SDL_WindowFlags;

namespace SdlLib;

public abstract class SdlGame: IDisposable
{
    private readonly Stopwatch _watchUpdate = new();
    public uint Width;
    public uint Height;
    public Camera Camera;
    public IntPtr WindowPtr;
    public IntPtr ContextPtr;

    public int CullFace;
    public bool Pressed;
    private bool _lockCamera;
    private bool _toggle;
    private readonly bool _openGl;
    public bool Toggle => _toggle;
    public bool LockCamera
    {
        get => _lockCamera;
        set
        {
            _lockCamera = value;
            SDL_SetWindowRelativeMouseMode(WindowPtr, !_lockCamera);
        }
    }

    public SdlGame(int width, int height, string title, bool openGl = true)
    {
        Width = (uint) width;
        Height = (uint) height;
        Camera = new Camera(new(0.1f, 0.3f, 0.9f), Width / (float) Height);
        _openGl = openGl;

        // ReSharper disable once VirtualMemberCallInConstructor
        InitSdl(width, height, title, openGl);
    }

    protected virtual void InitSdl(int width, int height, string title, bool openGl = true)
    {
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        if (openGl)
        {
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
            WindowPtr = SDL_CreateWindow(title, width, height, SDL_WINDOW_OPENGL | SDL_WINDOW_RESIZABLE);
        }
        else
            WindowPtr = SDL_CreateWindow(title, width, height, SDL_WINDOW_RESIZABLE);

        if (WindowPtr == IntPtr.Zero)
            throw new Exception("Failed to init window");

        if (openGl)
        {
            ContextPtr = SDL_GL_CreateContext(WindowPtr);
            if (ContextPtr == IntPtr.Zero)
                throw new Exception("Failed to init context");
        }

        SDL_SetWindowRelativeMouseMode(WindowPtr, !_lockCamera);
    }

    [DllImport("winmm")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    public void Run()
    {
        const int timePeriod = 8;
        timeBeginPeriod(timePeriod);

        _watchUpdate.Start();
        double updatePeriod = 0;

        var quit = false;
        while (!quit)
        {
            quit = PollEvents();

            var elapsed = (float)_watchUpdate.Elapsed.TotalSeconds;
            if (elapsed > updatePeriod)
            {
                _watchUpdate.Restart();
                ProcessInput(elapsed, ref quit);
                ProcessMouse();
                Update(elapsed);
                Render(elapsed);
                Swap();
            }

            // The time we have left to the next update.

            var timeToNextUpdate = updatePeriod - _watchUpdate.Elapsed.TotalSeconds;
            if (timeToNextUpdate > 0)
                AccurateSleep(timeToNextUpdate, timePeriod);
        }

        Close();
    }

    public void Close()
    {
        OnClose();
        Dispose();
        SDL_DestroyWindow(WindowPtr);
        SDL_Quit();
    }

    protected virtual void Swap()
    {
        if (_openGl)
            SDL_GL_SwapWindow(WindowPtr);
    }

    public static void AccurateSleep(double seconds, int expectedSchedulerPeriod)
    {
        const double tolerance = 0.02;
        var t0 = Stopwatch.GetTimestamp();
        var target = t0 + (long) (seconds * Stopwatch.Frequency);
        var ms = (seconds * 1000) - (expectedSchedulerPeriod * tolerance);
        var ticks = (int) (ms / expectedSchedulerPeriod);
        if (ticks > 0)
            Thread.Sleep(ticks * expectedSchedulerPeriod);

        while (Stopwatch.GetTimestamp() < target)
            Thread.Yield();
    }

    private bool PollEvents()
    {
        while (SDL_PollEvent(out var e))
        {
            OnSDLEvent(e);
            switch (e.type)
            {
                case (uint) SDL_EVENT_QUIT:
                    return true;
                case (uint) SDL_EVENT_MOUSE_WHEEL:
                {
                    var e2 = Unsafe.As<SDL_Event, SDL_MouseWheelEvent>(ref e);
                    ScrollCallback(e2);
                    break;
                }
                case (uint) SDL_EVENT_WINDOW_RESIZED:
                    var e3 = Unsafe.As<SDL_Event, SDL_WindowEvent>(ref e);
                    if (e3.data1 != Width || e3.data2 != Height)
                        OnFramebufferResize(e3.data1, e3.data2);
                    break;
            }
        }

        return false;
    }

    private unsafe void ProcessInput(float time, ref bool quit)
    {
        var ptr = SDL_GetKeyboardState(out var state);
        bool IsKeyDown(SDL_Scancode key)
        {
            var span = new Span<bool>((void*) ptr, state);
            return span[(int) key];
        }

        var flags = SDL_GetWindowFlags(WindowPtr);
        if (!flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        if (IsKeyDown(SDL_SCANCODE_ESCAPE))
            quit = true;

        var oldPos = Camera.Position;

        var scale = time * Camera.Speed;
        if (IsKeyDown(SDL_SCANCODE_LSHIFT))
            scale *= 2;

        if (IsKeyDown(SDL_SCANCODE_W))
            Camera.Position += Camera.Front * scale;

        if (IsKeyDown(SDL_SCANCODE_S))
            Camera.Position -= Camera.Front * scale;

        if (IsKeyDown(SDL_SCANCODE_A))
            Camera.Position -= Camera.Right * scale;

        if (IsKeyDown(SDL_SCANCODE_D))
            Camera.Position += Camera.Right * scale;

        if (IsKeyDown(SDL_SCANCODE_SPACE))
            Camera.Position += Camera.Up * scale;

        if (IsKeyDown(SDL_SCANCODE_LCTRL))
            Camera.Position -= Camera.Up * scale;

        if (Camera.Position != oldPos)
            OnCameraMove();

        if (IsKeyDown(SDL_SCANCODE_L) && !Pressed)
        {
            _lockCamera = !_lockCamera;
            SDL_SetWindowRelativeMouseMode(WindowPtr, !_lockCamera);
            Pressed = true;
        }
        else if (IsKeyDown(SDL_SCANCODE_T) && !Pressed)
        {
            SetToggle(!_toggle);
            Pressed = true;
        }
        else if (IsKeyDown(SDL_SCANCODE_F) && !Pressed)
        {
            switch (CullFace)
            {
                case 0:
                    //GL.Enable(EnableCap.CullFace);
                    //GL.CullFace(TriangleFace.Back);
                    CullFace = 1;
                    break;
                case 1:
                    //GL.CullFace(TriangleFace.Front);
                    CullFace = 2;
                    break;
                case 2:
                    //GL.CullFace(TriangleFace.FrontAndBack);
                    CullFace = 3;
                    break;
                default:
                    //GL.Disable(EnableCap.CullFace);
                    CullFace = 0;
                    break;
            }

            Pressed = true;
        }
        else if (!IsKeyDown(SDL_SCANCODE_F) && !IsKeyDown(SDL_SCANCODE_L))
        {
            Pressed = false;
        }
    }

    private void ProcessMouse()
    {
        if (_lockCamera)
            return;

        SDL_GetRelativeMouseState(out var x, out var y);

        var flags = SDL_GetWindowFlags(WindowPtr);
        if (!flags.HasFlag(SDL_WINDOW_MOUSE_FOCUS) || !flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        Camera.Yaw += x * Camera.Sensitivity;
        Camera.Pitch -= y * Camera.Sensitivity;
        if (x != 0 || y != 0)
            OnMouseMove(x, y);
    }

    private void ScrollCallback(SDL_MouseWheelEvent @event)
    {
        if (_lockCamera)
            return;

        Camera.Fov -= @event.y;
        OnMouseMove(0, 0);
    }

    protected void SetToggle(bool value)
    {
        if (_toggle == value)
            return;

        _toggle = value;
        OnToggled();
    }

    public float DegreesToRadians(float d) => d / 180 * MathF.PI;

    protected virtual void Update(float elapsed)
    {
    }

    protected abstract void Render(float elapsed);

    protected virtual void OnFramebufferResize(int width, int height)
    {
        Width = (uint) width;
        Height = (uint) height;
        UpdatePerspective();
    }

    protected virtual void OnToggled()
    {
    }

    protected virtual void OnCameraMove()
    {
    }

    protected virtual void OnMouseMove(float x, float y)
    {
        UpdatePerspective();
    }

    protected virtual void OnSDLEvent(SDL_Event @event)
    {
    }

    protected virtual void OnClose()
    {
    }

    protected virtual void UpdatePerspective()
    {
        Camera.AspectRatio = Width / (float) Height;
    }

    ~SdlGame()
    {
        Dispose(false);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }
}

