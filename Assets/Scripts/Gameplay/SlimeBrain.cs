using UnityEngine;

namespace Hamster.Gameplay
{
    // Controls the slime's perception-driven behaviour:
    //
    //   Idle     — idles until the hamster enters the sight cone.
    //   Chasing  — plays Attack01 once, then pursues the hamster node-by-node.
    //   Taunting — loops the Taunt animation when no path exists; retries chasing
    //              periodically until a connected node becomes available.
    [RequireComponent(typeof(AICharacter))]
    [RequireComponent(typeof(AIPerception))]
    [RequireComponent(typeof(SlimeAnimator))]
    public class SlimeBrain : MonoBehaviour
    {
        [Tooltip("Root transform of Hammy to track. Assign in the Inspector per level.")]
        [SerializeField] private Transform hamsterTarget;

        [Tooltip("How often (seconds) to poll line-of-sight when idle.")]
        [SerializeField] private float detectionInterval = 0.2f;

        [Tooltip("How often (seconds) to retry chasing while taunting.")]
        [SerializeField] private float tauntRetryInterval = 0.5f;

        private AICharacter  _character;
        private AIPerception _perception;
        private SlimeAnimator _slimeAnimator;

        private enum SlimeState { Idle, Chasing, Taunting }
        private SlimeState _state = SlimeState.Idle;

        private float _nextCheckTime;
        private float _nextRetryTime;

        private void Awake()
        {
            _character     = GetComponent<AICharacter>();
            _perception    = GetComponent<AIPerception>();
            _slimeAnimator = GetComponent<SlimeAnimator>();
        }

        private void OnEnable()
        {
            _character.OnStuck       += HandleStuck;
            _character.OnBeginMoving += HandleBeginMoving;
        }

        private void OnDisable()
        {
            _character.OnStuck       -= HandleStuck;
            _character.OnBeginMoving -= HandleBeginMoving;
        }

        private void Update()
        {
            if (hamsterTarget == null) return;

            float now = Time.time;

            // Poll for hamster when idle.
            if (_state == SlimeState.Idle && now >= _nextCheckTime)
            {
                _nextCheckTime = now + detectionInterval;

                if (_perception.IsVisible(hamsterTarget.position))
                {
                    Debug.Log("[SlimeBrain] Hamster spotted — attacking!");
                    _state = SlimeState.Chasing;

                    // Attack01 plays once; the animator transitions to Walk/Idle via exit time.
                    // BeginChasing sets IsWalking=true via OnBeginMoving so the
                    // Attack01 → Walk transition fires when the clip finishes.
                    _slimeAnimator.PlayAttack();
                    _character.BeginChasing(hamsterTarget);
                }
            }

            // While taunting, retry finding a path periodically.
            if (_state == SlimeState.Taunting && now >= _nextRetryTime)
            {
                _nextRetryTime = now + tauntRetryInterval;
                _character.BeginChasing(hamsterTarget);
                // If a path is found, OnBeginMoving fires → HandleBeginMoving switches to Chasing.
                // If still no path, OnStuck fires → HandleStuck (guards against non-Chasing state).
            }
        }

        // ── Event handlers ────────────────────────────────────────────────────

        private void HandleStuck()
        {
            // Only enter Taunting from the Chasing state (ignore spurious Stuck events).
            if (_state != SlimeState.Chasing) return;

            Debug.Log("[SlimeBrain] No path to hamster — taunting.");
            _state         = SlimeState.Taunting;
            _nextRetryTime = Time.time + tauntRetryInterval;
            _slimeAnimator.PlayTaunt();
        }

        private void HandleBeginMoving()
        {
            // A path was found while taunting — resume chasing.
            if (_state == SlimeState.Taunting)
            {
                Debug.Log("[SlimeBrain] Path found — chasing.");
                _state = SlimeState.Chasing;
                // The animator exits Taunt → Walk automatically when IsWalking becomes true.
            }
        }
    }
}
