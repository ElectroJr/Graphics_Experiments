using System.Reflection;
using LightingDemo;

namespace GpuRays;

public class GameGpuImp(int width, int height, string title) : GameGpu(width, height, title)
{
    public new static void Main()
    {
        var game = new GameGpuImp(800, 800, "GPU Raytracing");
        game.Run();
    }

    protected override Shader LoadRaytraceShader()
    {
        return new Shader("raytracer_imp.vert", $"raytracer_imp.frag", Assembly.GetExecutingAssembly());
    }
}
