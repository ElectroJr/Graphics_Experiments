using System.Reflection;
using OpenTkLib;
using Hexa.NET.ImGui;
using Hexa.NET.ImGui.Backends.OpenGL3;
using Hexa.NET.ImGui.Backends.SDL3;
using OpenTK.Graphics.OpenGL4;
using static SDL3.SDL;

namespace GpuRays;

public class GameGpuObj : GameGpu
{
    private UniformBuffer<ShaderSphere> _sphereUbo;

    public new static void Main()
    {
        var game = new GameGpuObj(1200, 900, "GPU Objects");
        game.Run();
    }

    public GameGpuObj(int width, int height, string title) : base(width, height, title)
    {
        ShaderSphere[] spheres = [
            new(new(-0.5f, -0.5f, +0.0f), 0.2f, new(.8f, .25f, new(1, 0, 0))),
            new(new(+0.5f, +0.0f, +0.5f), 0.2f, new(.9f, .1f, new(0, 1, 0))),
            new(new(+0.0f, +0.0f, -0.3f), 0.2f, new(.9f, .3f, new(0, 0, 1))),
            new(new(0, 1, 0), 0.5f, new(0, 0, new(1), new(1), new(5)))
        ];

        Console.WriteLine(GL.GetInteger(GetPName.MaxUniformBlockSize));
        _sphereUbo = new UniformBuffer<ShaderSphere>(spheres);
        _sphereUbo.Use();

        LockCamera = true;
        RaytraceShader.Use();
        RaytraceShader.Set("NumSpheres", spheres.Length);
        SetupImGui();
    }

    protected override OpenTkShader LoadRaytraceShader()
    {
        return new OpenTkShader("raytracer_obj.vert", $"raytracer_obj.frag", Assembly.GetExecutingAssembly());
    }

    private unsafe void SetupImGui()
    {
        var guiContext = ImGui.CreateContext();
        ImGui.SetCurrentContext(guiContext);
        ImGui.StyleColorsDark();

        var io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard; // Enable Keyboard Controls
        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;

        ImGuiImplSDL3.SetCurrentContext(guiContext);
        if (!ImGuiImplSDL3.InitForOpenGL(new SDLWindowPtr((SDLWindow*) WindowPtr),
                (void*) ContextPtr))
        {
            Console.WriteLine("Failed to init ImGui Impl SDL3");
            SDL_Quit();
            return;
        }

        ImGuiImplOpenGL3.SetCurrentContext(guiContext);
        if (ImGuiImplOpenGL3.Init((byte*) null))
            return;

        Console.WriteLine("Failed to init ImGui Impl OpenGL3");
        SDL_Quit();
    }

    protected override void Render(float elapsed)
    {
        base.Render(elapsed);
        RenderImGui(elapsed);
    }

    protected override unsafe void OnSDLEvent(SDL_Event e)
    {
        ImGuiImplSDL3.ProcessEvent((SDLEvent*) &e);
    }

    protected void RenderImGui(float elapsed)
    {
        if (!LockCamera)
            return;

        ImGuiImplOpenGL3.NewFrame();
        ImGuiImplSDL3.NewFrame();
        ImGui.NewFrame();

        var io = ImGui.GetIO();
        io.DisplaySize = new(Width, Height);
        io.DisplayFramebufferScale = new(1, 1);
        io.DeltaTime = elapsed;

        ImGui.Begin("Config");

        var changed = false;
        var span = _sphereUbo.Data.AsSpan();
        for (var i = 0; i < span.Length; i++)
        {
            ref var sphere = ref span[i];
            if (ImGui.CollapsingHeader($"Sphere {i}"))
            {
                ImGui.PushID(i);
                changed |= sphere.RenderImGui();
                ImGui.PopID();
            }
        }
        ImGui.End();

        if (changed)
        {
            _sphereUbo.Upload();
            NumSamples = 0;
        }

        ImGui.Render();
        ImGui.EndFrame();
        ImGuiImplOpenGL3.RenderDrawData(ImGui.GetDrawData());
        if ((io.ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
        {
            ImGui.UpdatePlatformWindows();
            ImGui.RenderPlatformWindowsDefault();
        }
    }
}
