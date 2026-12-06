using UnityEngine;
using Verse;

namespace RimVision
{
    internal sealed class ViewComposite
    {
#if !UNITY_EDITOR
        static readonly int _antialiasId = Shader.PropertyToID("_Antialias");
        static readonly Rect _screenTextureCoords = new Rect(0f, 1f, 1f, -1f);
        Material _material;
        Material _firstPersonMaterial;
#endif

        internal void Draw(Rect viewport, RenderTexture target, bool antialias)
        {
            if (target == null || Event.current?.type != EventType.Repaint) return;
#if !UNITY_EDITOR
            if (_material == null)
            {
                var shader = ModAssets.LoadShader("Rim3D/ViewComposite");
                if (shader != null && shader.isSupported)
                    _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            if (_material != null)
            {
                _material.SetFloat(_antialiasId, antialias ? 1f : 0f);
                Graphics.DrawTexture(viewport, target, _screenTextureCoords, 0, 0, 0, 0, _material, 0);
                return;
            }
            Widgets.DrawBoxSolid(viewport, Color.black);
#endif
            GUI.DrawTexture(viewport, target, ScaleMode.StretchToFill, false);
        }

        internal void DrawFirstPersonItems(Rect viewport, RenderTexture target, bool antialias)
        {
            if (target == null || Event.current?.type != EventType.Repaint) return;
#if !UNITY_EDITOR
            if (_firstPersonMaterial == null)
            {
                var shader = ModAssets.LoadShader("Rim3D/FirstPersonComposite");
                _firstPersonMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                _firstPersonMaterial.SetFloat("_Transparent", 1f);
            }
            _firstPersonMaterial.SetFloat(_antialiasId, antialias ? 1f : 0f);
            Graphics.DrawTexture(viewport, target, _screenTextureCoords, 0, 0, 0, 0, _firstPersonMaterial, 0);
#else
            GUI.DrawTexture(viewport, target, ScaleMode.StretchToFill, true);
#endif
        }

        internal void Dispose()
        {
#if !UNITY_EDITOR
            if (_material != null) Object.Destroy(_material);
            _material = null;
            if (_firstPersonMaterial != null) Object.Destroy(_firstPersonMaterial);
            _firstPersonMaterial = null;
#endif
        }
    }
}
