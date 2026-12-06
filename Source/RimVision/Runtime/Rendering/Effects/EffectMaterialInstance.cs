using UnityEngine;

namespace RimVision
{
    internal sealed class EffectMaterialInstance : MonoBehaviour
    {
        Material _material;

        internal static Material Attach(MeshRenderer renderer)
        {
            var owner = renderer.gameObject.AddComponent<EffectMaterialInstance>();
            owner._material = new Material(renderer.sharedMaterial) { hideFlags = HideFlags.DontSave };
            renderer.sharedMaterial = owner._material;
            return owner._material;
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
