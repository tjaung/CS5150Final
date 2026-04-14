using UnityEngine;

namespace Hamster.Levels
{
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "Hamster/Level Database")]
    public class LevelDatabase : ScriptableObject
    {
        [SerializeField] public LevelConfig[] levels;

        // 
        // Called by Unity when the asset is loaded into memory (both in Editor and at runtime).
        // Syncs each LevelConfig's isCompleted flag from PlayerPrefs so scripts can read it directly.
        
        private void OnEnable() => InitializeCompletionState();

        // 
        // Re-reads completion state from PlayerPrefs and applies it to every LevelConfig.
        // Call this after saving new progress to keep configs up to date.
        
        public void InitializeCompletionState()
        {
            if (levels == null) return;
            foreach (LevelConfig config in levels)
                if (config != null)
                    config.isCompleted = GameProgress.IsLevelCompleted(config.levelName);
        }

        // Returns the LevelConfig at the given index, or null if out of range.
        public LevelConfig GetConfig(int index)
            => (levels != null && index >= 0 && index < levels.Length) ? levels[index] : null;

        // Returns the index of the given config in the levels array, or -1 if not found.
        public int IndexOf(LevelConfig config)
            => config == null ? -1 : System.Array.IndexOf(levels, config);

        // 
        // Returns the first LevelConfig where isCompleted is false.
        // Falls back to the last level if all are complete.
        
        public LevelConfig GetFirstUncompletedLevel()
        {
            if (levels == null || levels.Length == 0) return null;
            foreach (LevelConfig config in levels)
                if (config != null && !config.isCompleted) return config;
            return levels[levels.Length - 1];
        }

        // 
        // Returns true if the given level is playable: either it has no previous level,
        // or its previous level is marked as completed.
        
        public bool IsLevelUnlocked(LevelConfig config)
        {
            if (config == null) return false;
            return config.previousLevel == null || config.previousLevel.isCompleted;
        }
    }
}
