#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 relativePosition;

layout(push_constant) uniform Push { mat4 modelMatrix; } objectData;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } view;

#include "RimVisionSimpleWater.glsl"

void main()
{
    vec3 origin = objectData.modelMatrix[3].xyz;
    vec3 offset = mat3(objectData.modelMatrix) * position;
    vec3 corrected = offset - material._Rim3DCameraPositionCorrection.xyz;
    gl_Position = view.ViewProj * vec4(origin, 1.0) + view.ViewProj * vec4(corrected, 0.0);
    worldPosition = origin + offset;
    relativePosition = (origin - material._Rim3DEffectCamera.xyz) + corrected;
}
