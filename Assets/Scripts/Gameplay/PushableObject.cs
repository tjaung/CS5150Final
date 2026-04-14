using System;
using System.Collections;
using UnityEngine;

namespace Hamster.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class PushableObject : Interactable
    {
        [Header("Highlight")]
        [Tooltip("Material applied to all enabled renderers when this object is hovered. " +
                 "Assign Block_Highlight.mat. If null, no highlight is shown.")]
        [SerializeField] private Material highlightMaterial;

        [Header("Hold")]
        [Tooltip("Angular damping applied to the Rigidbody while held. " +
                 "Higher values make the block stop spinning faster when the joystick returns to center.")]
        [SerializeField] private float holdAngularDamping = 6f;

        [Header("Respawn")]
        [Tooltip("How many units below the spawn Y the block must fall before respawning.")]
        [SerializeField] private float fallThreshold = 0.3f;

        public event Action OnPickedUp;

        public event Action OnDropped;

        public event Action OnSettled;

        [Tooltip("Duration in seconds for each fade (out and in).")]
        [SerializeField] private float fadeDuration = 0.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Rigidbody _rigidbody;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private PathNode _pathNode;

        private Material[][] _originalMaterials;

        // Base color read from the first enabled renderer's shared material.
        // Used during respawn fade.
        private Color _baseColor = Color.white;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private bool _isHeld;
        private bool _isRespawning;
        private Vector3 _holdTarget;

        // World space angular velocity set each frame from the rotation joystick.
        // Vector3.zero when the joystick is at center, angular damping decelerates the spin.
        private Vector3 _heldAngularVelocity;
        private bool _hasAngularVelocityInput;

        // Original damping values, saved/restored around a hold session.
        private float                _savedAngularDamping;
        private RigidbodyConstraints _savedConstraints;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _renderers = GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
            _pathNode = GetComponent<PathNode>();
            isGrabbable = true;

            // Store original material arrays and read base color for the respawn fade.
            _originalMaterials = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _originalMaterials[i] = _renderers[i].sharedMaterials;

                if (_renderers[i].enabled && _renderers[i].sharedMaterial != null)
                    _baseColor = _renderers[i].sharedMaterial.GetColor(BaseColorId);
            }
        }

        private void Update()
        {
            // Block grabbing while the AI character is resting on this node.
            isGrabbable = _pathNode == null || !_pathNode.isCharacterOn;
        }

        private void Start()
        {
            // Record world-space spawn transform after the level has been positioned.
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        private void FixedUpdate()
        {
            if (_isRespawning) return;

            if (_isHeld)
            {
                // Counteract gravity so it doesn't accumulate between steps.
                _rigidbody.AddForce(-Physics.gravity * _rigidbody.mass, ForceMode.Force);

                // Drive the block to the hold target in exactly one physics step —
                // no spring lag, sticks directly to the cursor.
                _rigidbody.linearVelocity = (_holdTarget - _rigidbody.position) / Time.fixedDeltaTime;

                // Rotation: directly set angular velocity from joystick so the block
                // responds immediately. When joystick returns to center, no input is
                // written and the Rigidbody's angular damping decelerates the spin.
                if (_hasAngularVelocityInput)
                {
                    _rigidbody.angularVelocity = _heldAngularVelocity;
                    _hasAngularVelocityInput   = false;
                }
                return;
            }
            if (transform.position.y < _spawnPosition.y - fallThreshold)
                StartCoroutine(RespawnRoutine());
        }

        // ── Respawn ───────────────────────────────────────────────────────────

        private IEnumerator RespawnRoutine()
        {
            _isRespawning = true;
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.isKinematic     = true;

            yield return StartCoroutine(FadeAlpha(1f, 0f));

            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);

            yield return StartCoroutine(FadeAlpha(0f, 1f));

            _rigidbody.isKinematic = false;
            _isRespawning = false;
        }

        private IEnumerator FadeAlpha(float from, float to)
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
                SetAlpha(alpha);
                yield return null;
            }
            SetAlpha(to);
        }

        // ── Interactable overrides ────────────────────────────────────────────
        public override void OnHoverEnter()
        {
            base.OnHoverEnter();
            if (_pathNode != null && _pathNode.isCharacterOn) return;
            if (highlightMaterial == null) return;

            foreach (Renderer r in _renderers)
                if (r.enabled)
                    r.sharedMaterial = highlightMaterial;
        }

        // <summary>Restores each renderer's original materials.
        public override void OnHoverExit()
        {
            base.OnHoverExit();
            for (int i = 0; i < _renderers.Length; i++)
                _renderers[i].sharedMaterials = _originalMaterials[i];
        }
        public override void OnPickUp()
        {
            base.OnPickUp();
            if (_isRespawning) return;
            _isHeld      = true;
            _holdTarget  = _rigidbody.position;

            _savedAngularDamping        = _rigidbody.angularDamping;
            _rigidbody.angularDamping   = holdAngularDamping;

            // Lift rotation constraints so the player can pitch and roll the block freely.
            // The constraints are restored on drop so they protect the block once placed.
            _savedConstraints           = _rigidbody.constraints;
            _rigidbody.constraints      = _savedConstraints & ~(
                RigidbodyConstraints.FreezeRotationX |
                RigidbodyConstraints.FreezeRotationY |
                RigidbodyConstraints.FreezeRotationZ);

            // Gravity stays on. the spring counteracts it in FixedUpdate.
            // Clear any existing velocity so the block doesn't drift on pickup.
            _rigidbody.linearVelocity  = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            OnPickedUp?.Invoke();
        }

        public override void OnDrop()
        {
            base.OnDrop();
            _isHeld                   = false;
            _hasAngularVelocityInput  = false;
            _rigidbody.angularDamping = _savedAngularDamping;

            // Restore only position constraints. Rotation constraints are intentionally
            // NOT restored so that gravity can tip the block to its natural resting face.
            RigidbodyConstraints positionOnly = _savedConstraints & (
                RigidbodyConstraints.FreezePositionX |
                RigidbodyConstraints.FreezePositionY |
                RigidbodyConstraints.FreezePositionZ);
            _rigidbody.constraints = positionOnly;

            OnDropped?.Invoke();
            StartCoroutine(WaitForSettleRoutine());
        }
        private IEnumerator WaitForSettleRoutine()
        {
            // Guarantee at least a few physics steps before polling so the body
            // has had time to leave its resting state and start responding to gravity.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            // Require two consecutive sleeping frames to avoid false positives.
            int sleepingFrames = 0;
            while (sleepingFrames < 2)
            {
                yield return new WaitForFixedUpdate();
                sleepingFrames = _rigidbody.IsSleeping() ? sleepingFrames + 1 : 0;
            }

            OnSettled?.Invoke();
        }

        public override void SetHoldTarget(Vector3 targetPosition)
        {
            _holdTarget = targetPosition;
        }

        public override void SetRotationVelocity(Vector3 worldAngularVelocity)
        {
            _heldAngularVelocity     = worldAngularVelocity;
            _hasAngularVelocityInput = true;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void SetAlpha(float alpha)
        {
            Color c = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
            foreach (Renderer r in _renderers)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}

