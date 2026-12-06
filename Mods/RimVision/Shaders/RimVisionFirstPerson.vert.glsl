#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 1) in vec3 normal; // @vertex Normal optional @default = vec4(0.0, 0.0, 1.0, 0.0)
layout(location = 2) in vec2 texcoord; // @vertex TexCoord0 required

layout(push_constant) uniform Push { mat4 modelMatrix; } objectData;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    mat4 _Rim3DFirstPersonProjection;
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _ColorTwo; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    float _UseMask;
    float _HandShading;
    float _Flash;
    float _Cull;
    float _Rim3DFirstPersonLight; // @default = 1.0
} material;

layout(location = 0) out vec2 uv;
layout(location = 1) out vec3 itemNormal;

void main()
{
    vec4 viewPosition = objectData.modelMatrix * vec4(position, 1.0);
    viewPosition.z = -viewPosition.z;
    gl_Position = material._Rim3DFirstPersonProjection * viewPosition;
    uv = texcoord * material._MainTex_ST.zw + material._MainTex_ST.xy;
    itemNormal = material._HandShading > 0.5
        ? transpose(inverse(mat3(objectData.modelMatrix))) * normal
        : normal;
}
