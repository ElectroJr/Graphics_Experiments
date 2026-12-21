using System.Numerics;
using GameLib;
using SDL3SilkDemo;
using Silk.NET.GLFW;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Glfw;
using ErrorCode = Silk.NET.OpenGL.ErrorCode;
using Shader = SDL3SilkDemo.Shader;
using Texture = SDL3SilkDemo.Texture;
using TextureNormalCube = SDL3SilkDemo.TextureNormalCube;
using TextureNormalQuad = SDL3SilkDemo.TextureNormalQuad;
using UnshadedCube = SDL3SilkDemo.UnshadedCube;

namespace SilkNetDemo;

public class Game
{
    public uint Width;
    public uint Height;

    public Camera Camera;

    private Shader _specularMapShader;
    private Shader _lightShader;
    private Shader _textureShader;

    private TextureNormalCube _cube;
    private UnshadedCube _lightCube;
    private TextureNormalQuad _quad;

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
    private IWindow _window;
    private Vector2 _lastMousePos;
    private IInputContext _input;
    private bool _firstMove = true;

    // ReSharper disable once InconsistentNaming
#pragma warning disable CA2211
    public static GL _gl = default!;
#pragma warning restore CA2211

    public static void Main()
    {
        var game = new Game(800, 600, "Silk.Net Demo");
        game.Run();
    }

    public Game(int width, int height, string title)
    {
        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(width, height),
            Title = title,
            API = GraphicsAPI.Default with { Version = new APIVersion(4,2) },

            PreferredBitDepth = new(8,8,8,8), // This is required in order for SRGB enabled framebuffers
            // fucking Silk.Net defaults to setting these to -1 i.e., "dont care", which either opengl or my intel b580 drivers dont interpret as the official default value of 8?
        };

        _window = Window.Create(options);
        _window.Load += OnLoad;
        _window.Update += OnUpdate;
        _window.Render += OnRender;
        _window.Resize += OnFramebufferResize;

        // Enable SRGB for GLFW
        // apparently theres no windowing-api agnostic way to do this?
        if (GlfwWindowing.GetExistingApi(_window) is { } glfw)
            glfw.WindowHint(WindowHintBool.SrgbCapable, true);

        Width = (uint) width;
        Height = (uint) height;
        Camera = new Camera(new(0.1f, 0.3f, 0.9f), Width / (float) Height);
    }

    private void OnLoad()
    {
        _input = _window.CreateInput();
        foreach (var m in _input.Mice)
        {
            m.Scroll += ScrollCallback;
            m.MouseMove += ProcessMouse;
            m.Cursor.CursorMode = CursorMode.Raw;
        }

        _gl = _window.CreateOpenGL();
        SDL3SilkDemo.Game._gl = _gl; // Yes this is cursed
        CheckErrors();
        _gl.Viewport(0, 0, Width, Height);

        Console.WriteLine(_gl.GetStringS(StringName.Vendor));
        Console.WriteLine(_gl.GetStringS(StringName.Renderer));
        Console.WriteLine(_gl.GetStringS(StringName.Version));

        _gl.GetInteger(GetPName.NumExtensions, out var numExtensions);
        unsafe
        {
            for (var i = 0; i < numExtensions; i++)
            {
                var d = _gl.GetString(StringName.Extensions, (uint) i);
                string result = new string((sbyte*) d);
                Console.WriteLine(result);
            }
        }

        _gl.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        _gl.Enable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.FramebufferSrgb);

        _brickTexture = new Texture("brickwall.jpg");
        _brickNormalTexture = new Texture("brickwall_normal.jpg", InternalFormat.Rgba);
        _cubeTexture = new Texture("container2.png");
        _cubeSpecTexture = new Texture("container2_specular.png");

        _cubeSpecTexture.Unit = TextureUnit.Texture1;
        _brickNormalTexture.Unit = TextureUnit.Texture1;

        _cube = new TextureNormalCube();
        _lightCube = new UnshadedCube();
        _quad = new TextureNormalQuad();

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

    private void OnUpdate(double deltaTime)
    {
        ProcessInput((float)deltaTime);
    }

    public void Run() => _window.Run();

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

    private Matrix4x4 GetCubeModel()
    {
        var model = Matrix4x4.CreateRotationX(DegreesToRadians(-55.0f));
        var time = 0f;//(float)(DateTime.Now - StartTime).TotalSeconds;
        model*= Matrix4x4.CreateRotationY(DegreesToRadians(time*25));
        return model * Matrix4x4.CreateScale(0.2f / 0.5f);
    }

    private float DegreesToRadians(float d)
    {
        return d / 180 * MathF.PI;
    }

    private Matrix4x4 UpdateLightModel()
    {
        var model = Matrix4x4.CreateScale(0.2f / 0.5f) * Matrix4x4.CreateScale(0.2f) * Matrix4x4.CreateTranslation(LightPos);
        return model;
    }

    private void ProcessInput(float time)
    {
        bool IsKeyDown(Key key)
        {
            foreach (var k in _input.Keyboards)
            {
                if (k.IsKeyPressed(key))
                    return true;
            }

            return false;
        }

        if (IsKeyDown(Key.Escape))
        {
            _window.Close();
            return;
        }

        var scale = time * Camera.Speed;
        if (IsKeyDown(Key.ShiftLeft))
            scale *= 2;

        if (IsKeyDown(Key.W))
            Camera.Position += Camera.Front * scale;

        if (IsKeyDown(Key.S))
            Camera.Position -= Camera.Front * scale;

        if (IsKeyDown(Key.A))
            Camera.Position -= Camera.Right * scale;

        if (IsKeyDown(Key.D))
            Camera.Position += Camera.Right * scale;

        if (IsKeyDown(Key.Space))
            Camera.Position += Camera.Up * scale;

        if (IsKeyDown(Key.ControlLeft))
            Camera.Position -= Camera.Up * scale;

        if (IsKeyDown(Key.L) && !Pressed)
        {
            _gl.PolygonMode(TriangleFace.FrontAndBack, Wireframe ? PolygonMode.Fill : PolygonMode.Line);
            Wireframe = !Wireframe;
            Pressed = true;
        }
        else if (IsKeyDown(Key.F) && !Pressed)
        {
            switch (CullFace)
            {
                case 0:
                    _gl.Enable(EnableCap.CullFace);
                    _gl.CullFace(TriangleFace.Back);
                    CullFace = 1;
                    break;
                case 1:
                    _gl.CullFace(TriangleFace.Front);
                    CullFace = 2;
                    break;
                case 2:
                    _gl.CullFace(TriangleFace.FrontAndBack);
                    CullFace = 3;
                    break;
                default:
                    _gl.Disable(EnableCap.CullFace);
                    CullFace = 0;
                    break;
            }

            Pressed = true;
        }
        else if (!IsKeyDown(Key.F) && !IsKeyDown(Key.L))
        {
            Pressed = false;
        }
    }

    private void ProcessMouse(IMouse mouse, Vector2 pos)
    {
        var delta = pos - _lastMousePos;
        _lastMousePos = pos;

        if (_firstMove)
        {
            _firstMove = false;
            return;
        }

        Camera.Yaw += delta.X * Camera.Sensitivity;
        Camera.Pitch -= delta.Y * Camera.Sensitivity;
    }

    private void ScrollCallback(IMouse mouse, ScrollWheel scrollWheel)
    {
        Camera.Fov -= scrollWheel.Y;
        UpdatePerspective();
        CheckErrors();
    }

    private void OnRender(double deltaTime)
    {
        var view = Camera.GetViewMatrix();

        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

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
        model = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(0,0,-1);
        _textureShader.SetView(ref view);
        _textureShader.SetModel(ref model);
        _textureShader.Set("viewPos", Camera.Position);
        _quad.Draw();

        model *= Matrix4x4.CreateRotationY(MathF.PI / 2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4x4.CreateRotationY(MathF.PI / 2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4x4.CreateRotationY(MathF.PI / 2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4x4.CreateRotationY(MathF.PI / 2);
        model *= Matrix4x4.CreateRotationX(MathF.PI / 2);
        _textureShader.SetModel(ref model);
        _quad.Draw();

        model *= Matrix4x4.CreateRotationX(MathF.PI);
        _textureShader.SetModel(ref model);
        _quad.Draw();


        _lightShader.Use();
        model = UpdateLightModel();
        _lightShader.SetModel(ref model);
        _lightShader.SetView(ref view);
        _lightCube.Draw();

        CheckErrors();
    }

    private void OnFramebufferResize(Vector2D<int> vector2D)
    {
        _gl.Viewport(0, 0, (uint) vector2D.X, (uint) vector2D.Y);
        Width = (uint) vector2D.X;
        Height = (uint) vector2D.Y;
        UpdatePerspective();
        CheckErrors();
    }

    public static void CheckErrors()
    {
        var error = _gl.GetError();
        if ((uint)error == (uint) ErrorCode.NoError)
            return;

        throw new Exception(error.ToString());
    }
}

