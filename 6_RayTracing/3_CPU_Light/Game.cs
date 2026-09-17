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
    private const int MaxBounce = 5;
    private const int Rays = 10;
    private const float AccumulationRate = 0.005f;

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
    private Vector3[] _accumulatedColors;
    private int _numSamples;

    private Stopwatch _watch = new();
    private int _frameIdx;
    private float[] _frameTime = new float[60];
    private Matrix4 _mat;
    private Vector3 _floorPosition = new(0, -.6f, 0);

    private readonly Sphere[] _spheres =
    [
        new(new(-0.5f, -0.5f, 0.0f), 0.2f, new(new(1, 0, 0), 0.15f, .25f)),
        new(new(0.5f, 0, 0.5f), 0.2f, new(new(0, 1, 0), 0.05f, .25f)),
        new(new(0.0f, -0.0f, -0.3f), 0.2f, new(new(0, 0, 1), 0.05f, .25f)),

        // Sun
        new(new(0.0f, 1, 0), 0.5f, new(new(1, 1, 1), 0, 0, new(5, 5, 5)))
    ];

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
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        _texture = new Texture(width, height);
        _textureData = new int[width * height];
        _accumulatedColors = new Vector3[width * height];
        _quad = new TexturedQuad();

        _shader = new Shader("texture.vert", "texture.frag");
        _shader.Use();
        CheckErrors();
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
        _numSamples++;
    }

    private void ProcessColumn(int y)
    {
        var mat = _mat;
        for (var x = 0; x < _texture.Width; x++)
        {
            UpdatePixel(x, y, in mat);
        }
    }

    private void UpdatePixel(int x, int y, in Matrix4 mat)
    {
        var origin = GetWorldOrigin(x, y, in mat);
        var direction = (origin - _camera.Position).Normalized();
        var color = GetRayColor(origin, direction, 0);
        var idx = y * _texture.Width + x;

        ref var accumulatedColor = ref _accumulatedColors[idx];
        if (_numSamples == 0)
            accumulatedColor = color;
        else
        {
            var rate = MathF.Max(1f / (_numSamples + 1), AccumulationRate);
            accumulatedColor = accumulatedColor * (1 - rate) + color * rate;
        }
        color = accumulatedColor;
        color *= 255;
        color = Vector3.Clamp(color, Vector3.Zero, Vector3.One * 255);
        color.Round();
        _textureData[idx] = ((int) color.X) | ((int) color.Y) << 8 | ((int) color.Z) << 16;
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private Vector3 GetRayColor(Vector3 origin, Vector3 direction, int nBounce)
    {
        var distance = float.MaxValue;
        Vector3 normal = default;
        Material mat = default;
        foreach (var sphere in _spheres)
        {
            var dist = sphere.GetIntersectionDistance(origin, direction);
            if (dist == -1)
                continue;

            if (dist >= distance)
                continue;

            distance = dist;
            var hit = origin + direction * dist;
            normal = (hit - sphere.Position).Normalized();
            mat = sphere.Material;

            if (distance != float.MinValue)
                continue;

            // TODO better handling of ray starting inside sphere.
            // for now, just make it slightly darker.
            // TODO this currently makes a weird ring around the edge of spheres
            // I guess the bounce off the rim/edge of a sphere can bounce into the circle?
            return mat.DiffuseColor * .5f;
        }

        HandleFloorPlane(in origin, in direction, ref distance, ref mat, ref normal);

        if (nBounce >= MaxBounce || distance == float.MaxValue || mat.Shiny <= 0)
            return mat.Light;

        nBounce++;

        origin += direction * distance;

        var numRays = nBounce == 1 ? Rays : 1;
        Vector3 avgRayColor = default;
        for (var i = 0; i < numRays; i++)
        {
            var r = Random.Shared.NextSingle();
            if (r < mat.Shiny)
                avgRayColor += mat.SpecularColor * GetSpecularRay(origin, direction, nBounce, normal, mat);
            else
                avgRayColor += mat.DiffuseColor * GetDiffuseRay(origin, nBounce, normal);
        }

        avgRayColor /= numRays;

        var color = mat.Light + avgRayColor;
        return color;
    }

    private Vector3 GetSpecularRay(in Vector3 origin, in Vector3 direction, int nBounce, in Vector3 normal, in Material mat)
    {
        var modNormal = (normal + RandomVec() * mat.Roughness).Normalized();
        var modDirection = direction - (2 * Vector3.Dot(direction, modNormal)) * modNormal;

        if (Vector3.Dot(normal, modDirection) <= 0)
        {
            // Ray is not bouncing into the surface.... uhhh lets just fudge it and re-bounce?
            modDirection = direction - (2 * Vector3.Dot(direction, normal)) * normal;
        }
        var modOrigin = origin + modDirection * 0.0001f;
        var partColor = GetRayColor(modOrigin, modDirection, nBounce);
        return partColor;
    }

    private Vector3 GetDiffuseRay(in Vector3 origin, int nBounce, in Vector3 normal)
    {
        var direction = RandomVec();
        if (Vector3.Dot(normal, direction) <= 0)
            direction = -direction;

        var partColor = GetRayColor(origin + direction * 0.0001f, direction, nBounce);
        return partColor;
    }

    private Vector3 RandomVec()
    {
        var z = Random.Shared.NextSingle();
        var theta = Random.Shared.NextSingle() * MathF.PI * 2;
        var r = MathF.Sqrt(1 -  z * z);
        return new Vector3(r * MathF.Cos(theta), r * MathF.Sin(theta), z);
    }

    private void HandleFloorPlane(in Vector3 origin, in Vector3 direction, ref float distance, ref Material mat,
        ref Vector3 normal)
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
        mat =  (((x ^ y) & 1) == 1) ? _whiteTile :  _blackTile;
        normal = (direction.Y < 0) ? Vector3.UnitY : - Vector3.UnitY;
    }

    private readonly Material _whiteTile = new(Vector3.One, .02f, .5f);
    private readonly Material _blackTile = new(Vector3.One/2, .02f, .5f);

    private Vector3 GetWorldOrigin(int x, int y, in Matrix4 mat)
    {
        var xNdc = (float) x / _texture.Width * 2 - 1;
        var yNdc = (float) y / _texture.Height * 2 - 1;
        var ndc = new Vector4(xNdc, yNdc, -1, 1);
        var world = ndc * mat;
        return world.Xyz / world.W;
    }

    private void OnFramebufferResize(int width, int height)
    {
        GL.Viewport(0, 0, width, height);
        _width = width;
        _height = height;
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
