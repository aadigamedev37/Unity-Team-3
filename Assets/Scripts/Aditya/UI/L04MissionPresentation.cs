using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using StealMan.Core;

// Scene-local presentation only: does not alter puzzle rules or saved progress.
public sealed class L04MissionPresentation : MonoBehaviour
{
    private TMP_Text objective;
    private RestoreTrigger passage;
    private StealableDoor door;
    private StealableDrawbridge bridge;
    private PlayerShadowStateMachine state;
    private string lastMessage;
    private float nextBind;
    

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "L04_Integration") return;
        foreach (var root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<L04MissionPresentation>(true) != null) return;
        var host = new GameObject("L04 Mission Presentation");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<L04MissionPresentation>();
    }

    private T InScene<T>() where T : Component
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

private void LateUpdate()
    {
        if (Time.unscaledTime >= nextBind && (objective == null || bridge == null || state == null))
        {
            nextBind=Time.unscaledTime+1f;
            door=InScene<StealableDoor>();
            passage=door!=null?door.GetComponent<RestoreTrigger>():null;
            bridge=InScene<StealableDrawbridge>();
            state=InScene<PlayerShadowStateMachine>();
            foreach(var root in gameObject.scene.GetRootGameObjects())
                foreach(var label in root.GetComponentsInChildren<TMP_Text>(true))
                    if(label!=null && (label.name=="ObjectiveText" || (!string.IsNullOrEmpty(label.text) && label.text.Contains("Objective:"))))
                    {
                        objective=label;
                        if (objective.transform.parent != null) objective.transform.parent.gameObject.SetActive(false);
                    }
        }
        if(objective==null || bridge==null || state==null)return;
        bool detached=state.CurrentState!=PlayerShadowState.Attached;
        string message;
        if(bridge.IsBridgeReady)message=detached?"Crossing restored. Recall your shadow.":"Cross the bridge. Avoid security and reach the exit.";
        else if(bridge.IsGhost)message="Bridge lowering. Wait for the crossing to lock.";
        else if(passage!=null && !passage.HasBeenPassed)
            message=door!=null && door.IsGhost?(detached?"Recall your shadow and pass through the door.":"Pass through the security door."):"Clear the security door.";
        else message="Use your shadow and the climbable wall to reach the bridge.";
        if(message==lastMessage)return;
        lastMessage=message;

        if (objective != null && objective.transform.parent != null)
        {
            objective.transform.parent.gameObject.SetActive(false);
        }

        // Persistent objective updates are managed centrally by CampaignObjectiveTracker.
        StealMan.UI.EspionageHandlerHUD.SetPersistentObjective(null, message, pulsePill: false);
    }
}
