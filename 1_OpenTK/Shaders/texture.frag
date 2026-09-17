#version 420 core

out vec4 FragColor;

in vec2 texCoord;

uniform sampler2D texture;

void main()
{
    FragColor = texture(texture, texCoord);
    // vec2 UV = gl_FragCoord.xy/vec2(800, 600);
    // FragColor.x = UV.x;
}
