using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
    internal static class MagicWingmanReportUtils
    {
        private const string IndexFileName = "MAGIC_AI_WINGMAN_INDEX.json";

        internal static string ReportsRoot => Path.Combine(Application.dataPath, "Magic AI Wingman");

        internal static string EnsureSubDirectory(params string[] segments)
        {
            string path = ReportsRoot;
            foreach (var segment in segments)
            {
                path = Path.Combine(path, segment);
            }
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            return path;
        }

        internal static string ComputeStableHash(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            using (var md5 = MD5.Create())
            {
                byte[] data = Encoding.UTF8.GetBytes(input);
                byte[] hash = md5.ComputeHash(data);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        internal static string ReadProjectVersion()
        {
            try
            {
                var projectSettingsPath = Path.Combine(Application.dataPath, "..", "ProjectSettings", "ProjectVersion.txt");
                if (File.Exists(projectSettingsPath))
                {
                    foreach (var line in File.ReadAllLines(projectSettingsPath))
                    {
                        if (line.StartsWith("m_EditorVersion", StringComparison.Ordinal))
                        {
                            var parts = line.Split(':');
                            if (parts.Length > 1) return parts[1].Trim();
                        }
                    }
                }
            }
            catch { }
            return "unknown";
        }

        internal static string ReadLightshipVersion()
        {
            try
            {
                var manifestPath = Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");
                if (!File.Exists(manifestPath)) return "unknown";
                var text = File.ReadAllText(manifestPath);
                var marker = "\"com.niantic.lightship";
                int idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return "not-installed";
                int colon = text.IndexOf(':', idx);
                if (colon < 0) return "unknown";
                int quoteStart = text.IndexOf('"', colon);
                if (quoteStart < 0) return "unknown";
                int quoteEnd = text.IndexOf('"', quoteStart + 1);
                if (quoteEnd < 0) return "unknown";
                return text.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
            }
            catch { }
            return "unknown";
        }

        internal static void UpdateIndex(MagicWingmanReportIndexEntry entry)
        {
            var indexPath = Path.Combine(ReportsRoot, IndexFileName);
            MagicWingmanReportIndex index;
            if (File.Exists(indexPath))
            {
                try
                {
                    index = JsonUtility.FromJson<MagicWingmanReportIndex>(File.ReadAllText(indexPath));
                }
                catch
                {
                    index = new MagicWingmanReportIndex();
                }
            }
            else
            {
                index = new MagicWingmanReportIndex();
            }

            if (index.entries == null) index.entries = new List<MagicWingmanReportIndexEntry>();
            int existing = index.entries.FindIndex(e => e.guid == entry.guid && e.reportType == entry.reportType);
            if (existing >= 0)
            {
                index.entries[existing] = entry;
            }
            else
            {
                index.entries.Add(entry);
            }

            index.entries = index.entries
                .OrderBy(e => e.reportType)
                .ThenBy(e => e.name)
                .ToList();

            File.WriteAllText(indexPath, JsonUtility.ToJson(index, true));
        }

        internal static string ToProjectRelativePath(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath)) return absolutePath;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            absolutePath = Path.GetFullPath(absolutePath);
            if (absolutePath.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            {
                string relative = absolutePath.Substring(projectRoot.Length);
                if (relative.StartsWith(Path.DirectorySeparatorChar.ToString()) || relative.StartsWith(Path.AltDirectorySeparatorChar.ToString()))
                {
                    relative = relative.Substring(1);
                }
                return relative.Replace('\\', '/');
            }
            return absolutePath.Replace('\\', '/');
        }
    }

    [Serializable]
    public class MagicWingmanReportIndex
    {
        public List<MagicWingmanReportIndexEntry> entries = new List<MagicWingmanReportIndexEntry>();
    }

    [Serializable]
    public class MagicWingmanReportIndexEntry
    {
        public string reportType;
        public string name;
        public string guid;
        public string assetPath;
        public string generatedAt;
        public string jsonPath;
        public string textPath;
        public string trigger;
    }

    [Serializable]
    public class MagicWingmanReportMetadata
    {
        public string reportType;
        public string name;
        public string guid;
        public string assetPath;
        public string generatedAt;
        public string unityVersion;
        public string projectVersion;
        public string lightshipVersion;
        public string trigger;
        public string hash;
        public string analysisVersion = "1.0";
    }

    [Serializable]
    public class MagicWingmanReportDelta
    {
        public string previousHash;
        public string currentHash;
        public List<string> addedGameObjects = new List<string>();
        public List<string> removedGameObjects = new List<string>();
        public List<string> addedComponents = new List<string>();
        public List<string> removedComponents = new List<string>();
        public bool hasChanges;
    }

    [Serializable]
    public class MagicWingmanKeyValue
    {
        public string key;
        public int value;
    }

    [Serializable]
    public class MagicWingmanPrefabReportEnvelope
    {
        public MagicWingmanReportMetadata metadata = new MagicWingmanReportMetadata();
        public MagicWingmanPrefabReport data = new MagicWingmanPrefabReport();
        public MagicWingmanReportDelta delta = new MagicWingmanReportDelta();
        public List<string> notes = new List<string>();
        public List<string> errors = new List<string>();
    }

    [Serializable]
    public class MagicWingmanPrefabReport
    {
        public MagicWingmanPrefabContext context = new MagicWingmanPrefabContext();
        public List<MagicWingmanPrefabNode> nodes = new List<MagicWingmanPrefabNode>();
        public List<MagicWingmanKeyValue> componentSummary = new List<MagicWingmanKeyValue>();
        public MagicWingmanPrefabTagLayer tags = new MagicWingmanPrefabTagLayer();
    }

    [Serializable]
    public class MagicWingmanPrefabContext
    {
        public string rootName;
        public int totalGameObjects;
        public int totalComponents;
        public int missingScripts;
        public List<string> assetDependencies = new List<string>();
    }

    [Serializable]
    public class MagicWingmanPrefabTagLayer
    {
        public List<string> usedTags = new List<string>();
        public List<string> usedLayers = new List<string>();
        public List<string> projectTags = new List<string>();
        public List<string> projectLayers = new List<string>();
    }

    [Serializable]
    public class MagicWingmanPrefabNode
    {
        public string stableId;
        public string path;
        public string name;
        public bool activeSelf;
        public bool activeInHierarchy;
        public bool hasMissingScripts;
        public string tag;
        public string layer;
        public List<MagicWingmanPrefabComponentInfo> components = new List<MagicWingmanPrefabComponentInfo>();
    }

    [Serializable]
    public class MagicWingmanPrefabComponentInfo
    {
        public string typeName;
        public bool enabled = true;
        public bool editorOnly;
        public List<MagicWingmanPrefabFieldInfo> fields = new List<MagicWingmanPrefabFieldInfo>();
        public List<MagicWingmanPrefabComponentProperty> properties = new List<MagicWingmanPrefabComponentProperty>();
    }

    [Serializable]
    public class MagicWingmanPrefabFieldInfo
    {
        public string name;
        public string value;
    }

    [Serializable]
    public class MagicWingmanPrefabComponentProperty
    {
        public string name;
        public string value;
    }

    [Serializable]
    public class MagicWingmanSceneReportEnvelope
    {
        public MagicWingmanReportMetadata metadata = new MagicWingmanReportMetadata();
        public MagicWingmanSceneReport data = new MagicWingmanSceneReport();
        public MagicWingmanReportDelta delta = new MagicWingmanReportDelta();
        public List<string> notes = new List<string>();
        public List<string> errors = new List<string>();
    }

    [Serializable]
    public class MagicWingmanSceneReport
    {
        public MagicWingmanSceneContext context = new MagicWingmanSceneContext();
        public List<MagicWingmanPrefabNode> hierarchy = new List<MagicWingmanPrefabNode>();
        public List<MagicWingmanKeyValue> componentSummary = new List<MagicWingmanKeyValue>();
        public List<string> loadedScenes = new List<string>();
        public List<string> buildScenes = new List<string>();
    }

    [Serializable]
    public class MagicWingmanSceneContext
    {
        public string path;
        public int buildIndex;
        public bool isLoaded;
        public int totalGameObjects;
        public int totalComponents;
        public int missingScripts;
    }

    [Serializable]
    public class MagicWingmanScriptableReportEnvelope
    {
        public MagicWingmanReportMetadata metadata = new MagicWingmanReportMetadata();
        public MagicWingmanScriptableReport data = new MagicWingmanScriptableReport();
        public MagicWingmanReportDelta delta = new MagicWingmanReportDelta();
        public List<string> notes = new List<string>();
        public List<string> errors = new List<string>();
    }

    [Serializable]
    public class MagicWingmanScriptableReport
    {
        public string type;
        public List<MagicWingmanScriptableField> fields = new List<MagicWingmanScriptableField>();
        public List<string> dependencies = new List<string>();
    }

    [Serializable]
    public class MagicWingmanScriptableField
    {
        public string path;
        public string value;
        public string valueType;
    }
}
