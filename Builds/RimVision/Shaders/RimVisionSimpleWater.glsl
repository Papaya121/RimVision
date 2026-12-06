layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _ShallowColor; // @color @default = vec4(0.17, 0.39, 0.38, 1.0)
    vec4 _DeepColor; // @color @default = vec4(0.055, 0.19, 0.25, 1.0)
    vec4 _Rim3DEffectCamera;
    vec4 _Rim3DCameraPositionCorrection;
    vec4 _Rim3DRoofMapSize;
    vec4 _Rim3DSunDirection;
    vec4 _Rim3DSunColor;
    vec4 _Rim3DAmbientColor;
    vec4 _Rim3DIndoorAmbientColor;
    vec4 _Rim3DFogColor;
    vec4 _Rim3DIndoorFogColor;
    vec4 _Rim3DWeatherFog;
    float _Rim3DRoofHeight;
    float _Depth;
} material;
