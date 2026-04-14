using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
    public static class WingmanPackageExporter
    {
        private const string RootFolder = "Assets/Magic AI Wingman";

        private static readonly string[] ExcludedFolders = new[]
        {
            Path.Combine(RootFolder, "Scene Analysis").Replace('\\', '/'),
            Path.Combine(RootFolder, "Prefab Analysis").Replace('\\', '/'),
            Path.Combine(RootFolder, "Runtime Analysis").Replace('\\', '/'),
            Path.Combine(RootFolder, "Project Settings analysis").Replace('\\', '/'),
            Path.Combine(RootFolder, "Solution Memory").Replace('\\', '/'),
            Path.Combine(RootFolder, "ScriptableObject Analysis").Replace('\\', '/')
        };

        [MenuItem("Window/Magic AI Wingman/Export Clean Package...", false, 20)]
        public static void ExportCleanPackage()
        {
            if (!AssetDatabase.IsValidFolder(RootFolder))
            {
                EditorUtility.DisplayDialog("Export Package", $"Root folder not found: {RootFolder}", "OK");
                return;
            }

            var guids = AssetDatabase.FindAssets(string.Empty, new[] { RootFolder });
            var includePaths = new List<string>(guids.Length);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                if (path.EndsWith(".meta")) continue;
                if (IsUnderExcludedFolder(path)) continue;
                includePaths.Add(path);
            }

            // Make sure we include the root folder asset itself
            if (!includePaths.Contains(RootFolder))
            {
                includePaths.Add(RootFolder);
            }

            if (includePaths.Count == 0)
            {
                EditorUtility.DisplayDialog("Export Package", "No assets to export after filtering.", "OK");
                return;
            }

            string defaultName = "MagicAIWingman_Clean.unitypackage";
            string savePath = EditorUtility.SaveFilePanel("Export Clean Package", Application.dataPath, defaultName, "unitypackage");
            if (string.IsNullOrEmpty(savePath)) return;

            AssetDatabase.ExportPackage(includePaths.ToArray(), savePath, ExportPackageOptions.Interactive);
            Debug.Log($"Magic AI Wingman: Clean package exported to {savePath} (excluded analysis output folders).");
        }

        private static bool IsUnderExcludedFolder(string assetPath)
        {
            // Normalize
            string norm = assetPath.Replace('\\', '/');
            foreach (var ex in ExcludedFolders)
            {
                if (norm.StartsWith(ex + "/") || norm == ex)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
