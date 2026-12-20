using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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

namespace SDL3Demo;

public class Game
{
    private readonly Stopwatch _watchUpdate = new();
    public int Width;
    public int Height;

    public Camera Camera;

    private Shader _specularMapShader;
    private Shader _lightShader;
    private Shader _textureShader;

    private NormalCube _cube;
    private UnshadedCube _lightCube;
    private TexturedQuad _quad;

    public DateTime StartTime;

    public bool Wireframe;
    public int CullFace;
    public bool Pressed;

    public Vector3 LightPos = new(0.24f, 0.4f, 0.4f);
    public Vector3 LightColor = new(1, 1, 1);
    public Vector4 ClearColor = Vector4.Zero;
    private Texture _brickTexture;
    private Texture _brickNormalTexture;
    private Texture _cubeTexture;
    private Texture _cubeSpecTexture;
    private IntPtr _windowPtr;

    public static void Main()
    {
        var game = new Game(800, 600, "SDL3 Demo");
        game.Run();
    }

    public Game(int width, int height, string title)
    {
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 4);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 2);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
        SDL_GL_SetAttribute(SDL_GL_FRAMEBUFFER_SRGB_CAPABLE, 1);

        _windowPtr = SDL_CreateWindow(title, width, height,SDL_WINDOW_OPENGL | SDL_WINDOW_RESIZABLE);
        var context = SDL_GL_CreateContext(_windowPtr);
        if (context == IntPtr.Zero)
            throw new Exception("Failed to init context");

        SDL_SetWindowRelativeMouseMode(_windowPtr, true);

        Width = width;
        Height = height;
        Camera = new Camera(new(0.1f, 0.3f, 0.9f), Width / (float) Height);

        GL.LoadBindings(new SdlBindingsContext());
        CheckErrors();
        GL.Viewport(0, 0, width, height);

        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        _brickTexture = new Texture("brickwall.jpg");
        _brickNormalTexture = new Texture("brickwall_normal.jpg", PixelInternalFormat.Rgba);
        _cubeTexture = new Texture("container2.png");
        _cubeSpecTexture = new Texture("container2_specular.png");

        _cubeSpecTexture.Unit = TextureUnit.Texture1;
        _brickNormalTexture.Unit = TextureUnit.Texture1;

        _cube = new NormalCube();
        _lightCube = new UnshadedCube();
        _quad = new TexturedQuad();

        _specularMapShader = new Shader("specular_map_shader.vert", "specular_map_shader.frag");
        _lightShader = new Shader("light_cube.vert", "light_cube.frag");
        _textureShader = new Shader("texture.vert", "texture.frag");
        CheckErrors();

        _specularMapShader.Use();
        _specularMapShader.Set("material.diffuse", 0);
        _specularMapShader.Set("material.specular", 1);
        _specularMapShader.Set("material.shininess", 32.0f);
        _specularMapShader.Set("light.position", LightPos);
        _specularMapShader.Set("light.ambient", new Vector3(.05f));
        _specularMapShader.Set("light.diffuse", new Vector3(.35f));
        _specularMapShader.Set("light.specular", new Vector3(2));
        CheckErrors();

        _textureShader.Use();
        _textureShader.Set("material.diffuse", 0);
        _textureShader.Set("normalMap", 1);
        _textureShader.Set("material.shininess", 64f);
        _textureShader.Set("light.position", LightPos);
        _textureShader.Set("light.ambient", new Vector3(.05f));
        _textureShader.Set("light.diffuse", new Vector3(.35f));
        _textureShader.Set("light.specular", new Vector3(1));
        CheckErrors();

        _lightShader.Use();
        _lightShader.Set( "lightColor", LightColor);
        CheckErrors();

        UpdatePerspective();
        StartTime = DateTime.Now;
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
        Camera.AspectRatio = Width / (float)Height;
        var proj = Camera.GetProjectionMatrix();

        _specularMapShader.Use();
        _specularMapShader.SetProj(ref proj);
        CheckErrors();

        _lightShader.Use();
        _lightShader.SetProj(ref proj);
        CheckErrors();

        _textureShader.Use();
        _textureShader.SetProj(ref proj);
        CheckErrors();
    }

    private Matrix4 GetCubeModel()
    {
        var model = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(-55.0f));
        var time = 0f;//(float)(DateTime.Now - StartTime).TotalSeconds;
        model*=Matrix4.CreateRotationY(MathHelper.DegreesToRadians(time*25));
        return model * Matrix4.CreateScale(0.2f / 0.5f);
    }

    private Matrix4 UpdateLightModel()
    {
        var model = Matrix4.CreateScale(0.2f / 0.5f) * Matrix4.CreateScale(0.2f) * Matrix4.CreateTranslation(LightPos);
        return model;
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

        if (IsKeyDown(SDL_SCANCODE_L) && !Pressed)
        {
            GL.PolygonMode(TriangleFace.FrontAndBack, Wireframe ? PolygonMode.Fill : PolygonMode.Line);
            Wireframe = !Wireframe;
            Pressed = true;
            Console.WriteLine("Pressed");
        }
        else if (IsKeyDown(SDL_SCANCODE_F) && !Pressed)
        {
            switch (CullFace)
            {
                case 0:
                    GL.Enable(EnableCap.CullFace);
                    GL.CullFace(TriangleFace.Back);
                    CullFace = 1;
                    break;
                case 1:
                    GL.CullFace(TriangleFace.Front);
                    CullFace = 2;
                    break;
                case 2:
                    GL.CullFace(TriangleFace.FrontAndBack);
                    CullFace = 3;
                    break;
                default:
                    GL.Disable(EnableCap.CullFace);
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
        SDL_GetRelativeMouseState(out var x, out var y);

        var flags = SDL_GetWindowFlags(_windowPtr);
        if (!flags.HasFlag(SDL_WINDOW_MOUSE_FOCUS) || !flags.HasFlag(SDL_WINDOW_INPUT_FOCUS))
            return;

        Camera.Yaw += x * Camera.Sensitivity;
        Camera.Pitch -= y * Camera.Sensitivity;
    }

    private void ScrollCallback(SDL_MouseWheelEvent @event)
    {
        Camera.Fov -= @event.y;
        UpdatePerspective();
        CheckErrors();
    }

    private void Render()
    {
        var view = Camera.GetViewMatrix();

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        _specularMapShader.Use();
        _cubeTexture.Use();
        _cubeSpecTexture.Use();
        var model = GetCubeModel();
        _specularMapShader.SetModel(ref model);
        _specularMapShader.SetView(ref view);
        _specularMapShader.Set("viewPos", Camera.Position);
        _cube.Draw();

        _textureShader.Use();
        _brickTexture.Use();
        _brickNormalTexture.Use();
        model = Matrix4.CreateScale(2) * Matrix4.CreateTranslation(0,0,-1);
        _textureShader.SetView(ref view);
        _textureShader.SetModel(ref model);
        _textureShader.Set("viewPos", Camera.Position);
        _quad.Draw();

        model *= Matrix4.CreateRotationY(MathHelper.PiOver2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4.CreateRotationY(MathHelper.PiOver2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4.CreateRotationY(MathHelper.PiOver2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4.CreateRotationY(MathHelper.PiOver2);
        model *= Matrix4.CreateRotationX(MathHelper.PiOver2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4.CreateRotationX(MathHelper.Pi);
        _textureShader.SetModel(ref model);
        _quad.Draw();


        _lightShader.Use();
        model = UpdateLightModel();
        _lightShader.SetModel(ref model);
        _lightShader.SetView(ref view);
        _lightCube.Draw();

        CheckErrors();
    }

    private void OnFramebufferResize(int width, int height)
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

