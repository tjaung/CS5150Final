using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hamster.Levels
{
    // Manages level completion state using PlayerPrefs.
    // Completion is keyed by level name so it is stable across level reordering.
    public static class GameProgress
    {
        private const string CompletedLevelsKey = "CompletedLevels";

        // Marks the level with the given name as completed.
        public static void SetLevelCompleted(string levelName)
        {
            HashSet<string> ids = LoadIds();
            if (ids.Add(levelName))
            {
                PlayerPrefs.SetString(CompletedLevelsKey, string.Join(",", ids));
                PlayerPrefs.Save();
            }
        }

        // Returns true if the level with the given name has been completed.
        public static bool IsLevelCompleted(string levelName)
            => LoadIds().Contains(levelName);

        // Wipes all saved progress.
        public static void ResetProgress()
        {
            PlayerPrefs.DeleteKey(CompletedLevelsKey);
            PlayerPrefs.Save();
        }

        private static HashSet<string> LoadIds()
        {
            string raw = PlayerPrefs.GetString(CompletedLevelsKey, "");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
                ids.Add(id);
            return ids;
        }
    }
}
