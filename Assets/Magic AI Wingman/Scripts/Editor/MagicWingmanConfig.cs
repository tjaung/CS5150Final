using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
    // Project-persistent configuration for Magic AI Wingman
    public class MagicWingmanConfig : ScriptableObject
    {
        public List<string> queuedScenePaths = new List<string>();

        private const string AssetDir = "Assets/Magic AI Wingman/Config";
        private const string AssetPath = AssetDir + "/MagicWingmanConfig.asset";

        public static MagicWingmanConfig GetOrCreate()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<MagicWingmanConfig>(AssetPath);
            if (cfg == null)
            {
                if (!System.IO.Directory.Exists(AssetDir)) System.IO.Directory.CreateDirectory(AssetDir);
                cfg = ScriptableObject.CreateInstance<MagicWingmanConfig>();
                AssetDatabase.CreateAsset(cfg, AssetPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            return cfg;
        }
    }
}


