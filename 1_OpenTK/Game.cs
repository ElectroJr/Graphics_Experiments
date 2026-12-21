using System.Reflection;
using GameLib;
using OpenTkLib;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using ErrorCode = OpenTK.Graphics.OpenGL4.ErrorCode;

namespace PhongDemo;

public class Game : GameWindow
{
    public int Width;
    public int Height;

    public Camera Camera;

    public Vector2 LastMousePos;

    private OpenTkShader _shader = default!;
    private OpenTkShader _lightShader = default!;
    private OpenTkShader _textureShader = default!;

    private NormalCube _cube = default!;
    private UnshadedCube _lightCube = default!;
    private TextureQuad _quad = default!;

    private bool _firstMove = true;

    public DateTime StartTime;

    public bool Wireframe;
    public int CullFace;
    public bool Pressed;

    public Vector3 LightPos = new(0.24f, 0.4f, 0.4f);
    public Vector3 LightColor = new(1, 1, 1);
    public Vector4 ClearColor = Vector4.Zero;
    private OpenTkTexture _texture;

    public static void Main()
    {
        var game = new Game(800, 600, "Phong Demo");
        game.Run();
    }

    public Game(int width, int height, string title) : base(
        GameWindowSettings.Default, new NativeWindowSettings {ClientSize = (width, height), Title = title})
    {
        Width = width;
        Height = height;
        Camera = new Camera(new(0, 0, 1.2f), Width / (float) Height);
    }

    protected override void  OnLoad()
    {
        base.OnLoad();
        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);

        _texture = new OpenTkTexture("wall.jpg");

        _cube = new NormalCube();
        _lightCube = new UnshadedCube();
        _quad = new TextureQuad();

        _shader = new OpenTkShader("shader.vert", "shader.frag", Assembly.GetExecutingAssembly());
        _lightShader = new OpenTkShader("shader.vert", "light.frag", Assembly.GetExecutingAssembly());
        _textureShader = new OpenTkShader("texture.vert", "texture.frag", Assembly.GetExecutingAssembly());

        _shader.Use();
        _shader.Set("material.ambient", new Vector3(1.0f, 0.5f, 0.31f));
        _shader.Set("material.diffuse", new Vector3(1.0f, 0.5f, 0.31f));
        _shader.Set("material.specular", new Vector3(0.5f, 0.5f, 0.5f));
        _shader.Set("material.shininess", 32.0f);

        _shader.Set("light.position", LightPos);
        _shader.Set("light.ambient", new Vector3(0.2f, 0.2f, 0.2f));
        _shader.Set("light.diffuse", new Vector3(0.5f, 0.5f, 0.5f));
        _shader.Set("light.specular", new Vector3(1.0f, 1.0f, 1.0f));

        _lightShader.Use();
        _lightShader.Set( "lightColor", LightColor);

        UpdatePerspective();
        CursorState = CursorState.Grabbed;
        StartTime = DateTime.Now;
        CheckErrors();
    }

    private void UpdatePerspective()
    {
        Camera.AspectRatio = Width / (float)Height;
        var proj = Camera.GetProjectionMatrix();

        _shader.Use();
        _shader.SetProj(ref proj);

        _lightShader.Use();
        _lightShader.SetProj(ref proj);

        _textureShader.Use();
        _lightShader.SetProj(ref proj);
        CheckErrors();
    }

    private Matrix4 GetCubeModel()
    {
        var model = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(-55.0f));
        var time = (float)(DateTime.Now - StartTime).TotalSeconds;
        model*=Matrix4.CreateRotationY(MathHelper.DegreesToRadians(time*45));
        return model * Matrix4.CreateScale(0.2f / 0.5f);
    }

    private Matrix4 UpdateLightModel()
    {
        var model = Matrix4.CreateScale(0.2f / 0.5f) * Matrix4.CreateScale(0.2f) * Matrix4.CreateTranslation(LightPos);
        return model;
    }


    protected override void OnUnload()
    {
        _shader.Dispose();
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

        _shader.Use();
        var model = GetCubeModel();
        _shader.SetModel(ref model);
        _shader.SetView(ref view);
        _shader.Set("viewPos", Camera.Position.X, Camera.Position.Y, Camera.Position.Z);
        _cube.Draw();

        _textureShader.Use();
        _texture.Use();
        model = Matrix4.CreateScale(2) * Matrix4.CreateTranslation(0,0,-1);
        _shader.SetView(ref view);
        _shader.SetModel(ref model);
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
