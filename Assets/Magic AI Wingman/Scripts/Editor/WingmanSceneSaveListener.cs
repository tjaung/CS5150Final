using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace AirCade.Editor
{
    // Lightweight listener: when a scene is saved and the toggle is enabled, run scene analysis
    [InitializeOnLoad]
    public static class WingmanSceneSaveListener
    {
        private const string AutoAnalyzeOnSaveKey = "MagicAIWingman_AutoSceneAnalyzeOnSave";

        static WingmanSceneSaveListener()
        {
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            EditorSceneManager.sceneSaved += OnSceneSaved;
        }

        private static void OnSceneSaved(Scene scene)
        {
            if (!EditorPrefs.GetBool(AutoAnalyzeOnSaveKey, false)) return;
            // Only analyze the active scene to keep it fast and predictable
            var active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == scene.path)
            {
                // Run immediately after save
                SceneIntelligenceGatherer.GatherSceneAnalysis(true);
            }
        }
    }
}


