using UnityEngine;

/// <summary>
/// Completes the RECALL / RECOVER flow at runtime.
///
/// PlayerShadowStateMachine.Recall() and Recover() move the state to Reuniting, but nothing in the
/// M1 scene ever called CompleteReunion(), so manual play stayed stuck in Reuniting (action button
/// disabled with "REUNITING"). This component moves the shadow back to the player's ShadowAnchor
/// and then calls CompleteReunion(), which returns control (and the camera) to the player.
///
/// Runs in LateUpdate so it overrides any joystick-driven shadow movement during the reunion.
/// </summary>
public class ShadowReunionController : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private PlayerShadowStateMachine stateMachine;
    [SerializeField] private Transform shadowRoot;
    [Tooltip("Point the shadow returns to (Player/ShadowAnchor). Falls back to the player's feet.")]
    [SerializeField] private Transform reunionPoint;

    [Header("Reunion Motion")]
    [SerializeField] private float returnSpeed = 10f;
    [SerializeField] private float arrivalDistance = 0.1f;
    [Tooltip("Hard cap so the reunion always completes, even if the path is blocked.")]
    [SerializeField] private float maxReunionDuration = 1.2f;

    private CharacterController shadowCharacterController;
    private bool isReuniting;
    private float reunionTimer;

    public bool IsReuniting => isReuniting;

    private void Awake()
    {
        EnsureReferences();
    }

    private void Start()
    {
        EnsureReferences();
    }

    public void EnsureReferences()
    {
        if (stateMachine == null)
        {
            stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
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
                var sObj = GameObject.Find("Shadow") ?? GameObject.Find("AuthoritativeShadow");
                if (sObj != null) shadowRoot = sObj.transform;
            }
        }

        if (reunionPoint == null)
        {
            var player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null)
            {
                Transform anchor = player.transform.Find("ShadowAnchor");
                reunionPoint = anchor != null ? anchor : player.transform;
            }
            else
            {
                var pObj = GameObject.Find("Player") ?? GameObject.FindWithTag("Player");
                if (pObj != null)
                {
                    Transform anchor = pObj.transform.Find("ShadowAnchor");
                    reunionPoint = anchor != null ? anchor : pObj.transform;
                }
            }
        }

        if (shadowRoot != null && shadowCharacterController == null)
        {
            shadowCharacterController = shadowRoot.GetComponent<CharacterController>();
        }
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (stateMachine != null) stateMachine.OnStateChanged += HandleStateChanged;
    }

    private void OnDisable()
    {
        if (stateMachine != null) stateMachine.OnStateChanged -= HandleStateChanged;
        isReuniting = false;
    }

    private void HandleStateChanged(PlayerShadowState newState)
    {
        isReuniting = newState == PlayerShadowState.Reuniting;
        reunionTimer = 0f;

        if (isReuniting)
        {
            EnsureReferences();

            // If shadow is currently climbing a wall, exit the wall immediately
            if (shadowRoot != null)
            {
                var st = shadowRoot.GetComponent<SurfaceTraversal>() ?? shadowRoot.GetComponentInChildren<SurfaceTraversal>(true);
                if (st != null && st.currentState == SurfaceTraversal.TraversalState.Wall)
                {
                    st.ExitWall();
                }

                if (shadowCharacterController != null)
                {
                    shadowCharacterController.enabled = false;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (!isReuniting)
        {
            if (stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Reuniting)
            {
                isReuniting = true;
                reunionTimer = 0f;
            }
            else
            {
                return;
            }
        }

        if (stateMachine == null)
        {
            EnsureReferences();
            if (stateMachine == null)
            {
                Finish();
                return;
            }
        }

        if (stateMachine.CurrentState != PlayerShadowState.Reuniting)
        {
            isReuniting = false;
            return;
        }

        reunionTimer += Time.deltaTime;

        if (shadowRoot == null || reunionPoint == null)
        {
            EnsureReferences();
            if (shadowRoot == null || reunionPoint == null)
            {
                Finish();
                return;
            }
        }

        Vector3 current = shadowRoot.position;
        Vector3 goal = reunionPoint.position;
        Vector3 next = Vector3.MoveTowards(current, goal, returnSpeed * Time.deltaTime);

        Vector3 flatDir = goal - current;
        flatDir.y = 0f;

        Quaternion targetRot = flatDir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flatDir) : shadowRoot.rotation;
        shadowRoot.SetPositionAndRotation(next, targetRot);

        if (Vector3.Distance(next, goal) <= arrivalDistance || reunionTimer >= maxReunionDuration)
        {
            SetShadowPose(goal, reunionPoint.rotation);
            Finish();
        }
    }

    private void SetShadowPose(Vector3 position, Quaternion rotation)
    {
        if (shadowRoot != null)
        {
            shadowRoot.SetPositionAndRotation(position, rotation);
        }
    }

    private void Finish()
    {
        isReuniting = false;
        if (shadowRoot != null && reunionPoint != null)
        {
            shadowRoot.SetPositionAndRotation(reunionPoint.position, reunionPoint.rotation);
        }
        if (shadowCharacterController != null)
        {
            shadowCharacterController.enabled = true;
        }
        if (stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Reuniting)
        {
            stateMachine.CompleteReunion();
        }
        if (shadowRoot != null)
        {
            var sma = shadowRoot.GetComponent<ShadowMovementAdapter>();
            if (sma != null) sma.Deactivate();
            shadowRoot.gameObject.SetActive(false);
        }
    }
}
