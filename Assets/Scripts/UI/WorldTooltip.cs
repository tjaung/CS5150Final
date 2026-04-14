using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// A screen-space tooltip panel that tracks a world-space target transform
    /// every frame via Camera.WorldToScreenPoint.
    ///
    /// Styling: white background with a black outline (Outline BaseMeshEffect),
    /// black TMP text. Height is driven by a VerticalLayoutGroup + ContentSizeFitter
    /// on the root so the panel auto-sizes without fighting the positioning code.
    ///
    /// Fade in / fade out uses a CanvasGroup.
    /// Create via WorldTooltip.Create() — no prefab required.
    
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class WorldTooltip : MonoBehaviour
    {
        // ── Configuration ─────────────────────────────────────────────────────

        private const float FadeDuration  = 0.25f;
        private const float TooltipWidth  = 550f;
        private const float PaddingH      = 28f;
        private const float PaddingV      = 20f;
        private const float FontSizeValue = 36f;
        private const float OffsetY       = 120f;  // screen-space pixels above the world target

        // ── Internal references ───────────────────────────────────────────────

        private RectTransform _rectTransform;
        private CanvasGroup   _canvasGroup;
        private Transform     _worldTarget;
        private Camera        _camera;

        // ── Factory ───────────────────────────────────────────────────────────

        // 
        /// Builds the tooltip panel hierarchy at runtime and returns the controller.
        /// The panel starts hidden and must be shown via <see cref="Show"/>.
        
        public static WorldTooltip Create(RectTransform parent, string message, Transform worldTarget)
        {
            Debug.Log($"[WorldTooltip] Create() — parent='{parent?.name}' target='{worldTarget?.name}' message='{message}'");

            // ── Root ─────────────────────────────────────────────────────────
            GameObject root = new GameObject("Tooltip");
            root.transform.SetParent(parent, false);

            // Anchor at canvas CENTER so anchoredPosition matches the local-space
            // coordinates returned by ScreenPointToLocalPointInRectangle directly.
            // Pivot bottom-center so the panel floats above the tracked point.
            RectTransform rootRt = root.AddComponent<RectTransform>();
            rootRt.anchorMin         = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax         = new Vector2(0.5f, 0.5f);
            rootRt.pivot             = new Vector2(0.5f, 0f);
            rootRt.anchoredPosition  = Vector2.zero;
            rootRt.sizeDelta         = new Vector2(TooltipWidth, 10f); // height overridden by fitter

            // White background.
            Image bg       = root.AddComponent<Image>();
            bg.color         = Color.white;
            bg.raycastTarget = false;

            // Black outline.
            UnityEngine.UI.Outline outline = root.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor    = Color.black;
            outline.effectDistance = new Vector2(3f, -3f);

            // CanvasGroup for fading.
            CanvasGroup cg    = root.AddComponent<CanvasGroup>();
            cg.alpha           = 0f;
            cg.blocksRaycasts  = false;
            cg.interactable    = false;

            // VerticalLayoutGroup controls child sizing; ContentSizeFitter adjusts
            // the root height to match the children's preferred height.
            VerticalLayoutGroup vlg = root.AddComponent<VerticalLayoutGroup>();
            vlg.padding              = new RectOffset((int)PaddingH, (int)PaddingH, (int)PaddingV, (int)PaddingV);
            vlg.childAlignment       = TextAnchor.MiddleCenter;
            vlg.childControlWidth    = true;
            vlg.childControlHeight   = true;
            vlg.childForceExpandWidth  = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = root.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // ── Text child ───────────────────────────────────────────────────
            GameObject textGo = new GameObject("Text");
            textGo.transform.SetParent(root.transform, false);

            TextMeshProUGUI tmp    = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text               = message;
            tmp.fontSize           = FontSizeValue;
            tmp.color              = Color.black;
            tmp.alignment          = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = true;
            tmp.raycastTarget      = false;

            // LayoutElement gives the layout group a concrete preferred size to work with.
            LayoutElement le  = textGo.AddComponent<LayoutElement>();
            le.preferredWidth = TooltipWidth - PaddingH * 2f;
            le.flexibleHeight = 1f;

            // ── Controller ───────────────────────────────────────────────────
            WorldTooltip tooltip   = root.AddComponent<WorldTooltip>();
            tooltip._rectTransform = rootRt;
            tooltip._canvasGroup   = cg;
            tooltip._worldTarget   = worldTarget;
            tooltip._camera        = Camera.main;

            Debug.Log($"[WorldTooltip] Panel built. Camera={(Camera.main != null ? Camera.main.name : "NULL")}");

            root.SetActive(false);
            return tooltip;
        }

        // ── Public API ────────────────────────────────────────────────────────

        // Replaces the displayed text without changing visibility.
        public void SetMessage(string message)
        {
            TextMeshProUGUI tmp = GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = message;
                Debug.Log($"[WorldTooltip] SetMessage → '{message}'");
            }
            else
            {
                Debug.LogWarning("[WorldTooltip] SetMessage: TMP child not found.");
            }
        }

        // Retargets the tooltip to track a different world transform.
        public void SetWorldTarget(Transform newTarget)
        {
            Debug.Log($"[WorldTooltip] SetWorldTarget → '{newTarget?.name}'");
            _worldTarget = newTarget;
        }

        // Activates the panel and fades it in.
        public void Show()
        {
            Debug.Log($"[WorldTooltip] Show(). active={gameObject.activeSelf} parent='{transform.parent?.name}' camera={(_camera != null ? _camera.name : "NULL")} target='{_worldTarget?.name}'");
            gameObject.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Fade(0f, 1f));
        }

        // Fades the panel out then deactivates it.
        public void Hide()
        {
            if (!gameObject.activeSelf)
            {
                Debug.Log("[WorldTooltip] Hide() skipped — already inactive.");
                return;
            }
            Debug.Log("[WorldTooltip] Hide() — fading out.");
            StopAllCoroutines();
            StartCoroutine(FadeAndHide());
        }

        // ── Lifecycle ─────────────────────────────────────────────────────────

        private void Update()
        {
            if (_worldTarget == null || _camera == null || _canvasGroup.alpha <= 0f) return;

            Vector3 screenPoint = _camera.WorldToScreenPoint(_worldTarget.position);
            if (screenPoint.z < 0f) return; // target behind camera

            RectTransform parentRt = _rectTransform.parent as RectTransform;
            if (parentRt == null) return;

            // Convert world → screen → local canvas coordinates.
            // Camera is null for ScreenSpaceOverlay canvases.
            Camera overlayCamera = parentRt.GetComponentInParent<Canvas>()?.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : _camera;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRt,
                new Vector2(screenPoint.x, screenPoint.y),
                overlayCamera,
                out Vector2 localPoint);

            // Apply vertical offset in canvas-local space so it scales correctly
            // with any CanvasScaler applied to the parent canvas.
            localPoint.y += OffsetY;

            _rectTransform.anchoredPosition = localPoint;
        }

        // ── Coroutines ────────────────────────────────────────────────────────

        private IEnumerator Fade(float from, float to)
        {
            Debug.Log($"[WorldTooltip] Fade {from:F2} → {to:F2}");
            float elapsed = 0f;
            while (elapsed < FadeDuration)
            {
                elapsed           += Time.deltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / FadeDuration);
                yield return null;
            }
            _canvasGroup.alpha = to;
            Debug.Log($"[WorldTooltip] Fade done. alpha={to:F2}");
        }

        private IEnumerator FadeAndHide()
        {
            yield return StartCoroutine(Fade(_canvasGroup.alpha, 0f));
            gameObject.SetActive(false);
            Debug.Log("[WorldTooltip] Deactivated after fade-out.");
        }
    }
}
