using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using CpuRoughness;
using OpenTkLib;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using SdlLib;
using static SDL3.SDL;
using static SDL3.SDL.SDL_GLAttr;
using static SDL3.SDL.SDL_WindowFlags;
using ErrorCode = OpenTK.Graphics.OpenGL4.ErrorCode;
using Vector3 = OpenTK.Mathematics.Vector3;
using Vector4 = OpenTK.Mathematics.Vector4;

namespace CpuSpheres;

public class GameCpu : SdlGame
{
    protected OpenTkShader QuadShader;
    protected ScreenTextureQuad Quad;
    protected OpenTkTexture ScreenOpenTkTexture;

    protected Vector4 ClearColor = Vector4.Zero;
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

    public static void Main()
    {
        var game = new GameCpu(800, 800, "CPU Spheres");
        game.Run();
    }

    public GameCpu(int width, int height, string title) : base(width, height, title)
    {
        Camera.Fov = 90;

        GL.LoadBindings(new SdlBindingsContext());
        CheckErrors();
        GL.Viewport(0, 0, width, height);

        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        ScreenOpenTkTexture = new OpenTkTexture(width, height);
        _textureData = new int[width * height];
        Quad = new ScreenTextureQuad();

        QuadShader = new OpenTkShader("simple_texture.vert", "simple_texture.frag", Assembly.GetExecutingAssembly());
        QuadShader.Use();
        CheckErrors();

        // ReSharper disable once VirtualMemberCallInConstructor
        UpdatePerspective();
        CheckErrors();
    }

    protected override void InitSdl(int width, int height, string title, bool openGl = true)
    {
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        if (openGl)
        {
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
            SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
            SDL_GL_SetAttribute(SDL_GL_FRAMEBUFFER_SRGB_CAPABLE, 1);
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

        SDL_SetWindowRelativeMouseMode(WindowPtr, !LockCamera);
    }

    protected override void Render(float elapsed)
    {
        UpdateTexture();

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        QuadShader.Use();
        ScreenOpenTkTexture.Use();
        Quad.Draw();
        CheckErrors();
    }

    protected virtual void UpdateTexture()
    {
        ScreenOpenTkTexture.Use();
        _watch.Restart();
        var proj = Camera.GetProjectionMatrix();
        var view = Camera.GetViewMatrix();
        _mat = Matrix4.Invert((Matrix4)(view * proj));

        Parallel.For(0, ScreenOpenTkTexture.Height, ProcessColumn);
        var elapsed =  _watch.Elapsed.TotalSeconds;
        _frameTime[_frameIdx++ % 60] = (float)elapsed;
        if (_frameIdx % 60 == 0)
            Console.WriteLine((int) (1/_frameTime.Average()));
        ScreenOpenTkTexture.Copy(_textureData);
    }

    private void ProcessColumn(int y)
    {
        var mat = _mat;
        var offset = y * ScreenOpenTkTexture.Width;
        for (var x = 0; x < ScreenOpenTkTexture.Width; x++)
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
        var direction = (origin -new Vector3(Camera.Position.X, Camera.Position.Y, Camera.Position.Z)).Normalized();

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
        var xNdc = (float) x / ScreenOpenTkTexture.Width * 2 - 1;
        var yNdc = (float) y / ScreenOpenTkTexture.Height * 2 - 1;
        var ndc = new Vector4(xNdc, yNdc, -1, 1);
        var world = ndc * mat;
        return world.Xyz / world.W;
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        GL.Viewport(0, 0, width, height);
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
