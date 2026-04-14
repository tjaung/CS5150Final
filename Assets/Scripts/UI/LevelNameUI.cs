using Hamster.Levels;
using TMPro;
using UnityEngine;

namespace Hamster.UI
{
    // 
    /// Displays the current level's name in the top bar.
    /// Reads the selected level index from LevelLoader and looks up the
    /// matching LevelConfig in LevelDatabase. Attach alongside other
    /// UI managers on GameManager.
    
    public class LevelNameUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase      levelDatabase;
        [SerializeField] private TextMeshProUGUI    levelNameText;

        private void Start()
        {
            Refresh();
        }

        // Re-reads the current level from LevelLoader and updates the label.
        public void Refresh()
        {
            if (levelNameText == null || levelDatabase == null)
                return;

            int         index  = LevelLoader.GetSelectedLevelIndex();
            LevelConfig config = levelDatabase.GetConfig(index);
            levelNameText.text = config != null ? config.levelName : string.Empty;
        }
    }
}
