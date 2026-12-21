using System.Reflection;
using CpuLight;
using OpenTkLib;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Vector4 = OpenTK.Mathematics.Vector4;

namespace GpuRays;

public class GameGpu : GameCpuLight
{
    protected OpenTkShader RaytraceShader;
    protected FrameBuffer RenderTarget;
    protected DateTime StartTime;
    protected Matrix4 Mat;

    public new static void Main()
    {
        var game = new GameGpu(800, 800, "GPU Raytracing");
        game.Run();
    }

    public GameGpu(int width, int height, string title) : base(width, height, title)
    {
        ClearColor = Vector4.UnitW;
        GL.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W);
        GL.Enable(EnableCap.FramebufferSrgb);
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);


        RenderTarget = new FrameBuffer(width, height);
        CheckErrors();
        // ReSharper disable once VirtualMemberCallInConstructor
        RaytraceShader = LoadRaytraceShader();
        CheckErrors();

        RaytraceShader.Use();
        RaytraceShader.Set("NumPixels", width * height);
        StartTime = DateTime.Now;
    }

    protected virtual OpenTkShader LoadRaytraceShader()
    {
        return new OpenTkShader("raytracer.vert", $"raytracer.frag", Assembly.GetExecutingAssembly());
    }

    protected override void Render(float elapsed)
    {
        GL.Clear(ClearBufferMask.ColorBufferBit);

        var proj = Camera.GetProjectionMatrix();
        var view = Camera.GetViewMatrix();
        Mat = Matrix4.Invert((Matrix4)(view * proj));

        // Draw scene to render target
        GL.Enable(EnableCap.Blend);
        RenderTarget.Use();
        RaytraceShader.Use();
        RaytraceShader.Set("ProjViewInv", Mat);
        RaytraceShader.Set("CameraPosition", Camera.Position);
        RaytraceShader.Set("Time", (float) (DateTime.Now - StartTime).TotalSeconds);
        RaytraceShader.Set("NumSamples", NumSamples);
        Quad.Draw();
        CheckErrors();

        // Draw render target to default frame buffer.
        GL.Disable(EnableCap.Blend);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        QuadShader.Use();
        RenderTarget.UseTexture();
        Quad.Draw();
        CheckErrors();
        NumSamples++;
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        RaytraceShader.Use();
        RaytraceShader.Set("NumPixels", width*height);
        CheckErrors();
    }
}
