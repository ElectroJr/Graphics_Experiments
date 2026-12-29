using OpenTK.Graphics.OpenGL4;
using OpenTkLib;

namespace GameLib;

public class UnshadedCube : NormalCube
{
    public UnshadedCube()
    {
        // No need for normal vectors
        GL.DisableVertexAttribArray(1);
    }
}
