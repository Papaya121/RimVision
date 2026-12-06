using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace RimVision
{
    [HarmonyPatch(typeof(Waylith.Rendering.Texture2D), "UploadCpuData")]
    internal static class TextureRevisions
    {
        sealed class Revision
        {
            internal uint Value;
        }

        static readonly ConditionalWeakTable<Waylith.Rendering.Texture2D, Revision> _tracked = new();

        internal static uint Read(Texture2D texture)
        {
            var core = texture.CoreTexture;
            return core == null ? 0 : _tracked.GetOrCreateValue(core).Value;
        }

        static void Postfix(Waylith.Rendering.Texture2D __instance)
        {
            if (_tracked.TryGetValue(__instance, out var revision))
                System.Threading.Interlocked.Increment(ref revision.Value);
        }
    }
}
