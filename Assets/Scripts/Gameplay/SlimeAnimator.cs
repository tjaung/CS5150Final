using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(AICharacter))]
    public class SlimeAnimator : MonoBehaviour
    {
        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamDie       = Animator.StringToHash("Die");
        private static readonly int ParamReborn    = Animator.StringToHash("Reborn");
        private static readonly int ParamAttack    = Animator.StringToHash("Attack");
        private static readonly int ParamTaunt     = Animator.StringToHash("Taunt");

        private Animator    _animator;
        private AICharacter _character;

        private void Awake()
        {
            // Animator lives on the SlimeModel child, not this root object.
            _animator  = GetComponentInChildren<Animator>();
            _character = GetComponent<AICharacter>();

            if (_animator == null)
                Debug.LogWarning("[SlimeAnimator] No Animator found in children.", this);

            SubscribeToEvents();
        }

        private void Start()
        {
            // Trigger the spawn animation on the first frame.
            _animator?.SetTrigger(ParamReborn);
        }

        private void OnDestroy() => UnsubscribeFromEvents();

        // ── Event wiring ──────────────────────────────────────────────────────

        private void SubscribeToEvents()
        {
            _character.OnBeginMoving += HandleBeginMoving;
            _character.OnStopMoving  += HandleStopMoving;
            _character.OnDied        += HandleDied;
            _character.OnRespawned   += HandleRespawned;
        }

        private void UnsubscribeFromEvents()
        {
            if (_character == null) return;
            _character.OnBeginMoving -= HandleBeginMoving;
            _character.OnStopMoving  -= HandleStopMoving;
            _character.OnDied        -= HandleDied;
            _character.OnRespawned   -= HandleRespawned;
        }

        // ── Event handlers ────────────────────────────────────────────────────

        // ── Public animation API for SlimeBrain ───────────────────────────────

        public void PlayAttack() => _animator?.SetTrigger(ParamAttack);

        public void PlayTaunt()  => _animator?.SetTrigger(ParamTaunt);

        // ── Event handlers ────────────────────────────────────────────────────

        private void HandleBeginMoving() => _animator?.SetBool(ParamIsWalking, true);

        private void HandleStopMoving() => _animator?.SetBool(ParamIsWalking, false);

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
