using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class BoatTestPlayer : MonoBehaviour
    {
        [SerializeField] private Transform view;
        [SerializeField] private float moveSpeed = 4.2f;
        [SerializeField] private float acceleration = 18f;
        [SerializeField] private float gravity = 22f;
        [SerializeField] private float jumpHeight = 1.15f;
        [SerializeField] private float mouseSensitivity = 0.12f;
        [SerializeField] private float groundProbeDistance = 0.32f;

        private CharacterController controller;
        private Vector3 planarVelocity;
        private float verticalVelocity;
        private float pitch;
        private Transform groundPlatform;
        private Vector3 previousPlatformPosition;
        private Quaternion previousPlatformRotation;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (view == null && Camera.main != null)
                view = Camera.main.transform;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            HandleCursor();
            ApplyPlatformMotion();
            ProbeGround();
            HandleLook();
            HandleMovement();
        }

        public void Configure(Transform cameraTransform)
        {
            view = cameraTransform;
        }

        private void HandleCursor()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void HandleLook()
        {
            if (view == null || Mouse.current == null || Cursor.lockState != CursorLockMode.Locked)
                return;

            Vector2 look = Mouse.current.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(Vector3.up, look.x, Space.World);
            pitch = Mathf.Clamp(pitch - look.y, -82f, 82f);
            view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 input = Vector2.zero;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                input.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                input = Vector2.ClampMagnitude(input, 1f);
            }

            Vector3 desired = (transform.right * input.x + transform.forward * input.y) * moveSpeed;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, acceleration * Time.deltaTime);

            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            if (controller.isGrounded && keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
            verticalVelocity -= gravity * Time.deltaTime;

            CollisionFlags flags = controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
                verticalVelocity = -2f;
        }

        private void ProbeGround()
        {
            Vector3 origin = transform.position + Vector3.up * 0.2f;
            float radius = Mathf.Max(0.08f, controller.radius * 0.8f);
            if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, groundProbeDistance + 0.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform candidate = hit.rigidbody != null ? hit.rigidbody.transform : null;
                if (candidate != groundPlatform)
                {
                    groundPlatform = candidate;
                    if (groundPlatform != null)
                    {
                        previousPlatformPosition = groundPlatform.position;
                        previousPlatformRotation = groundPlatform.rotation;
                    }
                }
            }
            else
            {
                groundPlatform = null;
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
            float yawDelta = rotationDelta.eulerAngles.y;
            if (yawDelta > 180f)
                yawDelta -= 360f;
            transform.Rotate(Vector3.up, yawDelta, Space.World);
            previousPlatformPosition = groundPlatform.position;
            previousPlatformRotation = groundPlatform.rotation;
        }
    }
}
