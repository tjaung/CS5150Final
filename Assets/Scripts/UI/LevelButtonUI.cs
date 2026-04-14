using System;
using Hamster.Levels;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Represents a single level entry in the level select panel.
    /// Displays the level name, completion state, and lock state.
    
    public class LevelButtonUI : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TextMeshProUGUI levelNameText;
        [SerializeField] private GameObject completedIndicator;
        [SerializeField] private GameObject lockedOverlay;

        // 
        /// Configures this button for the given level.
        
        public void Setup(LevelConfig config, int index, bool isCompleted, bool isUnlocked, Action onClicked)
        {
            levelNameText.text = isUnlocked ? $"Level {index + 1}\n{config.levelName}" : "Locked";
            completedIndicator.SetActive(isCompleted);
            lockedOverlay.SetActive(!isUnlocked);
            button.interactable = isUnlocked;
            button.onClick.AddListener(() => onClicked());
        }

        private void OnDestroy()
        {
            button.onClick.RemoveAllListeners();
        }
    }
}
