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
    float edge = abs(ribbonY * 2.0 - 1.0);
    float core = exp(-edge * edge * 220.0);
    float halo = pow(clamp(1.0 - edge, 0.0, 1.0), 3.0);
    vec4 fog = material._Rim3DWeatherFog;
    float distanceInFog = max(0.0, length(relativePosition) - fog.z) * material._Rim3DEffectCamera.w;
    float visibility = exp(-distanceInFog * fog.x * 0.07);
    vec3 light = vec3(0.24, 0.45, 1.0) * halo * 0.65 + vec3(0.86, 0.94, 1.0) * core * 3.0;
    outColor = vec4(light * vertexColor.rgb, vertexColor.a * visibility);
}
