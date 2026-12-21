using System.Diagnostics.CodeAnalysis;
using CpuBounce;
using OpenTK.Mathematics;
using Vector3 = OpenTK.Mathematics.Vector3;

namespace CpuRoughness;

public class GameCpuRough(int width, int height, string title) : GameCpuBounce(width, height, title)
{
    protected int Rays = 1;
    protected float AccumulationRate = 0.005f;

    private Vector3[] _accumulatedColors = new Vector3[width * height];
    protected int NumSamples;

    private readonly Material _whiteTile = new(Vector3.One, .02f, .5f);
    private readonly Material _blackTile = new(Vector3.One/2, .02f, .5f);

    public new static void Main()
    {
        var game = new GameCpuRough(800, 800, "CPU Roughness");
        game.Run();
    }

    protected override void UpdatePixel(int x, int y, out Vector3 color, in Matrix4 mat)
    {
        base.UpdatePixel(x, y, out color, mat);
        var idx = y * ScreenOpenTkTexture.Width + x;

        ref var accumulatedColor = ref _accumulatedColors[idx];
        if (NumSamples == 0)
            accumulatedColor = color;
        else
        {
            var rate = MathF.Max(1f / (NumSamples + 1), AccumulationRate);
            accumulatedColor = accumulatedColor * (1 - rate) + color * rate;

        }
        color = accumulatedColor;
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
            return mat.Color * .5f;
        }

        HandleFloorPlane(in origin, in direction, ref distance, ref mat, ref normal);

        if (nBounce >= MaxBounce || distance == float.MaxValue)
            return mat.Color;

        nBounce++;

        origin += direction * distance;

        if (!(mat.Roughness > 0))
        {
            direction -= (2 * Vector3.Dot(direction, normal)) * normal;
            origin += direction * 0.0001f;
            return mat.Color * (1 - mat.Shiny) + mat.Shiny * GetRayColor(origin, direction, nBounce);
        }

        // Surface roughness randomly modifies the normal vector.
        var numRays = nBounce == 1 ? Rays : 1;
        Vector3 avgColor = default;
        for (var i = 0; i < numRays; i++)
        {
            var modNormal = (normal + RandomVec(mat.Roughness)).Normalized();
            var modDirection = direction - (2 * Vector3.Dot(direction, modNormal)) * modNormal;
            var modOrigin = origin + modDirection * 0.0001f;
            avgColor += GetRayColor(modOrigin, modDirection, nBounce);
        }

        avgColor /= numRays;
        return mat.Color * (1 - mat.Shiny) + mat.Shiny * avgColor;
    }

    protected Vector3 RandomVec(float scale)
    {
        return new Vector3(Random.Shared.NextSingle(), Random.Shared.NextSingle(), Random.Shared.NextSingle())*scale;
    }

    protected void HandleFloorPlane(in Vector3 origin, in Vector3 direction, ref float distance, ref Material mat,
        ref Vector3 normal)
    {
        var dist = (FloorPosition.Y - origin.Y) / direction.Y;
        if (dist < 0)
            return; // Not moving towards floor plane

        if (dist > distance)
            return; // Already collided with something else closer than the floor.

        distance = dist;
        var dest = origin + direction * dist;
        var relDest = dest - FloorPosition;

        // Floor bounds
        if (Math.Abs(relDest.X) > 2 || Math.Abs(relDest.Z) > 2)
            return;

        // Checkerboard pattern
        relDest = (relDest + new Vector3(2)) * 2;
        var x = (int) relDest.X;
        var y = (int) relDest.Z;
        mat = (((x ^ y) & 1) == 1) ? _whiteTile : _blackTile;
        normal = (direction.Y < 0) ? Vector3.UnitY : -Vector3.UnitY;
    }

    protected override void OnCameraMove() => NumSamples = 0;

    protected override void OnMouseMove(float x, float y) => NumSamples = 0;

    protected override void UpdateTexture()
    {
        base.UpdateTexture();
        NumSamples++;
    }
}
