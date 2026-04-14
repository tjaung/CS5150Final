using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(AICharacter))]
    public class AICharacterAnimator : MonoBehaviour
    {
        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamIsRunning = Animator.StringToHash("IsRunning");
        private static readonly int ParamEat       = Animator.StringToHash("Eat");
        private static readonly int ParamDie       = Animator.StringToHash("Die");
        private static readonly int ParamReborn    = Animator.StringToHash("Reborn");

        private Animator    _animator;
        private AICharacter _character;

        private void Awake()
        {
            _animator  = GetComponentInChildren<Animator>();
            _character = GetComponent<AICharacter>();

            if (_animator == null)
                Debug.LogWarning("[AICharacterAnimator] No Animator found in children.", this);

            SubscribeToEvents();
        }

        private void Start()
        {
            // Play Reborn on the first frame to match the initial spawn behaviour.
            _animator?.SetTrigger(ParamReborn);
        }

        private void OnDestroy() => UnsubscribeFromEvents();

        // ── Event wiring ──────────────────────────────────────────────────────

        private void SubscribeToEvents()
        {
            _character.OnBeginMoving  += HandleBeginMoving;
            _character.OnStopMoving   += HandleStopMoving;
            _character.OnDied         += HandleDied;
            _character.OnRespawned    += HandleRespawned;
            _character.OnBeginFleeing += HandleBeginFleeing;
            _character.OnStopFleeing  += HandleStopFleeing;
        }

        private void UnsubscribeFromEvents()
        {
            if (_character == null) return;
            _character.OnBeginMoving  -= HandleBeginMoving;
            _character.OnStopMoving   -= HandleStopMoving;
            _character.OnDied         -= HandleDied;
            _character.OnRespawned    -= HandleRespawned;
            _character.OnBeginFleeing -= HandleBeginFleeing;
            _character.OnStopFleeing  -= HandleStopFleeing;
        }

        // ── Event handlers ────────────────────────────────────────────────────

        private void HandleBeginMoving()
        {
            _animator?.SetTrigger(ParamEat);
            _animator?.SetBool(ParamIsWalking, true);
        }

        private void HandleStopMoving()
        {
            _animator?.SetBool(ParamIsWalking, false);
            _animator?.SetBool(ParamIsRunning, false);
        }

        private void HandleBeginFleeing() => _animator?.SetBool(ParamIsRunning, true);

        private void HandleStopFleeing()  => _animator?.SetBool(ParamIsRunning, false);

        private void HandleDied()
        {
            _animator?.SetBool(ParamIsWalking, false);
            _animator?.ResetTrigger(ParamReborn);
            _animator?.SetTrigger(ParamDie);
        }

        private void HandleRespawned()
        {
            _animator?.ResetTrigger(ParamDie);
            _animator?.SetBool(ParamIsWalking, false);
            _animator?.SetTrigger(ParamReborn);
        }
    }
}
