using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public enum SoldierStance : byte { Standing = 0, Kneeling = 1, Crouching = 2, Prone = 3 }

    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 6.8f;
        [SerializeField] private float turnSharpness = 14f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float jumpHeight = 1.1f;
        [Header("Stances")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float kneelingHeight = 1.42f;
        [SerializeField] private float crouchingHeight = 1.12f;
        [SerializeField] private float proneHeight = 0.58f;
        [SerializeField] private float stanceTransitionSpeed = 10f;
        [SerializeField] private float kneelingSpeed = 0.68f;
        [SerializeField] private float crouchingSpeed = 0.48f;
        [SerializeField] private float proneSpeed = 0.22f;
        [Header("References")]
        [SerializeField] private Transform cameraBasis;
        [SerializeField] private Animator animator;

        private CharacterController controller;
        private Vector2 moveInput;
        private Vector2 lookInput;
        private float verticalVelocity;
        private float consumableSpeedMultiplier = 1f;
        private bool sprintHeld;
        private bool jumpQueued;
        private float leanInput;
        private bool leanLeftHeld;
        private bool leanRightHeld;
        private int lookFinger = -1;
        private float serverCameraYaw;
        private float serverCameraPitch;
        private bool hasServerCameraYaw;
        private bool externalNetworkInput;
        private SoldierStance stance;
        private float baseControllerRadius;
        private float targetHeight;
        private float targetCenterY;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            baseControllerRadius = controller.radius;
            standingHeight = Mathf.Max(standingHeight, controller.height);
            targetHeight = standingHeight;
            targetCenterY = standingHeight * 0.5f;
            if (cameraBasis == null && Camera.main != null) cameraBasis = Camera.main.transform;
        }

        private void Update()
        {
            if (!externalNetworkInput) ReadDesktopInput();
            Move(Time.deltaTime);
            UpdateStanceCollider(Time.deltaTime);
        }

        public void SetAnimator(Animator value) => animator = value;
        public Vector2 CurrentMoveInput => moveInput;
        public bool CurrentSprintInput => sprintHeld && stance == SoldierStance.Standing;
        public float CurrentLeanInput => leanInput;
        public void SetConsumableSpeedMultiplier(float value) => consumableSpeedMultiplier = Mathf.Clamp(value, 1f, 1.5f);
        public SoldierStance CurrentStance => stance;
        public void SetLeanInput(float value)
        {
            leanInput = stance == SoldierStance.Prone ? 0f : Mathf.Clamp(value, -1f, 1f);
        }

        public void SetLeanButton(bool left, bool held)
        {
            if (left) leanLeftHeld = held;
            else leanRightHeld = held;
            if (stance == SoldierStance.Prone) { leanInput = 0f; return; }
            leanInput = leanLeftHeld == leanRightHeld ? 0f : (leanLeftHeld ? -1f : 1f);
        }
        public float ServerCameraYaw => serverCameraYaw;
        public float ServerCameraPitch => serverCameraPitch;
        public bool HasServerCameraYaw => hasServerCameraYaw;
        public void SetServerCameraYaw(float yaw) { SetServerCameraRotation(yaw, serverCameraPitch); }
        public void SetServerCameraRotation(float yaw, float pitch)
        {
            serverCameraYaw = Mathf.Repeat(yaw, 360f);
            serverCameraPitch = Mathf.Clamp(pitch, -85f, 85f);
            hasServerCameraYaw = true;
        }
        public void SetExternalNetworkInputMode(bool enabled) { externalNetworkInput = enabled; }
        public void SetMoveInput(Vector2 value) => moveInput = Vector2.ClampMagnitude(value, 1f);
        public void SetLookInput(Vector2 value) => lookInput = Vector2.ClampMagnitude(value, 1f);
        public void SetSprint(bool value) => sprintHeld = value && stance == SoldierStance.Standing;
        public void QueueJump() { if (stance == SoldierStance.Standing) jumpQueued = true; }

        public void SetStance(SoldierStance value)
        {
            if ((byte)value > (byte)SoldierStance.Prone) return;
            stance = value;
            sprintHeld = false;
            if (stance == SoldierStance.Prone)
            {
                leanInput = 0f;
                leanLeftHeld = false;
                leanRightHeld = false;
            }
            switch (stance)
            {
                case SoldierStance.Kneeling: targetHeight = kneelingHeight; break;
                case SoldierStance.Crouching: targetHeight = crouchingHeight; break;
                case SoldierStance.Prone: targetHeight = proneHeight; break;
                default: targetHeight = standingHeight; break;
            }
            targetCenterY = targetHeight * 0.5f;
            if (animator != null) animator.SetInteger("Stance", (int)stance);
        }

        public void ToggleStance(SoldierStance requested)
        {
            SetStance(stance == requested ? SoldierStance.Standing : requested);
        }

        public Vector3 GetShotOriginOffset()
        {
            float vertical = stance == SoldierStance.Prone ? -0.82f :
                stance == SoldierStance.Crouching ? -0.38f :
                stance == SoldierStance.Kneeling ? -0.18f : 0f;
            Vector3 lateral = transform.right * (leanInput * 0.12f);
            return Vector3.up * vertical + lateral;
        }

        public void ResetMotion()
        {
            moveInput = Vector2.zero; lookInput = Vector2.zero; sprintHeld = false;
            jumpQueued = false; leanInput = 0f; verticalVelocity = 0f;
            SetStance(SoldierStance.Standing);
            if (animator != null)
            {
                animator.SetFloat("MoveSpeed", 0f);
                animator.SetBool("Grounded", controller != null && controller.isGrounded);
            }
        }

        private void UpdateStanceCollider(float dt)
        {
            if (controller == null) return;
            float h = Mathf.Lerp(controller.height, targetHeight, 1f - Mathf.Exp(-stanceTransitionSpeed * dt));
            controller.height = Mathf.Max(controller.radius * 2f, h);
            Vector3 center = controller.center;
            center.y = Mathf.Lerp(center.y, targetCenterY, 1f - Mathf.Exp(-stanceTransitionSpeed * dt));
            controller.center = center;
            controller.radius = Mathf.Min(baseControllerRadius, controller.height * 0.48f);
        }

        private void ReadDesktopInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Application.isMobilePlatform) return;
            moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            moveInput = Vector2.ClampMagnitude(moveInput, 1f);
            sprintHeld = Input.GetKey(KeyCode.LeftShift) && stance == SoldierStance.Standing;
            if (Input.GetButtonDown("Jump")) QueueJump();
            if (Input.GetKeyDown(KeyCode.C)) ToggleStance(SoldierStance.Crouching);
            if (Input.GetKeyDown(KeyCode.Z)) ToggleStance(SoldierStance.Prone);
            if (Input.GetKeyDown(KeyCode.X)) ToggleStance(SoldierStance.Kneeling);
            if (Input.GetMouseButton(1))
                lookInput = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            else lookInput = Vector2.zero;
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
            if (jumpQueued && controller.isGrounded && stance == SoldierStance.Standing)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpQueued = false;
            verticalVelocity += gravity * dt;
            float speed;
            if (stance == SoldierStance.Prone) speed = proneSpeed;
            else if (stance == SoldierStance.Crouching) speed = crouchingSpeed;
            else if (stance == SoldierStance.Kneeling) speed = kneelingSpeed;
            else speed = sprintHeld ? sprintSpeed * consumableSpeedMultiplier : walkSpeed;
            Vector3 velocity = wish * speed + Vector3.up * verticalVelocity;
            controller.Move(velocity * dt);
            if (animator != null)
            {
                animator.SetFloat("MoveSpeed", wish.magnitude * (sprintHeld ? 1.5f : 1f), 0.12f, dt);
                animator.SetBool("Grounded", controller.isGrounded);
                animator.SetInteger("Stance", (int)stance);
            }
        }
    }
}