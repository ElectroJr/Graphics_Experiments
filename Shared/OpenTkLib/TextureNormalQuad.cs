using OpenTK.Graphics.OpenGL4;
using OpenTkLib;

namespace GameLib;

public class TextureNormalQuad
{
    public int Vbo;
    public int Vao;

    public static readonly float[] Vertices =
    [
        //Position          Texture UV   Normal   Tangent
        0.5f, 0.5f, 0.0f,   1.0f, 1.0f,  0, 0, 1, 1, 0, 0, // top right
        0.5f, -0.5f, 0.0f,  1.0f, 0.0f,  0, 0, 1, 1, 0, 0, // bottom right
        -0.5f, 0.5f, 0.0f,  0.0f, 1.0f,  0, 0, 1, 1, 0, 0, // top left
        -0.5f, -0.5f, 0.0f, 0.0f, 0.0f,  0, 0, 1, 1, 0, 0, // bottom left
    ];

    public TextureNormalQuad()
    {
        Vao = GL.GenVertexArray();
        GL.BindVertexArray(Vao);

        Vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, Vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, Vertices.Length * sizeof(float), ref Vertices[0], BufferUsageHint.StaticDraw);

        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 11 * sizeof(float), 3 * sizeof(float));
        GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 5 * sizeof(float));
        GL.VertexAttribPointer(3, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 8 * sizeof(float));

        GL.EnableVertexAttribArray(0);
        GL.EnableVertexAttribArray(1);
        GL.EnableVertexAttribArray(2);
        GL.EnableVertexAttribArray(3);

        Helper.CheckErrors();
    }

    public void Draw()
    {
        GL.BindVertexArray(Vao);
        GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
        Helper.CheckErrors();
    }
}
