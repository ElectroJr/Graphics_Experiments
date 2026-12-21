using System.Diagnostics.CodeAnalysis;
using CpuSpheres;
using OpenTK.Mathematics;

namespace CpuBounce;

public class GameCpuBounce(int width, int height, string title) : GameCpu(width, height, title)
{
    protected int MaxBounce = 4;

    public new static void Main()
    {
        var game = new GameCpuBounce(800, 800, "CPU Bounce");
        game.Run();
    }

    protected override void UpdatePixel(int x, int y, out Vector3 color, in Matrix4 mat)
    {
        var origin = GetWorldOrigin(x, y, in mat);
        var direction = (origin - (Vector3)Camera.Position).Normalized();
        color = GetRayColor(origin, direction, 0);
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    protected virtual Vector3 GetRayColor(Vector3 origin, Vector3 direction, int nBounce)
    {
        Vector3 color = default;
        var distance = float.MaxValue;
        Vector3 normal = default;
        var shiny = 0f;
        foreach (var sphere in Spheres)
        {
            var dist = sphere.GetIntersectionDistance(origin, direction);
            if (dist == -1)
                continue;

            if (dist >= distance)
                continue;

            distance = dist;
            color = sphere.Color;
            var hit = origin + direction * dist;
            normal = (hit - sphere.Position).Normalized();
            shiny = 0.25f;

            if (distance != float.MinValue)
                continue;

            // TODO better handling of ray starting inside sphere.
            // for now, just make it slightly darker.
            color = sphere.Color * 0.5f;
            return color;
        }

        HandleFloorPlane(in origin, in direction, ref distance, ref color, ref normal, ref shiny);

        if (nBounce >= MaxBounce || distance == float.MaxValue)
            return color;

        nBounce++;

        origin += direction * distance;

        direction -= (2 * Vector3.Dot(direction, normal)) * normal;
        origin += direction * 0.0001f;
        color = color * (1 - shiny) + shiny * GetRayColor(origin, direction, nBounce);

        return color;
    }

    private void HandleFloorPlane(in Vector3 origin, in Vector3 direction, ref float distance, ref Vector3 color,
        ref Vector3 normal, ref float shiny)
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
        if (((x ^ y) & 1) == 1)
            color = Vector3.One;
        else
            color = Vector3.One * 0.5f;

        shiny = .5f;
        normal = (direction.Y < 0) ? Vector3.UnitY : - Vector3.UnitY;

    }
}

