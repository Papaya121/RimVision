using System;
using System.IO;
using HarmonyLib;
using Verse;

namespace RimVision
{
    internal static class LegacyNames
    {
        const string OldNamespace = "Recovery.Rim3D.";
        const string OldModClass = "Rim3DMod";

        internal static void Install(string settingsFolder)
        {
            const string id = "papaya.rimvision.legacyNames";
            if (Harmony.HasAnyPatches(id)) return;
            var harmony = new Harmony(id);
            harmony.Patch(AccessTools.Method(typeof(GenTypes), nameof(GenTypes.GetTypeInAnyAssembly)),
                prefix: new HarmonyMethod(typeof(LegacyNames), nameof(RemapTypeName)));
            MigrateSettingsFile(settingsFolder);
        }

        static void MigrateSettingsFile(string folder)
        {
            string PreviousOrCurrentPath(string className) => Path.Combine(GenFilePaths.ConfigFolderPath,
                GenText.SanitizeFilename($"Mod_{folder}_{className}.xml"));
            string previous = PreviousOrCurrentPath(OldModClass);
            string current = PreviousOrCurrentPath(nameof(RimVisionMod));
            if (!File.Exists(previous) || File.Exists(current)) return;
            try { File.Copy(previous, current); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Log.Warning("[RimVision] Could not migrate settings: " + error.Message);
            }
        }

        static void RemapTypeName(ref string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return;
            if (typeName.StartsWith(OldNamespace, StringComparison.Ordinal))
            {
                var name = typeName.Substring(OldNamespace.Length);
                int assemblySeparator = name.IndexOf(',');
                if (assemblySeparator >= 0) name = name.Substring(0, assemblySeparator);
                typeName = "RimVision." + RenameType(name);
                return;
            }
            var renamed = RenameType(typeName);
            if (renamed != typeName) typeName = "RimVision." + renamed;
        }

        static string RenameType(string name) => name switch
        {
            "Rim3DSettings" => nameof(RimVisionSettings),
            OldModClass => nameof(RimVisionMod),
            "Rim3DPreview" => nameof(RimVisionPreview),
            "Rim3DMultiplayer" => nameof(RimVisionMultiplayer),
            "Rim3DAction" => nameof(RimVisionAction),
            "Rim3DCommand" => nameof(RimVisionCommand),
            "JobDriver_Rim3DResearch" => nameof(JobDriver_RimVisionResearch),
            "JobDriver_Rim3DTend" => nameof(JobDriver_RimVisionTend),
            "JobDriver_Rim3DBuild" => nameof(JobDriver_RimVisionBuild),
            "JobDriver_Rim3DIngest" => nameof(JobDriver_RimVisionIngest),
            "JobDriver_Rim3DControl" => nameof(JobDriver_RimVisionControl),
            "JobDriver_Rim3DSleep" => nameof(JobDriver_RimVisionSleep),
            _ => name
        };
    }
}
