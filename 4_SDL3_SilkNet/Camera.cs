using System.Numerics;

namespace SDL3SilkDemo;

public class Camera(Vector3 position, float aspectRatio)
{
    private Vector3 _front = - Vector3.UnitZ;
    private Vector3 _up = Vector3.UnitY;
    private Vector3 _right = Vector3.UnitX;
    private float _pitch;
    private float _yaw = -MathF.PI / 2;
    private float _fov = MathF.PI / 4;

    public float Speed = 1.5f;
    public Vector3 Position = position;
    public float AspectRatio = aspectRatio;
    public float Sensitivity = 0.2f;

    public Vector3 Front => _front;

    public Vector3 Up => _up;

    public Vector3 Right => _right;

    public float Pitch
    {
        get => _pitch * 180 / MathF.PI;
        set
        {
            var angle = Math.Clamp(value, -89f, 89f);
            _pitch = angle * MathF.PI / 180;
            UpdateVectors();
        }
    }

    public float Yaw
    {
        get => _yaw * 180 / MathF.PI;
        set
        {
            _yaw = NormalizeRadians(value * MathF.PI / 180);
            UpdateVectors();
        }
    }

    public static float NormalizeRadians(float angle)
    {
        angle = ClampRadians(angle);
        if (angle > MathF.PI)
            angle -= 2 * MathF.PI;

        return angle;
    }

    public static float ClampRadians(float angle)
    {
        angle %= (MathF.PI*2);
        if (angle < 0.0f)
            angle += (MathF.PI * 2);

        return angle;
    }

    public float Fov
    {
        get => _fov * 180 / MathF.PI;
        set
        {
            var angle = Math.Clamp(value, 1f, 90f);
            _fov = angle * MathF.PI / 180;
        }
    }

    public Matrix4x4 GetViewMatrix()
    {
        return Matrix4x4.CreateLookTo(Position, _front, _up);
    }

    // Get the projection matrix using the same method we have used up until this point
    public Matrix4x4 GetProjectionMatrix()
    {
        return Matrix4x4.CreatePerspectiveFieldOfView(_fov, AspectRatio, 0.01f, 100f);
    }

    // This function is going to update the direction vertices using some of the math learned in the web tutorials.
    private void UpdateVectors()
    {
        // First, the front matrix is calculated using some basic trigonometry.
        _front.X = MathF.Cos(_pitch) * MathF.Cos(_yaw);
        _front.Y = MathF.Sin(_pitch);
        _front.Z = MathF.Cos(_pitch) * MathF.Sin(_yaw);

        // We need to make sure the vectors are all normalized, as otherwise we would get some funky results.
        _front = Vector3.Normalize(_front);

        // Calculate both the right and the up vector using cross product.
        // Note that we are calculating the right from the global up; this behaviour might
        // not be what you need for all cameras so keep this in mind if you do not want a FPS camera.
        _right = Vector3.Normalize(Vector3.Cross(_front, Vector3.UnitY));
        _up = Vector3.Normalize(Vector3.Cross(_right, _front));
    }
}
