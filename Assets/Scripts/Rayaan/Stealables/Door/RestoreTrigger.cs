using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Validates physical player passage through a stolen door and restores the door
/// to solid once the player body has fully cleared the doorway threshold.
/// Enforces:
/// 1. Only physical player root (shadows strictly ignored).
/// 2. Door must have been stolen during this attempt.
/// 3. Overlapping body colliders are tracked; only triggers when all colliders exit.
/// 4. Entry and exit must be on opposite sides of the doorway plane (backing out does not count).
/// </summary>
public class RestoreTrigger : MonoBehaviour
{
    [SerializeField]
    private StealableBase stealableObject;

    public bool HasBeenPassed { get; private set; } = false;

    private readonly HashSet<Collider> overlappingBodyColliders = new HashSet<Collider>();
    private float firstEntryOffset = 0f;
    private float firstEntrySign = 0f;
    private bool hasEntryRecorded = false;

    private void Awake()
    {
        if (stealableObject == null)
        {
            stealableObject = GetComponentInParent<StealableBase>();
        }

        if (stealableObject == null)
        {
            Debug.LogWarning("RestoreTrigger: Stealable object is not assigned!", gameObject);
        }
    }

    private void OnEnable()
    {
        ResetState();
    }

    private void OnDisable()
    {
        ResetState();
    }

    public void ResetState()
    {
        HasBeenPassed = false;
        overlappingBodyColliders.Clear();
        firstEntryOffset = 0f;
        firstEntrySign = 0f;
        hasEntryRecorded = false;
    }

    private Vector3 GetDoorwayNormal(out Vector3 planeCenter)
    {
        var triggerCol = GetComponent<Collider>();
        if (triggerCol != null && triggerCol.bounds.size.sqrMagnitude > 0.01f)
        {
            planeCenter = triggerCol.bounds.center;
        }
        else
        {
            planeCenter = transform.position;
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
        {
            return forward.normalized;
        }

        return Vector3.forward;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
            return;

        if (overlappingBodyColliders.Count == 0 || !hasEntryRecorded)
        {
            Vector3 playerPos = GetPlayerBodyPosition(other);
            Vector3 normal = GetDoorwayNormal(out Vector3 planeCenter);
            firstEntryOffset = Vector3.Dot(normal, playerPos - planeCenter);
            firstEntrySign = Mathf.Sign(firstEntryOffset);
            hasEntryRecorded = true;
            Debug.Log($"[RestoreTrigger] Player entered doorway. Entry offset: {firstEntryOffset:F2}, Sign: {firstEntrySign}");
        }

        overlappingBodyColliders.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
            return;

        overlappingBodyColliders.Remove(other);

        // Only evaluate passage when ALL overlapping colliders of the player body have cleared the trigger
        if (overlappingBodyColliders.Count == 0 && hasEntryRecorded)
        {
            Vector3 playerPos = GetPlayerBodyPosition(other);
            Vector3 normal = GetDoorwayNormal(out Vector3 planeCenter);
            float exitOffset = Vector3.Dot(normal, playerPos - planeCenter);
            float exitSign = Mathf.Sign(exitOffset);

            bool doorWasStolen = stealableObject != null && stealableObject.HasBeenStolen;
            bool crossedPlane = (firstEntrySign != exitSign) && (Mathf.Abs(firstEntryOffset) > 0.15f || Mathf.Abs(exitOffset) > 0.15f);

            Debug.Log($"[RestoreTrigger] All player colliders exited. EntrySign: {firstEntrySign}, ExitOffset: {exitOffset:F2}, ExitSign: {exitSign}, Crossed: {crossedPlane}, Stolen: {doorWasStolen}");

            if (doorWasStolen && crossedPlane)
            {
                HasBeenPassed = true;
                stealableObject.Restore();
                Debug.Log("[RestoreTrigger] Legitimate passage confirmed! Door restored to Solid.");
            }
            else
            {
                Debug.Log("[RestoreTrigger] Passage NOT validated (backed out on entry side or door wasn't stolen).");
            }

            hasEntryRecorded = false;
        }
    }

    private Vector3 GetPlayerBodyPosition(Collider col)
    {
        var cc = col.GetComponentInParent<CharacterController>();
        if (cc != null) return cc.bounds.center;
        return col.bounds.center;
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null) return false;

        // Strictly reject Shadow entity
        if (other.name.ToLower().Contains("shadow") || other.GetComponentInParent<IShadowController>() != null)
            return false;

        var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        if (sm != null && sm.shadow != null && (other.transform == sm.shadow.transform || other.transform.IsChildOf(sm.shadow.transform)))
            return false;

        return other.CompareTag("Player") ||
               other.GetComponentInParent<PlayerController>() != null ||
               other.GetComponentInParent<StarterAssets.ThirdPersonController>() != null ||
               other.name.ToLower().Contains("player");
    }
}