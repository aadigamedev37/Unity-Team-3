using UnityEngine;

/// <summary>
/// Drives the humanoid player Animator from CharacterController movement,
/// enabling idle, walk, run, jump, and free-fall animations without modifying existing controllers.
/// </summary>
public class PlayerAnimationAdapter : MonoBehaviour
{
    private CharacterController characterController;
    private PlayerController playerController;
    private StealMan.Combat.PlayerWeapon playerWeapon;
    private Animator animator;

    [SerializeField] private float speedDampTime = 0.1f;
    private bool hasIsCrouchingParam = false;
    private bool hasMoveXParam = false;
    private bool hasMoveYParam = false;
    private bool hasIsAimingParam = false;
    private bool hasIsSprintingParam = false;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        playerController = GetComponent<PlayerController>();
        playerWeapon = GetComponent<StealMan.Combat.PlayerWeapon>() ?? GetComponentInChildren<StealMan.Combat.PlayerWeapon>();
        animator = GetComponentInChildren<Animator>();
        CheckParameters();
    }

    private void CheckParameters()
    {
        if (animator == null) return;
        hasIsCrouchingParam = false;
        hasMoveXParam = false;
        hasMoveYParam = false;
        hasIsAimingParam = false;
        hasIsSprintingParam = false;

        foreach (var p in animator.parameters)
        {
            if (p.name == "IsCrouching") hasIsCrouchingParam = true;
            else if (p.name == "MoveX") hasMoveXParam = true;
            else if (p.name == "MoveY") hasMoveYParam = true;
            else if (p.name == "IsAiming") hasIsAimingParam = true;
            else if (p.name == "IsSprinting") hasIsSprintingParam = true;
        }
    }

    private void Update()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
            if (animator == null) return;
            CheckParameters();
        }

        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }

        if (playerWeapon == null)
        {
            playerWeapon = GetComponent<StealMan.Combat.PlayerWeapon>() ?? GetComponentInChildren<StealMan.Combat.PlayerWeapon>();
        }

        float horizontalSpeed = 0f;
        bool isGrounded = true;
        float verticalVel = 0f;

        if (characterController != null)
        {
            Vector3 vel = characterController.velocity;
            verticalVel = vel.y;
            vel.y = 0f;
            horizontalSpeed = vel.magnitude;
            isGrounded = characterController.isGrounded;
        }

        bool crouching = playerController != null && playerController.IsCrouching;
        bool sprinting = playerController != null && playerController.IsSprinting;
        bool aiming = playerController != null && playerController.IsAiming;
        float moveX = playerController != null ? playerController.MoveX : 0f;
        float moveY = playerController != null ? playerController.MoveY : (horizontalSpeed / 4f);

        // Smooth damped speed and 6-way locomotion updates
        animator.SetFloat("Speed", horizontalSpeed, speedDampTime, Time.deltaTime);
        animator.SetFloat("MotionSpeed", crouching ? 0.75f : 1f);
        animator.SetBool("Grounded", isGrounded);
        animator.SetBool("Jump", !isGrounded && verticalVel > 0.5f);
        animator.SetBool("FreeFall", !isGrounded && verticalVel < -0.5f);

        if (hasMoveXParam) animator.SetFloat("MoveX", moveX, speedDampTime, Time.deltaTime);
        if (hasMoveYParam) animator.SetFloat("MoveY", moveY, speedDampTime, Time.deltaTime);
        if (hasIsAimingParam) animator.SetBool("IsAiming", aiming);
        if (hasIsSprintingParam) animator.SetBool("IsSprinting", sprinting);
        if (hasIsCrouchingParam) animator.SetBool("IsCrouching", crouching);

        // Layer 1 (UpperBody) weight blending: overrides upper body when armed/aiming
        if (animator.layerCount > 1)
        {
            bool isArmed = playerWeapon != null && playerWeapon.gameObject.activeInHierarchy && playerWeapon.enabled;
            float targetUpperWeight = (aiming || isArmed) ? 1.0f : 0.0f;
            float curUpperWeight = animator.GetLayerWeight(1);
            animator.SetLayerWeight(1, Mathf.MoveTowards(curUpperWeight, targetUpperWeight, Time.deltaTime * 6f));
        }
    }
}
