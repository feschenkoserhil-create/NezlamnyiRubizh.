using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 6.8f;
        [SerializeField] private float turnSharpness = 14f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float jumpHeight = 1.1f;
        [Header("References")]
        [SerializeField] private Transform cameraBasis;
        [SerializeField] private Animator animator;

        private CharacterController controller;
        private Vector2 moveInput;
        private Vector2 lookInput;
        private float verticalVelocity;
        private bool sprintHeld;
        private bool jumpQueued;
        private float leanInput;
        private int lookFinger = -1;
        private float serverCameraYaw;
        private bool hasServerCameraYaw;
        private bool externalNetworkInput;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraBasis == null && Camera.main != null) cameraBasis = Camera.main.transform;
        }

        private void Update()
        {
            if (!externalNetworkInput) ReadDesktopInput();
            Move(Time.deltaTime);
        }

        public void SetAnimator(Animator value) => animator = value;
        public Vector2 CurrentMoveInput => moveInput;
        public bool CurrentSprintInput => sprintHeld;
        public float CurrentLeanInput => leanInput;
        public void SetLeanInput(float value) => leanInput = Mathf.Clamp(value, -1f, 1f);
        public void SetServerCameraYaw(float yaw) { serverCameraYaw = yaw; hasServerCameraYaw = true; }
        public void SetExternalNetworkInputMode(bool enabled) { externalNetworkInput = enabled; }
        public void SetMoveInput(Vector2 value) => moveInput = Vector2.ClampMagnitude(value, 1f);
        public void SetLookInput(Vector2 value) => lookInput = Vector2.ClampMagnitude(value, 1f);
        public void SetSprint(bool value) => sprintHeld = value;
        public void QueueJump() => jumpQueued = true;

        public void ResetMotion()
        {
            moveInput = Vector2.zero;
            lookInput = Vector2.zero;
            sprintHeld = false;
            jumpQueued = false;
            leanInput = 0f;
            verticalVelocity = 0f;
            if (animator != null)
            {
                animator.SetFloat("MoveSpeed", 0f);
                animator.SetBool("Grounded", controller != null && controller.isGrounded);
            }
        }

        private void ReadDesktopInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Application.isMobilePlatform) return;
            moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            moveInput = Vector2.ClampMagnitude(moveInput, 1f);
            sprintHeld = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetButtonDown("Jump")) jumpQueued = true;
            if (Input.GetMouseButton(1))
                lookInput = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            else
                lookInput = Vector2.zero;
#endif
        }

        private void Move(float dt)
        {
            Vector3 forward = hasServerCameraYaw
                ? Quaternion.Euler(0f, serverCameraYaw, 0f) * Vector3.forward
                : (cameraBasis != null ? cameraBasis.forward : transform.forward);
            Vector3 right = hasServerCameraYaw
                ? Quaternion.Euler(0f, serverCameraYaw, 0f) * Vector3.right
                : (cameraBasis != null ? cameraBasis.right : transform.right);
            forward.y = 0f; right.y = 0f;
            forward.Normalize(); right.Normalize();
            Vector3 wish = Vector3.ClampMagnitude(forward * moveInput.y + right * moveInput.x, 1f);

            if (wish.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(wish, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSharpness * dt);
            }

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (jumpQueued && controller.isGrounded)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpQueued = false;
            verticalVelocity += gravity * dt;

            float speed = sprintHeld ? sprintSpeed : walkSpeed;
            Vector3 velocity = wish * speed + Vector3.up * verticalVelocity;
            controller.Move(velocity * dt);

            if (animator != null)
            {
                animator.SetFloat("MoveSpeed", wish.magnitude * (sprintHeld ? 1.5f : 1f), 0.12f, dt);
                animator.SetBool("Grounded", controller.isGrounded);
            }
        }
    }
}
