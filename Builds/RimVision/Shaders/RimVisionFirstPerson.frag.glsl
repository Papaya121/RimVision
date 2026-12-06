#version 450

layout(location = 0) in vec2 uv;
layout(location = 1) in vec3 itemNormal;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    mat4 _Rim3DFirstPersonProjection;
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _ColorTwo; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    float _UseMask;
    float _HandShading;
    float _Flash;
    float _Cull;
    float _Rim3DFirstPersonLight; // @default = 1.0
} material;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _MaskTex;

void main()
{
    if ((material._Cull == 1.0 && gl_FrontFacing) || (material._Cull == 2.0 && !gl_FrontFacing))
        discard;

    vec2 start = material._MainTex_ST.xy;
    vec2 end = start + material._MainTex_ST.zw;
    vec2 inset = min(0.5 / vec2(textureSize(_MainTex, 0)), abs(end - start) * 0.5);
    vec2 sampleUV = clamp(uv, min(start, end) + inset, max(start, end) - inset);
    vec4 sprite = texture(_MainTex, sampleUV);
    if (material._Flash > 0.5)
    {
        if (sprite.a < 0.001) discard;
        float alpha = min(sprite.a * 8.0, 1.0) * material._Color.a;
        outColor = vec4(sprite.rgb * material._Color.rgb * alpha, alpha);
        return;
    }

    if (sprite.a < 0.1) discard;
    vec3 tint = material._Color.rgb;
    if (material._UseMask > 0.5)
    {
        vec2 mask = texture(_MaskTex, sampleUV).rg;
        tint = mix(mix(vec3(1.0), tint, mask.r), material._ColorTwo.rgb, mask.g);
    }
    if (material._HandShading > 0.5)
        tint *= 0.55 + 0.45 * max(0.0, dot(normalize(itemNormal), normalize(vec3(-0.4, 0.7, -0.6))));
    outColor = vec4(sprite.rgb * tint * material._Rim3DFirstPersonLight, 1.0);
}
