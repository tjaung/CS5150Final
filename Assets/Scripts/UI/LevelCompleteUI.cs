using Hamster.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Overlay shown when the AI character reaches the EndStone.
    /// Marks level progress by name and uses the LevelConfig.nextLevel reference
    /// so the Next Level button always loads the correct follow-up level.
    /// Show() is called by AICharacter when the goal is reached.
    
    public class LevelCompleteUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private GameObject    overlay;
        [SerializeField] private Button        nextLevelButton;
        [SerializeField] private Button        playAgainButton;
        [SerializeField] private Button        mainMenuButton;

        private void Awake()
        {
            overlay.SetActive(false);
            nextLevelButton.onClick.AddListener(OnNextLevel);
            playAgainButton.onClick.AddListener(OnPlayAgain);
            mainMenuButton.onClick.AddListener(OnMainMenu);
        }

        private void OnDestroy()
        {
            nextLevelButton.onClick.RemoveListener(OnNextLevel);
            playAgainButton.onClick.RemoveListener(OnPlayAgain);
            mainMenuButton.onClick.RemoveListener(OnMainMenu);
        }

        // 
        /// Saves level progress and shows the overlay.
        /// Called by AICharacter when the EndStone is reached.
        
        public void Show()
        {
            int          currentIndex  = LevelLoader.GetSelectedLevelIndex();
            LevelConfig  currentConfig = levelDatabase?.GetConfig(currentIndex);

            if (currentConfig != null)
            {
                currentConfig.isCompleted = true;
                GameProgress.SetLevelCompleted(currentConfig.levelName);
                levelDatabase.InitializeCompletionState();
            }

            nextLevelButton.interactable = currentConfig?.nextLevel != null;
            overlay.SetActive(true);
        }

        private void OnNextLevel()
        {
            int         currentIndex  = LevelLoader.GetSelectedLevelIndex();
            LevelConfig currentConfig = levelDatabase?.GetConfig(currentIndex);
            LevelConfig next          = currentConfig?.nextLevel;

            if (next != null && levelDatabase != null)
            {
                int nextIndex = levelDatabase.IndexOf(next);
                if (nextIndex >= 0)
                {
                    overlay.SetActive(false);

                    // Use in-place swap — keeps the AR session and current placement
                    // pose alive so the player doesn't have to re-scan between levels.
                    LevelLoader.LoadLevelInPlace(nextIndex);
                    return;
                }
            }
        }

        private void OnPlayAgain()
        {
            overlay.SetActive(false);
            LevelLoader.LoadLevelInPlace(LevelLoader.GetSelectedLevelIndex());
        }

        private void OnMainMenu()
        {
            LevelLoader.LoadMainMenu();
        }
    }
}
