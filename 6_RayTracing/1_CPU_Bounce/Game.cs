using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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
using Vector3 = OpenTK.Mathematics.Vector3;
using Vector4 = OpenTK.Mathematics.Vector4;

namespace Cube;

public class Game
{
    private const int MaxBounce = 4;

    private readonly Stopwatch _watchUpdate = new();

    private int _width;
    private int _height;
    private int _cullFace;
    private bool _wireframe;
    private bool _pressed;

    private Camera _camera;
    private Shader _shader;
    private TexturedQuad _quad;
    private Texture _texture;

    private Vector4 _clearColor = Vector4.Zero;
    private IntPtr _windowPtr;
    private int[] _textureData;

    private Stopwatch _watch = new();
    private int _frameIdx;
    private float[] _frameTime = new float[60];
    private Matrix4 _mat;
    private Vector3 _floorPosition = new(0, -.6f, 0);

    public Game(int width, int height, string title)
    {
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);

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
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        _texture = new Texture(width, height);
        _textureData = new int[width * height];
        _quad = new TexturedQuad();

        _shader = new Shader("texture.vert", "texture.frag");
        _shader.Use();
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
                Render();
            }

            // The time we have left to the next update.

            var timeToNextUpdate = updatePeriod - _watchUpdate.Elapsed.TotalSeconds;
            if (timeToNextUpdate > 0)
                Utils.AccurateSleep(timeToNextUpdate, timePeriod);

            SDL_GL_SwapWindow(_windowPtr);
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

    private void UpdatePerspective()
    {
        _camera.AspectRatio = _width / (float)_height;
        var proj = _camera.GetProjectionMatrix();
        CheckErrors();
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

        if (IsKeyDown(SDL_SCANCODE_L) && !_pressed)
        {
            GL.PolygonMode(TriangleFace.FrontAndBack, _wireframe ? PolygonMode.Fill : PolygonMode.Line);
            _wireframe = !_wireframe;
            _pressed = true;
            Console.WriteLine("Pressed");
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

    private void ProcessMouse()
    {
        SDL_GetRelativeMouseState(out var x, out var y);

        var flags = SDL_GetWindowFlags(_windowPtr);
        if (!flags.HasFlag(SDL_WINDOW_MOUSE_FOCUS) || !flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        _camera.Yaw += x * _camera.Sensitivity;
        _camera.Pitch -= y * _camera.Sensitivity;
    }

    private void ScrollCallback(SDL_MouseWheelEvent @event)
    {
        _camera.Fov -= @event.y;
        UpdatePerspective();
        CheckErrors();
    }

    private void Render()
    {
        UpdateTexture();

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        _shader.Use();
        _texture.Use();
        _quad.Draw();
        CheckErrors();
    }

    private void UpdateTexture()
    {
        _texture.Use();
        _watch.Restart();
        var proj = _camera.GetProjectionMatrix();
        var view = _camera.GetViewMatrix();
        _mat = Matrix4.Invert(view * proj);

        Parallel.For(0, _texture.Height, ProcessColumn);
        var elapsed =  _watch.Elapsed.TotalSeconds;
        _frameTime[_frameIdx++ % 60] = (float)elapsed;
        if (_frameIdx % 60 == 0)
            Console.WriteLine((int) (1/_frameTime.Average()));
        _texture.Copy(_textureData);
    }

    private void ProcessColumn(int y)
    {
        var mat = _mat;
        var offset = y * _texture.Width;
        for (var x = 0; x < _texture.Width; x++)
        {
            ref var pix = ref _textureData[offset + x];
            UpdatePixel(x, y, out pix, in mat);
        }
    }

    private void UpdatePixel(int x, int y, out int pixel, in Matrix4 mat)
    {
        var origin = GetWorldOrigin(x, y, in mat);
        var direction = (origin - _camera.Position).Normalized();
        var color = GetRayColor(origin, direction, 0);
        color *= 255;
        color.Round();
        pixel = ((int) color.X) | ((int) color.Y) << 8 | ((int) color.Z) << 16;
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private Vector3 GetRayColor(Vector3 origin, Vector3 direction, int nBounce)
    {
        Vector3 color = default;
        var distance = float.MaxValue;
        Vector3 normal = default;
        var shiny = 0f;
        foreach (var sphere in _spheres)
        {
            var dist = sphere.GetIntersectionDistance(origin, direction);
            if (dist == -1)
                continue;

            if (dist >= distance)
                continue;

            distance = dist;
            color = sphere.Color;
            var hit = origin + direction * dist;
            normal = (hit - sphere.Position).Normalized();
            shiny = 0.25f;

            if (distance != float.MinValue)
                continue;

            // TODO better handling of ray starting inside sphere.
            // for now, just make it slightly darker.
            color = sphere.Color * 0.5f;
            return color;
        }

        HandleFloorPlane(in origin, in direction, ref distance, ref color, ref normal, ref shiny);

        if (nBounce >= MaxBounce || distance == float.MaxValue)
            return color;

        nBounce++;

        origin += direction * distance;

        direction -= (2 * Vector3.Dot(direction, normal)) * normal;
        origin += direction * 0.0001f;
        color = color * (1 - shiny) + shiny * GetRayColor(origin, direction, nBounce);

        return color;
    }

    private void HandleFloorPlane(in Vector3 origin, in Vector3 direction, ref float distance, ref Vector3 color,
        ref Vector3 normal, ref float shiny)
    {
        var dist = (_floorPosition.Y - origin.Y) / direction.Y;
        if (dist < 0)
            return; // Not moving towards floor plane

        if (dist > distance)
            return; // Already collided with something else closer than the floor.

        distance = dist;
        var dest = origin + direction * dist;
        var relDest = dest - _floorPosition;

        // Floor bounds
        if (Math.Abs(relDest.X) > 2 || Math.Abs(relDest.Z) > 2)
            return;

        // Checkerboard pattern
        relDest = (relDest + new Vector3(2)) * 2;
        var x = (int) relDest.X;
        var y = (int) relDest.Z;
        if (((x ^ y) & 1) == 1)
            color = Vector3.One;
        else
            color = Vector3.One * 0.5f;

        shiny = .5f;
        normal = (direction.Y < 0) ? Vector3.UnitY : - Vector3.UnitY;
    }

    private Vector3 GetWorldOrigin(int x, int y, in Matrix4 mat)
    {
        var xNdc = (float) x / _texture.Width * 2 - 1;
        var yNdc = (float) y / _texture.Height * 2 - 1;
        var ndc = new Vector4(xNdc, yNdc, -1, 1);
        var world = ndc * mat;
        return world.Xyz / world.W;
    }

    public readonly record struct Sphere(Vector3 Position, float Radius, Vector3 Color)
    {
        public readonly float Radius2 = Radius * Radius;

        public float GetIntersectionDistance(Vector3 origin, in Vector3 direction)
        {
            origin -= Position;
            var o2 = origin.LengthSquared;
            var dot = Vector3.Dot(origin, direction);

            // Is our ray starting inside of the sphere?
            // TODO better handling of raycasts from inside sphere
            if (o2 <= Radius2)
                return float.MinValue;

            // Is the direction moving away from the sphere?
            if (dot > 0)
                return -1;

            var closestDistance2 = o2 - dot * dot;
            if (closestDistance2 >= Radius2)
                return -1;

            var delta = Radius2 - closestDistance2;

            var distance = - dot - MathF.Sqrt(delta);
            return distance;
        }
    }

    private readonly Sphere[] _spheres =
    [
        new(new(-0.5f, -0.5f,  0.0f), 0.2f, new(1,0,0)),
        new(new( 0.5f,  0,  0.5f), 0.2f, new(0,1,0)),
        new(new( 0.0f, -0.0f, -0.3f), 0.2f, new(0,0,1))
    ];

    private void OnFramebufferResize(int width, int height)
    {
        GL.Viewport(0, 0, width, height);
        _width = width;
        _height = height;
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

