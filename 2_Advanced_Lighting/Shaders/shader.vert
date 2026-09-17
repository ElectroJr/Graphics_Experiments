#version 420 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoords;

out vec3 FragPos;
out vec3 Normal;
out vec2 TexCoords;

uniform mat4 model;
uniform mat4 view;
uniform mat4 proj;

void main()
{
    vec4 pos =  model * vec4(aPosition, 1.0);
    gl_Position =  proj * view * pos;
    FragPos = pos.xyz;
    Normal = transpose(mat3(inverse(model))) * aNormal;
    TexCoords = aTexCoords;
}
