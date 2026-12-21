using System.Reflection;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.GraphicsLibraryFramework;
using OpenTkLib;

namespace TriangleDemo;

public class Game
{
    public int VertexBufferObject;
    public int VertexArrayObject;
    public OpenTkShader Shader;

    public unsafe Window* WindowPtr;

    public static void Main()
    {
        var game = new Game(800, 600, "Triangle Demo");
        game.Run();
    }

    public Game(int width, int height, string title)
    {
        GLFW.Init();
        GLFW.WindowHint(WindowHintBool.Resizable, true);
        GLFW.WindowHint(WindowHintClientApi.ClientApi, ClientApi.OpenGlApi);
        GLFW.WindowHint(WindowHintOpenGlProfile.OpenGlProfile, OpenGlProfile.Core);
        GLFW.WindowHint(WindowHintInt.ContextVersionMajor, 4);
        GLFW.WindowHint(WindowHintInt.ContextVersionMinor, 2);

        unsafe
        {
            WindowPtr = GLFW.CreateWindow(width, height, title, null, null);
            GLFW.MakeContextCurrent(WindowPtr);
            GLFW.SetFramebufferSizeCallback(WindowPtr, OnFramebufferResize);
        }

        var provider = new GLFWBindingsContext();
        GL.LoadBindings(provider);
        GL.Viewport(0, 0, width, height);
        GL.ClearColor(0.2f, 0.3f, 0.3f, 1.0f);
        CreateVbo();
        CreateVao();
        Shader = new OpenTkShader("shader.vert", "shader.frag", Assembly.GetExecutingAssembly());
    }

    public unsafe void Run()
    {
        while (!GLFW.WindowShouldClose(WindowPtr))
        {
            ProcessInput(WindowPtr);
            RenderFrame();
            GLFW.SwapBuffers(WindowPtr);
            GLFW.PollEvents();
        }

        GLFW.Terminate();
    }

    private unsafe void ProcessInput(Window* window)
    {
        if (GLFW.GetKey(window, Keys.Escape) == InputAction.Press)
            GLFW.SetWindowShouldClose(window, true);
    }

    private void CreateVbo()
    {
        Span<float> vertices =
        [
            -0.5f, -0.5f, 0.0f, //Bottom-left vertex
            0.5f, -0.5f, 0.0f, //Bottom-right vertex
            0.0f, 0.5f, 0.0f //Top vertex
        ];

        VertexBufferObject = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, VertexBufferObject);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), ref vertices[0], BufferUsageHint.StaticDraw);
    }

    private void CreateVao()
    {
        VertexArrayObject = GL.GenVertexArray();
        GL.BindVertexArray(VertexArrayObject);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
    }


    private void RenderFrame()
    {
        GL.Clear(ClearBufferMask.ColorBufferBit);
        Shader.Use();
        GL.BindVertexArray(VertexArrayObject);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    private unsafe void OnFramebufferResize(Window* window, int width, int height)
    {
        Console.WriteLine($"Resized {width} x {height}");
        GL.Viewport(0, 0, width, height);
    }
}
