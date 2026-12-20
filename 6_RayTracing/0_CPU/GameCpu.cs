using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CpuRoughness;
using LightingDemo;
using OpenTK;
using OpenTK.Core;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using static SDL3.SDL;
using static SDL3.SDL.SDL_EventType;
using static SDL3.SDL.SDL_GLAttr;
using static SDL3.SDL.SDL_Scancode;
using static SDL3.SDL.SDL_WindowFlags;
using ErrorCode = OpenTK.Graphics.OpenGL4.ErrorCode;
using Vector3 = OpenTK.Mathematics.Vector3;
using Vector4 = OpenTK.Mathematics.Vector4;

namespace CpuSpheres;

public class GameCpu
{
    private readonly Stopwatch _watchUpdate = new();

    protected int Width;
    protected int Height;
    private int _cullFace;
    private bool _pressed;
    private bool _lockCamera;
    private bool _toggle;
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

    protected Camera Camera;
    protected Shader QuadShader;
    protected ScreenTextureQuad Quad;
    protected Texture ScreenTexture;

    protected Vector4 ClearColor = Vector4.Zero;
    protected IntPtr WindowPtr;
    private int[] _textureData;

    protected Sphere[] Spheres =
    [
        new(new(-0.5f, -0.5f, 0.0f), 0.2f, new Material(new(1, 0, 0), 0.15f, .25f)),
        new(new(0.5f, 0, 0.5f), 0.2f, new Material(new(0, 1, 0), 0.05f, .25f)),
        new(new(0.0f, -0.0f, -0.3f), 0.2f, new Material(new(0, 0, 1), 0.05f, .25f))
    ];

    private Stopwatch _watch = new();
    private int _frameIdx;
    private float[] _frameTime = new float[60];
    private Matrix4 _mat;
    protected Vector3 FloorPosition = new(0, -.6f, 0);
    protected readonly IntPtr SdlGlContext;

    public static void Main()
    {
        var game = new GameCpu(800, 800, "CPU Spheres");
        game.Run();
    }

    public GameCpu(int width, int height, string title)
    {
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
        SDL_GL_SetAttribute(SDL_GL_FRAMEBUFFER_SRGB_CAPABLE, 1);

        WindowPtr = SDL_CreateWindow(title, width, height,SDL_WINDOW_OPENGL | SDL_WINDOW_RESIZABLE);
        SdlGlContext = SDL_GL_CreateContext(WindowPtr);
        if (SdlGlContext == IntPtr.Zero)
            throw new Exception("Failed to init context");

        SDL_SetWindowRelativeMouseMode(WindowPtr, !_lockCamera);

        Width = width;
        Height = height;
        Camera = new Camera(new(0, 0, 1), Width / (float) Height);
        Camera.Fov = 90;

        GL.LoadBindings(new SdlBindingsContext());
        CheckErrors();
        GL.Viewport(0, 0, width, height);

        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        ScreenTexture = new Texture(width, height);
        _textureData = new int[width * height];
        Quad = new ScreenTextureQuad();

        QuadShader = new Shader("simple_texture.vert", "simple_texture.frag", Assembly.GetExecutingAssembly());
        QuadShader.Use();
        CheckErrors();

        UpdatePerspective();
        CheckErrors();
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
                Render(elapsed);
            }

            // The time we have left to the next update.

            var timeToNextUpdate = updatePeriod - _watchUpdate.Elapsed.TotalSeconds;
            if (timeToNextUpdate > 0)
                Utils.AccurateSleep(timeToNextUpdate, timePeriod);

            SDL_GL_SwapWindow(WindowPtr);
        }

        SDL_DestroyWindow(WindowPtr);
        SDL_Quit();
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
                    OnFramebufferResize(e3.data1, e3.data2);
                    break;
            }
        }

        return false;
    }

    protected virtual void OnSDLEvent(SDL_Event @event)
    {
    }

    protected void UpdatePerspective()
    {
        Camera.AspectRatio = Width / (float)Height;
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

        var scale = time * Camera.Speed;
        if (IsKeyDown(SDL_SCANCODE_LSHIFT))
            scale *= 2;

        var oldPos = Camera.Position;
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

        if (IsKeyDown(SDL_SCANCODE_L) && !_pressed)
        {
            _lockCamera = !_lockCamera;
            SDL_SetWindowRelativeMouseMode(WindowPtr, !_lockCamera);
            _pressed = true;
        }
        else if (IsKeyDown(SDL_SCANCODE_T) && !_pressed)
        {
            SetToggle(!_toggle);
            _pressed = true;
        }
        else if (IsKeyDown(SDL_SCANCODE_F) && !_pressed)
        {
            switch (_cullFace)
            {
                case 0:
                    GL.Enable(EnableCap.CullFace);
                    GL.CullFace(TriangleFace.Back);
                    _cullFace = 1;
                    break;
                case 1:
                    GL.CullFace(TriangleFace.Front);
                    _cullFace = 2;
                    break;
                case 2:
                    GL.CullFace(TriangleFace.FrontAndBack);
                    _cullFace = 3;
                    break;
                default:
                    GL.Disable(EnableCap.CullFace);
                    _cullFace = 0;
                    break;
            }

            _pressed = true;
        }
        else if (!IsKeyDown(SDL_SCANCODE_F) && !IsKeyDown(SDL_SCANCODE_L))
        {
            _pressed = false;
        }
    }

    protected void SetToggle(bool value)
    {
        if (_toggle == value)
            return;

        _toggle = value;
        OnToggled();
    }

    protected virtual void OnToggled()
    {
    }

    protected virtual void OnCameraMove()
    {
    }

    private void ProcessMouse()
    {
        SDL_GetRelativeMouseState(out var x, out var y);
        if (_lockCamera)
            return;

        var flags = SDL_GetWindowFlags(WindowPtr);
        if (!flags.HasFlag(SDL_WINDOW_MOUSE_FOCUS) || !flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        Camera.Yaw += x * Camera.Sensitivity;
        Camera.Pitch -= y * Camera.Sensitivity;

        if (x != 0 || y != 0)
            OnMouseMove(x, y);
    }

    protected virtual void OnMouseMove(float x, float y)
    {
    }

    private void ScrollCallback(SDL_MouseWheelEvent @event)
    {
        if (_lockCamera)
            return;
        Camera.Fov -= @event.y;
        UpdatePerspective();
        CheckErrors();
        OnMouseMove(0, 0);
    }

    protected virtual void Render(float elapsed)
    {
        UpdateTexture();

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        QuadShader.Use();
        ScreenTexture.Use();
        Quad.Draw();
        CheckErrors();
    }

    protected virtual void UpdateTexture()
    {
        ScreenTexture.Use();
        _watch.Restart();
        var proj = Camera.GetProjectionMatrix();
        var view = Camera.GetViewMatrix();
        _mat = Matrix4.Invert(view * proj);

        Parallel.For(0, ScreenTexture.Height, ProcessColumn);
        var elapsed =  _watch.Elapsed.TotalSeconds;
        _frameTime[_frameIdx++ % 60] = (float)elapsed;
        if (_frameIdx % 60 == 0)
            Console.WriteLine((int) (1/_frameTime.Average()));
        ScreenTexture.Copy(_textureData);
    }

    private void ProcessColumn(int y)
    {
        var mat = _mat;
        var offset = y * ScreenTexture.Width;
        for (var x = 0; x < ScreenTexture.Width; x++)
        {
            ref var pix = ref _textureData[offset + x];
            UpdatePixel(x, y, out pix, in mat);
        }
    }

    private void UpdatePixel(int x, int y, out int pixel, in Matrix4 mat)
    {
        UpdatePixel(x, y, out Vector3 color, mat);
        color *= 255;
        color.Round();
        color = Vector3.Clamp(color, Vector3.Zero, Vector3.One * 255);
        pixel = ((int) color.X) | ((int) color.Y) << 8 | ((int) color.Z) << 16;
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    protected virtual void UpdatePixel(int x, int y, out Vector3 color, in Matrix4 mat)
    {
        var origin = GetWorldOrigin(x, y, in mat);
        var direction = (origin - Camera.Position).Normalized();

        color = default;
        var distance = float.MaxValue;
        foreach (var sphere in Spheres)
        {
            var dist = sphere.GetIntersectionDistance(origin, direction);
            if (dist == -1)
                continue;

            if (dist >= distance)
                continue;

            distance = dist;
            color = sphere.Color;
            if (distance != float.MinValue)
                continue;

            // TODO better handling of ray starting inside sphere.
            // for now, just make it slightly darker.
            color = sphere.Color * 0.5f;
            return;
        }

        HandleFloorPlane(origin, direction, ref distance, ref color);

    }

    private void HandleFloorPlane(Vector3 origin, Vector3 direction, ref float distance, ref Vector3 color)
    {
        origin -= FloorPosition;
        if (origin.Y * direction.Y > 0)
            return; // Not moving towards floor plane

        // Get intercept point.
        var dist = - origin.Y / direction.Y;
        if (dist > distance)
            return; // Already collided with something else closer than the floor.

        var dest = origin + direction * dist;

        // Floor bounds
        if (Math.Abs(dest.X) > 2 || Math.Abs(dest.Z) > 2)
            return;

        // Checkerboard pattern
        var x = (int) ((dest.X + 2) / 0.5f);
        var y = (int) ((dest.Z + 2) / 0.5f);
        if (((x ^ y) & 1) == 1)
            color = Vector3.One;
        else
            color = Vector3.One * 0.5f;
    }

    public Vector3 GetWorldOrigin(int x, int y, in Matrix4 mat)
    {
        var xNdc = (float) x / ScreenTexture.Width * 2 - 1;
        var yNdc = (float) y / ScreenTexture.Height * 2 - 1;
        var ndc = new Vector4(xNdc, yNdc, -1, 1);
        var world = ndc * mat;
        return world.Xyz / world.W;
    }

    protected virtual void OnFramebufferResize(int width, int height)
    {
        GL.Viewport(0, 0, width, height);
        Width = width;
        Height = height;
        UpdatePerspective();
        CheckErrors();
    }

    public static void CheckErrors()
    {
        var error = GL.GetError();
        if (error == ErrorCode.NoError)
            return;

        throw new Exception(error.ToString());
    }

    class SdlBindingsContext : IBindingsContext
    {
        public IntPtr GetProcAddress(string procName)
        {
            return SDL_GL_GetProcAddress(procName);
        }
    }
}
