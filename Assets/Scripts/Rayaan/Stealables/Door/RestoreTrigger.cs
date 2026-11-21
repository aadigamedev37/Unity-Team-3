using UnityEngine;

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Monitors physical player passage through a StealableDoor doorway threshold.
/// Distinguishes full forward passage from backing out, rejects shadow passage,
/// and aggregates multiple colliders so restoration only occurs when the player body fully clears.
/// </summary>
public class RestoreTrigger : MonoBehaviour
{
    [SerializeField]
    private StealableBase stealableObject;

    [field: SerializeField]
    public bool HasBeenPassed { get; private set; } = false;

    private readonly HashSet<Collider> activePlayerColliders = new HashSet<Collider>();
    private Vector3 entryPlayerPos;
    private bool hasRecordedEntry = false;

    private void Awake()
    {
        if (stealableObject == null)
        {
            stealableObject = GetComponentInParent<StealableBase>();
        }

        if (stealableObject == null)
        {
            Debug.LogError(
                "RestoreTrigger: Stealable object is not assigned!",
                gameObject
            );
        }
    }

    private void OnDisable()
    {
        activePlayerColliders.Clear();
        hasRecordedEntry = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
            return;

        if (activePlayerColliders.Count == 0 || !hasRecordedEntry)
        {
            entryPlayerPos = GetPlayerRootPosition(other);
            hasRecordedEntry = true;
            Debug.Log($"[RestoreTrigger] Player entered threshold at {entryPlayerPos}. Active colliders: {activePlayerColliders.Count + 1}");
        }

        activePlayerColliders.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
            return;

        activePlayerColliders.Remove(other);

        // Only evaluate passage when ALL child colliders of the player body have fully cleared the trigger volume
        if (activePlayerColliders.Count > 0)
        {
            return;
        }

        if (!hasRecordedEntry || stealableObject == null)
        {
            hasRecordedEntry = false;
            return;
        }

        Vector3 exitPlayerPos = GetPlayerRootPosition(other);
        hasRecordedEntry = false;

        // Evaluate doorway crossing plane
        Vector3 doorPos = stealableObject.transform.position;
        Vector3 doorNormal = stealableObject.transform.forward;

        float entryDot = Vector3.Dot(entryPlayerPos - doorPos, doorNormal);
        float exitDot = Vector3.Dot(exitPlayerPos - doorPos, doorNormal);
        float passageDistance = Vector3.Distance(entryPlayerPos, exitPlayerPos);

        // Full forward passage requires entering on one side and exiting on the opposite side across the threshold plane
        bool isOppositeSides = (entryDot * exitDot < -0.01f);
        bool hasSufficientTravel = passageDistance > 0.4f;

        if (isOppositeSides && hasSufficientTravel)
        {
            HasBeenPassed = true;
            Debug.Log($"[RestoreTrigger] Verified full forward passage through '{stealableObject.name}' (EntryDot: {entryDot:F2}, ExitDot: {exitDot:F2}, Dist: {passageDistance:F2}m). Restoring door.");
            stealableObject.Restore();
        }
        else
        {
            Debug.Log($"[RestoreTrigger] Player backed out without crossing doorway threshold (EntryDot: {entryDot:F2}, ExitDot: {exitDot:F2}, Dist: {passageDistance:F2}m). Door remains in current state.");
        }
    }

    private Vector3 GetPlayerRootPosition(Collider other)
    {
        var playerCtrl = other.GetComponentInParent<PlayerController>();
        if (playerCtrl != null) return playerCtrl.transform.position;

        var tpCtrl = other.GetComponentInParent<StarterAssets.ThirdPersonController>();
        if (tpCtrl != null) return tpCtrl.transform.position;

        return other.transform.root.position;
    }

    private bool IsPlayer(Collider other)
    {
        // Explicitly reject Shadow entity and non-body controllers
        if (other.name.ToLower().Contains("shadow") || 
            other.GetComponentInParent<IShadowController>() != null ||
            other.transform.root.name.ToLower().Contains("shadow"))
        {
            return false;
        }

        return other.CompareTag("Player") ||
               other.GetComponentInParent<PlayerController>() != null ||
               other.GetComponentInParent<StarterAssets.ThirdPersonController>() != null ||
               other.name.ToLower().Contains("player") ||
               other.transform.root.name.ToLower().Contains("player");
    }
}