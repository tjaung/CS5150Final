using UnityEngine;

namespace Hamster.Levels
{
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "Hamster/Level Config")]
    public class LevelConfig : ScriptableObject
    {
        [Header("Metadata")]
        [SerializeField] public string levelName;
        [SerializeField] public string description;
        [SerializeField] public int difficulty;
        [SerializeField] public Sprite thumbnail;

        [Header("Level Content")]
        [Tooltip("Prefab containing this level's full spatial layout.")]
        [SerializeField] public GameObject levelPrefab;

        [Header("Navigation")]
        [Tooltip("The level that follows this one. Used by the Next Level button.")]
        [SerializeField] public LevelConfig nextLevel;

        [Tooltip("The level that precedes this one. Used to determine unlock state.")]
        [SerializeField] public LevelConfig previousLevel;

        // True if the player has completed this level.
        // Populated at runtime by LevelDatabase.InitializeCompletionState() —
        // not stored here; PlayerPrefs is the authoritative source.
        [HideInInspector] public bool isCompleted;
    }
}
