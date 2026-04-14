using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hamster.Gameplay
{
    public class PathGrid : MonoBehaviour
    {
        [Tooltip("Max world-space distance between surface cells of two nodes " +
                 "for them to be considered adjacent. Should cover the gap between " +
                 "two touching blocks plus their combined surfacePadding.")]
        [SerializeField] private float connectionRadius = 0.025f;

        [Tooltip("How far below the Start stone's top surface a block's upmost face " +
                 "may sit and still contribute to the path. Use a value roughly equal " +
                 "to one block thickness so rotated/side-face blocks are not excluded.")]
        [SerializeField] private float maxDropTolerance = 0.05f;

        public event Action<bool> OnPathStateChanged;

        public bool IsPathComplete { get; private set; }

        public IReadOnlyList<PathNode> Nodes => _nodes;

        private readonly List<PathNode> _nodes = new();
        private bool _lastPathState;

        private void Update() => Evaluate();

        // ── Core evaluation ───────────────────────────────────────────────────
        public void Evaluate()
        {
            _nodes.Clear();
            _nodes.AddRange(GetComponentsInChildren<PathNode>());

            PathNode startNode = null;
            PathNode endNode   = null;

            foreach (PathNode node in _nodes)
            {
                node.isConnected    = false;
                node.isPathComplete = false;

                if      (node.nodeType == PathNode.NodeType.Start) startNode = node;
                else if (node.nodeType == PathNode.NodeType.End)   endNode   = node;
            }

            if (startNode == null || endNode == null) return;

            // Rebuild surface grids for all nodes from their current collider bounds.
            foreach (PathNode node in _nodes)
                node.RebuildSurface();

            // BFS sources: the StartStone plus any block the AI is currently resting on.
            // This lets the AI build a new path from wherever it is stranded, without
            // needing an unbroken connection back to the StartStone.
            var sources = new List<PathNode> { startNode };
            foreach (PathNode node in _nodes)
                if (node.isCharacterOn && node != startNode)
                    sources.Add(node);

            float minAllowedY = startNode.TopY - maxDropTolerance;
            BFS(sources, endNode, minAllowedY);

            bool pathNowComplete = IsPathComplete;
            if (pathNowComplete != _lastPathState)
            {
                _lastPathState = pathNowComplete;
                OnPathStateChanged?.Invoke(pathNowComplete);
            }
        }

        // ── BFS on node graph ─────────────────────────────────────────────────

        private void BFS(List<PathNode> sources, PathNode endNode, float minY)
        {
            IsPathComplete = false;
            float sqrRadius = connectionRadius * connectionRadius;

            var visited = new HashSet<PathNode>();
            var queue   = new Queue<PathNode>();

            foreach (PathNode src in sources)
            {
                if (src == null || !visited.Add(src)) continue;
                queue.Enqueue(src);
                src.isConnected = true;
            }

            while (queue.Count > 0)
            {
                PathNode current = queue.Dequeue();

                foreach (PathNode candidate in _nodes)
                {
                    if (visited.Contains(candidate)) continue;

                    // Height filter: skip blocks whose top surface is too low.
                    // Start and End stones are always eligible.
                    if (candidate.nodeType == PathNode.NodeType.Block &&
                        candidate.TopY < minY) continue;

                    if (!AreAdjacent(current, candidate, sqrRadius)) continue;

                    visited.Add(candidate);
                    queue.Enqueue(candidate);
                    candidate.isConnected = true;

                    if (candidate == endNode)
                    {
                        IsPathComplete           = true;
                        candidate.isPathComplete = true;
                    }
                }
            }
        }

        // ── Path resolution ───────────────────────────────────────────────────

        // BFS from Start to End using the already-evaluated node and surface data.
        // Reconstructs the ordered node sequence and converts each node to the
        // world-space centre of its surface grid.
        // The last waypoint is always the exact centre of the End node's surface cells.
        // Returns null when no path exists or when Evaluate() has not yet run.
        public List<Vector3> FindPath()
        {
            PathNode startNode = null, endNode = null;
            foreach (PathNode node in _nodes)
            {
                if      (node.nodeType == PathNode.NodeType.Start) startNode = node;
                else if (node.nodeType == PathNode.NodeType.End)   endNode   = node;
            }

            if (startNode == null || endNode == null) return null;

            float sqrRadius  = connectionRadius * connectionRadius;
            float minAllowedY = startNode.TopY - maxDropTolerance;

            var parent  = new Dictionary<PathNode, PathNode>();
            var visited = new HashSet<PathNode>();
            var queue   = new Queue<PathNode>();

            visited.Add(startNode);
            queue.Enqueue(startNode);
            parent[startNode] = null;

            bool found = false;
            while (queue.Count > 0)
            {
                PathNode current = queue.Dequeue();
                if (current == endNode) { found = true; break; }

                foreach (PathNode candidate in _nodes)
                {
                    if (visited.Contains(candidate)) continue;
                    if (candidate.nodeType == PathNode.NodeType.Block &&
                        candidate.TopY < minAllowedY) continue;
                    if (!AreAdjacent(current, candidate, sqrRadius)) continue;

                    visited.Add(candidate);
                    parent[candidate] = current;
                    queue.Enqueue(candidate);
                }
            }

            if (!found) return null;

            // Reconstruct node path from end → start, then reverse.
            var nodePath = new List<PathNode>();
            for (PathNode n = endNode; n != null; n = parent[n])
                nodePath.Add(n);
            nodePath.Reverse();

            // Convert each node to the world-space centre of its surface cells.
            var waypoints = new List<Vector3>(nodePath.Count);
            foreach (PathNode node in nodePath)
                waypoints.Add(SurfaceCenter(node));

            return waypoints;
        }

        // ── Neighbors ─────────────────────────────────────────────────────────
        public List<PathNode> GetNeighbors(PathNode node)
        {
            float sqrRadius   = connectionRadius * connectionRadius;
            float minAllowedY = node.TopY - maxDropTolerance;

            var result = new List<PathNode>();
            foreach (PathNode candidate in _nodes)
            {
                if (candidate == node) continue;
                if (candidate.nodeType == PathNode.NodeType.Block &&
                    candidate.TopY < minAllowedY) continue;
                if (AreAdjacent(node, candidate, sqrRadius))
                    result.Add(candidate);
            }
            return result;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static bool AreAdjacent(PathNode a, PathNode b, float sqrRadius)
        {
            foreach (Vector3 ca in a.SurfaceCells)
                foreach (Vector3 cb in b.SurfaceCells)
                    if ((ca - cb).sqrMagnitude <= sqrRadius)
                        return true;

            return false;
        }

        //Returns the average world space position of all surface cells on a node
        private static Vector3 SurfaceCenter(PathNode node)
        {
            IReadOnlyList<Vector3> cells = node.SurfaceCells;
            if (cells.Count == 0) return node.transform.position;

            Vector3 sum = Vector3.zero;
            foreach (Vector3 c in cells) sum += c;
            return sum / cells.Count;
        }
    }
}
