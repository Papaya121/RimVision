#if !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityStubs.Rendering;
using Verse;
using Waylith.Rendering;
using Material = UnityEngine.Material;
using Shader = UnityEngine.Shader;
using RenderTexture = UnityEngine.RenderTexture;

namespace RimVision
{
    internal sealed class AmbientOcclusion
    {
        static readonly int _depthTextureId = Shader.PropertyToID("_RimVisionAODepth");
        static readonly int _occlusionTextureId = Shader.PropertyToID("_RimVisionAOTexture");
        static readonly int _projectionId = Shader.PropertyToID("_RimVisionAOProjection");
        static readonly int _viewDirectionId = Shader.PropertyToID("_RimVisionAOViewDirection");
        static readonly int _intensityId = Shader.PropertyToID("_RimVisionAOIntensity");
        static readonly int _cameraPositionId = Shader.PropertyToID("_WorldSpaceCameraPos");
        static readonly int _depthUvId = Shader.PropertyToID("_RimVisionDepthUV");
        static readonly int _alphaClipId = Shader.PropertyToID("_RimVisionDepthAlphaClip");
        static readonly int _timeId = Shader.PropertyToID("_Time");
        static readonly int _billboardId = Shader.PropertyToID("_Billboard");
        static readonly int _foliageId = Shader.PropertyToID("_Foliage");
        static readonly int _flatItemId = Shader.PropertyToID("_FlatItem");
        static readonly int _unlitId = Shader.PropertyToID("_Unlit");
        static readonly int _opaqueId = Shader.PropertyToID("_Opaque");
        static readonly int _colorId = Shader.PropertyToID("_Color");

        sealed class DepthMaterial
        {
            public readonly Waylith.Rendering.Material Material;
            public int Version = -1;

            public DepthMaterial(Waylith.Rendering.Material material)
            {
                Material = material;
            }
        }

        readonly Camera _camera;
        readonly List<MeshDrawCommand> _draws = new();
        readonly Dictionary<Waylith.Rendering.Material, DepthMaterial> _materials = new();
        readonly Dictionary<PipelineState, Waylith.Rendering.Shader> _depthVariants = new();
        Material _sample, _composite;
        Waylith.Rendering.Shader _depthShader;
        RenderTexture _depth, _occlusion, _output;
        Vector4 _sceneTime;
        bool _configured, _outputReady, _failed, _logged;

        internal AmbientOcclusion(Camera camera)
        {
            _camera = camera;
        }

        internal RenderTexture Output => _outputReady ? _output : null;

        internal static bool MasksSurface(Waylith.Rendering.Material material) =>
            material.GetFloat(_billboardId) > .5f || material.GetFloat(_foliageId) > .5f ||
            material.GetFloat(_flatItemId) > .5f || material.GetFloat(_unlitId) > .5f;

        internal bool Configure(bool enabled, float intensity)
        {
            _draws.Clear();
            _configured = _outputReady = false;
            if (!enabled || intensity <= 0 || _failed)
            {
                ReleaseTargets();
                return false;
            }

            try
            {
                if (_composite == null)
                {
                    var depth = ModAssets.LoadShader("Rim3D/AODepth");
                    var sample = ModAssets.LoadShader("Rim3D/AOSample");
                    var composite = ModAssets.LoadShader("Rim3D/AOComposite");
                    if (depth == null || !depth.isSupported || sample == null || !sample.isSupported ||
                        composite == null || !composite.isSupported ||
                        CameraTextureRenderer.Current == null)
                        throw new NotSupportedException("The Waylith AO shaders or camera renderer are unavailable.");
                    var material = new Material(depth);
                    try { _depthShader = material.engineMaterial.Shader; }
                    finally { UnityEngine.Object.Destroy(material); }
                    _sample = new Material(sample) { hideFlags = HideFlags.DontSave };
                    _composite = new Material(composite) { hideFlags = HideFlags.DontSave };
                }

                var target = _camera.targetTexture;
                int depthDivisor = RimVisionSettings.Current.FullResolutionAmbientOcclusion ? 1 : 2;
                int depthWidth = Mathf.Max(1, target.width / depthDivisor);
                int depthHeight = Mathf.Max(1, target.height / depthDivisor);
                if (_output == null || _output.width != target.width || _output.height != target.height ||
                    _depth.width != depthWidth || _depth.height != depthHeight)
                {
                    ReleaseTargets();
                    _depth = new RenderTexture(depthWidth, depthHeight, 24, RenderTextureFormat.ARGBFloat)
                    { hideFlags = HideFlags.DontSave, filterMode = UnityEngine.FilterMode.Point, wrapMode = UnityEngine.TextureWrapMode.Clamp };
                    _occlusion = new RenderTexture(Mathf.Max(1, depthWidth / 2), Mathf.Max(1, depthHeight / 2),
                        0, RenderTextureFormat.ARGB32)
                    { hideFlags = HideFlags.DontSave, filterMode = UnityEngine.FilterMode.Point, wrapMode = UnityEngine.TextureWrapMode.Clamp };
                    _output = new RenderTexture(target.width, target.height, 24, target.format)
                    { hideFlags = HideFlags.DontSave, filterMode = UnityEngine.FilterMode.Bilinear };
                    if (!_depth.Create() || !_occlusion.Create() || !_output.Create())
                        throw new InvalidOperationException("Could not create the AO render targets.");
                    _composite.SetTexture(_depthTextureId, _depth);
                    _composite.SetTexture(_occlusionTextureId, _occlusion);
                }

                var projection = _camera.projectionMatrix;
                var forward = _camera.transform.forward;
                _sample.SetVector(_projectionId, new Vector4(Mathf.Abs(projection.m00), Mathf.Abs(projection.m11), 0, 0));
                _sample.SetVector(_viewDirectionId, new Vector4(forward.x, forward.y, forward.z, _camera.orthographic ? 1f : 0f));
                _composite.SetFloat(_intensityId, intensity);
                _configured = true;
                return true;
            }
            catch (Exception error)
            {
                Disable(error);
                return false;
            }
        }

        internal void Collect(List<MeshDrawCommand> commands, Vector3 eye)
        {
            if (!_configured) return;
            try
            {
                _sceneTime = Shader.GetGlobalVector(_timeId);
                float distanceSquared = OffscreenCameraRendering.DrawDistanceSquared(
                    _camera.orthographic ? 0 : RimVisionSettings.Current.AmbientOcclusionDistance);
                foreach (var command in commands) CollectDraw(in command, eye, distanceSquared);
            }
            catch (Exception error) { Disable(error); }
        }

        void CollectDraw(in MeshDrawCommand command, Vector3 eye, float distanceSquared)
        {
            if (command.Instancing != null) return;
            var source = command.Material;
            var shader = source.Shader;
            var pipeline = shader.PipelineState;
            if (shader.ShaderPath != SurfacePipeline.ShaderPath || !pipeline.Depth.Write || !pipeline.ColorWrite ||
                pipeline.Blend.Enabled || MasksSurface(source)) return;
            if (!float.IsPositiveInfinity(distanceSquared) &&
                OffscreenCameraRendering.TryGetWorldBounds(in command, out var bounds) &&
                OffscreenCameraRendering.HorizontalDistanceSquared(bounds, eye) > distanceSquared) return;

            if (!_materials.TryGetValue(source, out var cached))
            {
                cached = new DepthMaterial(new Waylith.Rendering.Material(_depthShader));
                _materials.Add(source, cached);
            }
            if (cached.Version != source.Version)
            {
                var depth = cached.Material;
                depth.Shader = DepthShader(pipeline);
                depth.MainTexture = source.MainTexture;
                depth.WrapModeOverride = source.WrapModeOverride;
                var scale = source.MainTextureScale;
                var offset = source.MainTextureOffset;
                depth.SetVector(_depthUvId, new System.Numerics.Vector4(scale.X, scale.Y, offset.X, offset.Y));
                float alpha = source.TryGetColor(_colorId, out var tint) ? tint.W : 1f;
                float alphaClip = source.TryGetFloat(_opaqueId, out var opaque) && opaque < .5f
                    ? .25f / Math.Max(.001f, alpha) : 0f;
                depth.SetFloat(_alphaClipId, alphaClip);
                cached.Version = source.Version;
            }
            _draws.Add(new MeshDrawCommand(command.Mesh, cached.Material, default,
                command.Matrix, command.SubmeshIndex, command.PassId));
        }

        Waylith.Rendering.Shader DepthShader(PipelineState surface)
        {
            var pipeline = _depthShader.PipelineState with { Cull = surface.Cull, Depth = surface.Depth, DepthBias = surface.DepthBias };
            if (pipeline.Equals(_depthShader.PipelineState)) return _depthShader;
            if (_depthVariants.TryGetValue(pipeline, out var variant)) return variant;
            variant = new Waylith.Rendering.Shader(_depthShader.Key + "/" + _depthVariants.Count, _depthShader.ShaderPath,
                _depthShader.Program, materialLayout: _depthShader.MaterialLayout,
                pipelineState: pipeline, vertexInputLayout: _depthShader.VertexInputLayout);
            _depthVariants.Add(pipeline, variant);
            return variant;
        }

        internal void Render(RenderTexture target, bool diagnose, bool compositeIntoTarget = false)
        {
            if (!_configured || _draws.Count == 0) return;
            var previous = RenderTexture.active;
            var previousTime = Shader.GetGlobalVector(_timeId);
            var previousCameraPosition = Shader.GetGlobalVector(_cameraPositionId);
            try
            {
                Shader.SetGlobalVector(_timeId, _sceneTime);
                var eye = _camera.transform.position;
                Shader.SetGlobalVector(_cameraPositionId, new Vector4(eye.x, eye.y, eye.z, 1));
                CameraTextureRenderer.Current.Render(_depth, _draws, CameraViewFactory.GetView(_camera),
                    new Rect(0f, 0f, 1f, 1f), Color.clear);
                UnityEngine.Graphics.Blit(_depth, _occlusion, _sample, 0);
                UnityEngine.Graphics.Blit(target, _output, _composite, 0);
                if (compositeIntoTarget) UnityEngine.Graphics.CopyTexture(_output, target);
                else _outputReady = true;
                if (diagnose && !_logged)
                {
                    _logged = true;
                    Log.Message("[RimVision AO] Submitted Waylith depth, AO sampling and composite passes: " +
                        _depth.width + "x" + _depth.height + " depth, " + _occlusion.width + "x" + _occlusion.height +
                        " AO, meshes=" + _draws.Count);
                }
            }
            catch (Exception error) { Disable(error); }
            finally
            {
                _draws.Clear();
                Shader.SetGlobalVector(_timeId, previousTime);
                Shader.SetGlobalVector(_cameraPositionId, previousCameraPosition);
                if (RenderTexture.active != previous) RenderTexture.active = previous;
            }
        }

        void Disable(Exception error)
        {
            _failed = true;
            _draws.Clear();
            ReleaseTargets();
            Log.Warning("[RimVision] Ambient occlusion disabled after rendering error: " + error);
        }

        void ReleaseTargets()
        {
            _configured = _outputReady = false;
            if (_composite != null)
            {
                _composite.SetTexture(_depthTextureId, null);
                _composite.SetTexture(_occlusionTextureId, null);
            }
            if (_sample != null) _sample.mainTexture = null;
            Release(ref _depth);
            Release(ref _occlusion);
            Release(ref _output);
        }

        static void Release(ref RenderTexture target)
        {
            if (target == null) return;
            if (RenderTexture.active == target) RenderTexture.active = null;
            target.Release();
            UnityEngine.Object.Destroy(target);
            target = null;
        }

        internal void Dispose()
        {
            ReleaseTargets();
            _draws.Clear();
            foreach (var cached in _materials.Values) cached.Material.Dispose();
            _materials.Clear();
            _depthVariants.Clear();
            if (_sample != null) UnityEngine.Object.Destroy(_sample);
            _sample = null;
            if (_composite != null) UnityEngine.Object.Destroy(_composite);
            _composite = null;
        }
    }
}
#endif
