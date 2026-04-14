using System.IO;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
    [InitializeOnLoad]
    public static class WingmanFoldersEnsurer
    {
        static WingmanFoldersEnsurer()
        {
            // Folder creation is lightweight; always ensure on load
            EnsureFolders();
        }

        private static void EnsureFolders()
        {
            string root = Path.Combine(Application.dataPath, "Magic AI Wingman");
            string scenes = Path.Combine(root, "Scene Analysis");
            string prefabs = Path.Combine(root, "Prefab Analysis");
            string scriptables = Path.Combine(root, "ScriptableObject Analysis");
            string runtime = Path.Combine(root, "Runtime Analysis");
            string config = Path.Combine(root, "Config");
            string solutionMemory = Path.Combine(root, "Solution Memory");
            string projectSettings = Path.Combine(root, "Project Settings analysis");

            Directory.CreateDirectory(root);
            Directory.CreateDirectory(scenes);
            Directory.CreateDirectory(prefabs);
            Directory.CreateDirectory(scriptables);
            Directory.CreateDirectory(runtime);
            Directory.CreateDirectory(config);
            Directory.CreateDirectory(solutionMemory);
            Directory.CreateDirectory(projectSettings);
        }
    }
}


