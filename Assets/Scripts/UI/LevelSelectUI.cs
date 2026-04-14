using Hamster.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Populates the level select panel with one button per level from the LevelDatabase.
    /// Refreshes each time the panel becomes active.
    
    public class LevelSelectUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private LevelButtonUI levelButtonPrefab;
        [SerializeField] private Transform buttonContainer;
        [SerializeField] private Button backButton;
        [SerializeField] private MainMenuUI mainMenuUI;

        private void Awake()
        {
            backButton.onClick.AddListener(OnBackClicked);
        }

        private void OnDestroy()
        {
            backButton.onClick.RemoveListener(OnBackClicked);
        }

        private void OnEnable()
        {
            PopulateLevelButtons();
        }

        private void PopulateLevelButtons()
        {
            foreach (Transform child in buttonContainer)
                Destroy(child.gameObject);

            for (int i = 0; i < levelDatabase.levels.Length; i++)
            {
                LevelConfig config    = levelDatabase.levels[i];
                bool        completed = config.isCompleted;
                bool        unlocked  = levelDatabase.IsLevelUnlocked(config);
                LevelButtonUI button  = Instantiate(levelButtonPrefab, buttonContainer);
                int levelIndex        = i;
                button.Setup(config, levelIndex, completed, unlocked,
                    () => LevelLoader.LoadLevel(levelIndex));
            }
        }

        private void OnBackClicked()
        {
            mainMenuUI.ShowMainMenu();
        }
    }
}
