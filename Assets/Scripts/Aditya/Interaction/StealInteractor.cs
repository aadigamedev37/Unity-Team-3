using System;
using System.Collections;
using UnityEngine;
using StealMan.Enemies;

/// <summary>
/// Detects Stealable objects within range of the Shadow and coordinates
/// with the CombatHUD, ContextualActionButton, and InputSystem to execute steals and restores.
/// Optimized for zero per-frame GC allocations using NonAlloc physics queries.
/// </summary>
public class StealInteractor : MonoBehaviour
{
    public static StealInteractor Instance { get; private set; }

    [Header("Dependencies")]
    [SerializeField] private PlayerShadowStateMachine stateMachine;
    [SerializeField] private InputSystem inputSystem;
    [SerializeField] private ContextualActionButton actionButton;

    [Header("Detection Settings")]
    [SerializeField] private float detectionRadius = 4.5f;
    [SerializeField] private LayerMask stealableLayer = ~0;

    // Buffer sized generously for scenes with dense modular floor/wall colliders
    private readonly Collider[] hitBuffer = new Collider[512];
    private StealableBase currentTarget;
    private StealableBase lastStolenObject;
    private SecurityGuard currentVeilTarget;
    private float nextDecoyPingTime = 0f;

    // Cached shadow transform
    private Transform cachedShadowTransform;
    private Transform cachedPlayerTransform;

    public StealableBase CurrentTarget => currentTarget;
    public StealableBase LastStolenObject => lastStolenObject;
    public bool HasTarget => currentTarget != null && currentTarget.CanSteal();
    public bool HasStealTarget => currentTarget != null && currentTarget.CanSteal();
    public bool HasVeilTarget => currentVeilTarget != null && !currentVeilTarget.IsBodyVeiled;
    public bool IsCarryingStolenObject => lastStolenObject != null && !lastStolenObject.IsSolid;
    public bool HasRestoreTarget => IsCarryingStolenObject || (currentTarget != null && !currentTarget.IsSolid);
    public bool CanStealOrRestore => HasStealTarget || HasRestoreTarget || HasVeilTarget;

    public event Action<StealableBase> OnStealExecuted;
    public event Action<StealableBase> OnRestoreExecuted;
    public static event Action<SecurityGuard> OnBodyVeiled;
    public static event Action<Vector3> OnDecoyPingEmitted;

    private void Awake()
    {
        Instance = this;
        ResolveDependencies();
        CacheTransforms();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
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
    /// Robustly locates the active Shadow transform across all level variants.
    /// </summary>
    public Transform GetShadowTransform()
    {
        if (cachedShadowTransform != null && cachedShadowTransform.gameObject.activeInHierarchy)
            return cachedShadowTransform;

        // 1. Try ShadowMovementAdapter
        var sma = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
        if (sma != null && sma.gameObject.activeInHierarchy)
        {
            cachedShadowTransform = sma.transform;
            return cachedShadowTransform;
        }

        // 2. Try ShadowManager
        var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        if (sm != null && sm.shadow != null && sm.shadow.activeInHierarchy)
        {
            cachedShadowTransform = sm.shadow.transform;
            return cachedShadowTransform;
        }

        // 3. Search hierarchy by name
        var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var t in allTransforms)
        {
            if (t.gameObject.activeInHierarchy && (t.name == "AuthoritativeShadow" || t.name == "Shadow"))
            {
                cachedShadowTransform = t;
                return cachedShadowTransform;
            }
        }

        return null;
    }

    private void CacheTransforms()
    {
        GetShadowTransform();

        if (cachedPlayerTransform == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayerTransform = p.transform;
            else
            {
                var pGO = GameObject.Find("Player") ?? GameObject.Find("PlayerArmature");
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

    public void CheckForNearbyStealables()
    {
        if (stateMachine == null || inputSystem == null)
        {
            ResolveDependencies();
        }

        // Enforce Shadow-Only Stealing: Human body (Attached/None) cannot steal objects.
        if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached)
        {
            if (currentTarget != null)
            {
                ClearTarget();
            }
            return;
        }

        Transform sTransform = GetShadowTransform();
        Vector3 samplePos = sTransform != null ? sTransform.position : transform.position;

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
            if (stealable != null)
            {
                // Can steal solid objects, or restore ghost objects if nearby
                if (stealable.CanSteal() || !stealable.IsSolid)
                {
                    Vector3 surfacePoint = col.bounds.ClosestPoint(samplePos);
                    float dist = Vector3.Distance(samplePos, surfacePoint);
                    if (dist < closestDistance)
                    {
                        closestDistance = dist;
                        closestValid = stealable;
                    }
                }
            }
        }

        // Also scan for downed, un-veiled guards within Shadow reach (Body-Veil)
        SecurityGuard prevVeil = currentVeilTarget;
        SecurityGuard nearestDowned = null;
        float bestVeilDist = 3.6f;
        var allGuards = SecurityGuard.ActiveGuards;
        for (int i = 0; i < allGuards.Count; i++)
        {
            var g = allGuards[i];
            if (g == null || g.Health == null || !g.Health.IsDead || g.IsBodyVeiled) continue;
            float d = Vector3.Distance(samplePos, g.transform.position);
            if (d <= bestVeilDist)
            {
                bestVeilDist = d;
                nearestDowned = g;
            }
        }
        currentVeilTarget = nearestDowned;

        if (closestValid != currentTarget || currentVeilTarget != prevVeil)
        {
            currentTarget = closestValid;
            bool targetAvailable = (currentTarget != null && currentTarget.CanSteal()) || HasVeilTarget;

            if (actionButton != null)
            {
                actionButton.SetStealTargetInRange(targetAvailable);
            }
        }
    }

    public void ClearTarget()
    {
        currentTarget = null;
        currentVeilTarget = null;
        if (actionButton != null)
        {
            actionButton.SetStealTargetInRange(false);
        }
    }

    private void HandleActionTriggered(InputAction action)
    {
        if (action == InputAction.Steal)
        {
            ExecuteStealOrRestore();
        }
    }

    /// <summary>
    /// Master entry point for Steal / Restore interaction.
    /// Triggers Steal when near a stealable target, or Restore when carrying a stolen object / near a ghost object.
    /// Strictly blocked if player is in Human form.
    /// </summary>
    public bool ExecuteStealOrRestore()
    {
        if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
        if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached)
        {
            Debug.LogWarning("StealInteractor: Cannot steal while not in Detached shadow state. Human body cannot steal.");
            return false;
        }

        CheckForNearbyStealables();

        // 1. If near a solid stealable target: Steal it!
        if (currentTarget != null && currentTarget.CanSteal())
        {
            return ExecuteSteal();
        }

        // 2. If near a downed guard: Shadow Body-Veil (conceals corpse from patrols & clears detection)
        if (TryVeilNearbyBody())
        {
            return true;
        }

        // 3. If carrying a stolen object: Restore it!
        if (lastStolenObject != null && !lastStolenObject.IsSolid)
        {
            return ExecuteRestore();
        }

        // 4. If near a ghost target: Restore it!
        if (currentTarget != null && !currentTarget.IsSolid)
        {
            lastStolenObject = currentTarget;
            return ExecuteRestore();
        }

        // 5. Open-space Detached Shadow tap: emit Shadow Decoy Ping to lure nearest guard
        if (EmitShadowDecoyPing())
        {
            return true;
        }

        return false;
    }

    public bool TryVeilNearbyBody()
    {
        if (currentVeilTarget == null || currentVeilTarget.Health == null || !currentVeilTarget.Health.IsDead || currentVeilTarget.IsBodyVeiled)
            return false;

        currentVeilTarget.SetBodyVeiled(true);
        var veiled = currentVeilTarget;
        currentVeilTarget = null;

        var shadow = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
        if (shadow != null) shadow.TriggerSteal();

        StealMan.Audio.EspionageAudio.PlayRecoveryChime();
        StealMan.Core.MobileHaptics.TriggerHaptic();
        StealMan.UI.EspionageHandlerHUD.PostUpdate("SHADOW VEIL // Guard trace dissolved — hidden from patrols.");
        OnBodyVeiled?.Invoke(veiled);
        StartCoroutine(VeilBodyVisualRoutine(veiled));
        return true;
    }

    private IEnumerator VeilBodyVisualRoutine(SecurityGuard guard)
    {
        if (guard == null) yield break;

        var renderers = guard.GetComponentsInChildren<Renderer>(true);
        Color veilTint = new Color(0.05f, 0.28f, 0.36f, 0.35f);
        float t = 0f;
        while (t < 0.45f && guard != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            guard.transform.position += Vector3.down * (0.28f * Time.unscaledDeltaTime);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].material != null)
                {
                    renderers[i].material.color = Color.Lerp(renderers[i].material.color, veilTint, k);
                    if (renderers[i].material.HasProperty("_EmissionColor"))
                    {
                        renderers[i].material.EnableKeyword("_EMISSION");
                        renderers[i].material.SetColor("_EmissionColor", new Color(0f, 0.65f, 0.85f) * (1f - k) * 1.4f);
                    }
                }
            }
            yield return null;
        }
        if (guard != null)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = false;
        }
    }

    public bool EmitShadowDecoyPing()
    {
        if (Time.unscaledTime < nextDecoyPingTime) return false;
        nextDecoyPingTime = Time.unscaledTime + 1.4f;

        Transform sTransform = GetShadowTransform();
        Vector3 pingPos = sTransform != null ? sTransform.position : transform.position;

        var shadow = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
        if (shadow != null) shadow.TriggerSteal();

        StealMan.Audio.EspionageAudio.PlaySuspicionBlip();
        StealMan.Core.MobileHaptics.TriggerHaptic();
        OnDecoyPingEmitted?.Invoke(pingPos);

        // Attract closest eligible guard within 8.5m
        SecurityGuard closestGuard = null;
        float bestDist = 8.5f;
        var guards = SecurityGuard.ActiveGuards;
        for (int i = 0; i < guards.Count; i++)
        {
            var g = guards[i];
            if (g == null || !g.IsActive || g.Perception == null) continue;
            var st = g.Perception.CurrentState;
            if (st == GuardState.Dead || st == GuardState.Disarmed || st == GuardState.Engaged || st == GuardState.Alert) continue;

            float d = Vector3.Distance(pingPos, g.transform.position);
            if (d <= bestDist)
            {
                bestDist = d;
                closestGuard = g;
            }
        }

        if (closestGuard != null)
        {
            closestGuard.Perception.HearDistractionPing(pingPos);
        }

        StartCoroutine(AnimateDecoyRippleRoutine(pingPos));
        return true;
    }

    private IEnumerator AnimateDecoyRippleRoutine(Vector3 origin)
    {
        var ringObj = new GameObject("ShadowDecoyRipple");
        var lr = ringObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 28;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.08f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));

        float elapsed = 0f;
        const float duration = 0.5f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            float radius = Mathf.Lerp(0.45f, 5.2f, u);
            float alpha = (1f - u) * 0.9f;
            lr.startColor = lr.endColor = new Color(0f, 0.92f, 1f, alpha);

            for (int i = 0; i < 28; i++)
            {
                float ang = (i / 28f) * Mathf.PI * 2f;
                lr.SetPosition(i, origin + new Vector3(Mathf.Cos(ang) * radius, 0.16f, Mathf.Sin(ang) * radius));
            }
            yield return null;
        }
        Destroy(ringObj);
    }

    public bool ExecuteSteal()
    {
        if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
        if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached)
        {
            Debug.LogWarning("StealInteractor: Cannot steal while not in Detached shadow state. Human body cannot steal.");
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
        lastStolenObject = currentTarget;
        currentTarget.Steal();
        OnStealExecuted?.Invoke(currentTarget);
        StealMan.Core.MobileHaptics.TriggerHaptic();

        var shadow = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
        if (shadow != null)
        {
            shadow.TriggerSteal();
        }

        // Restore normal timeScale on completing shadow steal unless Focus is actively held
        if (!Input.GetKey(KeyCode.F))
        {
            if (StealMan.Combat.FocusAbilityController.Instance != null)
            {
                StealMan.Combat.FocusAbilityController.Instance.ForceRestoreTimeScale();
            }
            else
            {
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        ClearTarget();
        return true;
    }

    public bool ExecuteRestore()
    {
        if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
        if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached)
        {
            Debug.LogWarning("StealInteractor: Cannot restore while not in Detached shadow state.");
            return false;
        }

        var toRestore = lastStolenObject ?? currentTarget;
        if (toRestore == null)
        {
            Debug.LogWarning("StealInteractor: No stolen object to restore.");
            return false;
        }

        Debug.Log($"StealInteractor: Restoring {toRestore.name} back to solid!");
        toRestore.Restore();
        OnRestoreExecuted?.Invoke(toRestore);
        StealMan.Core.MobileHaptics.TriggerHaptic();

        var shadow = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
        if (shadow != null)
        {
            shadow.TriggerSteal();
        }

        lastStolenObject = null;
        ClearTarget();
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Transform s = GetShadowTransform();
        Gizmos.DrawWireSphere(s != null ? s.position : transform.position, detectionRadius);
    }
}
