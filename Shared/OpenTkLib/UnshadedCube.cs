using OpenTK.Graphics.OpenGL4;

namespace GameLib;

public class UnshadedCube : NormalCube
{
    public UnshadedCube()
    {
        // No need for normal vectors
        GL.DisableVertexAttribArray(1);
    }
}
