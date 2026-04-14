using Hamster.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Controls the main menu panel, wiring Play and Level Select buttons.
    
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject levelSelectPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button levelSelectButton;

        private void Awake()
        {
            playButton.onClick.AddListener(OnPlayClicked);
            levelSelectButton.onClick.AddListener(OnLevelSelectClicked);
        }

        private void Start()
        {
            ShowMainMenu();
        }

        private void OnDestroy()
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
            levelSelectButton.onClick.RemoveListener(OnLevelSelectClicked);
        }

        private void OnPlayClicked()
        {
            LevelConfig target = levelDatabase.GetFirstUncompletedLevel();
            int index = levelDatabase.IndexOf(target);
            index = Mathf.Clamp(index, 0, levelDatabase.levels.Length - 1);
            LevelLoader.LoadLevel(index);
        }

        private void OnLevelSelectClicked()
        {
            ShowLevelSelect();
        }

        // 
        /// Shows the main menu panel and hides the level select panel.
        
        public void ShowMainMenu()
        {
            mainMenuPanel.SetActive(true);
            levelSelectPanel.SetActive(false);
        }

        // 
        /// Shows the level select panel and hides the main menu panel.
        
        public void ShowLevelSelect()
        {
            mainMenuPanel.SetActive(false);
            levelSelectPanel.SetActive(true);
        }
    }
}
