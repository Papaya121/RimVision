#version 450

layout(location = 0) in vec4 vertexColor;
layout(location = 1) in float ribbonY;
layout(location = 2) in vec3 relativePosition;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _Rim3DWeatherFog;
    vec4 _Rim3DEffectCamera;
    vec4 _Rim3DCameraPositionCorrection;
} material;

void main()
{
    vec4 fog = material._Rim3DWeatherFog;
    float distanceInFog = max(0.0, length(relativePosition) - mix(8.0, fog.z, fog.w)) * material._Rim3DEffectCamera.w;
    float visibility = exp(-distanceInFog * (mix(0.012, fog.x, fog.w) + distanceInFog * mix(0.00012, fog.y, fog.w)));
    float edge = clamp(1.0 - abs(ribbonY * 2.0 - 1.0), 0.0, 1.0);
    outColor = vertexColor * material._Color;
    outColor.a *= edge * edge * visibility;
}
