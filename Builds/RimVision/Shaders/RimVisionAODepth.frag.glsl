#version 450

layout(location = 0) in vec2 uv;
layout(location = 1) in vec3 relativePosition;
layout(location = 0) out vec4 outColor;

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
layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _Rim3DRoofMask;

void main()
{
    vec3 surface = cross(dFdx(relativePosition), dFdy(relativePosition));
    if (material._RimVisionDepthAlphaClip > 0.0 && texture(_MainTex, uv).a < material._RimVisionDepthAlphaClip)
        discard;
    float normalScale = dot(abs(surface), vec3(1.0));
    if (normalScale <= 0.0)
        discard;
    vec3 normal = surface / normalScale;
    vec2 oct = normal.xy;
    if (normal.z < 0.0)
        oct = (1.0 - abs(oct.yx)) * mix(vec2(-1.0), vec2(1.0), greaterThanEqual(oct, vec2(0.0)));
    vec2 encoded = floor((oct * 0.5 + 0.5) * 255.0 + 0.5);
    outColor = vec4(relativePosition, (1.0 + encoded.x + 256.0 * encoded.y) / 65536.0);
}
