#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 1) in vec4 color; // @vertex Color optional @default = vec4(1.0, 1.0, 1.0, 1.0)
layout(location = 2) in vec4 uv; // @vertex TexCoord0 required

layout(push_constant) uniform Push { mat4 modelMatrix; } objectData;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } view;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _Rim3DWeatherFog;
    vec4 _Rim3DEffectCamera;
    vec4 _Rim3DCameraPositionCorrection;
} material;

layout(location = 0) out vec4 vertexColor;
layout(location = 1) out float ribbonY;
layout(location = 2) out vec3 relativePosition;

void main()
{
    vec3 offset = mat3(objectData.modelMatrix) * position;
    vec3 origin = objectData.modelMatrix[3].xyz;
    relativePosition = (origin - material._Rim3DEffectCamera.xyz)
        - material._Rim3DCameraPositionCorrection.xyz + offset;
    gl_Position = view.ViewProj * vec4(origin, 1.0)
        + view.ViewProj * vec4(offset - material._Rim3DCameraPositionCorrection.xyz, 0.0);
    vertexColor = color;
    ribbonY = uv.y;
}
