using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class BoatTestPlayer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform view;
        [SerializeField] private SwimAnimationController swimAnimation;

        [Header("Walking")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.2f;
        [SerializeField, Min(0f)] private float groundAcceleration = 20f;
        [SerializeField, Min(0f)] private float airAcceleration = 6f;
        [SerializeField, Min(0f)] private float gravity = 22f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.15f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
        [SerializeField, Min(0.05f)] private float groundProbeDistance = 0.32f;

        [Header("Swimming")]
        [SerializeField, Min(0f)] private float swimSpeed = 3.2f;
        [SerializeField, Min(0f)] private float swimAcceleration = 8f;
        [SerializeField, Min(0f)] private float verticalSwimSpeed = 2.5f;
        [SerializeField, Min(0f)] private float waterDrag = 3.5f;
        [Tooltip("Water depth above the player's feet required to enter swimming.")]
        [SerializeField, Min(0f)] private float swimEnterDepth = 0.62f;
        [Tooltip("Smaller than Enter Depth to prevent rapid state switching at the surface.")]
        [SerializeField, Min(0f)] private float swimExitDepth = 0.36f;
        [SerializeField] private bool swimInViewDirection = true;

        [Header("Camera and Cursor")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
        [SerializeField] private Vector2 pitchLimits = new Vector2(-82f, 82f);
        [SerializeField] private bool lockCursorOnStart = true;

        private CharacterController controller;
        private Vector3 movementVelocity;
        private float verticalVelocity;
        private float pitch;
        private float lastGroundedTime = float.NegativeInfinity;
        private float lastJumpPressedTime = float.NegativeInfinity;
        private Transform groundPlatform;
        private Vector3 previousPlatformPosition;
        private Quaternion previousPlatformRotation;
        private bool skipLookThisFrame;
        private bool menuOpen;

        public bool IsSwimming { get; private set; }
        public bool IsGrounded { get; private set; }
        public float MovementAmount { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (view == null && Camera.main != null)
                view = Camera.main.transform;
            if (swimAnimation == null)
                swimAnimation = GetComponentInChildren<SwimAnimationController>(true);
        }

        private void Start()
        {
            if (view != null) pitch = Mathf.DeltaAngle(0f, view.localEulerAngles.x);
            SetCursorLocked(lockCursorOnStart);
        }

        private void Update()
        {
            skipLookThisFrame = false;
            if (!menuOpen)
            {
                HandleCursor();
                HandleLook();
            }
            UpdateSwimmingState();

            if (!IsSwimming)
                ApplyPlatformMotion();
            ProbeGround();
            HandleMovement();

            swimAnimation?.SetMovementState(IsSwimming, MovementAmount);
        }

        public void Configure(Transform cameraTransform, SwimAnimationController animation = null)
        {
            view = cameraTransform;
            swimAnimation = animation;
        }

        // Boarding should not carry underwater momentum or the old ground contact onto the deck.
        public void Board(Transform entry)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(entry.position, Quaternion.Euler(0, entry.eulerAngles.y, 0));
            controller.enabled = true;
            movementVelocity = Vector3.zero;
            verticalVelocity = 0;
            groundPlatform = null;
            IsSwimming = false;
            IsGrounded = false;
            lastJumpPressedTime = lastGroundedTime = float.NegativeInfinity;
            pitch = 18f;
            if (view != null) view.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public void SetMenuOpen(bool open)
        {
            menuOpen = open;
            SetCursorLocked(!open && enabled);
        }

        private void HandleCursor()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
                skipLookThisFrame = true;
                return;
            }

            // A click reaches this component only while the game window has focus.
            if (Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                SetCursorLocked(true);
                skipLookThisFrame = true;
            }
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleLook()
        {
            if (skipLookThisFrame || view == null || Mouse.current == null || Cursor.lockState != CursorLockMode.Locked)
                return;

            Vector2 look = Mouse.current.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(Vector3.up, look.x, Space.World);
            pitch = Mathf.Clamp(pitch - look.y, pitchLimits.x, pitchLimits.y);
            view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void UpdateSwimmingState()
        {
            if (!WaterHeightSampler.TrySample(transform.position, out WaterSample water))
            {
                IsSwimming = false;
                return;
            }

            float feetDepth = water.height - transform.position.y;
            IsSwimming = IsSwimming ? feetDepth > swimExitDepth : feetDepth > swimEnterDepth;
            if (IsSwimming)
            {
                groundPlatform = null;
                IsGrounded = false;
            }
        }

        private void HandleMovement()
        {
            Keyboard keyboard = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (!menuOpen && keyboard != null)
            {
                input.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                input = Vector2.ClampMagnitude(input, 1f);
                if (keyboard.spaceKey.wasPressedThisFrame)
                    lastJumpPressedTime = Time.time;
            }

            MovementAmount = input.magnitude;
            if (IsSwimming)
                MoveSwimming(input, keyboard);
            else
                MoveWalking(input);
        }

        private void MoveWalking(Vector2 input)
        {
            Vector3 desired = (transform.right * input.x + transform.forward * input.y) * moveSpeed;
            float acceleration = IsGrounded ? groundAcceleration : airAcceleration;
            Vector3 planar = new Vector3(movementVelocity.x, 0f, movementVelocity.z);
            planar = Vector3.MoveTowards(planar, desired, acceleration * Time.deltaTime);
            movementVelocity.x = planar.x;
            movementVelocity.z = planar.z;

            bool bufferedJump = Time.time - lastJumpPressedTime <= jumpBufferTime;
            bool canJump = Time.time - lastGroundedTime <= coyoteTime;
            if (bufferedJump && canJump)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
                lastJumpPressedTime = float.NegativeInfinity;
                lastGroundedTime = float.NegativeInfinity;
                IsGrounded = false;
            }
            else if (IsGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity -= gravity * Time.deltaTime;
            CollisionFlags flags = controller.Move((movementVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
                verticalVelocity = -2f;
        }

        private void MoveSwimming(Vector2 input, Keyboard keyboard)
        {
            float verticalInput = 0f;
            if (menuOpen) keyboard = null;
            if (keyboard != null)
                verticalInput = (keyboard.spaceKey.isPressed ? 1f : 0f) - (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed ? 1f : 0f);

            Vector3 forward = swimInViewDirection && view != null ? view.forward : transform.forward;
            Vector3 desiredDirection = forward * input.y + transform.right * input.x + Vector3.up * verticalInput;
            if (desiredDirection.sqrMagnitude > 1f)
                desiredDirection.Normalize();

            Vector3 desiredVelocity = desiredDirection * swimSpeed;
            desiredVelocity.y += verticalInput * Mathf.Max(0f, verticalSwimSpeed - swimSpeed);
            movementVelocity = Vector3.MoveTowards(movementVelocity, desiredVelocity, swimAcceleration * Time.deltaTime);
            movementVelocity = Vector3.MoveTowards(movementVelocity, Vector3.zero, waterDrag * 0.15f * Time.deltaTime);
            verticalVelocity = 0f;
            controller.Move(movementVelocity * Time.deltaTime);
        }

        private void ProbeGround()
        {
            if (IsSwimming)
                return;

            // Start above the deck. Sphere casts ignore colliders they overlap at the origin.
            float radius = Mathf.Max(0.08f, controller.radius * 0.8f);
            const float lift = .12f;
            Vector3 origin = transform.position + Vector3.up * (radius + lift);
            bool hitGround = Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit,
                groundProbeDistance + lift, ~0, QueryTriggerInteraction.Ignore);
            IsGrounded = controller.isGrounded || hitGround;
            if (IsGrounded)
                lastGroundedTime = Time.time;

            Transform candidate = hitGround && hit.rigidbody != null ? hit.rigidbody.transform : null;
            if (candidate == groundPlatform)
                return;

            groundPlatform = candidate;
            if (groundPlatform != null)
            {
                previousPlatformPosition = groundPlatform.position;
                previousPlatformRotation = groundPlatform.rotation;
            }
        }

        private void ApplyPlatformMotion()
        {
            if (groundPlatform == null)
                return;

            Quaternion rotationDelta = groundPlatform.rotation * Quaternion.Inverse(previousPlatformRotation);
            Vector3 relative = transform.position - previousPlatformPosition;
            Vector3 target = groundPlatform.position + rotationDelta * relative;
            controller.Move(target - transform.position);
            transform.Rotate(Vector3.up, Mathf.DeltaAngle(0f, rotationDelta.eulerAngles.y), Space.World);
            previousPlatformPosition = groundPlatform.position;
            previousPlatformRotation = groundPlatform.rotation;
        }
    }
}
