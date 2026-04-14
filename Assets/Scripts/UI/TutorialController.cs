using System.Collections;
using Hamster.AR;
using Hamster.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Drives the three-step tutorial tooltip sequence for level 1-1.
    ///
    /// Step 1 — Grab the block:
    ///   Shown 0.5 s after the level becomes active, positioned above Block_C.
    ///   Dismissed the instant the player picks up the block.
    ///
    /// Step 2 — Place the block:
    ///   Shown the instant the block is picked up, positioned above Block_C.
    ///   Dismissed when the block is dropped and the path from Start → End becomes
    ///   complete (PathGrid.OnPathStateChanged fires with true).
    ///
    /// Step 3 — Interact with the AI:
    ///   Shown when the path is first completed (and the block has been dropped),
    ///   positioned above the AICharacter.
    ///   Dismissed when the player triggers AICharacterInteraction.OnAction.
    ///
    /// The tooltip panel is created at runtime inside GameplayPanel so it sits
    /// on top of all other gameplay UI without requiring a prefab or scene reference.
    ///
    /// Attach this component to the root of the level1-1 prefab and assign
    /// the required references in the Inspector.
    
    public class TutorialController : MonoBehaviour
    {
        // ── Inspector fields ──────────────────────────────────────────────────

        [Tooltip("The single moveable block in this level.")]
        [SerializeField] private PushableObject block;

        [Tooltip("The AI character the player must interact with at the end.")]
        [SerializeField] private AICharacterInteraction aiInteraction;

        [Tooltip("The PathGrid that tracks whether the path is complete.")]
        [SerializeField] private PathGrid pathGrid;

        [Tooltip("Delay in seconds after the level is placed before the first tooltip appears.")]
        [SerializeField] private float initialDelay = 0.5f;

        private const string MessageGrab =
            "Move your phone towards the block like you're going to pick it up. " +
            "Then touch and hold the action button at the bottom to grab it.";

        private const string MessagePlace =
            "Move your phone around to place the block. " +
            "Try to connect the starting stone to the end stone.";

        private const string MessageAI =
            "Great! Now move the cursor over Hammy and " +
            "press the action button to tell him to start moving.";

        // ── Runtime state ─────────────────────────────────────────────────────

        private WorldTooltip  _tooltip;
        private RectTransform _uiParent;
        private bool          _blockPickedUp;
        private bool          _blockDroppedWithPath;

        private bool _step1Done;
        private bool _step2Done;
        private bool _step3Done;

        // ── Lifecycle ─────────────────────────────────────────────────────────

        private void Start()
        {
            Debug.Log($"[TutorialController] Start(). block={block}, aiInteraction={aiInteraction}, pathGrid={pathGrid}");

            if (block == null || aiInteraction == null || pathGrid == null)
            {
                Debug.LogError("[TutorialController] Missing required references. Tooltips will not show.");
                return;
            }

            block.OnPickedUp                += HandleBlockPickedUp;
            block.OnDropped                 += HandleBlockDropped;
            pathGrid.OnPathStateChanged     += HandlePathStateChanged;
            aiInteraction.OnActionTriggered += HandleAIActionTriggered;

            // Defer UI setup until the AR level is placed and GameplayPanel is active.
            ARPlacementManager placement = Object.FindFirstObjectByType<ARPlacementManager>();
            Debug.Log($"[TutorialController] ARPlacementManager found: {placement != null}. LevelPlaced: {placement?.LevelPlaced}");

            if (placement != null && placement.LevelPlaced)
            {
                Debug.Log("[TutorialController] Level already placed — initialising tooltip UI immediately.");
                StartCoroutine(InitTooltipUI());
            }
            else if (placement != null)
            {
                Debug.Log("[TutorialController] Waiting for OnLevelPlaced event.");
                placement.OnLevelPlaced += OnLevelPlaced;
            }
            else
            {
                Debug.Log("[TutorialController] No ARPlacementManager — editor fallback, initialising tooltip UI immediately.");
                StartCoroutine(InitTooltipUI());
            }
        }

        private void OnDestroy()
        {
            ARPlacementManager placement = Object.FindFirstObjectByType<ARPlacementManager>();
            if (placement != null)
                placement.OnLevelPlaced -= OnLevelPlaced;

            if (block != null)
            {
                block.OnPickedUp -= HandleBlockPickedUp;
                block.OnDropped  -= HandleBlockDropped;
            }

            if (pathGrid != null)
                pathGrid.OnPathStateChanged -= HandlePathStateChanged;

            if (aiInteraction != null)
                aiInteraction.OnActionTriggered -= HandleAIActionTriggered;

            // Destroy the standalone tooltip canvas if it was created.
            if (_uiParent != null)
            {
                Debug.Log("[TutorialController] Destroying tooltip canvas.");
                Destroy(_uiParent.gameObject);
            }
        }

        // ── Placement callback ────────────────────────────────────────────────

        private void OnLevelPlaced()
        {
            Debug.Log("[TutorialController] OnLevelPlaced fired — initialising tooltip UI.");
            ARPlacementManager placement = Object.FindFirstObjectByType<ARPlacementManager>();
            if (placement != null)
                placement.OnLevelPlaced -= OnLevelPlaced;

            StartCoroutine(InitTooltipUI());
        }

        // ── UI initialisation ─────────────────────────────────────────────────

        private IEnumerator InitTooltipUI()
        {
            Debug.Log("[TutorialController] InitTooltipUI — creating standalone tooltip canvas.");

            // Wait one frame for the scene to fully settle.
            yield return null;

            // Create a dedicated ScreenSpaceOverlay Canvas for the tooltip.
            // This is completely independent of GameHUD and GameplayPanel —
            // no scene hierarchy dependency, no timing issues, always on top.
            GameObject canvasGo = new GameObject("TutorialTooltipCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler       = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode        = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight  = 0.7f;

            _uiParent = canvasGo.GetComponent<RectTransform>();
            Debug.Log($"[TutorialController] Tooltip canvas created. Screen={Screen.width}x{Screen.height}");

            _tooltip = WorldTooltip.Create(_uiParent, MessageGrab, block.transform);

            yield return new WaitForSeconds(initialDelay);

            if (!_step1Done)
            {
                Debug.Log("[TutorialController] Showing step 1 tooltip.");
                _tooltip.Show();
            }
            else
            {
                Debug.Log("[TutorialController] Step 1 already done before delay elapsed — skipping show.");
            }
        }

        // ── Event handlers ────────────────────────────────────────────────────

        private void HandleBlockPickedUp()
        {
            Debug.Log($"[TutorialController] HandleBlockPickedUp. _step1Done={_step1Done} _tooltip={(object)_tooltip ?? "null"}");
            _blockPickedUp = true;

            if (_step1Done || _tooltip == null) return;
            _step1Done = true;

            _tooltip.Hide();
            StartCoroutine(ShowStep2AfterHide());
        }

        private IEnumerator ShowStep2AfterHide()
        {
            Debug.Log("[TutorialController] ShowStep2AfterHide — waiting 0.3s.");
            yield return new WaitForSeconds(0.3f);

            if (_step2Done) yield break;
            Debug.Log("[TutorialController] Showing step 2 tooltip.");
            _tooltip.SetMessage(MessagePlace);
            _tooltip.Show();
        }

        private void HandleBlockDropped()
        {
            Debug.Log($"[TutorialController] HandleBlockDropped. _blockDroppedWithPath={_blockDroppedWithPath} _step2Done={_step2Done}");
            _blockPickedUp = false;

            if (_blockDroppedWithPath && !_step2Done)
                AdvanceToStep3();
        }

        private void HandlePathStateChanged(bool isComplete)
        {
            Debug.Log($"[TutorialController] HandlePathStateChanged: isComplete={isComplete} _step2Done={_step2Done} _blockPickedUp={_blockPickedUp}");
            if (!isComplete || _step2Done) return;

            if (!_blockPickedUp)
                AdvanceToStep3();
            else
                _blockDroppedWithPath = true;
        }

        private void AdvanceToStep3()
        {
            Debug.Log("[TutorialController] AdvanceToStep3.");
            if (_step2Done || _tooltip == null) return;
            _step2Done = true;

            _tooltip.Hide();
            StartCoroutine(ShowStep3AfterHide());
        }

        private IEnumerator ShowStep3AfterHide()
        {
            Debug.Log("[TutorialController] ShowStep3AfterHide — waiting 0.3s.");
            yield return new WaitForSeconds(0.3f);

            if (_step3Done) yield break;
            Debug.Log("[TutorialController] Showing step 3 tooltip.");
            _tooltip.SetWorldTarget(aiInteraction.transform);
            _tooltip.SetMessage(MessageAI);
            _tooltip.Show();
        }

        private void HandleAIActionTriggered()
        {
            Debug.Log("[TutorialController] HandleAIActionTriggered — hiding step 3 tooltip.");
            if (_step3Done || _tooltip == null) return;
            _step3Done = true;

            _tooltip.Hide();
        }
    }
}
