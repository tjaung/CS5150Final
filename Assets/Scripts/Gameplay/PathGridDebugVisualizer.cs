using System.Collections.Generic;
using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(PathGrid))]
    public class PathGridDebugVisualizer : MonoBehaviour
    {
        [Tooltip("Transparent Unlit material for all debug quads (assign DebugCell.mat).")]
        [SerializeField] private Material cellMaterial;

        [Tooltip("Extra Y lift above the surface cell position.")]
        [SerializeField] private float yOffset = 0.0005f;

        [Tooltip("Scale of each quad relative to the node's surfaceCellSize.")]
        [SerializeField, Range(0.1f, 1f)] private float quadScale = 0.8f;

        [Header("Colors")]
        [SerializeField] private Color colorOccupied     = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        [SerializeField] private Color colorConnected    = new Color(0.3f, 0.8f, 1.0f, 0.7f);
        [SerializeField] private Color colorPathComplete = new Color(0.2f, 1.0f, 0.4f, 0.8f);
        [SerializeField] private Color colorStart        = new Color(1.0f, 0.9f, 0.2f, 0.8f);
        [SerializeField] private Color colorEndOpen      = new Color(1.0f, 0.3f, 0.3f, 0.8f);
        [SerializeField] private Color colorEndReached   = new Color(0.2f, 1.0f, 0.4f, 0.8f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PathGrid _grid;
        private MaterialPropertyBlock _mpb;

        private readonly List<Renderer> _pool = new();
        private int _activeCount;

        private void Awake()
        {
            _grid = GetComponent<PathGrid>();
            _mpb  = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (cellMaterial == null) return;
            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            _activeCount = 0;

            foreach (PathNode node in _grid.Nodes)
            {
                Color color = SelectColor(node);
                float size  = node.surfaceCellSize * quadScale;

                foreach (Vector3 cellPos in node.SurfaceCells)
                {
                    Renderer r = GetOrCreateQuad();

                    Transform t = r.transform;
                    t.position   = new Vector3(cellPos.x, cellPos.y + yOffset, cellPos.z);
                    t.localScale = new Vector3(size, size, size);

                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, color);
                    r.SetPropertyBlock(_mpb);

                    r.gameObject.SetActive(true);
                }
            }

            for (int i = _activeCount; i < _pool.Count; i++)
                _pool[i].gameObject.SetActive(false);
        }

        private Color SelectColor(PathNode node)
        {
            if (node.nodeType == PathNode.NodeType.Start) return colorStart;

            if (node.nodeType == PathNode.NodeType.End)
                return node.isConnected ? colorEndReached : colorEndOpen;

            if (_grid.IsPathComplete && node.isConnected) return colorPathComplete;

            return node.isConnected ? colorConnected : colorOccupied;
        }

        private Renderer GetOrCreateQuad()
        {
            if (_activeCount < _pool.Count)
                return _pool[_activeCount++];

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DebugCell";
            go.transform.SetParent(transform, true);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(go.GetComponent<Collider>());

            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = cellMaterial;
            _pool.Add(r);
            _activeCount++;
            return r;
        }
    }
}
