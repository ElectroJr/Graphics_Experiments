using OpenTK.Graphics.OpenGL4;

namespace GameLib;

public class UnshadedTexNormCube : TextureNormalCube
{
    public UnshadedTexNormCube()
    {
        // No need for normal vectors
        GL.DisableVertexAttribArray(1);
        GL.DisableVertexAttribArray(2);
    }
}
