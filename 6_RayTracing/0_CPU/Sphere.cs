using CpuRoughness;
using OpenTK.Mathematics;

namespace CpuSpheres;

public readonly record struct Sphere
{
    public readonly float Radius2;
    public readonly Vector3 Position;
    public readonly float Radius;
    public readonly Material Material;
    public Vector3 Color => Material.DiffuseColor;

    public Sphere(Vector3 position, float radius, Vector3 color)
    {
        Position = position;
        Radius = radius;;
        Radius2 = Radius * Radius;
        Material = new Material(color, 1, 1);
    }

    public Sphere(Vector3 position, float radius, Material material)
    {
        Position = position;
        Radius = radius;
        Material = material;
        Radius2 = Radius * Radius;
    }

    public float GetIntersectionDistance(Vector3 origin, in Vector3 direction)
    {
        origin -= Position;
        var o2 = origin.LengthSquared;
        var dot = Vector3.Dot(origin, direction);

        // Is our ray starting inside of the sphere?
        // TODO better handling of raycasts from inside sphere
        if (o2 <= Radius2)
            return float.MinValue;

        // Is the direction moving away from the sphere?
        if (dot > 0)
            return -1;

        var closestDistance2 = o2 - dot * dot;
        if (closestDistance2 >= Radius2)
            return -1;

        var delta = Radius2 - closestDistance2;

        var distance = -dot - MathF.Sqrt(delta);
        return distance;
    }
}
