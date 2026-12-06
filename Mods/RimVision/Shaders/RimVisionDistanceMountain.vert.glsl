#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 1) in vec3 normal; // @vertex Normal required
layout(location = 0) out vec3 relativePosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec2 mountainDepthHeight;

layout(push_constant) uniform Push { mat4 modelMatrix; } objectData;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } view;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RimVisionHorizonParams;
    vec4 _Rim3DEffectCamera;
    vec4 _Rim3DCameraPositionCorrection;
    vec4 _Rim3DFogColor;
    vec4 _Rim3DAmbientColor;
    vec4 _Rim3DWeatherFog;
    float _Rim3DMapGroundY;
} material;

void main()
{
    vec3 origin = objectData.modelMatrix[3].xyz;
    vec3 offset = mat3(objectData.modelMatrix) * position;
    vec3 corrected = offset - material._Rim3DCameraPositionCorrection.xyz;
    gl_Position = view.ViewProj * vec4(origin, 1.0) + view.ViewProj * vec4(corrected, 0.0);
    mountainDepthHeight = vec2(gl_Position.w, origin.y + offset.y - material._Rim3DMapGroundY);
    gl_Position.z = 0.00015;
    relativePosition = origin - material._Rim3DEffectCamera.xyz + corrected;
    worldNormal = mat3(objectData.modelMatrix) * normal;
}
