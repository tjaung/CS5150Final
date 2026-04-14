using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(AICharacter))]
    [RequireComponent(typeof(AIPerception))]
    public class HamsterFear : MonoBehaviour
    {
        [Tooltip("Root transform of the Slime to watch for. Assign in the Inspector per level.")]
        [SerializeField] private Transform slimeTarget;

        [Tooltip("How often (seconds) to poll line-of-sight to the slime.")]
        [SerializeField] private float detectionInterval = 0.1f;

        private AICharacter  _character;
        private AIPerception _perception;
        private bool         _isFleeing;
        private float        _nextCheckTime;

        private void Awake()
        {
            _character  = GetComponent<AICharacter>();
            _perception = GetComponent<AIPerception>();
        }

        private void Update()
        {
            if (slimeTarget == null) return;
            if (Time.time < _nextCheckTime) return;
            _nextCheckTime = Time.time + detectionInterval;

            bool slimeVisible = _perception.IsVisible(slimeTarget.position);

            if (slimeVisible && !_isFleeing)
            {
                _isFleeing = true;
                Debug.Log("[HamsterFear] Slime spotted — fleeing!");
                _character.BeginFleeing(slimeTarget);
            }
            else if (!slimeVisible && _isFleeing)
            {
                _isFleeing = false;
                Debug.Log("[HamsterFear] Slime lost — resuming pathing.");
                _character.ResumePathing();
            }
        }
    }
}
