#version 450

layout(location = 0) in vec3 relativePosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec2 mountainDepthHeight;
layout(location = 0) out vec4 outColor;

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
    float beyond = mountainDepthHeight.x - material._RimVisionHorizonParams.x;
    if (beyond < 0.0)
        discard;

    float distanceToEye = length(relativePosition);
    vec4 weather = material._Rim3DWeatherFog;
    float distanceInFog = max(0.0, distanceToEye - weather.z);
    float weatherVisibility = exp(-distanceInFog * (weather.x + distanceInFog * weather.y));
    float lowFogVisibility = smoothstep(2.0, 12.0, mountainDepthHeight.y);
    lowFogVisibility *= mix(0.25, 1.0, smoothstep(0.0, 10.0, beyond));
    float visibility = mix(weatherVisibility, lowFogVisibility, material._RimVisionHorizonParams.y);
    visibility *= exp(-distanceToEye * 0.0015);

    float light = 0.5 + 0.5 * max(0.0, normalize(worldNormal).y);
    vec3 horizon = material._Rim3DFogColor.rgb;
    vec3 rock = mix(material._Rim3DAmbientColor.rgb, horizon, 0.35) * light * 0.65;
    outColor = vec4(mix(horizon, rock, visibility), 1.0);
}
