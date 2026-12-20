#version 420 core

struct Material {
    sampler2D diffuse;
    sampler2D specular;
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
in vec3 FragPos;
in vec3 Normal;

uniform Material material;
uniform Light light;
uniform vec3 viewPos;

void main()
{
    vec3 objectColor = vec3(texture(material.diffuse, TexCoords));
    vec3 specColor = vec3(texture(material.specular, TexCoords));

    vec3 norm = normalize(Normal);
    vec3 lightDir = normalize(light.position - FragPos);
    vec3 viewDir    = normalize(viewPos - FragPos);
    vec3 halfwayDir = normalize(lightDir + viewDir);
    vec3 reflectDir = reflect(-lightDir, norm);

    //  Blinn-Phong shading
    float spec = pow(max(dot(norm, halfwayDir), 0.0), material.shininess);
    // Phong Shading
    // float spec = pow(max(dot(viewDir, reflectDir), 0.0), material.shininess);

    vec3 ambient = light.ambient * objectColor;
    vec3 diffuse = max(dot(norm, lightDir), 0.0) * light.diffuse * objectColor;
    vec3 specular = spec * light.specular * specColor;

    vec3 result = ambient + diffuse + specular;
    FragColor = vec4(result, 1.0);
}
