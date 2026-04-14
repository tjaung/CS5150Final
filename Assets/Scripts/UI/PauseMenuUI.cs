using Hamster.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Controls the pause menu overlay (Resume / Restart / Quit).
    /// Toggle visibility via the menu button in the gameplay HUD.
    
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject overlay;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button quitButton;

        private void Awake()
        {
            overlay.SetActive(false);
            menuButton.onClick.AddListener(OpenMenu);
            resumeButton.onClick.AddListener(Resume);
            restartButton.onClick.AddListener(Restart);
            quitButton.onClick.AddListener(Quit);
        }

        private void OnDestroy()
        {
            menuButton.onClick.RemoveListener(OpenMenu);
            resumeButton.onClick.RemoveListener(Resume);
            restartButton.onClick.RemoveListener(Restart);
            quitButton.onClick.RemoveListener(Quit);
        }

        // Opens the pause menu overlay.
        public void OpenMenu() => overlay.SetActive(true);

        // Closes the pause menu overlay.
        public void Resume() => overlay.SetActive(false);

        // Reloads the current game scene.
        public void Restart() => LevelLoader.LoadLevel(LevelLoader.GetSelectedLevelIndex());

        // Returns to the main menu.
        public void Quit() => LevelLoader.LoadMainMenu();
    }
}
