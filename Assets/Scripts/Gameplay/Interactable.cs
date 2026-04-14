using UnityEngine;

namespace Hamster.Gameplay
{
    public class Interactable : MonoBehaviour
    {
        [Tooltip("Player can pick up and freely move this object.")]
        public bool isGrabbable;

        [Tooltip("Object has a defined action triggered by the interact button. " +
                 "Shows an indicator to the player when hovered.")]
        public bool hasAction;

        private bool _isHovered;

        public bool IsHovered => _isHovered;

        public virtual void OnHoverEnter()
        {
            _isHovered = true;
        }

        public virtual void OnHoverExit()
        {
            _isHovered = false;
        }

        public virtual void OnPickUp() { }

        public virtual void OnDrop() { }

        public virtual void SetHoldTarget(Vector3 targetPosition) { }

        public virtual void SetRotationVelocity(Vector3 worldAngularVelocity) { }

        public virtual void OnAction() { }
    }
}
