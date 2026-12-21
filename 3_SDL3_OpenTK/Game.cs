using GameLib;
using OpenTkLib;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using SdlLib;
using static SDL3.SDL;
using ErrorCode = OpenTK.Graphics.OpenGL4.ErrorCode;

namespace SDL3Demo;

public class Game : SdlGame
{
    private OpenTkShader _specularMapShader;
    private OpenTkShader _lightShader;
    private OpenTkShader _textureShader;

    private TextureNormalCube _cube;
    private UnshadedTexNormCube _lightCube;
    private TextureNormalQuad _quad;

    public Vector3 LightPos = new(0.24f, 0.4f, 0.4f);
    public Vector3 LightColor = new(1, 1, 1);
    public Vector4 ClearColor = Vector4.Zero;
    private OpenTkTexture _brickOpenTkTexture;
    private OpenTkTexture _brickNormalOpenTkTexture;
    private OpenTkTexture _cubeOpenTkTexture;
    private OpenTkTexture _cubeSpecOpenTkTexture;

    public static void Main()
    {
        var game = new Game(800, 600, "SDL3 Demo");
        game.Run();
    }

    public Game(int width, int height, string title) : base(width, height, title)
    {
        GL.LoadBindings(new SdlBindingsContext());
        CheckErrors();
        GL.Viewport(0, 0, width, height);

        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.FramebufferSrgb);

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
        CheckErrors();
    }

    protected override void UpdatePerspective()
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

    protected override void Render(float elapsed)
    {
        var view = Camera.GetViewMatrix();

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

        CheckErrors();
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

