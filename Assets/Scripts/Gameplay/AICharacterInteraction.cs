using System;
using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(AICharacter))]
    public class AICharacterInteraction : Interactable
    {
        [Tooltip("Child GameObject that renders the light blue outline sphere.")]
        [SerializeField] private GameObject outlineObject;

        private AICharacter _aiCharacter;

        public event Action OnActionTriggered;

        private void Awake()
        {
            _aiCharacter = GetComponent<AICharacter>();
            isGrabbable  = false;
            hasAction    = true;

            if (outlineObject != null)
                outlineObject.SetActive(false);
        }
        public override void OnHoverEnter()
        {
            base.OnHoverEnter();
            if (outlineObject != null)
                outlineObject.SetActive(true);
        }

        public override void OnHoverExit()
        {
            base.OnHoverExit();
            if (outlineObject != null)
                outlineObject.SetActive(false);
        }

        public override void OnAction()
        {
            Debug.Log("[AICharacterInteraction] Action button pressed — triggering BeginPathing.");
            _aiCharacter.BeginPathing();

            if (outlineObject != null)
                outlineObject.SetActive(false);

            OnActionTriggered?.Invoke();
            enabled = false;
        }
    }
}
