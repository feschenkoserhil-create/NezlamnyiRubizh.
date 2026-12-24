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
        private int lookFinger = -1;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraBasis == null && Camera.main != null) cameraBasis = Camera.main.transform;
        }

        private void Update()
        {
            ReadDesktopInput();
            ReadTouchInput();
            Move(Time.deltaTime);
        }

        public void SetMoveInput(Vector2 value) => moveInput = Vector2.ClampMagnitude(value, 1f);
        public void SetLookInput(Vector2 value) => lookInput = Vector2.ClampMagnitude(value, 1f);
        public void SetSprint(bool value) => sprintHeld = value;
        public void QueueJump() => jumpQueued = true;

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

        private void ReadTouchInput()
        {
            if (!Application.isMobilePlatform) return;
            Vector2 move = Vector2.zero;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.position.x < Screen.width * 0.48f)
                {
                    Vector2 origin = touch.position - touch.deltaPosition;
                    Vector2 delta = touch.position - origin;
                    move = Vector2.ClampMagnitude(delta / 90f, 1f);
                }
                else
                {
                    if (touch.phase == TouchPhase.Began) lookFinger = touch.fingerId;
                    if (touch.fingerId == lookFinger)
                        lookInput = Vector2.ClampMagnitude(touch.deltaPosition / 14f, 1f);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        if (touch.fingerId == lookFinger) { lookFinger = -1; lookInput = Vector2.zero; }
                }
            }
            if (Input.touchCount == 0) { moveInput = Vector2.zero; lookInput = Vector2.zero; }
            else moveInput = move;
        }

        private void Move(float dt)
        {
            Vector3 forward = cameraBasis != null ? cameraBasis.forward : transform.forward;
            Vector3 right = cameraBasis != null ? cameraBasis.right : transform.right;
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
