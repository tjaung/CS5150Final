using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public class KillPlane : MonoBehaviour
    {
        [Tooltip("Show the plane mesh in the scene and game view for positioning.")]
        [SerializeField] private bool showPlane;

        private MeshRenderer _renderer;

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            ApplyVisibility();
        }

        private void OnValidate() => ApplyVisibility();

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out AICharacter ai))
                ai.Respawn();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void ApplyVisibility()
        {
            if (_renderer == null)
                _renderer = GetComponent<MeshRenderer>();

            if (_renderer != null)
                _renderer.enabled = showPlane;
        }
    }
}
