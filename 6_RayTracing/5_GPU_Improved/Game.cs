using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
using Vector4 = OpenTK.Mathematics.Vector4;

namespace Cube;

public class Game
{
    private readonly Stopwatch _watchUpdate = new();

    private int _width;
    private int _height;
    private int _cullFace;
    private bool _pressed;
    private bool _lockCamera = true;
    private bool _toggle;

    private Camera _camera;
    private Shader _shader;
    private Shader _quadShader;
    private TexturedQuad _quad;
    private FrameBuffer _renderTarget;

    private Vector4 _clearColor = Vector4.UnitW;
    private IntPtr _windowPtr;
    private int _numSamples;

    private DateTime _start;
    private Stopwatch _watch = new();
    private int _frameIdx;
    private float[] _frameTime = new float[60];
    private Matrix4 _mat;

    public Game(int width, int height, string title)
    {
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
        SDL_GL_SetAttribute(SDL_GL_FRAMEBUFFER_SRGB_CAPABLE, 1);

        _windowPtr = SDL_CreateWindow(title, width, height,SDL_WINDOW_OPENGL | SDL_WINDOW_RESIZABLE);
        var context = SDL_GL_CreateContext(_windowPtr);
        if (context == IntPtr.Zero)
            throw new Exception("Failed to init context");

        SDL_SetWindowRelativeMouseMode(_windowPtr, true);

        _width = width;
        _height = height;
        _camera = new Camera(new(0, 0, 1), _width / (float) _height);

        GL.LoadBindings(new SdlBindingsContext());
        CheckErrors();
        GL.Viewport(0, 0, width, height);

        GL.ClearColor(_clearColor.X, _clearColor.Y, _clearColor.Z, _clearColor.W);
        GL.Enable(EnableCap.FramebufferSrgb);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _quad = new TexturedQuad();
        _renderTarget = new FrameBuffer(width, height);
        CheckErrors();

        _shader = new Shader("texture.vert", "texture.frag");
        CheckErrors();
        _quadShader = new Shader("quad.vert", "quad.frag");
        CheckErrors();

        _shader.Use();
        _shader.Set("NumPixels", width * height);
        _start = DateTime.Now;
    }

    [DllImport("winmm")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    public void Run()
    {
        const int timePeriod = 8;
        timeBeginPeriod(timePeriod);

        _watchUpdate.Start();
        _watch.Restart();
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
                Render();
                _numSamples++;
            }

            // The time we have left to the next update.

            var timeToNextUpdate = updatePeriod - _watchUpdate.Elapsed.TotalSeconds;
            if (timeToNextUpdate > 0)
                Utils.AccurateSleep(timeToNextUpdate, timePeriod);

            SDL_GL_SwapWindow(_windowPtr);

            if (elapsed > updatePeriod)
            {
                _frameTime[_frameIdx++ % 60] = (float) _watch.Elapsed.TotalSeconds;
                if (_frameIdx % 60 == 0)
                    Console.WriteLine((int) (1 / _frameTime.Average()));
                _watch.Restart();
            }
        }

        SDL_DestroyWindow(_windowPtr);
        SDL_Quit();
    }

    private bool PollEvents()
    {
        while (SDL_PollEvent(out var e))
        {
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

    private unsafe void ProcessInput(float time, ref bool quit)
    {
        var ptr = SDL_GetKeyboardState(out var state);
        bool IsKeyDown(SDL_Scancode key)
        {
            var span = new Span<bool>((void*) ptr, state);
            return span[(int) key];
        }

        var flags = SDL_GetWindowFlags(_windowPtr);
        if (!flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        if (IsKeyDown(SDL_SCANCODE_ESCAPE))
            quit = true;

        var scale = time * _camera.Speed;
        if (IsKeyDown(SDL_SCANCODE_LSHIFT))
            scale *= 2;

        var oldPos = _camera.Position;

        if (IsKeyDown(SDL_SCANCODE_W))
            _camera.Position += _camera.Front * scale;

        if (IsKeyDown(SDL_SCANCODE_S))
            _camera.Position -= _camera.Front * scale;

        if (IsKeyDown(SDL_SCANCODE_A))
            _camera.Position -= _camera.Right * scale;

        if (IsKeyDown(SDL_SCANCODE_D))
            _camera.Position += _camera.Right * scale;

        if (IsKeyDown(SDL_SCANCODE_SPACE))
            _camera.Position += _camera.Up * scale;

        if (IsKeyDown(SDL_SCANCODE_LCTRL))
            _camera.Position -= _camera.Up * scale;

        if (_camera.Position != oldPos)
            _numSamples = 0;

        if (IsKeyDown(SDL_SCANCODE_L) && !_pressed)
        {
            _lockCamera = !_lockCamera;
            _pressed = true;
        }
        else if (IsKeyDown(SDL_SCANCODE_T) && !_pressed)
        {
            _toggle = !_toggle;
            _shader.Use();
            _shader.TrySet("Toggle", _toggle);
            _numSamples = 0;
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
        else if (!IsKeyDown(SDL_SCANCODE_F) && !IsKeyDown(SDL_SCANCODE_L) && !IsKeyDown(SDL_SCANCODE_T))
        {
            _pressed = false;
        }
    }

    private void ProcessMouse()
    {
        SDL_GetRelativeMouseState(out var x, out var y);
        if (_lockCamera)
            return;

        var flags = SDL_GetWindowFlags(_windowPtr);
        if (!flags.HasFlag(SDL_WINDOW_MOUSE_FOCUS) || !flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        if (x != 0 || y != 0)
            _numSamples = 0;

        _camera.Yaw += x * _camera.Sensitivity;
        _camera.Pitch -= y * _camera.Sensitivity;
    }

    private void ScrollCallback(SDL_MouseWheelEvent @event)
    {
        _camera.Fov -= @event.y;
        _numSamples = 0;
        CheckErrors();
    }

    private void Render()
    {
        GL.Clear(ClearBufferMask.ColorBufferBit);

        var proj = _camera.GetProjectionMatrix();
        var view = _camera.GetViewMatrix();
        _mat = Matrix4.Invert(view * proj);

        // Draw scene to render target
        GL.Enable(EnableCap.Blend);
        _renderTarget.Use();
        _shader.Use();
        _shader.Set("ProjViewInv", _mat);
        _shader.Set("CameraPosition", _camera.Position);
        _shader.Set("Time", (float) (DateTime.Now - _start).TotalSeconds);
        _shader.Set("NumSamples", _numSamples);
        _quad.Draw();
        CheckErrors();

        // Draw render target to default frame buffer.
        GL.Disable(EnableCap.Blend);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _quadShader.Use();
        _renderTarget.UseTexture();
        _quad.Draw();
        CheckErrors();
    }

    private void OnFramebufferResize(int width, int height)
    {
        GL.Viewport(0, 0, width, height);
        _width = width;
        _height = height;
        _renderTarget.Resize(width, height);
        _camera.AspectRatio = (float)width / height;
        _numSamples = 0;

        _shader.Use();
        _shader.Set("NumPixels", width*height);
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
