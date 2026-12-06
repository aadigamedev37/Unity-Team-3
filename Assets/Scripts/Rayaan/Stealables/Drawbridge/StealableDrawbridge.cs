using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A drawbridge obstacle that lowers into a walkable crossing when its shadow is stolen.
/// Extends StealableBase following Rayaan's interaction framework.
/// Automatically handles linked security doors (e.g., DOOR_right / DOOR_LEFT behind the bridge)
/// and provides seamless, step-free ramp colliders for 60 FPS mobile locomotion.
/// </summary>
public class StealableDrawbridge : StealableBase
{
    [Header("Bridge References")]
    [SerializeField] private Collider walkableCollider;
    [SerializeField] private Collider blockingCollider;
    [SerializeField] private Transform bridgeArm;
    [SerializeField] private BoxCollider smoothRampCollider;

    [Header("Rotation Configuration")]
    [SerializeField] private Vector3 raisedEuler = new Vector3(-60f, 0f, 0f);
    [SerializeField] private Vector3 loweredEuler = Vector3.zero;
    [SerializeField] private float transitionDuration = 0.8f;

    [Header("Linked Gateway Doors")]
    [SerializeField] private List<Collider> linkedDoorColliders = new List<Collider>();
    private readonly List<Transform> linkedDoorVisuals = new List<Transform>();
    private readonly List<Quaternion> doorClosedRotations = new List<Quaternion>();

    public bool IsBridgeReady => IsGhost && transitionCoroutine == null && bridgeArm != null && walkableCollider != null && walkableCollider.enabled && !walkableCollider.isTrigger;

    private Coroutine transitionCoroutine;

    private void Awake()
    {
        ResolveReferences();
        ApplyCurrentState(false);
    }

    private void Start()
    {
        ResolveReferences();
        ApplyCurrentState(false);
    }

    private void ResolveReferences()
    {
        if (bridgeArm == null)
        {
            Transform arm = transform.Find("BridgeArm") ?? transform.Find("Visual") ?? transform.Find("drawbridge") ?? transform.Find("platform");
            bridgeArm = arm != null ? arm : transform;
        }

        if (walkableCollider == null)
        {
            walkableCollider = GetComponent<Collider>() ?? GetComponentInChildren<Collider>();
        }

        // Auto-detect linked doors (DOOR_right, DOOR_LEFT, or door colliders within 8.5m)
        FindLinkedDoors();

        // Ensure smooth ramp collider so player CharacterController never snags on lips
        EnsureSmoothRampCollider();
    }

    private void FindLinkedDoors()
    {
        linkedDoorColliders.Clear();
        linkedDoorVisuals.Clear();
        doorClosedRotations.Clear();

        var allColliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Vector3 bridgePos = transform.position;

        foreach (var col in allColliders)
        {
            if (col == null || col.gameObject.scene != gameObject.scene) continue;
            if (col.transform.IsChildOf(transform)) continue;

            string colName = col.gameObject.name.ToLower();
            bool isDrawbridgeDoor = (colName.Contains("door_right") || colName.Contains("door_left")) || 
                                    (!colName.Contains("door_frame") && (colName.Contains("door") || colName.Contains("dbrised")));

            if (isDrawbridgeDoor)
            {
                float dist = Vector3.Distance(col.bounds.center, bridgePos);
                if (dist <= 8.5f)
                {
                    linkedDoorColliders.Add(col);
                    linkedDoorVisuals.Add(col.transform);
                    doorClosedRotations.Add(col.transform.localRotation);
                }
            }
        }
    }

    private void EnsureSmoothRampCollider()
    {
        if (smoothRampCollider != null) return;

        Transform parentTransform = bridgeArm != null ? bridgeArm : transform;
        Transform existingRamp = parentTransform.Find("SmoothRampCollider");
        if (existingRamp != null)
        {
            smoothRampCollider = existingRamp.GetComponent<BoxCollider>();
            if (smoothRampCollider != null) return;
        }

        var rampObj = new GameObject("SmoothRampCollider");
        rampObj.transform.SetParent(parentTransform, false);
        smoothRampCollider = rampObj.AddComponent<BoxCollider>();

        // Size to bridge threshold seamlessly (width ~4.8m, height ~0.45m, length extending slightly past both edges)
        smoothRampCollider.size = new Vector3(4.8f, 0.45f, 5.2f);
        smoothRampCollider.center = new Vector3(0f, 0.15f, 2.5f);
        smoothRampCollider.enabled = IsGhost;
    }

    protected override StealableState GetStateAfterSteal()
    {
        // When stolen, the bridge drops down (becomes usable/walkable)
        return StealableState.Ghost;
    }

    protected override void OnStateChanged(StealableState newState)
    {
        ApplyCurrentState(true);
        Debug.Log("StealableDrawbridge: State changed to " + newState);
    }

    private void ApplyCurrentState(bool animated)
    {
        bool isLowered = IsGhost;

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        if (animated && Application.isPlaying && gameObject.activeInHierarchy)
        {
            transitionCoroutine = StartCoroutine(AnimateTransition(isLowered));
        }
        else
        {
            SetImmediateState(isLowered);
        }
    }

    private void SetImmediateState(bool isLowered)
    {
        if (blockingCollider != null)
        {
            blockingCollider.enabled = !isLowered;
            if (walkableCollider != null)
            {
                walkableCollider.enabled = isLowered;
            }
        }
        else if (walkableCollider != null)
        {
            walkableCollider.enabled = true;
        }

        if (smoothRampCollider != null)
        {
            smoothRampCollider.enabled = isLowered;
        }

        if (bridgeArm != null)
        {
            bridgeArm.localEulerAngles = isLowered ? loweredEuler : raisedEuler;
        }

        // Update linked doors behind or beside the drawbridge
        UpdateLinkedDoors(isLowered, 1.0f);

        Physics.SyncTransforms();
    }

    private void UpdateLinkedDoors(bool isLowered, float progress)
    {
        for (int i = 0; i < linkedDoorColliders.Count; i++)
        {
            var col = linkedDoorColliders[i];
            if (col == null) continue;

            // When bridge is lowered, disable blocking collider
            col.enabled = !isLowered;

            // Smoothly swing visuals open ~90 degrees
            if (i < linkedDoorVisuals.Count && linkedDoorVisuals[i] != null && i < doorClosedRotations.Count)
            {
                var t = linkedDoorVisuals[i];
                Quaternion closedRot = doorClosedRotations[i];
                string name = t.name.ToLower();
                float swingSign = name.Contains("left") ? -1f : 1f;
                Quaternion openRot = closedRot * Quaternion.Euler(0f, 90f * swingSign, 0f);
                t.localRotation = Quaternion.Slerp(closedRot, isLowered ? openRot : closedRot, progress);
            }
        }
    }

    private IEnumerator AnimateTransition(bool toLowered)
    {
        Vector3 startEuler = bridgeArm != null ? bridgeArm.localEulerAngles : (toLowered ? raisedEuler : loweredEuler);
        Vector3 targetEuler = toLowered ? loweredEuler : raisedEuler;

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            if (bridgeArm != null)
            {
                bridgeArm.localEulerAngles = new Vector3(
                    Mathf.LerpAngle(startEuler.x, targetEuler.x, smooth),
                    Mathf.LerpAngle(startEuler.y, targetEuler.y, smooth),
                    Mathf.LerpAngle(startEuler.z, targetEuler.z, smooth)
                );
            }

            UpdateLinkedDoors(toLowered, smooth);

            yield return null;
        }

        SetImmediateState(toLowered);
        transitionCoroutine = null;
    }
}
