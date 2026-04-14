using Hamster.AR;
using UnityEngine;

namespace Hamster.UI
{
    // 
    /// Drives the in-game HUD state machine:
    ///   Scanning  -> surface not yet found, show scanning instructions.
    ///   Placement -> surface found, waiting for the player to tap and place the level.
    ///   Gameplay  -> level placed, show the interaction controls.
    
    public class GameHUD : MonoBehaviour
    {
        [SerializeField] private ARPlacementManager placementManager;

        [Header("Panels")]
        [SerializeField] private GameObject scanningPanel;
        [SerializeField] private GameObject placementPanel;
        [SerializeField] private GameObject gameplayPanel;

        // 
        /// The RectTransform of GameplayPanel. Used by runtime UI systems (e.g. TutorialController)
        /// that need to inject overlay elements into the gameplay HUD layer.
        
        public RectTransform GameplayPanelRect => gameplayPanel != null
            ? gameplayPanel.GetComponent<RectTransform>()
            : null;

        // Singleton-style accessor. Valid after Awake on GameHUD.
        public static GameHUD Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            ShowScanning();
        }

        private void OnEnable()
        {
            placementManager.OnSurfaceFound += HandleSurfaceFound;
            placementManager.OnLevelPlaced += HandleLevelPlaced;
        }

        private void OnDisable()
        {
            placementManager.OnSurfaceFound -= HandleSurfaceFound;
            placementManager.OnLevelPlaced -= HandleLevelPlaced;
        }

        private void HandleSurfaceFound() => ShowPlacement();
        private void HandleLevelPlaced() => ShowGameplay();

        // Shows the scanning instructions panel.
        public void ShowScanning()
        {
            scanningPanel.SetActive(true);
            placementPanel.SetActive(false);
            gameplayPanel.SetActive(false);
        }

        // Shows the surface-found / tap-to-place panel.
        public void ShowPlacement()
        {
            scanningPanel.SetActive(false);
            placementPanel.SetActive(true);
            gameplayPanel.SetActive(false);
        }

        // Shows the gameplay HUD (cursor, interaction button, menu).
        public void ShowGameplay()
        {
            scanningPanel.SetActive(false);
            placementPanel.SetActive(false);
            gameplayPanel.SetActive(true);
        }
    }
}
