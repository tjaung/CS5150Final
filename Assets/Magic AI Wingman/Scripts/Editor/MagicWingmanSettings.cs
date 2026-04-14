using UnityEditor;

namespace AirCade.Editor
{
    // Settings class retained (without menu) in case we reintroduce toggles later.
    public static class MagicWingmanSettings
    {
        private const string EnabledKey = "MagicAIWingman_Enabled";

        public static bool IsEnabled()
        {
            // Currently unused; always return true so future checks don't block features.
            return true;
        }
    }
}


