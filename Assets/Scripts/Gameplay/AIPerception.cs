using UnityEngine;

namespace Hamster.Gameplay
{
    public class AIPerception : MonoBehaviour
    {
        [Header("Sight Cone")]
        [Tooltip("Transform whose forward direction defines the sight direction. " +
                 "Assign the HamsterModel child so the cone follows the model's facing.")]
        [SerializeField] private Transform facingTransform;

        [Tooltip("Full opening angle of the sight cone in degrees. " +
                 "40° means ±20° around the forward direction.")]
        [SerializeField] [Range(1f, 180f)] private float sightAngle = 40f;

        [Tooltip("Maximum sight distance in world units.")]
        [SerializeField] private float sightRange = 0.1f;

        [Header("Line of Sight")]
        [Tooltip("Layers treated as opaque obstacles for the sight raycast. " +
                 "Exclude the character's own layer so it does not block its own view.")]
        [SerializeField] private LayerMask obstacleLayerMask = Physics.DefaultRaycastLayers;

        [Header("Visualization")]
        [Tooltip("Show or hide the cone gizmo in the Scene view.")]
        [SerializeField] private bool showConeVisualization = true;

        [Tooltip("Fill colour of the sight cone gizmo.")]
        [SerializeField] private Color coneColor = new Color(0.4f, 0.9f, 1f, 0.2f);

        private float HalfAngle => sightAngle * 0.5f;

        private const float k_ColliderMargin = 0.025f;

        public bool IsVisible(Vector3 worldPosition)
        {
            if (facingTransform == null) return false;

            Vector3 origin   = facingTransform.position;
            Vector3 toTarget = worldPosition - origin;
            float   dist     = toTarget.magnitude;

            if (dist > sightRange || dist < Mathf.Epsilon) return false;
            if (Vector3.Angle(facingTransform.forward, toTarget) > HalfAngle) return false;

            // Cast slightly short of the target to skip its own collider surface.
            float checkDist = Mathf.Max(0f, dist - k_ColliderMargin);
            return !Physics.Raycast(origin, toTarget / dist, checkDist, obstacleLayerMask);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!showConeVisualization || facingTransform == null) return;
            DrawConeGizmo();
        }

        private void DrawConeGizmo()
        {
            const int CircleSegments = 32;

            Vector3 origin  = facingTransform.position;
            Vector3 forward = facingTransform.forward;
            Vector3 right   = facingTransform.right;
            Vector3 up      = facingTransform.up;
            float   half    = HalfAngle;

            // Filled horizontal arc
            UnityEditor.Handles.color = coneColor;
            Vector3 arcFrom = Quaternion.AngleAxis(-half, Vector3.up) * forward;
            UnityEditor.Handles.DrawSolidArc(origin, Vector3.up, arcFrom, sightAngle, sightRange);

            // Rim colour is the same hue but more opaque.
            Color rim = new Color(coneColor.r, coneColor.g, coneColor.b, Mathf.Min(1f, coneColor.a * 5f));

            // 3-D end cap circle.
            Gizmos.color = rim;
            Vector3 prev = default;
            for (int i = 0; i <= CircleSegments; i++)
            {
                float   t    = (float)i / CircleSegments * Mathf.PI * 2f;
                Vector3 axis = Mathf.Cos(t) * right + Mathf.Sin(t) * up;
                Vector3 tip  = origin + Quaternion.AngleAxis(half, axis) * forward * sightRange;
                if (i > 0) Gizmos.DrawLine(prev, tip);
                prev = tip;
            }

            Vector3[] cardinalDirs =
            {
                Quaternion.AngleAxis( half,  right) * forward,
                Quaternion.AngleAxis(-half,  right) * forward,
                Quaternion.AngleAxis( half,  up)    * forward,
                Quaternion.AngleAxis(-half,  up)    * forward,
            };

            foreach (Vector3 dir in cardinalDirs)
                Gizmos.DrawLine(origin, origin + dir * sightRange);

            // Central axis line for orientation reference
            Gizmos.DrawLine(origin, origin + forward * sightRange);
        }
#endif
    }
}
