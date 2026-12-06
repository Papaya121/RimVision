#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    float _Antialias;
    float _Transparent;
} material;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

float luminance(vec4 color)
{
    return dot(color.rgb, vec3(0.2126, 0.7152, 0.0722)) + material._Transparent * color.a;
}

void main()
{
    vec2 uv = vUv;
    vec4 center = texture(_MainTex, uv);
    outColor = vec4(center.rgb, mix(1.0, center.a, material._Transparent));
    if (material._Antialias < 0.5)
        return;

    vec2 pixel = 1.0 / vec2(textureSize(_MainTex, 0));
    if (any(lessThan(uv, 1.5 * pixel)) || any(greaterThan(uv, vec2(1.0) - 1.5 * pixel)))
        return;
    float middle = luminance(center);
    float north = luminance(texture(_MainTex, uv - vec2(0.0, pixel.y)));
    float south = luminance(texture(_MainTex, uv + vec2(0.0, pixel.y)));
    float west = luminance(texture(_MainTex, uv - vec2(pixel.x, 0.0)));
    float east = luminance(texture(_MainTex, uv + vec2(pixel.x, 0.0)));
    float low = min(middle, min(min(north, south), min(west, east)));
    float high = max(middle, max(max(north, south), max(west, east)));
    if (high - low < max(0.045, high * 0.15))
        return;

    float horizontal = abs(north + south - 2.0 * middle);
    float vertical = abs(west + east - 2.0 * middle);
    vec2 along = horizontal >= vertical ? vec2(pixel.x, 0.0) : vec2(0.0, pixel.y);
    vec2 across = horizontal >= vertical ? vec2(0.0, pixel.y) : vec2(pixel.x, 0.0);
    float negative = horizontal >= vertical ? north : west;
    float positive = horizontal >= vertical ? south : east;
    float side = abs(negative - middle) >= abs(positive - middle) ? -1.0 : 1.0;
    vec2 edge = uv + across * (side * 0.25);
    vec4 filtered = (texture(_MainTex, edge - along * 0.5) +
                     texture(_MainTex, edge + along * 0.5)) * 0.5;
    outColor = mix(center, filtered, 0.65);
    outColor.a = mix(1.0, outColor.a, material._Transparent);
}
