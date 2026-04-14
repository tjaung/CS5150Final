using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Draws a four-line crosshair as a UGUI Graphic — no sprite required.
    /// Attach this instead of (or alongside) an Image on the CenterCursor object.
    /// All size values are in canvas pixels.
    
    [RequireComponent(typeof(CanvasRenderer))]
    public class UICrosshair : Graphic
    {
        [Tooltip("Length of each arm from the gap edge outward.")]
        [SerializeField] private float lineLength = 10f;

        [Tooltip("Thickness of each arm.")]
        [SerializeField] private float lineThickness = 2f;

        [Tooltip("Empty space between the center and the start of each arm.")]
        [SerializeField] private float gapSize = 5f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            float half = lineThickness * 0.5f;

            // Left arm
            AddRect(vh, -(gapSize + lineLength), -half, lineLength, lineThickness);
            // Right arm
            AddRect(vh, gapSize, -half, lineLength, lineThickness);
            // Top arm
            AddRect(vh, -half, gapSize, lineThickness, lineLength);
            // Bottom arm
            AddRect(vh, -half, -(gapSize + lineLength), lineThickness, lineLength);
        }

        private void AddRect(VertexHelper vh, float x, float y, float w, float h)
        {
            int baseIndex = vh.currentVertCount;

            vh.AddVert(new Vector3(x,     y),     color, Vector2.zero);
            vh.AddVert(new Vector3(x + w, y),     color, Vector2.zero);
            vh.AddVert(new Vector3(x + w, y + h), color, Vector2.zero);
            vh.AddVert(new Vector3(x,     y + h), color, Vector2.zero);

            vh.AddTriangle(baseIndex,     baseIndex + 1, baseIndex + 2);
            vh.AddTriangle(baseIndex,     baseIndex + 2, baseIndex + 3);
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
