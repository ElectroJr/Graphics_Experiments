using System.Runtime.InteropServices;
using Hexa.NET.ImGui;
using OpenTK.Mathematics;

namespace GpuRays;

[StructLayout(LayoutKind.Sequential)]
public record struct ShaderMaterial
{
    public ShaderMaterial(
        float smooth,
        float shiny,
        Vector3 diffuseColor,
        Vector3? specularColor = null,
        Vector3 light = default)
    {
        DiffuseColor_Smoothness = new(diffuseColor, smooth);
        SpecularColor_Probability = new(specularColor ?? Vector3.One, shiny);
        Light = new(light, 1);
    }

    public Vector4 DiffuseColor_Smoothness;
    public Vector4 SpecularColor_Probability;
    public Vector4 Light;

    public bool RenderImGui()
    {
        var changed = false;
        changed |= ImGui.SliderFloat("Smoothness", ref DiffuseColor_Smoothness.W, 0, 1);
        changed |= ImGui.SliderFloat("Reflectivity", ref SpecularColor_Probability.W, 0, 1);
        changed |= ImGui.ColorEdit3("Diffuse", ref DiffuseColor_Smoothness.X);
        changed |= ImGui.ColorEdit3("Specular", ref SpecularColor_Probability.X);
        changed |= ImGui.ColorEdit3("Light", ref Light.X);
        return changed;
    }
}
