using UnityEngine;

namespace Hamster.Levels
{
    // 
    /// Configures the physical dimensions of the AR play area and the scale
    /// applied to LevelRoot. Adjust uniformScale until the level fits the
    /// desired tabletop footprint on your target surface.
    
    [CreateAssetMenu(fileName = "PlayAreaSettings", menuName = "Hamster/Play Area Settings")]
    public class PlayAreaSettings : ScriptableObject
    {
        [Header("Physical Dimensions (reference)")]
        [Tooltip("Target width of the play area in meters. Default ~1 foot.")]
        public float width = 0.305f;

        [Tooltip("Target depth of the play area in meters. Default ~8 inches.")]
        public float depth = 0.203f;

        [Header("AR Scale")]
        [Tooltip("Uniform scale applied to LevelRoot in AR space. Increase to make the level larger. " +
                 "Adjust this live in Play Mode until the play area matches the target physical size.")]
        public float uniformScale = 0.05f;

        [Header("Out of Bounds")]
        [Tooltip("Seconds after leaving the play area before a grabbable object resets to its original position.")]
        public float outOfBoundsResetDelay = 1.5f;

        // Returns the computed LevelRoot localScale from uniformScale.
        public Vector3 LevelScale => Vector3.one * uniformScale;
    }
}
