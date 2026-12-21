using System.Reflection;
using GameLib;
using OpenTkLib;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using ErrorCode = OpenTK.Graphics.OpenGL4.ErrorCode;

namespace LightingDemo;

public class Game : GameWindow
{
    public int Width;
    public int Height;

    public Camera Camera;

    public Vector2 LastMousePos;

    private OpenTkShader _specularMapShader = default!;
    private OpenTkShader _lightShader = default!;
    private OpenTkShader _textureShader = default!;

    private TextureNormalCube _cube = default!;
    private UnshadedTexNormCube _lightCube = default!;
    private TextureNormalQuad _quad = default!;

    private bool _firstMove = true;

    public DateTime StartTime;

    public bool Wireframe;
    public int CullFace;
    public bool Pressed;

    public Vector3 LightPos = new(0.24f, 0.4f, 0.4f);
    public Vector3 LightColor = new(1, 1, 1);
    public Vector4 ClearColor = Vector4.Zero;
    private OpenTkTexture _brickOpenTkTexture;
    private OpenTkTexture _brickNormalOpenTkTexture;
    private OpenTkTexture _cubeOpenTkTexture;
    private OpenTkTexture _cubeSpecOpenTkTexture;

    public static void Main()
    {
        var game = new Game(800, 600, "Lighting Demo");
        game.Run();
    }

    public Game(int width, int height, string title) : base(
        GameWindowSettings.Default, new NativeWindowSettings {ClientSize = (width, height), Title = title, SrgbCapable = true})
    {
        Width = width;
        Height = height;
        Camera = new Camera(new(0.1f, 0.3f, 0.9f), Width / (float) Height);
    }

    protected override void  OnLoad()
    {
        base.OnLoad();
        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

        Console.WriteLine(GL.GetString(StringName.Vendor));
        Console.WriteLine(GL.GetString(StringName.Renderer));
        Console.WriteLine(GL.GetString(StringName.Version));

        GL.GetInteger(GetPName.NumExtensions, out var numExtensions);
        for (var i = 0; i < numExtensions; i++)
        {
            Console.WriteLine(GL.GetString(StringNameIndexed.Extensions, i));
        }

        _brickOpenTkTexture = new OpenTkTexture("brickwall.jpg");
        _brickNormalOpenTkTexture = new OpenTkTexture("brickwall_normal.jpg", PixelInternalFormat.Rgba);
        _cubeOpenTkTexture = new OpenTkTexture("container2.png");
        _cubeSpecOpenTkTexture = new OpenTkTexture("container2_specular.png");

        _cubeSpecOpenTkTexture.Unit = TextureUnit.Texture1;
        _brickNormalOpenTkTexture.Unit = TextureUnit.Texture1;

        _cube = new TextureNormalCube();
        _lightCube = new UnshadedTexNormCube();
        _quad = new TextureNormalQuad();

        _specularMapShader = new OpenTkShader("specular_map_shader.vert", "specular_map_shader.frag", typeof(Camera).Assembly);
        _lightShader = new OpenTkShader("light_cube.vert", "light_cube.frag", typeof(Camera).Assembly);
        _textureShader = new OpenTkShader("texture.vert", "texture.frag", typeof(Camera).Assembly);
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
        CursorState = CursorState.Grabbed;
        StartTime = DateTime.Now;
        CheckErrors();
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

    protected override void OnUnload()
    {
        _specularMapShader.Dispose();
        _lightShader.Dispose();
        _textureShader.Dispose();
        CheckErrors();
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);
        if (!IsFocused)
            return;

        if (KeyboardState.IsKeyDown(Keys.Escape))
        {
            Close();
            return;
        }

        var scale = (float)e.Time * Camera.Speed;
        if (KeyboardState.IsKeyDown(Keys.LeftShift))
            scale *= 2;

        if (KeyboardState.IsKeyDown(Keys.W))
            Camera.Position += Camera.Front * scale;

        if (KeyboardState.IsKeyDown(Keys.S))
            Camera.Position -= Camera.Front * scale;

        if (KeyboardState.IsKeyDown(Keys.A))
            Camera.Position -= Camera.Right * scale;

        if (KeyboardState.IsKeyDown(Keys.D))
            Camera.Position += Camera.Right * scale;

        if (KeyboardState.IsKeyDown(Keys.Space))
            Camera.Position += Camera.Up * scale;

        if (KeyboardState.IsKeyDown(Keys.LeftControl))
            Camera.Position -= Camera.Up * scale;

        if (KeyboardState.IsKeyDown(Keys.L) && !Pressed)
        {
            GL.PolygonMode(TriangleFace.FrontAndBack, Wireframe ? PolygonMode.Fill : PolygonMode.Line);
            Wireframe = !Wireframe;
            Pressed = true;
            Console.WriteLine("Pressed");
        }
        else if (KeyboardState.IsKeyDown(Keys.F) && !Pressed)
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
        else if (!KeyboardState.IsKeyDown(Keys.F) && !KeyboardState.IsKeyDown(Keys.L))
        {
            Pressed = false;
        }

        if (_firstMove)
        {
            LastMousePos = new Vector2(MouseState.X, MouseState.Y);
            _firstMove = false;
        }
        else
        {
            var deltaX = MouseState.X - LastMousePos.X;
            var deltaY = MouseState.Y - LastMousePos.Y;
            LastMousePos = new Vector2(MouseState.X, MouseState.Y);

            // Apply the camera pitch and yaw (we clamp the pitch in the camera class)
            Camera.Yaw += deltaX * Camera.Sensitivity;
            Camera.Pitch -= deltaY * Camera.Sensitivity; // Reversed since y-coordinates range from bottom to top
        }
        CheckErrors();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Camera.Fov -= e.OffsetY;
        UpdatePerspective();
        CheckErrors();
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        var view = Camera.GetViewMatrix();

        base.OnRenderFrame(e);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        _specularMapShader.Use();
        _cubeOpenTkTexture.Use();
        _cubeSpecOpenTkTexture.Use();
        var model = GetCubeModel();
        _specularMapShader.SetModel(ref model);
        _specularMapShader.SetView(ref view);
        _specularMapShader.Set("viewPos", Camera.Position);
        _cube.Draw();

        _textureShader.Use();
        _brickOpenTkTexture.Use();
        _brickNormalOpenTkTexture.Use();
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

        SwapBuffers();
        CheckErrors();
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);
        GL.Viewport(0, 0, e.Width, e.Height);
        Width = e.Width;
        Height = e.Height;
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
}
