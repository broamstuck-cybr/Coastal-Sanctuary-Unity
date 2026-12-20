using UnityEngine;
using UnityEngine.InputSystem;

namespace CoastalSanctuary.Runtime
{
    /// <summary>
    /// Genshin-style third-person hero controller using Unity Input System and CharacterController.
    /// Includes camera-relative movement, sprint/dash burst, jump gravity, Q/X/E/R skill hooks,
    /// and automatic weapon stowing after idling for 4.5 seconds.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class ThirdPersonHeroController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float runSpeed = 6.4f;
        [SerializeField] private float dashSpeed = 12.0f;
        [SerializeField] private float dashDuration = 0.18f;
        [SerializeField] private float turnSmoothSpeed = 12.0f;
        [SerializeField] private float jumpHeight = 1.6f;
        [SerializeField] private float gravity = -19.6f;

        [Header("Weapon Auto-Stow")]
        [SerializeField] private GameObject weaponVisual;
        [SerializeField] private float weaponStowDelay = 4.5f;

        [Header("References")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Animator animator;

        private CharacterController controller;
        private Vector3 velocity;
        private float dashTimer;
        private float weaponStowTimer;
        private bool isArmed;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int ArmedHash = Animator.StringToHash("Armed");
        private static readonly int SkillTriggerHash = Animator.StringToHash("Skill");
        private static readonly int SkillSlotHash = Animator.StringToHash("SkillSlot");

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
            SetWeaponArmed(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool grounded = controller.isGrounded;
            if (grounded && velocity.y < 0f)
            {
                velocity.y = -2f;
            }

            Vector2 moveInput = Vector2.zero;
            if (keyboard.wKey.isPressed) moveInput.y += 1f;
            if (keyboard.sKey.isPressed) moveInput.y -= 1f;
            if (keyboard.dKey.isPressed) moveInput.x += 1f;
            if (keyboard.aKey.isPressed) moveInput.x -= 1f;
            moveInput = Vector2.ClampMagnitude(moveInput, 1f);

            bool sprinting = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (keyboard.leftShiftKey.wasPressedThisFrame && moveInput.sqrMagnitude > 0.01f && grounded)
            {
                dashTimer = dashDuration;
            }

            Vector3 moveDir = Vector3.zero;
            if (moveInput.sqrMagnitude > 0.01f && cameraTransform != null)
            {
                Vector3 camForward = cameraTransform.forward;
                Vector3 camRight = cameraTransform.right;
                camForward.y = 0f;
                camRight.y = 0f;
                camForward.Normalize();
                camRight.Normalize();

                moveDir = (camForward * moveInput.y + camRight * moveInput.x).normalized;
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSmoothSpeed * Time.deltaTime);
            }

            float targetSpeed = moveDir.sqrMagnitude > 0.01f ? (sprinting ? runSpeed : walkSpeed) : 0f;
            if (dashTimer > 0f)
            {
                dashTimer -= Time.deltaTime;
                targetSpeed = dashSpeed;
                if (moveDir.sqrMagnitude < 0.01f) moveDir = transform.forward;
            }

            if (grounded && keyboard.spaceKey.wasPressedThisFrame)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            velocity.y += gravity * Time.deltaTime;
            Vector3 horizontal = moveDir * targetSpeed;
            controller.Move((horizontal + velocity) * Time.deltaTime);

            HandleCombatInput(keyboard);

            if (isArmed)
            {
                weaponStowTimer -= Time.deltaTime;
                if (weaponStowTimer <= 0f)
                {
                    SetWeaponArmed(false);
                }
            }

            if (animator != null)
            {
                animator.SetFloat(SpeedHash, targetSpeed / runSpeed, 0.12f, Time.deltaTime);
                animator.SetBool(GroundedHash, grounded);
                animator.SetBool(ArmedHash, isArmed);
            }
        }

        private void HandleCombatInput(Keyboard keyboard)
        {
            int slot = 0;
            if (keyboard.kKey.wasPressedThisFrame) slot = 0;
            else if (keyboard.qKey.wasPressedThisFrame) slot = 1;
            else if (keyboard.xKey.wasPressedThisFrame) slot = 2;
            else if (keyboard.eKey.wasPressedThisFrame) slot = 3;
            else if (keyboard.rKey.wasPressedThisFrame) slot = 4;
            else return;

            SetWeaponArmed(true);
            weaponStowTimer = weaponStowDelay;

            if (animator != null)
            {
                animator.SetInteger(SkillSlotHash, slot);
                animator.SetTrigger(SkillTriggerHash);
            }
        }

        public void SetWeaponArmed(bool armed)
        {
            isArmed = armed;
            if (weaponVisual != null)
            {
                weaponVisual.SetActive(armed);
            }
        }
    }
}
