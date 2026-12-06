#version 450

#include "RimVisionAO.glsl"

layout(location = 0) in vec2 uv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _RimVisionAOProjection;
    vec4 _RimVisionAOViewDirection;
} material;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

float ambientOcclusion()
{
    ivec2 size = textureSize(_MainTex, 0);
    ivec2 aoSize = max(size / 2, ivec2(1));
    ivec2 aoPixel = ivec2(uv * vec2(aoSize));
    ivec2 pixel = surfacePixel(aoPixel, aoSize, size);
    vec4 center = texelFetch(_MainTex, pixel, 0);
    if (center.a <= 0.0)
        return 0.0;

    vec4 viewDirection = material._RimVisionAOViewDirection;
    float depth = dot(center.xyz, viewDirection.xyz);
    float fade = 1.0 - smoothstep(25.0, 45.0, depth);
    if (fade <= 0.0)
        return 0.0;

    vec3 normal = decodeNormal(center.a);
    bool orthographic = viewDirection.w > 0.5;
    if (dot(normal, orthographic ? viewDirection.xyz : center.xyz) > 0.0)
        normal = -normal;

    const float radius = 0.75;
    float projectionDepth = orthographic ? 1.0 : max(depth, 0.15);
    vec2 sampleRadius = min(vec2(0.10), material._RimVisionAOProjection.xy * (radius * 0.5 / projectionDepth));
    sampleRadius *= vec2(size);
    float noise = fract(52.9829189 * fract(dot(vec2(aoPixel), vec2(0.06711056, 0.00583715))));
    float angle = noise * 6.28318531;
    vec2 direction = vec2(cos(angle), sin(angle));
    const mat2 rotation = mat2(-0.7373689, 0.6754903, -0.6754903, -0.7373689);
    const int samples = 24;
    float radialJitter = fract(noise * 7.13 + 0.37);
    float occlusion = 0.0;
    for (int i = 0; i < samples; ++i)
    {
        float distanceFraction = sqrt((float(i) + radialJitter) / float(samples));
        ivec2 samplePixel = pixel + ivec2(round(direction * sampleRadius * distanceFraction));
        direction = rotation * direction;
        if (any(lessThan(samplePixel, ivec2(0))) || any(greaterThanEqual(samplePixel, size)))
            continue;
        vec4 surface = texelFetch(_MainTex, samplePixel, 0);
        if (surface.a <= 0.0)
            continue;
        vec3 delta = surface.xyz - center.xyz;
        float distanceSquared = dot(delta, delta);
        float elevation = clamp((dot(normal, delta) - 0.025) * inversesqrt(max(distanceSquared, 1e-6)), 0.0, 1.0);
        occlusion += elevation * max(0.0, 1.0 - distanceSquared / (radius * radius));
    }
    return occlusion * (2.4 / float(samples)) * fade;
}

void main()
{
    outColor = vec4(ambientOcclusion(), 0.0, 0.0, 1.0);
}
