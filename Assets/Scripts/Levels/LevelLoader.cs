using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;

namespace Hamster.Levels
{
    // 
    /// Handles scene transitions and passes the selected level index into the game scene.
    ///
    /// When the AR session is already live (i.e. going from one level to the next inside the
    /// same session), use <see cref="LoadLevelInPlace"/> instead of <see cref="LoadLevel"/> so
    /// the scene is NOT reloaded and the existing AR placement pose is preserved.
    
    public static class LevelLoader
    {
        private const string GameSceneName          = "SampleScene";
        private const string MainMenuSceneName      = "MainMenu";
        private const string SelectedLevelIndexKey  = "SelectedLevelIndex";

        // ── In-place level swap ───────────────────────────────────────────────

        // 
        /// Raised when the next level should be loaded without reloading the scene.
        /// Subscribers (e.g. <see cref="GameStateManager"/>) swap the level prefab in place.
        
        public static event Action<int> OnLoadLevelInPlace;

        // 
        /// Switches to <paramref name="levelIndex"/> while keeping the AR session and current
        /// placement pose alive. Fires <see cref="OnLoadLevelInPlace"/> instead of reloading the scene.
        
        public static void LoadLevelInPlace(int levelIndex)
        {
            PlayerPrefs.SetInt(SelectedLevelIndexKey, levelIndex);
            OnLoadLevelInPlace?.Invoke(levelIndex);
        }

        // ── Full scene load (first entry / return from main menu) ─────────────

        // 
        /// Stores the level index and reloads the game scene from scratch.
        /// Use this only when entering the game scene for the first time or returning from the menu.
        
        public static void LoadLevel(int levelIndex)
        {
            PlayerPrefs.SetInt(SelectedLevelIndexKey, levelIndex);
            SceneManager.LoadScene(GameSceneName);
        }

        // Returns the level index that was set before entering the game scene.
        public static int GetSelectedLevelIndex()
        {
            return PlayerPrefs.GetInt(SelectedLevelIndexKey, 0);
        }

        // 
        /// Resets the AR session (if one is active) then returns to the main menu.
        /// Resetting before the scene unloads prevents the subsystem from being
        /// left in a stale state, which would cause a black camera feed on re-entry.
        
        public static void LoadMainMenu()
        {
            ARSession session = UnityEngine.Object.FindFirstObjectByType<ARSession>();
            if (session != null)
                session.Reset();

            SceneManager.LoadScene(MainMenuSceneName);
        }
    }
}
