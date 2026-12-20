using OpenTK.Graphics.OpenGL4;

namespace CpuSpheres;

public class ScreenTextureQuad
{
    public int Vbo;
    public int Vao;

    public static readonly float[] Vertices =
    [
        1, 1, 0,   1.0f, 1.0f,
        1, -1, 0,  1.0f, 0.0f,
        -1, 1, 0,  0.0f, 1.0f,
        -1, -1, 0, 0.0f, 0.0f,
    ];

    public ScreenTextureQuad()
    {
        Vao = GL.GenVertexArray();
        GL.BindVertexArray(Vao);

        Vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, Vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, Vertices.Length * sizeof(float), ref Vertices[0], BufferUsageHint.StaticDraw);

        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 5 * sizeof(float), 0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 5 * sizeof(float), 3 * sizeof(float));

        GL.EnableVertexAttribArray(0);
        GL.EnableVertexAttribArray(1);

        GameCpu.CheckErrors();
    }

    public void Draw()
    {
        GL.BindVertexArray(Vao);
        GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
        GameCpu.CheckErrors();
    }
}
