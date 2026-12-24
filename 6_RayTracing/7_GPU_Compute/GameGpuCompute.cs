using System.Reflection;
using OpenTkLib;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GpuRays;

public class GameGpuCompute : GameGpuObj
{
    public new static void Main()
    {
        var game = new GameGpuCompute(1024, 1024, "GPU Compute");
        game.Run();
    }

    public GameGpuCompute(int width, int height, string title) : base(width, height, title)
    {
        // Attach texture to compute shader image
        RaytraceShader.Use();
        GL.BindImageTexture(0, RenderTarget.Texture, 0, false, 0, TextureAccess.ReadWrite, SizedInternalFormat.Rgba16f);

        var data = new int[3];
        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupCount, 0, out data[0]);
        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupCount, 1, out data[1]);
        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupCount, 2, out data[2]);
        Console.WriteLine($"Max Workgroup count: {data[0]} x {data[1]} x {data[2]}");

        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupSize, 0, out data[0]);
        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupSize, 1, out data[1]);
        GL.GetInteger((GetIndexedPName) GetPName.MaxComputeWorkGroupSize, 2, out data[2]);
        Console.WriteLine($"Max Workgroup size: {data[0]} x {data[1]} x {data[2]}");

        Console.WriteLine($"Max Workgroup Invocations: {GL.GetInteger(GetPName.MaxComputeWorkGroupInvocations)}");
    }

    protected override OpenTkShader LoadRaytraceShader()
    {
        var cs = new OpenTkShader("compute.glsl", Assembly.GetExecutingAssembly());
        cs.Use();

        // Attach texture to compute shader image
        GL.BindImageTexture(0, RenderTarget.Texture, 0, false, 0, TextureAccess.ReadWrite, SizedInternalFormat.Rgba16f);
        return cs;
    }

    protected override void Update(float elapsed)
    {
        base.Update(elapsed);
        var proj = Camera.GetProjectionMatrix();
        var view = Camera.GetViewMatrix();
        Mat = Matrix4.Invert((Matrix4) (view * proj));
    }

    protected override void Render(float elapsed)
    {
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // Draw scene to render target
        RaytraceShader.Use();
        RaytraceShader.Set("ProjViewInv", Mat);
        RaytraceShader.Set("CameraPosition", Camera.Position);
        RaytraceShader.Set("Time", (float) (DateTime.Now - StartTime).TotalSeconds);
        RaytraceShader.Set("NumSamples", NumSamples);
        GL.DispatchCompute(RenderTarget.Width / 32, RenderTarget.Height / 32, 1);
        CheckErrors();
        GL.MemoryBarrier(MemoryBarrierFlags.ShaderImageAccessBarrierBit);
        CheckErrors();


        // Draw render target to default frame buffer.
        GL.Disable(EnableCap.Blend);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        QuadShader.Use();
        RenderTarget.UseTexture();
        Quad.Draw();
        CheckErrors();
        NumSamples++;
        RenderImGui(elapsed);
    }
}
