using OpenTK.Graphics.OpenGL4;

namespace OpenTkLib;

public static class Helper
{
    public static void CheckErrors()
    {
        var error = GL.GetError();
        if (error == ErrorCode.NoError)
            return;

        throw new Exception(error.ToString());
    }
}
