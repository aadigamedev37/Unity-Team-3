using UnityEngine;

/// <summary>
/// Base framework for environmental light hazards.
/// Handles shared activation state, trigger detection, and Human vs. Shadow distinction.
/// </summary>
public abstract class LightHazardBase : MonoBehaviour
{
    [Header("Hazard Configuration")]
    [SerializeField] private bool isActive = true;

    public bool IsActive => isActive;

    public void Activate()
    {
        isActive = true;
    }

    public void Deactivate()
    {
        isActive = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActive)
            return;

        HandleHazardEnter(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!isActive)
            return;

        HandleHazardStay(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!isActive)
            return;

        HandleHazardExit(other);
    }

    protected abstract void HandleHazardEnter(Collider other);
    protected virtual void HandleHazardStay(Collider other) {}
    protected virtual void HandleHazardExit(Collider other) {}

    protected bool IsShadow(Collider other)
    {
        if (other == null) return false;
        var behaviours = other.GetComponentsInParent<MonoBehaviour>();
        foreach (var b in behaviours)
        {
            if (b is IShadowController)
                return true;
        }
        return other.name.ToLower().Contains("shadow") || (other.tag != null && other.CompareTag("Shadow"));
    }

    protected bool IsHumanPlayer(Collider other, out StealMan.Combat.PlayerHealth health)
    {
        health = null;
        if (other == null || IsShadow(other)) return false;

        health = other.GetComponentInParent<StealMan.Combat.PlayerHealth>() 
              ?? other.GetComponentInChildren<StealMan.Combat.PlayerHealth>();
        if (health != null) return true;

        if (other.CompareTag("Player") || other.name.ToLower().Contains("player"))
        {
            health = other.GetComponentInParent<StealMan.Combat.PlayerHealth>();
            return true;
        }

        return false;
    }
}
