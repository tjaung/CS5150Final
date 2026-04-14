using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Hamster.Gameplay
{
    public class LevelNavMesh : MonoBehaviour
    {
        private const int   AgentTypeID   = 0;
        private const float AgentRadius   = 0.005f;
        private const float AgentHeight   = 0.030f;
        private const float AgentClimb    = 0.050f; 
        private const float AgentSlope    = 45f;
        private const float VoxelSize     = 0.001f; 
        private const float MinRegionArea = 0.000001f;

        private NavMeshData         _navMeshData;
        private NavMeshDataInstance _navMeshInstance;

        private void Start()
        {
            // Subscribe to every child block so the NavMesh rebuilds after each settles.
            foreach (PushableObject block in GetComponentsInChildren<PushableObject>())
                block.OnSettled += OnBlockSettled;

            Rebuild();
        }

        private void OnDestroy()
        {
            foreach (PushableObject block in GetComponentsInChildren<PushableObject>())
                block.OnSettled -= OnBlockSettled;

            NavMesh.RemoveNavMeshData(_navMeshInstance);
        }

        private void OnBlockSettled() => Rebuild();
        public void Rebuild()
        {
            if (_navMeshData != null)
                NavMesh.RemoveNavMeshData(_navMeshInstance);
            Collider[] aiColliders = GetCollidersOnAICharacters();
            SetCollidersEnabled(aiColliders, false);

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                transform,
                ~0,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                new List<NavMeshBuildMarkup>(),
                sources
            );
            Transform groundTransform = transform.Find("Ground");
            if (groundTransform != null)
            {
                var groundColliders = new HashSet<Object>(
                    groundTransform.GetComponentsInChildren<Collider>().Cast<Object>());
                int removed = sources.RemoveAll(s => groundColliders.Contains(s.component));
                Debug.Log($"[LevelNavMesh] Excluded {removed} Ground source(s) from bake.");
            }
            int triggerCount = sources.RemoveAll(s => s.component is Collider c && c.isTrigger);
            if (triggerCount > 0)
                Debug.Log($"[LevelNavMesh] Excluded {triggerCount} trigger collider source(s) from bake.");

            SetCollidersEnabled(aiColliders, true);

            Debug.Log($"[LevelNavMesh] Collected {sources.Count} build sources.");

            Bounds worldBounds = ComputeChildBounds();
            Debug.Log($"[LevelNavMesh] Bake bounds: center={worldBounds.center}, size={worldBounds.size}");

            NavMeshBuildSettings settings = new NavMeshBuildSettings
            {
                agentTypeID       = AgentTypeID,
                agentRadius       = AgentRadius,
                agentHeight       = AgentHeight,
                agentClimb        = AgentClimb,
                agentSlope        = AgentSlope,
                overrideVoxelSize = true,
                voxelSize         = VoxelSize,
                minRegionArea     = MinRegionArea,
            };
            _navMeshData     = NavMeshBuilder.BuildNavMeshData(
                                   settings, sources, worldBounds,
                                   Vector3.zero, Quaternion.identity);
            _navMeshInstance = NavMesh.AddNavMeshData(_navMeshData);

            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[LevelNavMesh] NavMesh rebuilt — {tri.vertices.Length} vertices, " +
                      $"{tri.indices.Length / 3} triangles.");

            if (tri.vertices.Length == 0)
                Debug.LogError("[LevelNavMesh] 0 vertices — geometry may be too small for the " +
                               $"voxel size ({VoxelSize}). Try halving VoxelSize in LevelNavMesh.cs.");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private Collider[] GetCollidersOnAICharacters()
        {
            AICharacter[] agents = GetComponentsInChildren<AICharacter>();
            var result = new List<Collider>();
            foreach (AICharacter ai in agents)
                result.AddRange(ai.GetComponents<Collider>());
            return result.ToArray();
        }

        private static void SetCollidersEnabled(Collider[] colliders, bool enabled)
        {
            foreach (Collider c in colliders)
                c.enabled = enabled;
        }

        private Bounds ComputeChildBounds()
        {
            Collider[] cols = GetComponentsInChildren<Collider>();
            if (cols.Length == 0)
                return new Bounds(transform.position, Vector3.one);

            Bounds b = cols[0].bounds;
            for (int i = 1; i < cols.Length; i++)
                b.Encapsulate(cols[i].bounds);

            b.Expand(0.05f);
            return b;
        }
    }
}

