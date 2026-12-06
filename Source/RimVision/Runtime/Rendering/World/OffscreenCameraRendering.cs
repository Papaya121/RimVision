using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RimVision
{
    internal enum ChunkDetail : byte
    {
        None,
        Grass,
        GroundItem
    }

    internal sealed class OffscreenCameraRendering
    {
#if !UNITY_EDITOR
        const string GroundShadowShaderPath = "Recovery/Rim3D/GroundShadow";
        static readonly FieldInfo _captureField = AccessTools.Field(typeof(Graphics), "ImmediateCapture");
        static readonly FieldInfo _drawnByOwner = AccessTools.Field(typeof(Renderer), "DrawnByOwner");
        static readonly FieldInfo _submissionCapture =
            AccessTools.Field(typeof(Waylith.Rendering.MeshDrawSubmission), "captureTarget");
        static readonly Func<Renderer, Material> _renderMaterial =
            AccessTools.PropertyGetter(typeof(Renderer), "renderMaterial")?.CreateDelegate<Func<Renderer, Material>>();
        static readonly int _projectionId = Shader.PropertyToID("glstate_matrix_projection");
        static readonly int _cameraPositionId = Shader.PropertyToID("_WorldSpaceCameraPos");
        static readonly int _projectionParamsId = Shader.PropertyToID("_ProjectionParams");
        static readonly int _orthoParamsId = Shader.PropertyToID("unity_OrthoParams");
        static readonly int _timeId = Shader.PropertyToID("_Time");
        static readonly int _billboardId = Shader.PropertyToID("_Billboard");
        static readonly int _positionCorrectionId = Shader.PropertyToID("_Rim3DCameraPositionCorrection");

        internal static bool SupportsChunkSubmission { get; } =
            _drawnByOwner?.FieldType == typeof(bool) &&
            _captureField?.FieldType == typeof(List<Waylith.Rendering.MeshDrawCommand>) &&
            _submissionCapture?.FieldType == _captureField.FieldType &&
            _renderMaterial != null;

        static readonly int _horizonParamsId = Shader.PropertyToID("_RimVisionHorizonParams");
        readonly Plane[] _planes = new Plane[6];
        readonly Plane[] _horizonPlanes = new Plane[5];
        Material _horizonMaterial;
        bool _drawHorizon;
        readonly SortedList<int, List<Waylith.Rendering.MeshDrawCommand>> _drawQueues = new();
        sealed class RenderChunk
        {
            internal readonly List<(MeshRenderer Renderer, MeshFilter Filter, ChunkDetail Detail, bool Shadow, Mesh Horizon)> Renderers = new();
            internal Bounds Bounds, ShadowCasterBounds;
            internal bool HasShadow, HasUnboundedShader, HasHorizon;
        }

        readonly Dictionary<Transform, RenderChunk> _chunks = new();
        readonly Camera.CameraCallback _prepareDraws;
        readonly Func<Bounds, Bounds> _projectShadow;
        AmbientOcclusion _ambientOcclusion;
#else
        internal static bool SupportsChunkSubmission => false;
#endif
        readonly Camera _camera;

        internal OffscreenCameraRendering(Camera camera, Func<Bounds, Bounds> projectShadow, bool mainMap)
        {
            _camera = camera;
#if !UNITY_EDITOR
            _prepareDraws = PrepareDraws;
            _projectShadow = projectShadow;
            if (mainMap && SupportsChunkSubmission)
            {
                var shader = ModAssets.LoadShader("Rim3D/DistanceMountain");
                if (shader != null && shader.isSupported)
                    _horizonMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
#endif
        }

        internal void Render(AmbientOcclusion ambientOcclusion = null, ViewDistanceAtmosphere atmosphere = default)
        {
#if UNITY_EDITOR
            _camera.Render();
#else
            var projection = Shader.GetGlobalMatrix(_projectionId);
            var cameraPosition = Shader.GetGlobalVector(_cameraPositionId);
            var projectionParams = Shader.GetGlobalVector(_projectionParamsId);
            var orthoParams = Shader.GetGlobalVector(_orthoParamsId);
            var time = Shader.GetGlobalVector(_timeId);
            float originalFar = _camera.farClipPlane;
            bool applyAtmosphere = atmosphere.SceneDistance > 0;
            var weather = applyAtmosphere ? Shader.GetGlobalVector(MapView.WeatherFogId) : default;
            _ambientOcclusion = ambientOcclusion;
            Camera.onPostRender += _prepareDraws;
            try
            {
                if (applyAtmosphere)
                {
                    if (atmosphere.SceneDistance < originalFar) _camera.farClipPlane = atmosphere.SceneDistance;
                    Shader.SetGlobalVector(MapView.WeatherFogId, atmosphere.Fog);
                    if (atmosphere.SceneDistance >= originalFar && _horizonMaterial != null)
                    {
                        _horizonMaterial.SetVector(_horizonParamsId,
                            new Vector4(atmosphere.SceneDistance, atmosphere.BoundaryFog, 0, 0));
                        _drawHorizon = true;
                    }
                }
                var eye = _camera.transform.position;
                float far = _camera.farClipPlane;
                float seconds = Time.time;
                Shader.SetGlobalMatrix(_projectionId, _camera.projectionMatrix);
                Shader.SetGlobalVector(_cameraPositionId, new Vector4(eye.x, eye.y, eye.z, 1));
                Shader.SetGlobalVector(_projectionParamsId, new Vector4(-1, _camera.nearClipPlane, far, 1f / far));
                float orthoSize = _camera.orthographicSize * 2f;
                Shader.SetGlobalVector(_orthoParamsId, new Vector4(orthoSize * _camera.aspect, orthoSize, 0,
                    _camera.orthographic ? 1 : 0));
                Shader.SetGlobalVector(_timeId, new Vector4(seconds / 20f, seconds, seconds * 2f, seconds * 3f));
                _camera.Render();
            }
            finally
            {
                Camera.onPostRender -= _prepareDraws;
                _ambientOcclusion = null;
                _drawHorizon = false;
                if (applyAtmosphere)
                {
                    if (atmosphere.SceneDistance < originalFar) _camera.farClipPlane = originalFar;
                    Shader.SetGlobalVector(MapView.WeatherFogId, weather);
                }
                Shader.SetGlobalMatrix(_projectionId, projection);
                Shader.SetGlobalVector(_cameraPositionId, cameraPosition);
                Shader.SetGlobalVector(_projectionParamsId, projectionParams);
                Shader.SetGlobalVector(_orthoParamsId, orthoParams);
                Shader.SetGlobalVector(_timeId, time);
            }
#endif
        }

        internal static float DetailDistanceSquared(ChunkDetail detail, bool orthographic)
        {
            if (orthographic) return float.PositiveInfinity;
            var settings = RimVisionSettings.Current;
            int distance = detail switch
            {
                ChunkDetail.Grass => settings.GrassDrawDistance,
                ChunkDetail.GroundItem => settings.GroundItemDrawDistance,
                _ => 0
            };
            return DrawDistanceSquared(distance);
        }

        internal static float DrawDistanceSquared(int distance) =>
            distance > 0 ? distance * distance : float.PositiveInfinity;

        internal static float HorizontalDistanceSquared(Bounds bounds, Vector3 eye)
        {
            eye.y = bounds.center.y;
            return bounds.SqrDistance(eye);
        }

        internal void RegisterChunkRenderer(Transform root, MeshRenderer renderer, MeshFilter filter, ChunkDetail detail, Mesh horizon = null)
        {
#if !UNITY_EDITOR
            if (!SupportsChunkSubmission) return;
            var mesh = filter.sharedMesh;
            var material = _renderMaterial(renderer);
            if (mesh == null || material == null) return;
            if (!_chunks.TryGetValue(root, out var chunk))
                _chunks.Add(root, chunk = new RenderChunk());
            var bounds = Geometry.TransformBounds(mesh.bounds,
                root.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            if (chunk.Renderers.Count == 0) chunk.Bounds = bounds;
            else chunk.Bounds.Encapsulate(bounds);
            var shader = material.engineMaterial.Shader.ShaderPath;
            bool shadow = shader == GroundShadowShaderPath;
            if (shadow)
            {
                if (chunk.HasShadow) chunk.ShadowCasterBounds.Encapsulate(bounds);
                else chunk.ShadowCasterBounds = bounds;
                chunk.HasShadow = true;
            }
            chunk.HasUnboundedShader |= !shadow && !HasBoundedChunkSurface(shader);
            _drawnByOwner.SetValue(renderer, true);
            chunk.HasHorizon |= horizon != null;
            chunk.Renderers.Add((renderer, filter, detail, shadow, horizon));
#endif
        }

        internal void RemoveChunk(Transform root)
        {
#if !UNITY_EDITOR
            if (!_chunks.Remove(root, out var chunk)) return;
            foreach (var entry in chunk.Renderers)
                if (entry.Renderer != null) _drawnByOwner.SetValue(entry.Renderer, false);
#endif
        }

        internal void ClearChunkRenderers()
        {
#if !UNITY_EDITOR
            _chunks.Clear();
            if (_horizonMaterial != null) UnityEngine.Object.Destroy(_horizonMaterial);
            _horizonMaterial = null;
#endif
        }

#if !UNITY_EDITOR
        void PrepareDraws(Camera camera)
        {
            if (camera != _camera ||
                _captureField?.GetValue(null) is not List<Waylith.Rendering.MeshDrawCommand> commands)
                return;

            CalculateWaylithFrustumPlanes(camera);
            Vector3 positionCorrection = Shader.GetGlobalVector(_positionCorrectionId);
            var eye = camera.transform.position + positionCorrection;
            float shadowDistance = DrawDistanceSquared(camera.orthographic ? 0 : RimVisionSettings.Current.ShadowDrawDistance);
            int pending = commands.Count;
            int culledParts = SubmitChunks(commands, positionCorrection, eye, shadowDistance, out int culledChunks);
            int submitted = 0;
            try
            {
                for (int i = 0; i < commands.Count; i++)
                {
                    var command = commands[i];
                    if (i < pending && OutsideView(in command, positionCorrection, eye, shadowDistance)) continue;
                    SurfacePipeline.Apply(command.Material, _ambientOcclusion != null);
                    int queue = command.RenderQueueOverride > 0 ? command.RenderQueueOverride : command.Material.RenderQueue;
                    if (!_drawQueues.TryGetValue(queue, out var draws))
                        _drawQueues.Add(queue, draws = new List<Waylith.Rendering.MeshDrawCommand>());
                    draws.Add(command);
                    submitted++;
                }
                PerformanceCapture.RecordRenderSubmission(camera.pixelWidth, camera.pixelHeight,
                    commands.Count + culledParts, submitted, culledChunks);
                commands.Clear();
                var queues = _drawQueues.Values;
                for (int i = 0; i < queues.Count; i++) commands.AddRange(queues[i]);
                _ambientOcclusion?.Collect(commands, eye);
            }
            finally
            {
                var queues = _drawQueues.Values;
                for (int i = 0; i < queues.Count; i++) queues[i].Clear();
            }
        }

        int SubmitChunks(List<Waylith.Rendering.MeshDrawCommand> commands, Vector3 positionCorrection,
            Vector3 eye, float shadowDistance, out int culledChunks)
        {
            culledChunks = 0;
            if (_chunks.Count == 0) return 0;
            int culled = 0;
            bool limitShadowDistance = !float.IsPositiveInfinity(shadowDistance);
            float grassDistance = DetailDistanceSquared(ChunkDetail.Grass, _camera.orthographic);
            float itemDistance = DetailDistanceSquared(ChunkDetail.GroundItem, _camera.orthographic);
            object previous = Waylith.Rendering.MeshDrawSubmission.IsCapturing ? _submissionCapture.GetValue(null) : null;
            try
            {
                using (Waylith.Rendering.MeshDrawSubmission.BeginCapture(commands))
                {
                    foreach (var pair in _chunks)
                    {
                        var root = pair.Key;
                        if (root == null || !root.gameObject.activeInHierarchy) continue;
                        var chunk = pair.Value;
                        var chunkMatrix = root.localToWorldMatrix;
                        var bounds = Geometry.TransformBounds(chunk.Bounds, chunkMatrix);
                        if (_drawHorizon && chunk.HasHorizon)
                            SubmitHorizonMountains(chunk, bounds, positionCorrection);
                        bool surfacesOutside = !chunk.HasUnboundedShader && OutsideView(bounds, positionCorrection);
                        bool shadowsOutside = chunk.HasShadow && (surfacesOutside || limitShadowDistance) && ShadowOutsideView(
                            Geometry.TransformBounds(chunk.ShadowCasterBounds, chunkMatrix), positionCorrection, eye, shadowDistance);
                        if (surfacesOutside && (!chunk.HasShadow || shadowsOutside))
                        {
                            culledChunks++;
                            continue;
                        }
                        float chunkDistance = HorizontalDistanceSquared(bounds, eye);
                        foreach (var entry in chunk.Renderers)
                        {
                            var renderer = entry.Renderer;
                            if (renderer == null || entry.Filter == null) continue;
                            var obj = renderer.gameObject;
                            if (!renderer.enabled || !obj.activeInHierarchy) continue;
                            var mesh = entry.Filter.sharedMesh;
                            if (mesh == null) continue;
                            float detailDistance = entry.Detail switch
                            {
                                ChunkDetail.Grass => grassDistance,
                                ChunkDetail.GroundItem => itemDistance,
                                _ => float.PositiveInfinity
                            };
                            if ((entry.Shadow && shadowsOutside) || chunkDistance > detailDistance)
                            {
                                culled++;
                                continue;
                            }
                            var material = _renderMaterial(renderer);
                            if (material == null) continue;
                            string shader = material.engineMaterial.Shader.ShaderPath;
                            bool shadow = shader == GroundShadowShaderPath;
                            if (shadow ? shadowsOutside : surfacesOutside && HasBoundedChunkSurface(shader))
                            {
                                culled++;
                                continue;
                            }
                            var matrix = renderer.transform.localToWorldMatrix;
                            var meshBounds = Geometry.TransformBounds(mesh.bounds, matrix);
                            if (detailDistance < float.PositiveInfinity &&
                                HorizontalDistanceSquared(meshBounds, eye) > detailDistance)
                            {
                                culled++;
                                continue;
                            }
                            if (shadow ? ShadowOutsideView(meshBounds, positionCorrection, eye, shadowDistance)
                                : HasBoundedChunkSurface(shader) && OutsideView(meshBounds, positionCorrection))
                            {
                                culled++;
                                continue;
                            }
                            Graphics.DrawMesh(mesh, matrix, material, obj.layer, null, 0, null);
                        }
                    }
                }
            }
            finally { if (previous != null) _submissionCapture.SetValue(null, previous); }
            return culled;
        }

        void CalculateWaylithFrustumPlanes(Camera camera)
        {
            var clipFromWorld = camera.projectionMatrix * camera.worldToCameraMatrix;
            GeometryUtility.CalculateFrustumPlanes(clipFromWorld, _planes);
            var farNormal = new Vector3(clipFromWorld.m20, clipFromWorld.m21, clipFromWorld.m22);
            float length = farNormal.magnitude;
            if (length > 0) _planes[4] = new Plane(farNormal / length, clipFromWorld.m23 / length);
            if (_drawHorizon)
            {
                Array.Copy(_planes, _horizonPlanes, 4);
                _horizonPlanes[4] = _planes[5];
            }
        }

        void SubmitHorizonMountains(RenderChunk chunk, Bounds bounds, Vector3 positionCorrection)
        {
            bounds.center -= positionCorrection;
            if (!CrossesFarPlane(bounds) || !GeometryUtility.TestPlanesAABB(_horizonPlanes, bounds)) return;
            foreach (var entry in chunk.Renderers)
            {
                if (entry.Horizon == null || entry.Renderer == null) continue;
                var obj = entry.Renderer.gameObject;
                if (!obj.activeInHierarchy) continue;
                var matrix = entry.Renderer.transform.localToWorldMatrix;
                var mountainBounds = Geometry.TransformBounds(entry.Horizon.bounds, matrix);
                mountainBounds.center -= positionCorrection;
                if (!CrossesFarPlane(mountainBounds) || !GeometryUtility.TestPlanesAABB(_horizonPlanes, mountainBounds)) continue;
                Graphics.DrawMesh(entry.Horizon, matrix, _horizonMaterial, obj.layer, null, 0, null);
            }
        }

        bool CrossesFarPlane(Bounds bounds)
        {
            var plane = _planes[4];
            var normal = plane.normal;
            var extents = bounds.extents;
            float radius = Mathf.Abs(normal.x) * extents.x + Mathf.Abs(normal.y) * extents.y +
                Mathf.Abs(normal.z) * extents.z;
            return (Vector3.Dot(normal, bounds.center) + plane.distance) <= radius;
        }

        static bool HasBoundedChunkSurface(string shader) =>
            shader is SurfacePipeline.ShaderPath or ModAssets.WaterShaderName or ModAssets.SimpleWaterShaderName;

        bool OutsideView(in Waylith.Rendering.MeshDrawCommand command, Vector3 positionCorrection, Vector3 eye, float shadowDistance)
        {
            var material = command.Material;
            string shader = material.Shader.ShaderPath;
            bool shadow = shader == GroundShadowShaderPath;
            if (command.Instancing != null || (!shadow && shader != SurfacePipeline.ShaderPath)) return false;
            bool billboard = material.GetFloat(_billboardId) > .5f;
            if (billboard && (!shadow || float.IsPositiveInfinity(shadowDistance))) return false;
            if (!TryGetWorldBounds(in command, out var bounds)) return false;
            if (shadow)
            {
                bounds = _projectShadow(bounds);
                if (BeyondShadowDistance(bounds, eye, shadowDistance)) return true;
            }
            return !billboard && OutsideView(bounds, positionCorrection);
        }

        bool ShadowOutsideView(Bounds casterBounds, Vector3 positionCorrection, Vector3 eye, float shadowDistance)
        {
            var projectedBounds = _projectShadow(casterBounds);
            return BeyondShadowDistance(projectedBounds, eye, shadowDistance) || OutsideView(projectedBounds, positionCorrection);
        }

        static bool BeyondShadowDistance(Bounds projectedBounds, Vector3 eye, float distanceSquared) =>
            !float.IsPositiveInfinity(distanceSquared) && HorizontalDistanceSquared(projectedBounds, eye) > distanceSquared;

        internal static bool TryGetWorldBounds(in Waylith.Rendering.MeshDrawCommand command, out Bounds worldBounds)
        {
            worldBounds = default;
            var meshBounds = command.Mesh.Bounds;
            if (meshBounds.IsEmpty) return false;
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(meshBounds.MinX, meshBounds.MinY, meshBounds.MinZ),
                new Vector3(meshBounds.MaxX, meshBounds.MaxY, meshBounds.MaxZ));
            var model = command.Matrix;
            worldBounds = Geometry.TransformBounds(bounds, new Matrix4x4
            {
                m00 = model.M11, m01 = model.M12, m02 = model.M13, m03 = model.M14,
                m10 = model.M21, m11 = model.M22, m12 = model.M23, m13 = model.M24,
                m20 = model.M31, m21 = model.M32, m22 = model.M33, m23 = model.M34,
                m33 = 1
            });
            return true;
        }

        bool OutsideView(Bounds bounds, Vector3 positionCorrection)
        {
            bounds.center -= positionCorrection;
            bounds.Expand(.02f);
            return !GeometryUtility.TestPlanesAABB(_planes, bounds);
        }
#endif
    }
}
