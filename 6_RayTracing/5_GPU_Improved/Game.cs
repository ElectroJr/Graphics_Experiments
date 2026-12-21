using System.Reflection;
using OpenTkLib;

namespace GpuRays;

public class GameGpuImp(int width, int height, string title) : GameGpu(width, height, title)
{
    public new static void Main()
    {
        var game = new GameGpuImp(800, 800, "GPU Raytracing");
        game.Run();
    }

    protected override OpenTkShader LoadRaytraceShader()
    {
        return new OpenTkShader("raytracer_imp.vert", $"raytracer_imp.frag", Assembly.GetExecutingAssembly());
    }
}
