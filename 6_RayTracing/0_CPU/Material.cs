using OpenTK.Mathematics;

namespace CpuRoughness;

public readonly record struct Material
{
    public Material(Vector3 diffuseColor,
        float roughness,
        float shiny,
        Vector3 light = default,
        Vector3? specularColor = null)
    {
        DiffuseColor = diffuseColor;
        Roughness = roughness;
        Shiny = shiny;
        Light = light;
        SpecularColor = specularColor ?? Vector3.One;
    }

    public readonly Vector3 DiffuseColor;
    public readonly float Roughness;
    public readonly float Shiny;
    public readonly Vector3 Light;
    public readonly Vector3 SpecularColor;
    public Vector3 Color => DiffuseColor;
}
