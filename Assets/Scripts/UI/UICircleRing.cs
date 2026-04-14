using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Draws a filled circle ring as a UGUI Graphic — no sprite required.
    /// The ring fits inside the RectTransform bounds.
    /// Attach this instead of (or alongside) an Image on the button visual object.
    
    [RequireComponent(typeof(CanvasRenderer))]
    public class UICircleRing : Graphic
    {
        [Range(2f, 60f)]
        [Tooltip("Thickness of the ring in canvas pixels.")]
        [SerializeField] private float thickness = 6f;

        [Range(16, 128)]
        [Tooltip("Number of quad segments used to approximate the circle. Higher = smoother.")]
        [SerializeField] private int segments = 64;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            float outerRadius = Mathf.Min(r.width, r.height) * 0.5f;
            float innerRadius = Mathf.Max(0f, outerRadius - thickness);

            float step = 2f * Mathf.PI / segments;

            for (int i = 0; i < segments; i++)
            {
                float a0 = i       * step;
                float a1 = (i + 1) * step;

                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outerRadius, Mathf.Sin(a0) * outerRadius);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outerRadius, Mathf.Sin(a1) * outerRadius);
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * innerRadius, Mathf.Sin(a0) * innerRadius);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * innerRadius, Mathf.Sin(a1) * innerRadius);

                int baseIndex = vh.currentVertCount;

                vh.AddVert(i0, color, Vector2.zero);
                vh.AddVert(o0, color, Vector2.zero);
                vh.AddVert(o1, color, Vector2.zero);
                vh.AddVert(i1, color, Vector2.zero);

                vh.AddTriangle(baseIndex,     baseIndex + 1, baseIndex + 2);
                vh.AddTriangle(baseIndex,     baseIndex + 2, baseIndex + 3);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
