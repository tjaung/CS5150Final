using UnityEngine;
using UnityEngine.UI;

namespace Hamster.Gameplay
{
    public class InteractionManager : MonoBehaviour
    {
        [Tooltip("Maximum raycast distance for detecting and picking up objects.")]
        [SerializeField] private float pickUpRange = 10f;

        [Tooltip("Layers the interaction raycast tests against.")]
        [SerializeField] private LayerMask interactableLayers = Physics.DefaultRaycastLayers;

        [Tooltip("Maximum rotation speed in degrees per second at full joystick displacement.")]
        [SerializeField] private float maxRotationSpeed = 180f;

        private Camera _camera;
        private Interactable _hovered;
        private Interactable _held;

        // Distance along the center ray at which the object was grabbed.
        // The object stays at this fixed distance for the entire hold duration.
        private float _holdDistance;

        private void Awake()
        {
            _camera = Camera.main;
        }

        private void Update()
        {
            UpdateHover();
        }

        // ── Hover ─────────────────────────────────────────────────────────────

        private void UpdateHover()
        {
            // Dont update hover target while an object is held
            if (_held != null) return;

            Interactable found = RaycastCenter(out _);

            if (found == _hovered) return;

            _hovered?.OnHoverExit();
            _hovered = found;
            _hovered?.OnHoverEnter();
        }

        // ── Grab / hold / drop — called by GameStateManager ──────────────────

        // Call when the interaction button is pressed.
        // If the hovered object has an action, triggers it.
        // If the hovered object is grabbable, records the hit distance and locks the object to the center ray.
        public void OnGrabPressed()
        {
            if (_hovered == null) return;

            // Action-only interactable: fire the action without grabbing.
            if (_hovered.hasAction && !_hovered.isGrabbable)
            {
                _hovered.OnAction();
                return;
            }

            if (!_hovered.isGrabbable) return;

            if (!Physics.Raycast(CenterRay(), out RaycastHit hit, pickUpRange, interactableLayers))
                return;

            _held = _hovered;
            _holdDistance = hit.distance;
            _held.OnPickUp();
        }

        // Call every frame while the interaction button is held.
        // Passes the desired position to the held object — the object drives
        // its own movement so it can respect physics constraints.
        public void OnGrabHeld()
        {
            if (_held == null) return;

            Ray ray = CenterRay();
            Vector3 targetPosition = ray.origin + ray.direction * _holdDistance;
            _held.SetHoldTarget(targetPosition);
        }

        // Call when the interaction button is released.
        // Drops the held object and restores its physics.
        public void OnGrabReleased()
        {
            if (_held == null) return;

            _held.OnDrop();
            _held = null;
        }

        public void ApplyRotationJoystick(Vector2 joystickAxis)
        {
            if (_held == null) return;
            Vector2 dominant = Mathf.Abs(joystickAxis.x) >= Mathf.Abs(joystickAxis.y)
                ? new Vector2(joystickAxis.x, 0f)
                : new Vector2(0f, joystickAxis.y);

            float maxRadPerSec = maxRotationSpeed * Mathf.Deg2Rad;
            float yawRate      =  dominant.x * maxRadPerSec;
            float pitchRate    = -dominant.y * maxRadPerSec; // invert: drag-up tilts toward player

            Vector3 angularVelocity = Vector3.up             * yawRate
                                    + _camera.transform.right * pitchRate;

            _held.SetRotationVelocity(angularVelocity);
        }

        public void ClearState()
        {
            // Drop any held object without restoring its state — it's about to be destroyed.
            _held    = null;

            // Clear hover without calling OnHoverExit — the renderer is about to be destroyed.
            _hovered = null;
        }

        //Returns true if an object is currently being held
        public bool IsHolding => _held != null;

        // ── Helpers ───────────────────────────────────────────────────────────

        private Interactable RaycastCenter(out RaycastHit hitInfo)
        {
            if (!Physics.Raycast(CenterRay(), out hitInfo, pickUpRange, interactableLayers))
                return null;

            return hitInfo.collider.GetComponentInParent<Interactable>();
        }

        private Ray CenterRay()
        {
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            return _camera.ScreenPointToRay(center);
        }
    }
}
