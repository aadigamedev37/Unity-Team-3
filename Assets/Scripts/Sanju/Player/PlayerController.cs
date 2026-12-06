
//production ready script



using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour, IPlayerAgent, IPlayerController
{
    //Header for initializing speed, gravity values and movement reference
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float crouchSpeed = 2.1f;
    [SerializeField] private float sprintSpeed = 6.5f;
    [SerializeField] private float sprintFootstepMultiplier = 1.6f;
    [SerializeField] private float acceleration = 9.0f;
    [SerializeField] private float deceleration = 12.0f;
    [SerializeField] private float rotationSmoothTime = 0.12f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private Transform movementReference;

    [Header("Crouch & Stealth")]
    [SerializeField] private bool isCrouching = false;
    [SerializeField] private float standingHeight = 2.0f;
    [SerializeField] private float crouchingHeight = 1.2f;
    [SerializeField] private Vector3 standingCenter = Vector3.zero;
    [SerializeField] private Vector3 crouchingCenter = new Vector3(0f, -0.4f, 0f);
    [SerializeField] private float crouchTransitionSpeed = 10f;
    [SerializeField] private float ceilingCheckRadius = 0.28f;
    [SerializeField] private LayerMask ceilingLayers = ~0;
    [Range(0.1f, 1f)]
    [SerializeField] private float crouchVisibilityMultiplier = 0.65f;
    [Range(0.1f, 1f)]
    [SerializeField] private float crouchFootstepRadiusMultiplier = 0.4f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float jumpTimeout = 0.15f;
    private float jumpTimeoutDelta = 0f;
    private bool jumpRequested = false;

    private float jumpBufferedUntil = -1f;
    private float lastGroundedTime = -10f;
    private bool jumpConsumed;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private CharacterController characterController; //reference to the CharacterController
    private StealMan.Combat.PlayerWeapon playerWeapon; //reference to PlayerWeapon for aiming checks
    private Vector3 currentVelocity; // smoothed horizontal movement velocity
    private Vector3 verticalVelocity; //stores the player's vertical falling velocity
    private float targetRotationYaw = 0f;
    private float rotationVelocity = 0f;
    private bool isFrozen; //checks whether the player is currently frozen
    private bool isSprinting = false;
    private bool mobileSprintActive = false;
    private float moveX = 0f;
    private float moveY = 0f;
    private Vector3 initialSpawnPosition;
    private Quaternion initialSpawnRotation;

    public bool IsCrouching => isCrouching;
    public bool IsSprinting => isSprinting;
    public float MoveX => moveX;
    public float MoveY => moveY;
    public bool IsAiming => playerWeapon != null && (playerWeapon.IsAiming || playerWeapon.AimOverride);
    public bool IsInCover { get; set; } = false;
    public float CrouchVisibilityMultiplier => (isCrouching && IsInCover && !IsAiming) ? 0.35f : (isCrouching ? crouchVisibilityMultiplier : 1.0f);
    public float CrouchFootstepRadiusMultiplier => isCrouching ? crouchFootstepRadiusMultiplier : 1.0f;
    public float FootstepRadiusMultiplier => isCrouching ? crouchFootstepRadiusMultiplier : (isSprinting ? sprintFootstepMultiplier : 1.0f);
    public float CurrentSpeed => currentVelocity.magnitude;

    public void SetSprint(bool sprint) => mobileSprintActive = sprint;
    public void ToggleSprint() => mobileSprintActive = !mobileSprintActive;

    private void Awake()
    {
        transform.localScale = Vector3.one; // Strictly lock player root scale to (1, 1, 1)
        characterController = GetComponent<CharacterController>(); //initialize the CharacterController here
        playerWeapon = GetComponent<StealMan.Combat.PlayerWeapon>() ?? GetComponentInChildren<StealMan.Combat.PlayerWeapon>();

        if (characterController != null)
        {
            // Dynamically synchronize standing & crouch dimensions with authored CharacterController
            standingHeight = characterController.height;
            standingCenter = characterController.center;
            float capsuleBottom = standingCenter.y - (standingHeight * 0.5f);
            crouchingHeight = standingHeight * 0.6f;
            crouchingCenter = new Vector3(standingCenter.x, capsuleBottom + (crouchingHeight * 0.5f), standingCenter.z);
        }

        if (movementReference == null)
        {
            var mainCam = Camera.main;
            movementReference = mainCam != null ? mainCam.transform : transform;
        }
    }

    private void Start()
    {
        initialSpawnPosition = transform.position;
        initialSpawnRotation = transform.rotation;
        verticalVelocity = Vector3.zero;

        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (characterController != null && characterController.enabled)
        {
            // Initial downward nudge to immediately latch to floor geometry
            characterController.Move(Vector3.down * 0.05f);
        }
    }

    private void Update()
    {
        // Out-of-bounds safety net: if player falls into a pit or void, restart level
        if (transform.position.y < -10f)
        {
            var restart = FindAnyObjectByType<RestartSystem>();
            if (restart != null)
            {
                restart.RestartCurrentLevel();
            }
            else
            {
                ResetToSpawn(initialSpawnPosition, initialSpawnRotation);
            }
        }

        // Editor / PC QA Crouch Toggle shortcut
        if (!isFrozen && Input.GetKeyDown(KeyCode.C))
        {
            ToggleCrouch();
        }

        // Smooth CharacterController crouch height & center transition
        UpdateCrouchDimensions(Time.deltaTime);
    }

    public bool ToggleCrouch()
    {
        if (isCrouching)
        {
            // Trying to stand up: verify ceiling clearance first
            if (CanStandUp())
            {
                isCrouching = false;
                return true;
            }
            else
            {
                Debug.Log("[PlayerController] Cannot stand up - low ceiling detected!");
                return false;
            }
        }
        else
        {
            isCrouching = true;
            return true;
        }
    }

    public void SetCrouch(bool crouch)
    {
        if (crouch)
        {
            isCrouching = true;
        }
        else if (CanStandUp())
        {
            isCrouching = false;
        }
    }

    public bool CanStandUp()
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        Vector3 origin = transform.position + Vector3.up * (crouchingCenter.y + (crouchingHeight * 0.5f));
        float checkDistance = (standingCenter.y + (standingHeight * 0.5f)) - (crouchingCenter.y + (crouchingHeight * 0.5f)) + 0.05f;
        
        // Raycast and SphereCast ceiling verification
        if (Physics.Raycast(origin, Vector3.up, checkDistance, ceilingLayers, QueryTriggerInteraction.Ignore))
            return false;
            
        if (Physics.SphereCast(origin, ceilingCheckRadius, Vector3.up, out RaycastHit _, checkDistance, ceilingLayers, QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }

    private void UpdateCrouchDimensions(float dt)
    {
        if (characterController == null || !characterController.enabled) return;

        float targetHeight = isCrouching ? crouchingHeight : standingHeight;
        Vector3 targetCenter = isCrouching ? crouchingCenter : standingCenter;

        characterController.height = Mathf.MoveTowards(characterController.height, targetHeight, dt * crouchTransitionSpeed);
        characterController.center = Vector3.MoveTowards(characterController.center, targetCenter, dt * crouchTransitionSpeed);
    }

    //Player-side movement function.
    //The Input System will provide the Vector2 input from outside this class.
    public void HandleMovement(Vector2 input)
    {
        if (isFrozen)
        {
            currentVelocity = Vector3.MoveTowards(currentVelocity, Vector3.zero, deceleration * Time.deltaTime);
            return;
        }

        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        //Get the forward and right directions from the movement reference
        if (movementReference == null)
        {
            var mainCam = Camera.main;
            movementReference = mainCam != null ? mainCam.transform : transform;
        }

        Vector3 forward = movementReference.forward;
        Vector3 right = movementReference.right;

        //Ignore vertical rotation so movement stays on the ground plane
        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        if (playerWeapon == null)
            playerWeapon = GetComponent<StealMan.Combat.PlayerWeapon>() ?? GetComponentInChildren<StealMan.Combat.PlayerWeapon>();

        bool isAiming = playerWeapon != null && (playerWeapon.IsAiming || playerWeapon.AimOverride);
        bool autoSprint = Mohit.MetaSystems.SettingsManager.Instance != null && Mohit.MetaSystems.SettingsManager.Instance.AutoSprint && input.magnitude > 0.85f;
        bool sprintInput = Input.GetKey(KeyCode.LeftShift) || mobileSprintActive || autoSprint;
        isSprinting = sprintInput && !isCrouching && !isAiming && input.sqrMagnitude > 0.05f;

        //Convert 2D input into 3D movement direction
        Vector3 inputDir = right * input.x + forward * input.y;
        float baseSpeed = isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : moveSpeed);
        float targetSpeed = baseSpeed * Mathf.Clamp01(input.magnitude);
        Vector3 targetVelocity = inputDir.sqrMagnitude > 0.001f ? inputDir.normalized * targetSpeed : Vector3.zero;

        // Smooth anti-bot acceleration / deceleration
        float rate = targetVelocity.sqrMagnitude > currentVelocity.sqrMagnitude ? acceleration : deceleration;
        if (Vector3.Dot(currentVelocity, targetVelocity) < 0f) rate = Mathf.Max(acceleration, deceleration) * 1.5f;
        currentVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, rate * Time.deltaTime);

        // 6-Way Locomotion & Facing Handling
        if (isAiming)
        {
            // When aiming: face camera aim direction on ground plane
            if (forward.sqrMagnitude > 0.001f)
            {
                Quaternion targetAimRot = Quaternion.LookRotation(forward);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetAimRot, 720f * Time.deltaTime);
            }

            // Directional strafe inputs in character local space (-1 to +1)
            Vector3 localVel = transform.InverseTransformDirection(currentVelocity);
            moveX = Mathf.Clamp(localVel.x / moveSpeed, -1f, 1f);
            moveY = Mathf.Clamp(localVel.z / moveSpeed, -1f, 1f);
        }
        else
        {
            // When exploring: smooth free-run facing towards movement direction
            if (currentVelocity.sqrMagnitude > 0.04f)
            {
                targetRotationYaw = Mathf.Atan2(currentVelocity.x, currentVelocity.z) * Mathf.Rad2Deg;
                float smoothedYaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetRotationYaw, ref rotationVelocity, rotationSmoothTime);
                transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
            }

            moveX = 0f;
            if (isSprinting)
            {
                moveY = 1.0f + Mathf.Clamp01((currentVelocity.magnitude - moveSpeed) / Mathf.Max(0.1f, sprintSpeed - moveSpeed));
            }
            else
            {
                moveY = currentVelocity.magnitude / moveSpeed;
            }
        }

        if (jumpTimeoutDelta > 0f)
        {
            jumpTimeoutDelta -= Time.deltaTime;
        }

        bool grounded = IsGroundedForMovement();
        if (grounded && verticalVelocity.y <= 0f)
        {
            lastGroundedTime = Time.time;
            jumpConsumed = false;
            verticalVelocity.y = -2f;
        }
        if (jumpRequested && Time.time > jumpBufferedUntil) jumpRequested = false;
        if (jumpRequested && !jumpConsumed && Time.time - lastGroundedTime <= 0.1f && jumpTimeoutDelta <= 0f && !isCrouching)
        {
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpTimeoutDelta = jumpTimeout;
            jumpRequested = false;
            jumpConsumed = true;
            lastGroundedTime = -10f;
        }
        //Apply gravity over time
        verticalVelocity.y += gravity * Time.deltaTime;

        //Combine horizontal damped velocity and vertical velocity
        Vector3 finalMovement = currentVelocity + verticalVelocity;

        //Move the CharacterController once using the combined movement
        characterController.Move(finalMovement * Time.deltaTime);
    }

public void Jump() { if (isFrozen || Time.timeScale <= 0f || isCrouching) return; jumpRequested = true; jumpBufferedUntil = Time.time + 0.12f; }

    //Function used to freeze the player
    public bool IsFrozen => isFrozen;

    public void Freeze()
    {
        isFrozen = true; //set frozen state
        verticalVelocity = Vector3.zero; //clear downward velocity
    }

    //Function used to unfreeze the player
    public void Unfreeze()
    {
        isFrozen = false; //allow movement again
        currentVelocity = Vector3.zero;

        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (characterController != null && !characterController.enabled)
            characterController.enabled = true;

        if (playerWeapon == null)
            playerWeapon = GetComponent<StealMan.Combat.PlayerWeapon>() ?? GetComponentInChildren<StealMan.Combat.PlayerWeapon>();

        // Clear aim override so player isn't stuck in slow aim-walk after shadow interaction
        if (playerWeapon != null && !Input.GetMouseButton(1))
        {
            playerWeapon.AimOverride = false;
        }

        // Restore normal locomotion speed: if crouch is not physically held, stand up
        bool crouchHeld = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
        if (!crouchHeld && isCrouching && CanStandUp())
        {
            isCrouching = false;
            var hud = FindAnyObjectByType<StealMan.UI.CombatHUD>();
            if (hud != null) hud.UpdateCrouchVisuals(false);
        }

        // Restore Time.timeScale to 1.0f unless Focus is actively held
        bool focusHeld = Input.GetKey(KeyCode.F);
        if (!focusHeld)
        {
            if (StealMan.Combat.FocusAbilityController.Instance != null)
            {
                StealMan.Combat.FocusAbilityController.Instance.SetFocusActive(false);
                StealMan.Combat.FocusAbilityController.Instance.ForceRestoreTimeScale();
            }
            else
            {
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
        }
    }

    //Reset the player to the specified spawn position and rotation
    public void ResetToSpawn(Vector3 position, Quaternion rotation)
    {
        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (characterController != null)
            characterController.enabled = false; //disable CharacterController so the player can be repositioned safely

        transform.SetPositionAndRotation(position, rotation); //set the player's position and rotation

        verticalVelocity = Vector3.zero; //reset vertical velocity
        isFrozen = false; //reset frozen state
        currentVelocity = Vector3.zero; jumpRequested = false; jumpBufferedUntil = -1f;
        lastGroundedTime = -10f; jumpConsumed = false; jumpTimeoutDelta = 0f; mobileSprintActive = false; isSprinting = false;

        characterController.enabled = true; //enable the CharacterController again
    }

    public void Reset()
    {
        ResetToSpawn(transform.position, transform.rotation);
    }


private bool IsGroundedForMovement()
{
    if (characterController == null || !characterController.enabled || verticalVelocity.y > 0.1f) return false;
    if (characterController.isGrounded) return true;
    Vector3 center = transform.TransformPoint(characterController.center);
    float radius = characterController.radius * 0.9f;
    Vector3 origin = center - Vector3.up * (characterController.height * 0.5f - radius) + Vector3.up * 0.04f;
    int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits, 0.12f, ~0, QueryTriggerInteraction.Ignore);
    for (int i = 0; i < count; i++)
    {
        var hit = groundHits[i];
        if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
        if (Vector3.Angle(hit.normal, Vector3.up) <= characterController.slopeLimit) return true;
    }
    return false;
}
}



//----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

//test script (only for testing)
/*using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour, IPlayerAgent
{
    //Header for initializing speed mul. and gravity values
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private Transform movementReference;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float jumpTimeout = 0.15f;
    private float jumpTimeoutDelta = 0f;
    private bool jumpRequested = false;
    private float jumpBufferedUntil = -1f;
    private float lastGroundedTime = -10f;
    private bool jumpConsumed;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];

    private CharacterController characterController;  //reference to character controller
    private Vector3 verticalVelocity;       //falling velocity vertical axis and a boolean to check and freeze the player state
    private bool isFrozen;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>(); //initialized the char controller here
    }

    //frozen state for the player all updates will be skipped for this frame
    private void Update()
    {
        if (isFrozen)
            return;

        HandleMovement();
        HandleGravity();      //applying a downward acceleration here and ground checks
    }

    // Temporary keyboard input used only for isolated PlayerTestScene testing.
    private void HandleMovement()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector2 input = Vector2.ClampMagnitude(
            new Vector2(horizontal, vertical), 1f);

        Vector3 forward = movementReference.forward;
        Vector3 right = movementReference.right;

        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        Vector3 moveDirection =
            right * input.x +
            forward * input.y;

        characterController.Move(
            moveDirection * moveSpeed * Time.deltaTime);
    }

    private void HandleGravity() //this fnction handles the gravity
    {
        if (characterController.isGrounded && verticalVelocity.y < 0f)     //if the char is grounded(i.e. ground check is ==true and vertical velocity(y) is less than 0f)
        {
            verticalVelocity.y = -2f; //applied a vertical velocity
        }

        verticalVelocity.y += gravity * Time.deltaTime; //gravity can be initialized a value and that multiplied time.deltatime(if u dont know its used to make, game logic and movement not to depend on the frame rates of diff. devices)

        characterController.Move(verticalVelocity * Time.deltaTime); // so its like i referred to the character controller and used a move fnc and the parameters are  (vertical velocity whose value we have now multiplied by time.deltatime)
    }

    public void Freeze() //the fnc to freeze
    {
        isFrozen = true;      //if true
        verticalVelocity = Vector3.zero; //clear the downwrd speed
    }

    public void Unfreeze() //to unfreeze
    {
        isFrozen = false;
    }

    public void ResetToSpawn(Vector3 position, Quaternion rotation)
    {
        characterController.enabled = false;      //disable collision to teleport

        transform.SetPositionAndRotation(position, rotation); //set the pos and rotatiom

        verticalVelocity = Vector3.zero; //velocity and states are reset here
        isFrozen = false;

        characterController.enabled = true; //enabled the collision i.e. the char controller
    }
}*/