#version 450

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 relativePosition;
layout(location = 0) out vec4 outColor;

#include "RimVisionSimpleWater.glsl"

layout(set = 2, binding = 1) uniform sampler2D _Rim3DShorelineMask;
layout(set = 2, binding = 2) uniform sampler2D _Rim3DRoofMask;
layout(set = 2, binding = 3) uniform sampler2D _Rim3DGameLightMap;

float roofCoverage(vec2 uv)
{
    if (any(lessThan(uv, vec2(0.0))) || any(greaterThanEqual(uv, vec2(1.0))))
        return 0.0;
    return texture(_Rim3DRoofMask, uv).r;
}

void main()
{
    vec2 mapSize = max(material._Rim3DRoofMapSize.xy, vec2(1.0));
    vec2 mapUV = worldPosition.xz / mapSize;
    float shore = smoothstep(0.5, 0.95, texture(_Rim3DShorelineMask, mapUV).r);
    vec3 sun = normalize(material._Rim3DSunDirection.xyz);
    float roofDistance = material._Rim3DRoofHeight - worldPosition.y;
    float belowRoof = step(0.0, roofDistance);
    float overhead = belowRoof * roofCoverage(mapUV);
    vec2 roofRay = sun.xz * max(0.0, roofDistance) / max(0.05, sun.y);
    float sunVisible = (1.0 - overhead) * (1.0 - belowRoof * roofCoverage(mapUV + roofRay / mapSize));
    vec3 lamps = min(texture(_Rim3DGameLightMap, mapUV).rgb * 3.6, vec3(1.35));
    vec3 ambient = mix(material._Rim3DAmbientColor.rgb, material._Rim3DIndoorAmbientColor.rgb, overhead);
    vec3 light = ambient * mix(1.0, 0.32, overhead)
        + material._Rim3DSunColor.rgb * (0.3 + 0.7 * max(0.0, sun.y)) * sunVisible + lamps;
    vec3 baseColor = mix(material._ShallowColor.rgb, material._DeepColor.rgb, material._Depth * shore) * material._Color.rgb;
    float distanceToEye = length(relativePosition);
    vec3 eyeDirection = -relativePosition / max(distanceToEye, 0.001);
    float fresnel = pow(1.0 - clamp(eyeDirection.y, 0.0, 1.0), 5.0);
    vec3 sky = mix(material._Rim3DFogColor.rgb * 0.8,
        material._Rim3DFogColor.rgb * 0.45 + material._Rim3DAmbientColor.rgb * 0.38, clamp(eyeDirection.y, 0.0, 1.0));
    vec3 rgb = mix(baseColor * light, sky, (0.06 + fresnel * 0.68) * (1.0 - overhead));
    vec3 halfway = normalize(sun + eyeDirection + vec3(0.0, 0.0001, 0.0));
    float gloss = mix(96.0, 24.0, clamp(distanceToEye * 0.025, 0.0, 1.0));
    float specular = pow(clamp(halfway.y, 0.0, 1.0), gloss);
    rgb += material._Rim3DSunColor.rgb * specular * 0.55 * sunVisible * clamp(sun.y * 8.0, 0.0, 1.0);
    vec4 weather = material._Rim3DWeatherFog;
    float outdoorFog = weather.w * (1.0 - overhead);
    float fogDistance = max(0.0, distanceToEye - mix(8.0, weather.z, outdoorFog)) * material._Rim3DEffectCamera.w;
    float visibility = exp(-fogDistance * (mix(0.012, weather.x, outdoorFog) + fogDistance * mix(0.00012, weather.y, outdoorFog)));
    vec3 fogColor = mix(material._Rim3DIndoorFogColor.rgb, material._Rim3DFogColor.rgb, outdoorFog);
    outColor = vec4(mix(fogColor, rgb, visibility), shore);
}
