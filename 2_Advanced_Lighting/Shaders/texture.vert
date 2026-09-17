#version 420 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoords;
layout (location = 2) in vec3 aNormal;
layout (location = 3) in vec3 aTangent;

out vec2 TexCoords;
out vec3 TangentLightPos;
out vec3 TangentViewPos;
out vec3 TangentFragPos;

struct Light {
    vec3 position;
    vec3 ambient;
    vec3 diffuse;
    vec3 specular;
};

uniform Light light;
uniform vec3 viewPos;
uniform mat4 model;
uniform mat4 view;
uniform mat4 proj;

void main()
{
    vec3 T = normalize(vec3(model * vec4(aTangent, 0.0)));
    vec3 N = normalize(vec3(model * vec4(aNormal, 0.0)));
    T = normalize(T - dot(T, N) * N);
    vec3 B = cross(N, T);
    mat3 TBN = transpose(mat3(T, B, N));

    vec4 pos =  model * vec4(aPosition, 1.0);

    TangentLightPos = TBN * light.position;
    TangentViewPos  = TBN * viewPos;
    TangentFragPos  = TBN * vec3(pos);

    gl_Position =  proj * view * pos;
    TexCoords = aTexCoords;
}
