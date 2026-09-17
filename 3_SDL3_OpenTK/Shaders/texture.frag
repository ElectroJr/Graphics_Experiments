#version 420 core

struct Material {
    sampler2D diffuse;
    float shininess;
};

struct Light {
    vec3 position;
    vec3 ambient;
    vec3 diffuse;
    vec3 specular;
};

out vec4 FragColor;

in vec2 TexCoords;
in vec3 TangentLightPos;
in vec3 TangentViewPos;
in vec3 TangentFragPos;


uniform sampler2D texture;
uniform sampler2D normalMap;

uniform Material material;
uniform Light light;
uniform vec3 viewPos;
uniform mat4 model;

void main()
{
    vec3 objectColor = vec3(texture(material.diffuse, TexCoords));
    vec3 specColor = objectColor;

    vec3 norm = texture(normalMap, TexCoords).rgb;
    norm = normalize(norm * 2.0 - 1.0);

    // We flip images when loading (StbImage.stbi_set_flip_vertically_on_load(1))
    // Hence need to flip normal direction along y axis
    norm.g *= -1;

    vec3 lightDir = normalize(TangentLightPos - TangentFragPos);
    vec3 viewDir    = normalize(TangentViewPos - TangentFragPos);
    vec3 halfwayDir = normalize(lightDir + viewDir);
    vec3 reflectDir = reflect(-lightDir, norm);

    float spec = pow(max(dot(norm, halfwayDir), 0.0), material.shininess);

    vec3 ambient = light.ambient * objectColor;
    vec3 diffuse = max(dot(norm, lightDir), 0.0) * light.diffuse * objectColor;
    vec3 specular = spec * light.specular;

    vec3 result = ambient + diffuse + specular * 0.2;
    FragColor = vec4(result, 1.0);
}
