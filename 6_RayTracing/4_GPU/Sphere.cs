using OpenTK.Mathematics;

namespace Cube;

public readonly record struct Sphere(Vector3 Position, float Radius, Material Material)
{
    public readonly float Radius2 = Radius * Radius;

    public float GetIntersectionDistance(Vector3 origin, in Vector3 direction)
    {
        origin -= Position;
        var o2 = origin.LengthSquared;
        var dot = Vector3.Dot(origin, direction);

        // Is our ray starting inside of the sphere?
        // TODO better handling of raycasts from inside sphere
        if (o2 <= Radius2 - 0.0001)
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
