vec3 decodeNormal(float encoded)
{
    float packed = encoded * 65536.0 - 1.0;
    vec2 oct = vec2(mod(packed, 256.0), floor(packed / 256.0)) * (2.0 / 255.0) - 1.0;
    vec3 normal = vec3(oct, 1.0 - abs(oct.x) - abs(oct.y));
    normal.xy -= clamp(-normal.z, 0.0, 1.0) * mix(vec2(-1.0), vec2(1.0), greaterThanEqual(oct, vec2(0.0)));
    return normalize(normal);
}

ivec2 surfacePixel(ivec2 aoPixel, ivec2 aoSize, ivec2 surfaceSize)
{
    return ((2 * aoPixel + 1) * surfaceSize) / (2 * aoSize);
}
