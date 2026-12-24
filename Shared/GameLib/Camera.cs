using System.Numerics;

namespace GameLib;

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
    public bool LeftHanded;

    public Vector3 Front => _front;

    public Vector3 Up => _up;

    public Vector3 Right => LeftHanded ? -_right :_right;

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

    public float FovRadians
    {
        get => _fov;
        set => _fov = value;
    }

    public Matrix4x4 GetViewMatrix()
    {
        return LeftHanded
            ? Matrix4x4.CreateLookToLeftHanded(Position, _front, _up)
            : Matrix4x4.CreateLookTo(Position, _front, _up);
    }

    public Matrix4x4 GetProjectionMatrix()
    {
        return LeftHanded
                ? Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(_fov, AspectRatio, 0.01f, 100f)
                : Matrix4x4.CreatePerspectiveFieldOfView(_fov, AspectRatio, 0.01f, 100f);
    }

    private void UpdateVectors()
    {
        var yaw = LeftHanded ? -_yaw : _yaw;
        _front.X = MathF.Cos(_pitch) * MathF.Cos(yaw);
        _front.Y = MathF.Sin(_pitch);
        _front.Z = MathF.Cos(_pitch) * MathF.Sin(yaw);
        _front = Vector3.Normalize(_front);
        _right = Vector3.Normalize(Vector3.Cross(_front, Vector3.UnitY));
        _up = Vector3.Normalize(Vector3.Cross(_right, _front));
    }
}
