using UnityEditor;
using UnityEngine;

namespace AirCade.SceneIntelligence
{
    // 
    /// Automatically stops and exports the minimal runtime logger when exiting Play Mode.
    
    [InitializeOnLoad]
    internal static class RuntimeMinimalLoggerAutoStopHook
    {
        static RuntimeMinimalLoggerAutoStopHook()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode)
            {
                return;
            }

            if (PlayerPrefs.GetInt("MagicAIWingman_RuntimeAutoStop_Min", 0) != 1)
            {
                return;
            }

            if (!RuntimeMinimalLogger.IsActive())
            {
                return;
            }

            RuntimeMinimalLogger.StopAndExport();
        }
    }
}
