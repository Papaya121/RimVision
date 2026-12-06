#version 450

layout(location = 0) in vec3 position; // @vertex Position required
layout(location = 1) in vec2 texcoord; // @vertex TexCoord0 optional
layout(location = 2) in vec4 plant; // @vertex TexCoord3 optional @default = vec4(0.0, 0.0, 0.0, 0.0)
layout(location = 0) out vec2 uv;
layout(location = 1) out vec3 relativePosition;

layout(push_constant) uniform Push { mat4 modelMatrix; } objectData;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } view;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RimVisionDepthUV;
    vec4 _Rim3DCameraPositionCorrection;
    vec4 _WorldSpaceCameraPos;
    vec4 _Rim3DPlantWind;
    vec4 _Rim3DRoofMapSize;
    vec4 _Time;
    float _RimVisionDepthAlphaClip;
} material;
layout(set = 2, binding = 2) uniform sampler2D _Rim3DRoofMask;

vec3 windOffset(vec3 vertex)
{
    vec4 wind = material._Rim3DPlantWind;
    float height = max(0.0, vertex.y - plant.y);
    if (plant.w >= 0.0 || wind.z <= 0.0 || height <= 0.0)
        return vec3(0.0);
    vec3 root = (objectData.modelMatrix * vec4(plant.xyz, 1.0)).xyz;
    vec2 roofUv = root.xz / max(material._Rim3DRoofMapSize.xy, vec2(1.0));
    float shelter = 0.0;
    if (all(greaterThanEqual(roofUv, vec2(0.0))) && all(lessThan(roofUv, vec2(1.0))))
        shelter = textureLod(_Rim3DRoofMask, roofUv, 0.0).r;
    float seconds = material._Time.y;
    float travel = dot(root.xz, wind.xy);
    float phase = dot(root.xz, vec2(1.73, 2.39));
    float storm = clamp(wind.w, 0.0, 1.0);
    float gust = 0.65 + 0.35 * sin(travel * 0.19 - seconds * 0.85);
    float sway = 0.6 + (0.25 + 0.07 * storm) * sin(seconds * 1.7 - travel * 0.43 + sin(phase))
        + (0.13 + 0.05 * storm) * sin(seconds * 3.1 + phase);
    float flutter = sin(seconds * 5.3 + phase * 2.7) * (0.12 + 0.14 * storm);
    float bend = -plant.w * height * (0.35 + 0.65 * height / (1.0 + height)) * wind.z * gust * (1.0 - shelter);
    vec2 offset = (wind.xy * sway + vec2(-wind.y, wind.x) * flutter) * bend;
    return vec3(offset.x, 0.0, offset.y);
}

void main()
{
    vec3 offset = mat3(objectData.modelMatrix) * position + windOffset(position) - material._Rim3DCameraPositionCorrection.xyz;
    gl_Position = view.ViewProj * objectData.modelMatrix[3] + view.ViewProj * vec4(offset, 0.0);
    relativePosition = (objectData.modelMatrix[3].xyz - material._WorldSpaceCameraPos.xyz) + offset;
    uv = texcoord * material._RimVisionDepthUV.xy + material._RimVisionDepthUV.zw;
}
