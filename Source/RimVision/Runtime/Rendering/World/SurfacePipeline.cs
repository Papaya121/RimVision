#if !UNITY_EDITOR
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Waylith.Rendering;

namespace RimVision
{
    internal static class SurfacePipeline
    {
        internal const string ShaderPath = "Recovery/Rim3D/PreviewSurface";
        const string CombatBillboardShaderPath = "Recovery/Rim3D/CombatBillboard";
        static readonly int _sourceBlend = UnityEngine.Shader.PropertyToID("_SrcBlend");
        static readonly int _destinationBlend = UnityEngine.Shader.PropertyToID("_DstBlend");
        static readonly int _cull = UnityEngine.Shader.PropertyToID("_Cull");
        static readonly int _depthWrite = UnityEngine.Shader.PropertyToID("_ZWrite");
        static readonly int _depthTest = UnityEngine.Shader.PropertyToID("_ZTest");
        static readonly int _depthBias = UnityEngine.Shader.PropertyToID("_TerrainDepthBias");
        static readonly int _colorMask = UnityEngine.Shader.PropertyToID("_ColorMask");
        static readonly int _stencilReference = UnityEngine.Shader.PropertyToID("_GroundStencil");
        static readonly int _stencilCompare = UnityEngine.Shader.PropertyToID("_StencilComp");
        static readonly int _stencilReadMask = UnityEngine.Shader.PropertyToID("_StencilReadMask");
        static readonly int _stencilWriteMask = UnityEngine.Shader.PropertyToID("_StencilWriteMask");

        sealed class MaterialState
        {
            internal int Version = -1;
            internal bool OcclusionCoverage;
        }

        static readonly ConditionalWeakTable<Material, MaterialState> _materials = new();
        static readonly Dictionary<PipelineState, Shader> _variants = new();
        static Shader _surface;
        static Shader _combatBillboard;
        static Shader _additiveCombatBillboard;

        internal static void Apply(Material material, bool occlusionCoverage)
        {
            var shader = material.Shader;
            if (shader.PrecompiledStages == null) return;
            if (shader.ShaderPath == CombatBillboardShaderPath)
            {
                _combatBillboard ??= shader;
                if (Read(material, _destinationBlend, ModAssets.BlendOneMinusSrcAlpha) == ModAssets.BlendOne)
                {
                    _additiveCombatBillboard ??= new Shader(_combatBillboard.Key + "/Additive", CombatBillboardShaderPath,
                        _combatBillboard.Program, materialLayout: _combatBillboard.MaterialLayout,
                        pipelineState: _combatBillboard.PipelineState with { Blend = BlendState.Additive },
                        vertexInputLayout: _combatBillboard.VertexInputLayout, precompiledStages: _combatBillboard.PrecompiledStages);
                    if (!ReferenceEquals(shader, _additiveCombatBillboard)) material.Shader = _additiveCombatBillboard;
                }
                else if (ReferenceEquals(shader, _additiveCombatBillboard)) material.Shader = _combatBillboard;
                return;
            }
            if (shader.ShaderPath != ShaderPath) return;
            var cached = _materials.GetValue(material, static _ => new MaterialState());
            if (cached.Version == material.Version && cached.OcclusionCoverage == occlusionCoverage) return;

            _surface ??= shader;
            int source = Read(material, _sourceBlend, 1);
            int destination = Read(material, _destinationBlend, 0);
            int compare = Read(material, _stencilCompare, 8);
            float bias = -Read(material, _depthBias, 0);
            var pipeline = _surface.PipelineState with
            {
                Blend = (source, destination) switch
                {
                    (ModAssets.BlendOne, 0) => BlendState.Opaque,
                    (ModAssets.BlendSrcAlpha, ModAssets.BlendOneMinusSrcAlpha) => BlendState.Alpha,
                    (ModAssets.BlendSrcAlpha, ModAssets.BlendOne) => BlendState.Additive,
                    _ => _surface.PipelineState.Blend
                },
                Cull = Read(material, _cull, 0) switch { 2 => FaceCull.Back, 1 => FaceCull.Front, _ => FaceCull.None },
                Depth = new DepthState(Read(material, _depthTest, 4) is not (0 or 8), Read(material, _depthWrite, 1) != 0),
                DepthBias = new DepthBiasState(bias, bias),
                ColorWrite = Read(material, _colorMask, 15) != 0,
                Stencil = new StencilState(true, compare == 0 ? StencilCompare.Always : (StencilCompare)(compare - 1), StencilOp.Replace,
                    StencilOp.Keep, StencilOp.Keep, (byte)Read(material, _stencilReference, 0),
                    (byte)Read(material, _stencilReadMask, 255), (byte)Read(material, _stencilWriteMask, 64))
            };
            if (occlusionCoverage && pipeline.ColorWrite)
            {
                var blend = pipeline.Blend;
                if (blend.Enabled)
                    pipeline = pipeline with { Blend = blend with { SrcAlpha = BlendFactor.Zero, DstAlpha = BlendFactor.One } };
                else if (pipeline.Depth.Write && AmbientOcclusion.MasksSurface(material))
                    pipeline = pipeline with
                    {
                        Blend = blend with { Enabled = true, SrcAlpha = BlendFactor.Zero, DstAlpha = BlendFactor.Zero }
                    };
            }
            if (!_variants.TryGetValue(pipeline, out var variant))
            {
                variant = new Shader(_surface.Key + "/" + _variants.Count, ShaderPath, _surface.Program,
                    materialLayout: _surface.MaterialLayout, pipelineState: pipeline,
                    vertexInputLayout: _surface.VertexInputLayout, precompiledStages: _surface.PrecompiledStages);
                _variants.Add(pipeline, variant);
            }
            material.Shader = variant;
            cached.Version = material.Version;
            cached.OcclusionCoverage = occlusionCoverage;
        }

        static int Read(Material material, int id, int fallback) =>
            material.TryGetInt(id, out int integer) ? integer :
            material.TryGetFloat(id, out float value) ? (int)value : fallback;
    }
}
#endif
