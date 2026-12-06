#version 450

#include "RimVisionAO.glsl"

layout(location = 0) in vec2 uv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    float _RimVisionAOIntensity;
} material;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _RimVisionAODepth;
layout(set = 2, binding = 3) uniform sampler2D _RimVisionAOTexture;

float filteredOcclusion()
{
    ivec2 size = textureSize(_RimVisionAODepth, 0);
    ivec2 aoSize = textureSize(_RimVisionAOTexture, 0);
    vec4 center = texelFetch(_RimVisionAODepth, ivec2(uv * vec2(size)), 0);
    if (center.a <= 0.0)
        return 0.0;

    vec3 normal = decodeNormal(center.a);
    vec2 samplePosition = uv * vec2(aoSize) - 0.5;
    ivec2 nearest = ivec2(floor(samplePosition + 0.5));
    float sum = 0.0;
    float weightSum = 0.0;
    for (int y = -1; y <= 1; ++y)
    for (int x = -1; x <= 1; ++x)
    {
        ivec2 aoPixel = nearest + ivec2(x, y);
        if (any(lessThan(aoPixel, ivec2(0))) || any(greaterThanEqual(aoPixel, aoSize)))
            continue;
        vec4 surface = texelFetch(_RimVisionAODepth, surfacePixel(aoPixel, aoSize, size), 0);
        if (surface.a <= 0.0)
            continue;
        vec3 delta = surface.xyz - center.xyz;
        float planeDistance = abs(dot(normal, delta));
        if (planeDistance >= 0.09)
            continue;
        float alignment = abs(dot(normal, decodeNormal(surface.a)));
        vec2 offset = vec2(aoPixel) - samplePosition;
        float weight = exp2(-dot(offset, offset) * 1.5) * (1.0 - smoothstep(0.015, 0.09, planeDistance)) *
            smoothstep(0.75, 0.95, alignment);
        sum += texelFetch(_RimVisionAOTexture, aoPixel, 0).r * weight;
        weightSum += weight;
    }
    return sum / max(weightSum, 0.05);
}

void main()
{
    outColor = texture(_MainTex, uv);
    if (outColor.a > 0.5)
        outColor.rgb *= 1.0 - clamp(filteredOcclusion() * material._RimVisionAOIntensity, 0.0, 0.8);
    outColor.a = 1.0;
}
