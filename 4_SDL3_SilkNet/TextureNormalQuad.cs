using Silk.NET.OpenGL;

namespace SDL3SilkDemo;

public class TextureNormalQuad
{
    public uint Vbo;
    public uint Vao;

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
        Vao = Game._gl.GenVertexArray();
        Game._gl.BindVertexArray(Vao);

        Vbo = Game._gl.GenBuffer();
        Game._gl.BindBuffer(BufferTargetARB.ArrayBuffer, Vbo);
        Game._gl.BufferData(BufferTargetARB.ArrayBuffer, Vertices, BufferUsageARB.StaticDraw);

        Game._gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 0);
        Game._gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 11 * sizeof(float), 3 * sizeof(float));
        Game._gl.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 5 * sizeof(float));
        Game._gl.VertexAttribPointer(3, 3, VertexAttribPointerType.Float, false, 11 * sizeof(float), 8 * sizeof(float));

        Game._gl.EnableVertexAttribArray(0);
        Game._gl.EnableVertexAttribArray(1);
        Game._gl.EnableVertexAttribArray(2);
        Game._gl.EnableVertexAttribArray(3);

        Game.CheckErrors();
    }

    public void Draw()
    {
        Game._gl.BindVertexArray(Vao);
        Game._gl.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
        Game.CheckErrors();
    }
}
