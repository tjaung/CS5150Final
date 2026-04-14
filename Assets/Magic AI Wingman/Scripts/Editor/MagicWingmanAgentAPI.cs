using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
    public static class MagicWingmanAgentAPI
    {
        public static IReadOnlyList<string> AnalyzePrefabs(IEnumerable<GameObject> prefabs)
        {
            var results = new List<string>();
            if (prefabs == null) return results;

            foreach (var prefab in prefabs.Where(p => p != null).Distinct())
            {
                var path = AssetDatabase.GetAssetPath(prefab);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) continue;
                try
                {
                    var reportPath = PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(asset, "api");
                    if (!string.IsNullOrEmpty(reportPath))
                    {
                        results.Add(MagicWingmanReportUtils.ToProjectRelativePath(reportPath));
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"MagicWingmanAgentAPI.AnalyzePrefabs failed for {asset.name}: {e.Message}");
                }
            }

            AssetDatabase.Refresh();
            return results;
        }

        public static string AnalyzeScriptableObject(ScriptableObject asset)
        {
            if (asset == null) return null;
            try
            {
                var reportPath = ScriptableObjectIntelligenceAnalyzer.AnalyzeAndWriteScriptableObject(asset, "api");
                return MagicWingmanReportUtils.ToProjectRelativePath(reportPath);
            }
            catch (Exception e)
            {
                Debug.LogError($"MagicWingmanAgentAPI.AnalyzeScriptableObject failed for {asset.name}: {e.Message}");
                return null;
            }
        }

        public static void AnalyzeActiveScene(bool includeDeepPrefabs)
        {
            var trigger = includeDeepPrefabs ? "api-deep" : "api";
            SceneIntelligenceGatherer.GatherSceneAnalysis(true, trigger);
        }

        public static MagicWingmanReportIndex LoadIndex()
        {
            try
            {
                var indexPath = Path.Combine(MagicWingmanReportUtils.ReportsRoot, "MAGIC_AI_WINGMAN_INDEX.json");
                if (!File.Exists(indexPath)) return new MagicWingmanReportIndex();
                return JsonUtility.FromJson<MagicWingmanReportIndex>(File.ReadAllText(indexPath)) ?? new MagicWingmanReportIndex();
            }
            catch (Exception e)
            {
                Debug.LogError($"MagicWingmanAgentAPI.LoadIndex failed: {e.Message}");
                return new MagicWingmanReportIndex();
            }
        }

        public static T LoadReport<T>(string relativeJsonPath) where T : class
        {
            if (string.IsNullOrEmpty(relativeJsonPath)) return null;
            try
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var fullPath = Path.GetFullPath(Path.Combine(projectRoot, relativeJsonPath));
                if (!File.Exists(fullPath)) return null;
                return JsonUtility.FromJson<T>(File.ReadAllText(fullPath));
            }
            catch (Exception e)
            {
                Debug.LogError($"MagicWingmanAgentAPI.LoadReport<{typeof(T).Name}> failed: {e.Message}");
                return null;
            }
        }
    }
}
