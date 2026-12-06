using UnityEngine;

/// <summary>
/// Drives a lightweight "camera focus" transform that the gameplay CinemachineCamera follows.
///
/// The focus tracks the ROOT transform of the currently controlled entity (never a child
/// model/skeleton transform), which avoids orbital motion when the character turns.
///
/// Active entity is resolved from the authoritative PlayerShadowStateMachine:
///   Attached  -> Player
///   Detached  -> Shadow
///   Trapped   -> Shadow
///   Reuniting -> Player (camera returns to the player while the shadow travels back)
/// Falls back to InputSystem.ActiveTarget if no state machine is assigned.
///
/// Camera rotation is NOT controlled here; the CinemachineCamera keeps a fixed yaw/pitch so
/// camera-relative joystick movement stays stable and dragging the joystick never orbits.
/// </summary>
[DefaultExecutionOrder(-100)]
public class ActiveEntityCameraFocus : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private PlayerShadowStateMachine stateMachine;
    [SerializeField] private InputSystem inputSystem;
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Transform shadowRoot;

    [Header("Framing")]
    [Tooltip("Height of the focus point above the entity's feet.")]
    [SerializeField] private float focusHeight = 1.1f;

    [Tooltip("Constant world-space look-ahead toward the course direction (exit is +Z in M1).")]
    [SerializeField] private Vector3 courseLookAhead = Vector3.zero;

    [Tooltip("Extra look-ahead in the entity's horizontal movement direction.")]
    [SerializeField] private float movementLookAhead = 0.5f;

    [SerializeField] private float lookAheadSmoothTime = 0.4f;

    [Header("Damping")]
    [Tooltip("Positional smoothing while following the same entity.")]
    [SerializeField] private float followSmoothTime = 0.15f;

    [Tooltip("Positional smoothing while transitioning to a newly controlled entity.")]
    [SerializeField] private float transitionSmoothTime = 0.35f;

    [Tooltip("How long the softer transition smoothing is applied after a target switch.")]
    [SerializeField] private float transitionDuration = 0.35f;

    [SerializeField] private float maxFocusSpeed = 60f;

    [Header("Rotation Following")]
    [Tooltip("If true, the focus point smoothly matches the yaw of the active target so the camera stays behind the character.")]
    [SerializeField] private bool followTargetRotation = true;
    [SerializeField] private float rotationSmoothTime = 0.25f;

    [Tooltip("Downward camera pitch angle in degrees (e.g. 12-14 degrees for a natural behind-the-player view).")]
    [SerializeField] private float cameraPitch = 12f;

    private bool combatAim;
    private float combatYaw;
    private float combatPitch;
    private float currentDampedYaw;
    private float currentDampedPitch;
    private float yawDampVelocity;
    private float pitchDampVelocity;
    [SerializeField] private float cameraWeightSmoothTime = 0.045f;
    private float rotationVelocity;
    private Vector3 focusVelocity;
    private Vector3 lookAheadOffset;
    private Vector3 lookAheadVelocity;
    private Vector3 lastTargetPosition;
    private float transitionTimer;
    private bool hasLastTargetPosition;

    public InputTarget CurrentFocus { get; private set; } = InputTarget.Player;
    public Transform CurrentTarget => CurrentFocus == InputTarget.Shadow ? shadowRoot : playerRoot;
    public bool IsTransitioning => transitionTimer > 0f;

    public static ActiveEntityCameraFocus Instance { get; private set; }

    private Vector3 recoilImpulse;
    private Vector3 recoilVelocity;

    // Interactive Cinematic Extraction Orbit
    private bool isCinematicOrbit = false;
    private Transform orbitCenter;
    private float orbitSpeed = 18f;
    private float orbitDistance = 2.1f;
    private float orbitHeight = 1.35f;
    private float currentOrbitAngle = 0f;
    private Vector3 orbitVelocity;

    private void Awake()
    {
        Instance = this;
        ResolveTargets();
        currentDampedYaw = transform.eulerAngles.y;
        combatYaw = currentDampedYaw;
        currentDampedPitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
        combatPitch = currentDampedPitch;
    }

    private void ResolveTargets()
    {
        if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
        if (inputSystem == null) inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);

        if (playerRoot == null)
        {
            var player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null)
            {
                playerRoot = player.transform;
            }
            else
            {
                var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
                if (sm != null && sm.player != null)
                {
                    playerRoot = sm.player;
                }
                else
                {
                    var pObj = GameObject.Find("PlayerArmature") ?? GameObject.Find("Player") ?? GameObject.FindWithTag("Player");
                    if (pObj != null) playerRoot = pObj.transform;
                }
            }
        }

        if (shadowRoot == null)
        {
            var shadow = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
            if (shadow != null)
            {
                shadowRoot = shadow.transform;
            }
            else
            {
                var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
                if (sm != null && sm.shadow != null)
                {
                    shadowRoot = sm.shadow.transform;
                }
                else
                {
                    var sObj = GameObject.Find("Shadow") ?? GameObject.Find("AuthoritativeShadow");
                    if (sObj != null) shadowRoot = sObj.transform;
                }
            }
        }
    }

    private void OnEnable()
    {
        if (stateMachine != null)
        {
            stateMachine.OnStateChanged += HandleStateChanged;
        }
    }

    private void OnDisable()
    {
        if (stateMachine != null)
        {
            stateMachine.OnStateChanged -= HandleStateChanged;
        }
    }

    private void Start()
    {
        ResolveTargets();
        CurrentFocus = ResolveFocus();
        SnapToTarget();
    }

    private void HandleStateChanged(PlayerShadowState newState)
    {
        InputTarget resolved = ResolveFocus();
        if (resolved != CurrentFocus)
        {
            SwitchFocus(resolved);
        }
    }

    private InputTarget ResolveFocus()
    {
        if (stateMachine != null)
        {
            switch (stateMachine.CurrentState)
            {
                case PlayerShadowState.Detached:
                case PlayerShadowState.Trapped:
                    return InputTarget.Shadow;
                default:
                    return InputTarget.Player;
            }
        }

        return inputSystem != null ? inputSystem.ActiveTarget : InputTarget.Player;
    }

    private void SwitchFocus(InputTarget newFocus)
    {
        CurrentFocus = newFocus;
        transitionTimer = transitionDuration;
        hasLastTargetPosition = false;
        lookAheadVelocity = Vector3.zero;
    }

    /// <summary>Immediately places the focus on the active entity (used at start / after resets).</summary>
    public void SnapToTarget()
    {
        Transform target = CurrentTarget;
        if (target == null) return;

        lookAheadOffset = Vector3.zero;
        lookAheadVelocity = Vector3.zero;
        focusVelocity = Vector3.zero;
        transform.position = GetFeetPosition(target) + Vector3.up * focusHeight + courseLookAhead;
        if (target != null) transform.rotation = Quaternion.Euler(cameraPitch, target.eulerAngles.y, 0f);
        lastTargetPosition = target.position;
        hasLastTargetPosition = true;
    }

    private void LateUpdate()
    {
        if (playerRoot == null || shadowRoot == null)
        {
            ResolveTargets();
        }
        // Safety net: keep in sync even if a state event was missed (e.g. reset paths).
        InputTarget resolved = ResolveFocus();
        if (resolved != CurrentFocus)
        {
            SwitchFocus(resolved);
        }

        Transform target = CurrentTarget;
        if (target == null) return;

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        // Interactive Cinematic Orbit Mode
        if (isCinematicOrbit && orbitCenter != null)
        {
            UpdateCinematicOrbit(dt);
            return;
        }

        // Estimate horizontal velocity of the target root for movement look-ahead.
        Vector3 desiredLookAhead = Vector3.zero;
        if (hasLastTargetPosition)
        {
            Vector3 delta = target.position - lastTargetPosition;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            if (speed > 0.2f)
            {
                desiredLookAhead = delta.normalized * movementLookAhead * Mathf.Clamp01(speed / 4f);
            }
        }
        lastTargetPosition = target.position;
        hasLastTargetPosition = true;

        lookAheadOffset = Vector3.SmoothDamp(lookAheadOffset, desiredLookAhead, ref lookAheadVelocity, lookAheadSmoothTime);

        Vector3 desired = GetFeetPosition(target) + Vector3.up * focusHeight + courseLookAhead + lookAheadOffset;

        float smoothTime = followSmoothTime;
        if (transitionTimer > 0f)
        {
            transitionTimer -= dt;
            smoothTime = transitionSmoothTime;
        }

        transform.position = Vector3.SmoothDamp(transform.position, desired, ref focusVelocity, smoothTime, maxFocusSpeed, dt);

        // Apply and damp camera recoil impulse
        if (recoilImpulse.sqrMagnitude > 0.0001f)
        {
            transform.position += recoilImpulse;
            recoilImpulse = Vector3.SmoothDamp(recoilImpulse, Vector3.zero, ref recoilVelocity, 0.09f, 30f, dt);
        }

        // Editor mouse-drag look (disabled when active touch controls are used)
#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.touchCount == 0 && Input.GetMouseButton(1))
        {
            Vector2 mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 14f;
            AddLookInput(mouseDelta);
        }
#endif

        if (combatAim)
        {
            currentDampedYaw = Mathf.SmoothDampAngle(currentDampedYaw, combatYaw, ref yawDampVelocity, cameraWeightSmoothTime, 1000f, dt);
            currentDampedPitch = Mathf.SmoothDamp(currentDampedPitch, combatPitch, ref pitchDampVelocity, cameraWeightSmoothTime, 1000f, dt);
            transform.rotation = Quaternion.Euler(currentDampedPitch, currentDampedYaw, 0f);
        }
        else if (followTargetRotation && target != null)
        {
            float targetYaw = target.eulerAngles.y;
            float currentYaw = transform.eulerAngles.y;
            float smoothYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref rotationVelocity, rotationSmoothTime, 360f, dt);
            transform.rotation = Quaternion.Euler(cameraPitch, smoothYaw, 0f);
        }
    }

    /// <summary>
    /// Multi-touch safe look input from TouchLookPad or dragging Fire button with subtle cinematic Rockstar damping.
    /// </summary>
    public void AddLookInput(Vector2 delta)
    {
        if (delta.sqrMagnitude < 0.0001f) return;
        if (!combatAim)
        {
            combatAim = true;
            combatYaw = transform.eulerAngles.y;
            currentDampedYaw = combatYaw;
            combatPitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
            currentDampedPitch = combatPitch;
        }
        float sens = Mohit.MetaSystems.SettingsManager.Instance != null ? Mohit.MetaSystems.SettingsManager.Instance.CameraSensitivity : 1.0f;
        float aimSens = Mohit.MetaSystems.SettingsManager.Instance != null ? Mohit.MetaSystems.SettingsManager.Instance.AimSensitivity : 0.8f;
        bool invertY = Mohit.MetaSystems.SettingsManager.Instance != null && Mohit.MetaSystems.SettingsManager.Instance.InvertY;
        float effectiveSens = (combatAim) ? (sens * aimSens) : sens;

        float refHeight = Screen.height > 0 ? (float)Screen.height : 1080f;
        float normFactor = 1080f / refHeight;

        combatYaw += delta.x * (0.14f * effectiveSens * normFactor);
        float pitchDelta = delta.y * (0.12f * effectiveSens * normFactor);
        combatPitch = Mathf.Clamp(combatPitch + (invertY ? pitchDelta : -pitchDelta), -25f, 55f);
    }

    public void AddCameraImpulse(Vector3 impulse)
    {
        recoilImpulse += impulse;
    }

    public void TriggerMeleeShoulderAccent(Vector3 direction, bool strongFinisher = true)
    {
        Vector3 dir = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
        AddCameraImpulse(dir * (strongFinisher ? 0.24f : 0.12f) + Vector3.up * (strongFinisher ? 0.06f : 0.03f));
    }

    private static Vector3 GetFeetPosition(Transform target)
    {
        var cc = target.GetComponent<CharacterController>();
        if (cc != null)
        {
            Vector3 center = target.TransformPoint(cc.center);
            float halfHeight = cc.height * 0.5f * target.lossyScale.y;
            return new Vector3(target.position.x, center.y - halfHeight, target.position.z);
        }

        return target.position;
    }


    public void StartCinematicOrbit(Transform center, float speed = 18f, float distance = 2.1f, float height = 1.35f)
    {
        isCinematicOrbit = true;
        orbitCenter = center;
        orbitSpeed = speed;
        orbitDistance = distance;
        orbitHeight = height;
        currentOrbitAngle = transform.eulerAngles.y;
    }

    public void StopCinematicOrbit()
    {
        isCinematicOrbit = false;
        orbitCenter = null;
    }

    private void UpdateCinematicOrbit(float dt)
    {
        Vector2 dragDelta = Vector2.zero;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Moved) dragDelta += touch.deltaPosition;
        }
#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.touchCount == 0 && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
        {
            dragDelta += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
        }
#endif
        combatYaw += dragDelta.x * 0.14f;
        combatPitch = Mathf.Clamp(combatPitch - dragDelta.y * 0.12f, -15f, 40f);

        currentOrbitAngle += orbitSpeed * dt;

        Quaternion rot = Quaternion.Euler(14f + combatPitch, currentOrbitAngle + combatYaw, 0f);
        Vector3 offset = rot * (Vector3.back * orbitDistance);
        Vector3 targetPos = orbitCenter.position + Vector3.up * orbitHeight + offset;

        transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref orbitVelocity, 0.08f, 25f, dt);

        Vector3 lookTarget = orbitCenter.position + Vector3.up * (orbitHeight * 0.85f);
        transform.rotation = Quaternion.LookRotation(lookTarget - transform.position);
    }

public void SetCombatAim(bool active, Vector2 delta)
{
    if (active && !combatAim) { combatYaw = transform.eulerAngles.y; combatPitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x); }
    combatAim = active;
    if (!active) return;
    combatYaw += delta.x * 0.12f;
    combatPitch = Mathf.Clamp(combatPitch - delta.y * 0.12f, -25f, 55f);
}
}
