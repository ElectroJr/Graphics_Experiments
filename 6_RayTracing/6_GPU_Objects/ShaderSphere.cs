using System.Runtime.InteropServices;
using Hexa.NET.ImGui;
using OpenTK.Mathematics;

namespace GpuRays;

[StructLayout(LayoutKind.Sequential)]
public record struct ShaderSphere
{
    public ShaderSphere(Vector3 position, float radius, ShaderMaterial mat)
    {
        Position_Radius = new Vector4(position, radius * radius);
        Mat = mat;
    }

    public Vector4 Position_Radius;
    public ShaderMaterial Mat;

    public bool RenderImGui()
    {
        var changed = false;
        changed |= ImGui.DragFloat3("Position", ref  Position_Radius.X, 0.005f);
        changed |= ImGui.DragFloat("Radius", ref Position_Radius.W, 0.005f, 0, 2);
        changed |= Mat.RenderImGui();
        return changed;
    }
}

