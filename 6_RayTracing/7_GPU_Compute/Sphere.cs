using System.Runtime.InteropServices;
using Hexa.NET.ImGui;
using OpenTK.Mathematics;

namespace Cube;

[StructLayout(LayoutKind.Sequential)]
public record struct Sphere
{
    public Sphere(Vector3 position, float radius, Material material)
    {
        Position_Radius = new Vector4(position, radius * radius);
        Material = material;
    }

    public Vector4 Position_Radius;
    public Material Material;

    public bool RenderImGui()
    {
        var changed = false;
        changed |= ImGui.DragFloat3("Position", ref  Position_Radius.X, 0.005f);
        changed |= ImGui.DragFloat("Radius", ref Position_Radius.W, 0.005f, 0, 2);
        changed |= Material.RenderImGui();
        return changed;
    }
}

