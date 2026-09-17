#version 420 core
out vec4 FragColor;

in vec2 TexCoord;

uniform sampler2D texture;

void main()
{
    FragColor.xyz = texture(texture, TexCoord).xyz;
}
