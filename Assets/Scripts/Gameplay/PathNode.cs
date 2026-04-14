using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hamster.Gameplay
{
    // Marks a GameObject as a node in the surface-based path system.
    //
    // Each frame PathGrid calls RebuildSurface(), which samples the face of
    // this node's collider that is most aligned with world-up into a regular
    // grid of world-space points. This means the walkable surface follows the
    // blocks physical orientation. when a block is rotated so that a side face
    // becomes the topmost face, the path grid automatically moves to that face.
    //
    // Two nodes are considered adjacent when any of their surface cells are within
    // PathGrid.connectionRadius of each other, giving tolerance for slight
    // misalignment and gaps between objects.
    public class PathNode : MonoBehaviour
    {
        // six face normals in local space, paired with the axis index used
        // to compute the face's half-extent and centre offset
        private static readonly (Vector3 normal, int axis, float sign)[] LocalFaces =
        {
            (Vector3.up,      1,  1f),
            (Vector3.down,    1, -1f),
            (Vector3.right,   0,  1f),
            (Vector3.left,    0, -1f),
            (Vector3.forward, 2,  1f),
            (Vector3.back,    2, -1f),
        };
        public enum NodeType { Block, Start, End }

        [Tooltip("Role of this node in the path.")]
        public NodeType nodeType = NodeType.Block;

        [Tooltip("World-space spacing between surface grid cells.")]
        public float surfaceCellSize = 0.012f;

        [Tooltip("Extra world-space padding beyond the collider bounds on all four sides of the face. " +
                 "Should be at least half of PathGrid.connectionRadius so edge cells from adjacent " +
                 "blocks overlap within the connection check.")]
        public float surfacePadding = 0.015f;

        //True when this node is reachable from the Start node
        [NonSerialized] public bool isConnected;

        // True when this node is the End node and has been reached
        [NonSerialized] public bool isPathComplete;

        // True when the AI character is currently resting on this node
        // Set by AICharacter whenever it stops moving. While true, this block
        // cannot be picked up by the player and acts as a secondary path anchor
        [NonSerialized] public bool isCharacterOn;

        private Collider _collider;
        private readonly List<Vector3> _surfaceCells = new();

        // World-space positions on the topmost surface. Valid after RebuildSurface()
        public IReadOnlyList<Vector3> SurfaceCells => _surfaceCells;

        // World space Y of the centre of the face most aligned with world up.
        // used by PathGrid for height filtering.
        public float TopY
        {
            get
            {
                if (_collider == null) return transform.position.y;
                GetUpmostFaceData(out Vector3 faceCenterWorld, out _, out _, out _);
                return faceCenterWorld.y;
            }
        }

        private void Awake() => _collider = GetComponent<Collider>();

        // samples the face of the collider most aligned with world-up into a grid
        // of world space points. The grid axes are the two tangent directions of that
        // face in world space, so it always lies flush against the chosen face.
        // Called by PathGrid each frame before running BFS.
        public void RebuildSurface()
        {
            _surfaceCells.Clear();
            if (_collider == null) return;

            GetUpmostFaceData(
                out Vector3 faceCenterWorld,
                out Vector3 tangentU,
                out Vector3 tangentV,
                out Vector2 halfExtents);

            float worldScale = Mathf.Abs(transform.lossyScale.x);
            float step       = surfaceCellSize;
            float pad        = surfacePadding;

            float minU = -halfExtents.x - pad;
            float maxU =  halfExtents.x + pad;
            float minV = -halfExtents.y - pad;
            float maxV =  halfExtents.y + pad;

            int countU = Mathf.Max(1, Mathf.RoundToInt((maxU - minU) / step) + 1);
            int countV = Mathf.Max(1, Mathf.RoundToInt((maxV - minV) / step) + 1);

            for (int ui = 0; ui < countU; ui++)
                for (int vi = 0; vi < countV; vi++)
                {
                    float u = minU + ui * step;
                    float v = minV + vi * step;
                    _surfaceCells.Add(faceCenterWorld + tangentU * u + tangentV * v);
                }
        }

        // ── Helpers ───────────────────────────────────────────────────────────
        private void GetUpmostFaceData(
            out Vector3 faceCenterWorld,
            out Vector3 tangentU,
            out Vector3 tangentV,
            out Vector2 halfExtents)
        {
            // Resolve collider bounds in local space.
            Vector3 localCenter, localHalfSize;
            if (_collider is BoxCollider box)
            {
                localCenter   = box.center;
                localHalfSize = box.size * 0.5f;
            }
            else
            {
                Bounds wb     = _collider.bounds;
                localCenter   = transform.InverseTransformPoint(wb.center);
                Vector3 e     = transform.InverseTransformVector(wb.extents);
                localHalfSize = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
            }

            // Pick the face whose world space normal points most toward world up.
            int   bestFace = 0;
            float bestDot  = float.MinValue;

            for (int i = 0; i < LocalFaces.Length; i++)
            {
                Vector3 worldNormal = transform.TransformDirection(LocalFaces[i].normal);
                float   dot         = Vector3.Dot(worldNormal, Vector3.up);
                if (dot > bestDot) { bestDot = dot; bestFace = i; }
            }

            var (localNormal, axis, _) = LocalFaces[bestFace];

            // Offset the collider centre by halfsize along the chosen axis to reach face centre.
            float[] halfSizeArr  = { localHalfSize.x, localHalfSize.y, localHalfSize.z };
            Vector3 localFaceCenter = localCenter + localNormal * halfSizeArr[axis];
            faceCenterWorld = transform.TransformPoint(localFaceCenter);

            // Half extents: the two local axes that span the face (excluding the normal axis).
            int axisU = (axis + 1) % 3;
            int axisV = (axis + 2) % 3;

            // Derive tangent axes from the blocks own local face axes so the grid
            // is always aligned with the block's geometry, not world axes.
            Vector3[] localAxes = { transform.right, transform.up, transform.forward };
            tangentU = localAxes[axisU];
            tangentV = localAxes[axisV];

            float[] halfArr = { localHalfSize.x, localHalfSize.y, localHalfSize.z };
            float[] scale   = { Mathf.Abs(transform.lossyScale.x),
                                 Mathf.Abs(transform.lossyScale.y),
                                 Mathf.Abs(transform.lossyScale.z) };

            halfExtents = new Vector2(
                halfArr[axisU] * scale[axisU],
                halfArr[axisV] * scale[axisV]);
        }
    }
}
