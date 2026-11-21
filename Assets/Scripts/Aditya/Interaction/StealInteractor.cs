using System;
using UnityEngine;

/// <summary>
/// Detects Stealable objects within range of the Shadow and coordinates
/// with the ContextualActionButton and InputSystem to execute steals.
/// Optimized for zero per-frame GC allocations using NonAlloc physics queries.
/// </summary>
public class StealInteractor : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private PlayerShadowStateMachine stateMachine;
    [SerializeField] private InputSystem inputSystem;
    [SerializeField] private ContextualActionButton actionButton;

    [Header("Detection Settings")]
    [SerializeField] private float detectionRadius = 3.5f;
    [SerializeField] private LayerMask stealableLayer = ~0;

    // Buffer sized generously for scenes with dense modular floor/wall colliders
    private readonly Collider[] hitBuffer = new Collider[512];
    private StealableBase currentTarget;

    // Cached shadow transform — resolved once and refreshed; avoids Find() skipping inactive objects
    private Transform cachedShadowTransform;
    private Transform cachedPlayerTransform;

    public StealableBase CurrentTarget => currentTarget;
    public bool HasTarget => currentTarget != null && currentTarget.CanSteal();

    public event Action<StealableBase> OnStealExecuted;

    private void Awake()
    {
        ResolveDependencies();
        CacheTransforms();
    }

    private void ResolveDependencies()
    {
        if (stateMachine == null)
            stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);

        if (inputSystem == null)
            inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);

        if (actionButton == null)
            actionButton = FindAnyObjectByType<ContextualActionButton>(FindObjectsInactive.Include);
    }

    /// <summary>
    /// Cache Shadow and Player transforms using FindObjectsInactive so inactive shadow GO is found.
    /// Called on Awake and refreshed every frame when cache is stale.
    /// </summary>
    private void CacheTransforms()
    {
        if (cachedShadowTransform == null)
        {
            // FindObjectsByType includes inactive GameObjects — avoids the Find("Shadow") bug
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t.name == "Shadow" && t.GetComponent<CharacterController>() != null)
                {
                    cachedShadowTransform = t;
                    break;
                }
            }
        }

        if (cachedPlayerTransform == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayerTransform = p.transform;
            else
            {
                var pGO = GameObject.Find("Player");
                if (pGO != null) cachedPlayerTransform = pGO.transform;
            }
        }
    }

    private void OnEnable()
    {
        ResolveDependencies();
        CacheTransforms();
        if (inputSystem != null)
        {
            inputSystem.OnAction -= HandleActionTriggered;
            inputSystem.OnAction += HandleActionTriggered;
        }
    }

    private void OnDisable()
    {
        if (inputSystem != null)
        {
            inputSystem.OnAction -= HandleActionTriggered;
        }

        ClearTarget();
    }

    private void Update()
    {
        CheckForNearbyStealables();
    }

    private void CheckForNearbyStealables()
    {
        if (stateMachine == null || actionButton == null || inputSystem == null)
        {
            ResolveDependencies();
        }

        // Refresh caches if stale
        CacheTransforms();

        Vector3 samplePos = transform.position;
        if (stateMachine != null)
        {
            if (stateMachine.CurrentState == PlayerShadowState.Attached)
            {
                if (cachedPlayerTransform != null)
                    samplePos = cachedPlayerTransform.position;
                else
                {
                    var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                    if (p != null) samplePos = p.transform.position;
                }
            }
            else if (stateMachine.CurrentState == PlayerShadowState.Detached)
            {
                // Use cached shadow transform — works even when Shadow GO was inactive at scene start
                if (cachedShadowTransform != null && cachedShadowTransform.gameObject.activeInHierarchy)
                {
                    samplePos = cachedShadowTransform.position;
                }
                else
                {
                    // Fallback: refresh cache (shadow may have been activated this frame)
                    cachedShadowTransform = null;
                    CacheTransforms();
                    if (cachedShadowTransform != null && cachedShadowTransform.gameObject.activeInHierarchy)
                        samplePos = cachedShadowTransform.position;
                }
            }
            else
            {
                if (currentTarget != null)
                {
                    ClearTarget();
                }
                return;
            }
        }

        int hitCount = Physics.OverlapSphereNonAlloc(samplePos, detectionRadius, hitBuffer, stealableLayer);
        StealableBase closestValid = null;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitBuffer[i];
            if (col == null) continue;

            // Never target decorative door frames
            if (col.name.ToLower().Contains("door_frame")) continue;

            StealableBase stealable = col.GetComponentInParent<StealableBase>() ?? col.GetComponentInChildren<StealableBase>();
            if (stealable != null && stealable.CanSteal())
            {
                // Bounds.ClosestPoint is universally supported on all collider types without throwing warnings
                Vector3 surfacePoint = col.bounds.ClosestPoint(samplePos);
                float dist = Vector3.Distance(samplePos, surfacePoint);
                if (dist < closestDistance)
                {
                    closestDistance = dist;
                    closestValid = stealable;
                }
            }
        }

        if (closestValid != currentTarget)
        {
            currentTarget = closestValid;
            bool targetAvailable = currentTarget != null;

            if (actionButton != null)
            {
                actionButton.SetStealTargetInRange(targetAvailable);
            }
        }
    }

    private void ClearTarget()
    {
        currentTarget = null;
        if (actionButton != null)
        {
            actionButton.SetStealTargetInRange(false);
        }
    }

    private void HandleActionTriggered(InputAction action)
    {
        if (action == InputAction.Steal)
        {
            ExecuteSteal();
        }
    }

    public bool ExecuteSteal()
    {
        if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached && stateMachine.CurrentState != PlayerShadowState.Attached)
        {
            Debug.LogWarning("StealInteractor: Cannot steal while not in Detached or Attached state.");
            return false;
        }

        if (currentTarget == null || !currentTarget.CanSteal())
        {
            CheckForNearbyStealables();
            if (currentTarget == null || !currentTarget.CanSteal())
            {
                Debug.LogWarning("StealInteractor: No valid stealable target in range.");
                return false;
            }
        }

        Debug.Log($"StealInteractor: Stealing {currentTarget.name}!");
        currentTarget.Steal();
        OnStealExecuted?.Invoke(currentTarget);

        ClearTarget();
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
