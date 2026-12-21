using System.Numerics;
using SdlLib;
using Silk.NET.OpenGL;
using static SDL3.SDL;

namespace SDL3SilkDemo;

public sealed class Game : SdlGame
{
    private Shader _specularMapShader;
    private Shader _lightShader;
    private Shader _textureShader;

    private TextureNormalCube _cube;
    private UnshadedCube _lightCube;
    private TextureNormalQuad _quad;

    public Vector3 LightPos = new(0.24f, 0.4f, 0.4f);
    public Vector3 LightColor = new(1, 1, 1);
    public Vector4 ClearColor = Vector4.Zero;
    private Texture _brickTexture;
    private Texture _brickNormalTexture;
    private Texture _cubeTexture;
    private Texture _cubeSpecTexture;

    // ReSharper disable once InconsistentNaming
#pragma warning disable CA2211
    public static GL _gl = default!;
#pragma warning restore CA2211

    public static void Main()
    {
        var game = new Game(800, 600, "SDL3+Silk.Net Demo");
        game.Run();
    }

    public Game(int width, int height, string title) : base(width, height, title)
    {
        _gl = GL.GetApi(SDL_GL_GetProcAddress);
        CheckErrors();
        _gl.Viewport(0, 0, (uint) width, (uint) height);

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

    private Matrix4x4 GetCubeModel()
    {
        var model = Matrix4x4.CreateRotationX(DegreesToRadians(-55.0f));
        var time = 0f;//(float)(DateTime.Now - StartTime).TotalSeconds;
        model*= Matrix4x4.CreateRotationY(DegreesToRadians(time*25));
        return model * Matrix4x4.CreateScale(0.2f / 0.5f);
    }


    private Matrix4x4 UpdateLightModel()
    {
        var model = Matrix4x4.CreateScale(0.2f / 0.5f) * Matrix4x4.CreateScale(0.2f) * Matrix4x4.CreateTranslation(LightPos);
        return model;
    }

    protected override void Render(float elapsed)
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

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        _gl.Viewport(0, 0, (uint)width, (uint) height);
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

