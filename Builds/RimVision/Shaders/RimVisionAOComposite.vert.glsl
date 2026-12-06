#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 1) in vec2 texcoord; // @vertex TexCoord0 required
layout(location = 0) out vec2 uv;

void main()
{
    gl_Position = vec4(position.xz * 2.0, 0.0, 1.0);
    uv = texcoord;
}
