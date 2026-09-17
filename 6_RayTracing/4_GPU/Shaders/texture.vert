#version 420 core
layout (location = 0) in vec3 aPos;
layout (location = 1) in vec2 aTexCoord;

out vec3 WorldPos;

uniform mat4 ProjViewInv;

void main()
{
    gl_Position = vec4(aPos, 1.0);
    vec4 world = ProjViewInv * vec4(aPos.xy, -1.0, 1.0);
    WorldPos = world.xyz / world.w;
}
