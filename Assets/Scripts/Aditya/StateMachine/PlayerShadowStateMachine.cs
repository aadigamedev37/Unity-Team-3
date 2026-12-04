using System;
using UnityEngine;

public class PlayerShadowStateMachine : MonoBehaviour
{
    public PlayerShadowState CurrentState { get; private set; }

    public event Action<PlayerShadowState> OnStateChanged;
    public ShadowManager ShadowManager;

    private void Awake()
    {
        CurrentState = PlayerShadowState.Attached;
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
    }

    private void Start()
    {
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
    }

    public bool CanPerformAction(InputAction action)
    {
        switch (action)
        {
            case InputAction.Detach:
                return CurrentState == PlayerShadowState.Attached;

            case InputAction.Recall:
                return CurrentState == PlayerShadowState.Detached;

            case InputAction.Steal:
                return CurrentState == PlayerShadowState.Detached || CurrentState == PlayerShadowState.Attached;

            case InputAction.Recover:
                return CurrentState == PlayerShadowState.Trapped;

            default:
                return false;
        }
    }

    public bool Detach()
    {
        if (!CanPerformAction(InputAction.Detach))
        {
            Debug.Log("Detach blocked. Current state: " + CurrentState);
            return false;
        }

        ChangeState(PlayerShadowState.Detached);
        StealMan.Core.MobileHaptics.TriggerHaptic();
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
        if (ShadowManager != null)
        {
            ShadowManager.SpawnShadow();
        }
        GameEvents.RaiseShadowDetached();
        Debug.Log("Shadow Detached");
        return true;
    }

    public bool Recall()
    {
        if (!CanPerformAction(InputAction.Recall))
        {
            Debug.Log("Recall blocked. Current state: " + CurrentState);
            return false;
        }

        ChangeState(PlayerShadowState.Reuniting);
        Debug.Log("Shadow Reuniting");

        // Hard failsafe: automatically completes reunion if not completed within 1.2s
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(ReunionTimeoutFailsafe(1.2f));
        }

        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
        if (ShadowManager != null)
        {
            ShadowManager.ExitShadow();
            CompleteReunion();
        }
        else
        {
            var reunion = FindAnyObjectByType<ShadowReunionController>(FindObjectsInactive.Include);
            if (reunion == null || !reunion.isActiveAndEnabled)
            {
                // Defensive failsafe: if no reunion controller is present or active, complete reunion immediately so game does not hang
                CompleteReunion();
            }
        }
        return true;
    }

    private System.Collections.IEnumerator ReunionTimeoutFailsafe(float timeout)
    {
        yield return new WaitForSeconds(timeout);
        if (CurrentState == PlayerShadowState.Reuniting)
        {
            Debug.LogWarning("[PlayerShadowStateMachine] Reunion timed out! Forcing CompleteReunion.");
            CompleteReunion();
        }
    }

    public bool CompleteReunion()
    {
        if (CurrentState != PlayerShadowState.Reuniting)
        {
            Debug.Log("CompleteReunion blocked. Current state: " + CurrentState);
            return false;
        }

        ChangeState(PlayerShadowState.Attached);
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
        if (ShadowManager != null)
        {
            ShadowManager.ExitShadow();
        }
        GameEvents.RaiseShadowRecalled();

        Debug.Log("Shadow Reunited");
        return true;
    }

    public bool Trap()
    {
        if (CurrentState != PlayerShadowState.Detached)
        {
            Debug.Log("Trap blocked. Current state: " + CurrentState);
            return false;
        }

        ChangeState(PlayerShadowState.Trapped);

        Debug.Log("Shadow Trapped");
        return true;
    }

    public bool Steal()
    {
        if (!CanPerformAction(InputAction.Steal))
        {
            Debug.Log("Steal blocked. Current state: " + CurrentState);
            return false;
        }

        Debug.Log("Steal triggered");
        StealMan.Core.MobileHaptics.TriggerHaptic();
        return true;
    }

    public bool Recover()
    {
        if (!CanPerformAction(InputAction.Recover))
        {
            Debug.Log("Recover blocked. Current state: " + CurrentState);
            return false;
        }

        ChangeState(PlayerShadowState.Reuniting);
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
        if (ShadowManager != null)
        {
            ShadowManager.ExitShadow();
            CompleteReunion();
        }
        else
        {
            var reunion = FindAnyObjectByType<ShadowReunionController>(FindObjectsInactive.Include);
            if (reunion == null)
            {
                CompleteReunion();
            }
        }

        Debug.Log("Recover triggered. Shadow is reuniting.");
        return true;
    }

    public bool IsState(PlayerShadowState state)
    {
        return CurrentState == state;
    }

    public void ResetToAttached()
    {
        ChangeState(PlayerShadowState.Attached);
        if (ShadowManager == null)
        {
            ShadowManager = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        }
        if (ShadowManager != null)
        {
            ShadowManager.ExitShadow();
        }
        GameEvents.RaiseShadowRecalled();
        Debug.Log("PlayerShadowStateMachine: Reset to Attached.");
    }

    private void ChangeState(PlayerShadowState newState)
    {
        if (CurrentState == newState)
            return;

        CurrentState = newState;
        OnStateChanged?.Invoke(CurrentState);
    }
}