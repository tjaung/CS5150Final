using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hamster.UI
{
    // 
    /// Applies a subtle top-to-bottom vertical gradient to any UI Graphic by
    /// modifying vertex colors after the Graphic populates its mesh.
    /// The gradient is always relative to the Graphic's own color, so the
    /// Image color field and the Button ColorTint transition continue to work
    /// as expected — the gradient just rides on top of whatever base color is set.
    
    [RequireComponent(typeof(Graphic))]
    public class UIGradient : BaseMeshEffect
    {
        [Tooltip("How much to mix white into the top edge (0 = no lightening).")]
        [Range(0f, 1f)]
        [SerializeField] private float _topLightness   = 0.12f;

        [Tooltip("How much to darken the bottom edge (0 = no darkening).")]
        [Range(0f, 1f)]
        [SerializeField] private float _bottomDarkness = 0.18f;

        private static readonly List<UIVertex> s_Verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;

            s_Verts.Clear();
            vh.GetUIVertexStream(s_Verts);

            // Determine vertical bounds of the mesh.
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            foreach (UIVertex v in s_Verts)
            {
                if (v.position.y < minY) minY = v.position.y;
                if (v.position.y > maxY) maxY = v.position.y;
            }

            float height = maxY - minY;
            if (height <= 0f) return;

            for (int i = 0; i < s_Verts.Count; i++)
            {
                UIVertex v = s_Verts[i];

                // t = 0 at bottom, 1 at top.
                float t = (v.position.y - minY) / height;

                Color baseColor = (Color)v.color;

                // Lighten toward white at the top.
                Color lightColor = new Color(
                    baseColor.r + (1f - baseColor.r) * _topLightness,
                    baseColor.g + (1f - baseColor.g) * _topLightness,
                    baseColor.b + (1f - baseColor.b) * _topLightness,
                    baseColor.a);

                // Darken toward black at the bottom.
                Color darkColor = new Color(
                    baseColor.r * (1f - _bottomDarkness),
                    baseColor.g * (1f - _bottomDarkness),
                    baseColor.b * (1f - _bottomDarkness),
                    baseColor.a);

                v.color = Color.Lerp(darkColor, lightColor, t);
                s_Verts[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(s_Verts);
        }
    }
}
