using OpenTK.Mathematics;

namespace Cube;

public readonly record struct Material(Vector3 Color, float Roughness, float Shiny);