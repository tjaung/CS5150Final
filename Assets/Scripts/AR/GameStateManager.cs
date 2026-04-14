using Hamster.AR;
using Hamster.Gameplay;
using Hamster.Levels;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hamster.Game
{
    // manages the two gameplay phases:
    //   Placement - interaction button places the level onto the detected surface
    //   Gameplay  - interaction button triggers the player action
    // also shows a status label hinting the player what to do.
    public class GameStateManager : MonoBehaviour
    {
        [SerializeField] private ARPlacementManager placementManager;
        [SerializeField] private InteractionManager interactionManager;
        [SerializeField] private LevelBuilder       levelBuilder;

        [Header("Interaction Button")]
        [SerializeField] private Button interactionButton;
        [SerializeField] private TextMeshProUGUI interactionLabel;

        [Header("Status Label")]
        [SerializeField] private TextMeshProUGUI statusLabel;

        private const string StatusScanning = "Scan a flat surface to begin";
        private const string StatusReady    = "Tap to place the level";
        private const string StatusPlaced   = "";

        private bool _levelPlaced;

        private void Awake()
        {
            interactionButton.interactable = false;
            SetStatus(StatusScanning);

            if (interactionLabel != null)
                interactionLabel.text = "Place";

            if (interactionManager != null)
                interactionManager.enabled = false;
        }

        private void OnEnable()
        {
            placementManager.OnSurfaceFound += HandleSurfaceFound;
            placementManager.OnLevelPlaced  += HandleLevelPlaced;
            interactionButton.onClick.AddListener(OnInteractionPressed);
            LevelLoader.OnLoadLevelInPlace   += HandleLoadLevelInPlace;

            var trigger = interactionButton.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();

            var pressEntry = new UnityEngine.EventSystems.EventTrigger.Entry
                { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
            pressEntry.callback.AddListener(_ => OnInteractionDown());
            trigger.triggers.Add(pressEntry);

            var releaseEntry = new UnityEngine.EventSystems.EventTrigger.Entry
                { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
            releaseEntry.callback.AddListener(_ => OnInteractionUp());
            trigger.triggers.Add(releaseEntry);
        }

        private void OnDisable()
        {
            placementManager.OnSurfaceFound -= HandleSurfaceFound;
            placementManager.OnLevelPlaced  -= HandleLevelPlaced;
            interactionButton.onClick.RemoveListener(OnInteractionPressed);
            LevelLoader.OnLoadLevelInPlace   -= HandleLoadLevelInPlace;

            var trigger = interactionButton.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger != null)
                Destroy(trigger);
        }

        private void HandleSurfaceFound()
        {
            interactionButton.interactable = true;
            SetStatus(StatusReady);
        }

        private void HandleLevelPlaced()
        {
            _levelPlaced = true;
            SetStatus(StatusPlaced);

            if (interactionLabel != null)
                interactionLabel.text = "Act";

            if (interactionManager != null)
                interactionManager.enabled = true;
        }

        // swaps the level prefab in place without restarting AR scanning or placement
        // AR pose is already locked, so skip straight to gameplay state
        private void HandleLoadLevelInPlace(int levelIndex)
        {
            if (levelBuilder == null)
            {
                Debug.LogError("[GameStateManager] LevelBuilder reference missing — cannot swap level in place.");
                return;
            }

            // Disable InteractionManager BEFORE the swap so its Update() cant
            // recapture a reference to an old object after ClearState() but before
            // Destroy() actually removes the previous level (Destroy is end-of-frame)
            if (interactionManager != null)
                interactionManager.enabled = false;

            interactionManager?.ClearState();
            levelBuilder.BuildLevel();

            // Reenable once the new level is live.
            if (interactionManager != null)
                interactionManager.enabled = true;

            if (!_levelPlaced)
            {
                _levelPlaced = true;
                SetStatus(StatusPlaced);

                if (interactionLabel != null)
                    interactionLabel.text = "Act";
            }
        }

        [Header("Rotation Joystick")]
        [Tooltip("Pixel distance from the press origin the thumb must travel before rotation begins.")]
        [SerializeField] private float rotationStartPixels = 40f;

        [Tooltip("Pixel distance from the press origin that maps to maximum rotation speed. " +
                 "Must be greater than rotationStartPixels.")]
        [SerializeField] private float joystickMaxRadius = 80f;

        private bool    _grabHeld;
        private Vector2 _dragOrigin;

        private void Update()
        {
            if (!_levelPlaced || !_grabHeld || interactionManager == null) return;

            interactionManager.OnGrabHeld();

            // Compute joystick vector from the drag displacement relative to the
            // screen position where the player first pressed the button.
            Vector2 currentPos   = Pointer.current?.position.ReadValue() ?? _dragOrigin;
            Vector2 displacement = currentPos - _dragOrigin;
            float   radius       = displacement.magnitude;

            // No rotation until the thumb crosses the start threshold.
            // Past that, ramp from 0 to 1 linearly up to joystickMaxRadius.
            if (radius > rotationStartPixels)
            {
                float activeRange    = Mathf.Max(joystickMaxRadius - rotationStartPixels, 0.001f);
                float remapped       = Mathf.Clamp01((radius - rotationStartPixels) / activeRange);
                Vector2 joystickAxis = (displacement / radius) * remapped;
                interactionManager.ApplyRotationJoystick(joystickAxis);
            }
        }

        private void OnInteractionDown()
        {
            if (!_levelPlaced) return;
            _grabHeld   = true;
            _dragOrigin = Pointer.current?.position.ReadValue() ?? Vector2.zero;
            interactionManager?.OnGrabPressed();
        }

        private void OnInteractionUp()
        {
            _grabHeld = false;
            interactionManager?.OnGrabReleased();
        }

        private void OnInteractionPressed()
        {
            if (!_levelPlaced)
                placementManager.TryPlace();
        }

        private void SetStatus(string message)
        {
            if (statusLabel != null)
                statusLabel.text = message;
        }
    }
}
