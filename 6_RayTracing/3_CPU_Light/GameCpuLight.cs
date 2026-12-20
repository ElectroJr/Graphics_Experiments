using System.Diagnostics.CodeAnalysis;
using CpuRoughness;
using Vector3 = OpenTK.Mathematics.Vector3;

namespace CpuLight;

public class GameCpuLight : GameCpuRough
{
    public new static void Main()
    {
        var game = new GameCpuLight(800, 800, "CPU Light");
        game.Run();
    }

    public GameCpuLight(int width, int height, string title) : base(width, height, title)
    {
        MaxBounce = 5;
        Rays = 10;
        AccumulationRate = 0.005f;
        Spheres = [.. Spheres, new(new(0.0f, 1, 0), 0.5f, new Material(new(1, 1, 1), 0, 0, new(5, 5, 5)))];
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    protected override Vector3 GetRayColor(Vector3 origin, Vector3 direction, int nBounce)
    {
        var distance = float.MaxValue;
        Vector3 normal = default;
        Material mat = default;
        foreach (var sphere in Spheres)
        {
            var dist = sphere.GetIntersectionDistance(origin, direction);
            if (dist == -1)
                continue;

            if (dist >= distance)
                continue;

            distance = dist;
            var hit = origin + direction * dist;
            normal = (hit - sphere.Position).Normalized();
            mat = sphere.Material;

            if (distance != float.MinValue)
                continue;

            // TODO better handling of ray starting inside sphere.
            // for now, just make it slightly darker.
            // TODO this currently makes a weird ring around the edge of spheres
            // I guess the bounce off the rim/edge of a sphere can bounce into the circle?
            return mat.DiffuseColor * .5f;
        }

        HandleFloorPlane(in origin, in direction, ref distance, ref mat, ref normal);

        if (nBounce >= MaxBounce || distance == float.MaxValue || mat.Shiny <= 0)
            return mat.Light;

        nBounce++;

        origin += direction * distance;

        var numRays = nBounce == 1 ? Rays : 1;
        Vector3 avgRayColor = default;
        for (var i = 0; i < numRays; i++)
        {
            var r = Random.Shared.NextSingle();
            if (r < mat.Shiny)
                avgRayColor += mat.SpecularColor * GetSpecularRay(origin, direction, nBounce, normal, mat);
            else
                avgRayColor += mat.DiffuseColor * GetDiffuseRay(origin, nBounce, normal);
        }

        avgRayColor /= numRays;

        var color = mat.Light + avgRayColor;
        return color;
    }

    private Vector3 GetSpecularRay(in Vector3 origin, in Vector3 direction, int nBounce, in Vector3 normal, in Material mat)
    {
        var modNormal = (normal + RandomVec() * mat.Roughness).Normalized();
        var modDirection = direction - (2 * Vector3.Dot(direction, modNormal)) * modNormal;

        if (Vector3.Dot(normal, modDirection) <= 0)
        {
            // Ray is not bouncing into the surface.... uhhh lets just fudge it and re-bounce?
            modDirection = direction - (2 * Vector3.Dot(direction, normal)) * normal;
        }
        var modOrigin = origin + modDirection * 0.0001f;
        var partColor = GetRayColor(modOrigin, modDirection, nBounce);
        return partColor;
    }

    private Vector3 GetDiffuseRay(in Vector3 origin, int nBounce, in Vector3 normal)
    {
        var direction = RandomVec();
        if (Vector3.Dot(normal, direction) <= 0)
            direction = -direction;

        var partColor = GetRayColor(origin + direction * 0.0001f, direction, nBounce);
        return partColor;
    }

    protected Vector3 RandomVec()
    {
        var z = Random.Shared.NextSingle();
        var theta = Random.Shared.NextSingle() * MathF.PI * 2;
        var r = MathF.Sqrt(1 -  z * z);
        return new Vector3(r * MathF.Cos(theta), r * MathF.Sin(theta), z);
    }

    protected override void OnFramebufferResize(int width, int height)
    {
        base.OnFramebufferResize(width, height);
        NumSamples = 0;
    }
}
