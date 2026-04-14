using System;
using System.Collections.Generic;
using Hamster.UI;
using UnityEngine;

namespace Hamster.Gameplay
{
    // Graph based AI character that travels node by node from StartStone to EndStone.

    // On each interaction, the ai moves to the adjacent PathNode whose surface
    // center is closest to the EndStone and has not yet been visited. When no
    // forward neighbor exists the ai stops in place and renables the interaction
    // component, letting the player reposition blocks and continue without respawning
    //
    // Movement is driven by Rigidbody.MovePosition with gravity disabled while
    // travelling. Gravity is restored whenever the ball stops.
    [RequireComponent(typeof(Rigidbody))]
    public class AICharacter : MonoBehaviour
    {
        [Tooltip("World-space movement speed in m/s.")]
        [SerializeField] private float moveSpeed = 0.05f;

        [Tooltip("World-space distance at which the ball is considered to have arrived at a node center.")]
        [SerializeField] private float arrivalThreshold = 0.015f;

        [Tooltip("Visual model transform to rotate when turning (HamsterModel). " +
                 "Rotates independently from the physics body so the SphereCollider is unaffected.")]
        [SerializeField] private Transform modelTransform;

        [Tooltip("Rotation speed in degrees per second. Higher values = snappier turns.")]
        [SerializeField] private float turnSpeed = 480f;

        [Tooltip("Speed multiplier applied to moveSpeed while fleeing.")]
        [SerializeField] private float fleeSpeedMultiplier = 2f;

        // ── Navigation mode ───────────────────────────────────────────────────

        private enum NavigationMode { Pathing, Fleeing, Chasing }
        private NavigationMode _navMode   = NavigationMode.Pathing;
        private Transform      _navTarget;

        // ── Events ────────────────────────────────────────────────────────────

        // Fired when the character begins moving toward the next node
        public event Action OnBeginMoving;

        //Fired when the character stops moving (arrived, stuck, or goal reached)
        public event Action OnStopMoving;

        //Fired when the character hits the kill plane and dies
        public event Action OnDied;

        //Fired immediately after the character teleports back to spawn
        public event Action OnRespawned;

        //Fired when the character switches into flee mode
        public event Action OnBeginFleeing;

        //Fired when the character leaves flee mode
        public event Action OnStopFleeing;

        //Fired when the character cannot find a valid next node
        public event Action OnStuck;

        //True while the character is in motion toward a node
        public bool IsMoving => _isMoving;

        private Rigidbody              _rigidbody;
        private SphereCollider         _sphereCollider;
        private PathGrid               _grid;
        private AICharacterInteraction _interaction;
        private Vector3                _spawnLocalPosition;
        private float                  _ballRadius;

        private PathNode _endNode;
        private PathNode _currentNode;    // last node reached; null until first BeginPathing
        private Vector3  _targetPosition; // world-space position the ball is moving toward
        private bool     _isMoving;

        private readonly HashSet<PathNode> _visitedNodes = new();

        private void Awake()
        {
            _rigidbody      = GetComponent<Rigidbody>();
            _sphereCollider = GetComponent<SphereCollider>();
            _grid           = GetComponentInParent<PathGrid>();
            _interaction    = GetComponent<AICharacterInteraction>();

            _spawnLocalPosition = transform.localPosition;

            // World-space ball radius, computed once after the level transform settles.
            _ballRadius = _sphereCollider != null
                ? _sphereCollider.radius * transform.lossyScale.x
                : 0.013f;
        }

        private void Start()
        {
            foreach (PathNode node in _grid.GetComponentsInChildren<PathNode>())
            {
                if (node.nodeType == PathNode.NodeType.End)
                {
                    _endNode = node;
                    break;
                }
            }

            if (_endNode == null)
                Debug.LogError("[AICharacter] No EndStone PathNode found under PathGrid.");
            else
                Debug.Log($"[AICharacter] EndStone found: {_endNode.name}.");
        }

        private void FixedUpdate()
        {
            if (!_isMoving) return;

            float dist = Vector3.Distance(_rigidbody.position, _targetPosition);
            if (dist <= arrivalThreshold)
            {
                OnNodeArrived();
                return;
            }

            float speed = _navMode == NavigationMode.Fleeing
                ? moveSpeed * fleeSpeedMultiplier
                : moveSpeed;

            Vector3 next = Vector3.MoveTowards(
                _rigidbody.position,
                _targetPosition,
                speed * Time.fixedDeltaTime);

            _rigidbody.MovePosition(next);

            // Rotate the visual model to face the direction of travel.
            // Projected onto the horizontal plane so the model stays upright while
            // moving between blocks at different heights.
            RotateModelTowardTarget();
        }

        private void RotateModelTowardTarget()
        {
            if (modelTransform == null) return;

            Vector3 dir = _targetPosition - _rigidbody.position;
            dir.y = 0f;

            if (dir.sqrMagnitude < 0.0001f) return;

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            modelTransform.rotation = Quaternion.RotateTowards(
                modelTransform.rotation, targetRot, turnSpeed * Time.fixedDeltaTime);
        }

        // ── Private helpers ───────────────────────────────────────────────────

        private void OnNodeArrived()
        {
            // Only check the EndStone goal in Pathing mode.
            if (_navMode == NavigationMode.Pathing && _currentNode == _endNode)
            {
                _currentNode.isCharacterOn = true;
                StopMovement();
                Debug.Log("[AICharacter] Goal reached — arrived at EndStone.");
                UnityEngine.Object.FindFirstObjectByType<LevelCompleteUI>(FindObjectsInactive.Include)?.Show();
                return;
            }

            PathNode next = FindNextNode(_currentNode);
            if (next == null)
            {
                _currentNode.isCharacterOn = true;
                StopMovement();
                OnStuck?.Invoke();

                // Renable player interaction only in normal pathing mode.
                if (_navMode == NavigationMode.Pathing && _interaction != null)
                    _interaction.enabled = true;

                Debug.Log($"[AICharacter] No {_navMode} neighbor — stopped.");
                return;
            }

            SetTarget(next);
        }

        // Picks the next node according to the current navigation mode.
        //  Pathing:  greedy toward EndStone.
        //  Fleeing:  greedy away from _navTarget (picks farthest unvisited neighbor).
        //  Chasing:  greedy toward _navTarget (picks closest unvisited neighbor).
        private PathNode FindNextNode(PathNode from)
        {
            if (from == null) return null;
            List<PathNode> neighbors = _grid.GetNeighbors(from);

            if (_navMode == NavigationMode.Fleeing && _navTarget != null)
            {
                Vector3  threatPos = _navTarget.position;
                PathNode best      = null;
                float    bestSqr   = -1f;

                foreach (PathNode n in neighbors)
                {
                    if (_visitedNodes.Contains(n)) continue;
                    float sqr = (SurfaceCenter(n) - threatPos).sqrMagnitude;
                    if (sqr > bestSqr) { bestSqr = sqr; best = n; }
                }
                return best;
            }

            if (_navMode == NavigationMode.Chasing && _navTarget != null)
            {
                Vector3  targetPos = _navTarget.position;
                PathNode best      = null;
                float    bestSqr   = float.MaxValue;

                foreach (PathNode n in neighbors)
                {
                    if (_visitedNodes.Contains(n)) continue;
                    float sqr = (SurfaceCenter(n) - targetPos).sqrMagnitude;
                    if (sqr < bestSqr) { bestSqr = sqr; best = n; }
                }
                return best;
            }

            // Default: Pathing toward EndStone.
            Vector3  goalPos     = SurfaceCenter(_endNode);
            PathNode bestPath    = null;
            float    bestPathSqr = float.MaxValue;

            foreach (PathNode n in neighbors)
            {
                if (_visitedNodes.Contains(n)) continue;
                float sqr = (SurfaceCenter(n) - goalPos).sqrMagnitude;
                if (sqr < bestPathSqr) { bestPathSqr = sqr; bestPath = n; }
            }
            return bestPath;
        }

        private void SetTarget(PathNode node)
        {
            _currentNode = node;
            _visitedNodes.Add(node);

            Vector3 center  = SurfaceCenter(node);
            _targetPosition = new Vector3(center.x, node.TopY + _ballRadius, center.z);

            Debug.Log($"[AICharacter] Moving to {node.name} — target {_targetPosition}.");
        }

        private void StopMovement()
        {
            _isMoving                  = false;
            _rigidbody.useGravity      = true;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            OnStopMoving?.Invoke();
        }

        private static Vector3 SurfaceCenter(PathNode node)
        {
            IReadOnlyList<Vector3> cells = node.SurfaceCells;
            if (cells.Count == 0) return node.transform.position;

            Vector3 sum = Vector3.zero;
            foreach (Vector3 c in cells) sum += c;
            return sum / cells.Count;
        }

        // ── Public API ────────────────────────────────────────────────────────

        // Begins or resumes navigation toward the EndStone
        // First call starts from StartStone. Subsequent calls after a stop resume
        // from the last reached node so the player can continue after adjusting blocks
        // Called by AICharacterInteraction when the action button is pressed.
        public void BeginPathing()
        {
            Debug.Log("[AICharacter] Interaction received — attempting to begin pathing.");

            if (_isMoving)
            {
                Debug.LogWarning("[AICharacter] Already moving — ignoring.");
                return;
            }

            if (_endNode == null)
            {
                Debug.LogError("[AICharacter] No EndStone found.");
                return;
            }

            // First interaction: initialise from StartStone.
            if (_currentNode == null)
            {
                PathNode startNode = null;
                foreach (PathNode n in _grid.GetComponentsInChildren<PathNode>())
                {
                    if (n.nodeType == PathNode.NodeType.Start) { startNode = n; break; }
                }

                if (startNode == null)
                {
                    Debug.LogError("[AICharacter] No StartStone found.");
                    return;
                }

                _visitedNodes.Clear();
                _currentNode = startNode;
                _visitedNodes.Add(startNode);
            }
            else
            {
                _visitedNodes.Clear();
                _visitedNodes.Add(_currentNode);
            }

            PathNode next = FindNextNode(_currentNode);
            if (next == null)
            {
                Debug.Log("[AICharacter] No path available from current node — place blocks to connect the path.");
                return;
            }

            // Leave the current node — clear its anchor flag before moving.
            _currentNode.isCharacterOn = false;

            _rigidbody.useGravity      = false;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;

            SetTarget(next);
            _isMoving = true;
            OnBeginMoving?.Invoke();
        }

        // ── Flee / Chase / Resume ─────────────────────────────────────────────

        // Switches to flee mode and moves away from <paramref name="threat"/> each step.
        // If already moving, the direction change applies on the next node arrival.
        // Fires <see cref="OnBeginFleeing"/> immediately so the animator can run.
        public void BeginFleeing(Transform threat)
        {
            _navMode   = NavigationMode.Fleeing;
            _navTarget = threat;
            OnBeginFleeing?.Invoke();

            if (_isMoving) return;

            PathNode startNode = _currentNode ?? FindClosestNode();
            if (startNode == null) return;

            _currentNode = startNode;
            _visitedNodes.Clear();
            _visitedNodes.Add(_currentNode);

            PathNode next = FindNextNode(_currentNode);
            if (next == null) { OnStuck?.Invoke(); return; }

            _currentNode.isCharacterOn = false;
            _rigidbody.useGravity      = false;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;

            SetTarget(next);
            _isMoving = true;
            OnBeginMoving?.Invoke();
        }

        // Switches to chase mode and moves toward <paramref name="target"/> each step.
        // If already moving, the direction change applies on the next node arrival.
        // Fires <see cref="OnStuck"/> immediately when no adjacent node is closer.
        public void BeginChasing(Transform target)
        {
            _navMode   = NavigationMode.Chasing;
            _navTarget = target;

            if (_isMoving) return;

            PathNode startNode = _currentNode ?? FindClosestNode();
            if (startNode == null) { OnStuck?.Invoke(); return; }

            _currentNode = startNode;
            _visitedNodes.Clear();
            _visitedNodes.Add(_currentNode);

            PathNode next = FindNextNode(_currentNode);
            if (next == null) { OnStuck?.Invoke(); return; }

            _currentNode.isCharacterOn = false;
            _rigidbody.useGravity      = false;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;

            SetTarget(next);
            _isMoving = true;
            OnBeginMoving?.Invoke();
        }

        // Returns to Pathing mode and re-enables player interaction when stationary.
        // Called by HamsterFear when the slime leaves the sight cone.
        public void ResumePathing()
        {
            _navMode   = NavigationMode.Pathing;
            _navTarget = null;
            OnStopFleeing?.Invoke();

            if (!_isMoving && _interaction != null)
                _interaction.enabled = true;
        }

        // Returns the PathNode whose surface centre is closest to the character's
        // world position. Used to initialise <see cref="_currentNode"/> before the
        // first navigation call on characters that start idle (e.g. the Slime).
        private PathNode FindClosestNode()
        {
            PathNode best    = null;
            float    bestSqr = float.MaxValue;

            foreach (PathNode n in _grid.GetComponentsInChildren<PathNode>())
            {
                float sqr = (transform.position - SurfaceCenter(n)).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = n; }
            }

            return best;
        }

        // Resets the ai to its spawn position, clears navigation state, and
        // re-enables the interaction component. Called by KillPlane on trigger enter.
        public void Respawn()
        {
            Debug.Log("[AICharacter] Respawning.");

            OnDied?.Invoke();

            if (_currentNode != null)
                _currentNode.isCharacterOn = false;

            _isMoving    = false;
            _currentNode = null;
            _navMode     = NavigationMode.Pathing;
            _navTarget   = null;
            _visitedNodes.Clear();

            _rigidbody.useGravity      = true;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;

            transform.localPosition = _spawnLocalPosition;

            OnRespawned?.Invoke();

            if (_interaction != null)
                _interaction.enabled = true;
        }
    }
}
