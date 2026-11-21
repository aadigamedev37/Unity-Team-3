using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using StealMan.Core;
using Mohit.MetaSystems;

/// <summary>
/// Detects the Player entering the level exit portal,
/// enforces tutorial restrictions, displays cinematic level completion directives,
/// and executes seamless cinematic screen-fade transitions to subsequent levels.
/// </summary>
public class ExitTrigger : MonoBehaviour
{
    [Header("Level Settings")]
    [SerializeField] private int levelId = 1;
    [SerializeField] private bool isLocked = false;

    [Header("Explicit Target Requirements (Per-Level)")]
    [SerializeField] private StealableDoor[] requiredDoors;
    [SerializeField] private RestoreTrigger[] requiredPassageTriggers;
    [SerializeField] private StealableDrawbridge[] requiredDrawbridges;

    private LevelManager levelManager;
    private bool hasTriggered = false;

    public int LevelId { get => levelId; set => levelId = value; }
    public bool IsLocked { get => isLocked; set => isLocked = value; }
    public System.Action OnLockedExitAttempted;

    // Singleton fader canvas for seamless cinematic cross-scene fade
    private static GameObject faderCanvasInstance;
    private static CanvasGroup faderGroup;

    private void Awake()
    {
        EnsureFaderCanvas();
        SyncLevelId();
    }

    private void SyncLevelId()
    {
        string sceneName = gameObject.scene.name;
        var match = System.Text.RegularExpressions.Regex.Match(sceneName, @"L(\d+)");
        if (match.Success && int.TryParse(match.Groups[1].Value, out int parsedId))
        {
            levelId = parsedId;
            return;
        }

        if (LevelManager.Instance != null && LevelManager.Instance.CurrentLevel != null)
        {
            levelId = LevelManager.Instance.CurrentLevel.LevelId;
            return;
        }
    }

    private void OnEnable()
    {
        hasTriggered = false;
    }

    private void Start()
    {
        // Fade in from black if coming from previous scene
        if (faderGroup != null && faderGroup.alpha > 0.05f)
        {
            StartCoroutine(FadeRoutine(1f, 0f, 0.6f));
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryCompleteLevel(other);
    }

    private void OnTriggerStay(Collider other)
    {
        // Re-evaluates predicates continuously so players waiting in the exit complete immediately
        // once prerequisites are met without needing to exit and re-enter.
        if (!hasTriggered)
        {
            TryCompleteLevel(other);
        }
    }

    private void TryCompleteLevel(Collider other)
    {
        // -------------------------------------------------------------
        // STEP 1: VALIDATE (Physical-Player Identity + Objective Predicates)
        // -------------------------------------------------------------
        if (hasTriggered)
            return;

        // Strict rule: Only the Player body completes the level, NOT the Shadow!
        if (!IsPlayer(other))
            return;

        if (isLocked)
        {
            Debug.Log($"ExitTrigger: Exit is locked for Level {levelId}.");
            OnLockedExitAttempted?.Invoke();
            return;
        }

        if (!EvaluateObjectivePredicates())
        {
            return;
        }

        // -------------------------------------------------------------
        // STEP 2: LATCH COMPLETION ONCE (Atomic guard against races)
        // -------------------------------------------------------------
        hasTriggered = true;
        Debug.Log($"[ExitTrigger] Level {levelId} validated & completed successfully!");

        // Notify tutorials and gameplay systems
        GameEvents.RaiseLevelComplete(levelId);

        var l01 = FindAnyObjectByType<L01_MovementTutorial>();
        if (l01 != null) l01.OnLevelCompleted();

        var l02 = FindAnyObjectByType<L02_SandboxTutorial>();
        if (l02 != null) l02.SendMessage("HandleLevelComplete", levelId, SendMessageOptions.DontRequireReceiver);

        var l03 = FindAnyObjectByType<L03_GhostGateTutorial>();
        if (l03 != null) l03.SendMessage("HandleLevelComplete", levelId, SendMessageOptions.DontRequireReceiver);

        // Freeze player movement during cinematic exit
        var playerCtrl = other.GetComponentInParent<PlayerController>();
        if (playerCtrl != null) playerCtrl.enabled = false;
        var thirdPersonCtrl = other.GetComponentInParent<StarterAssets.ThirdPersonController>();
        if (thirdPersonCtrl != null) thirdPersonCtrl.enabled = false;

        // -------------------------------------------------------------
        // STEP 3: PERSIST PROGRESS (Atomic save update)
        // -------------------------------------------------------------
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.CompleteLevel(levelId);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetCurrentLevelId(levelId);
        }

        // -------------------------------------------------------------
        // STEP 4: SELECT DESTINATION (1-10 Scope Enforced)
        // -------------------------------------------------------------
        string targetScene = GetDestinationScene();

        // -------------------------------------------------------------
        // STEP 5: TRANSITION OR CAMPAIGN-COMPLETE UI
        // -------------------------------------------------------------
        if (levelId < 10)
        {
            EnsureFaderCanvas();
            if (faderCanvasInstance != null)
            {
                var runner = faderCanvasInstance.GetComponent<CinematicTransitionRunner>() ?? faderCanvasInstance.AddComponent<CinematicTransitionRunner>();
                runner.StartTransition(targetScene, faderGroup);
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.StartCoroutine(CinematicExitRoutine(targetScene));
            }
            else
            {
                StartCoroutine(CinematicExitRoutine(targetScene));
            }
        }
        else
        {
            Debug.Log("[ExitTrigger] Level 10 Campaign Complete! Linger for player choice (Replay / Level Select / Main Menu).");
        }
    }

    private bool EvaluateObjectivePredicates()
    {
        // 1. Unforced levels (L01 & L02): physical player presence alone satisfies exit
        if (levelId <= 2)
            return true;

        // 2. Minimum target expectations per level specification
        int minDoors = 0;
        int minBridges = 0;
        int minPassage = 0;

        switch (levelId)
        {
            case 3: minDoors = 1; minPassage = 1; break;
            case 4: minBridges = 1; break;
            case 5: minDoors = 1; minPassage = 1; break;
            case 6: minDoors = 2; minPassage = 2; break;
            case 7: minBridges = 1; break;
            case 8: minDoors = 1; minPassage = 1; break;
            case 9: minBridges = 1; break;
            case 10: minBridges = 1; minDoors = 1; minPassage = 1; break;
        }

        // Auto-bind targets if not explicitly assigned in inspector
        EnsureTargetsBound();

        int doorsCount = requiredDoors != null ? requiredDoors.Length : 0;
        int bridgesCount = requiredDrawbridges != null ? requiredDrawbridges.Length : 0;
        int passageCount = requiredPassageTriggers != null ? requiredPassageTriggers.Length : 0;

        // Missing targets report configuration failure—never silently permit completion!
        if (doorsCount < minDoors || bridgesCount < minBridges || passageCount < minPassage)
        {
            Debug.LogError($"[ExitTrigger] Level {levelId} Configuration Failure: Missing required targets! Found {doorsCount}/{minDoors} doors, {bridgesCount}/{minBridges} bridges, {passageCount}/{minPassage} passage triggers. Completion BLOCKED.");
            return false;
        }

        // 3. Validate Drawbridges (if required by level specification)
        if (minBridges > 0 && requiredDrawbridges != null)
        {
            foreach (var bridge in requiredDrawbridges)
            {
                if (bridge == null || !bridge.IsBridgeReady)
                {
                    return false;
                }
            }
        }

        // 4. Validate Stealable Doors (if required by level specification)
        if (minDoors > 0 && requiredDoors != null)
        {
            foreach (var door in requiredDoors)
            {
                if (door == null || !door.HasBeenStolen)
                {
                    return false;
                }
            }
        }

        // 5. Validate Door Passage (if required by level specification)
        if (minPassage > 0 && requiredPassageTriggers != null)
        {
            foreach (var rt in requiredPassageTriggers)
            {
                if (rt == null || !rt.HasBeenPassed)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void EnsureTargetsBound()
    {
        if (requiredDrawbridges == null || requiredDrawbridges.Length == 0)
        {
            requiredDrawbridges = FindObjectsByType<StealableDrawbridge>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        if (requiredDoors == null || requiredDoors.Length == 0)
        {
            requiredDoors = FindObjectsByType<StealableDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        if (requiredPassageTriggers == null || requiredPassageTriggers.Length == 0)
        {
            requiredPassageTriggers = FindObjectsByType<RestoreTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }
    }

    private string GetDestinationScene()
    {
        if (levelId < 10)
        {
            int nextLevelId = levelId + 1;
            return GameManager.GetSceneNameForLevel(nextLevelId);
        }
        return "LevelSelect";
    }

    private IEnumerator CinematicExitRoutine(string targetScene)
    {
        EnsureFaderCanvas();

        // Brief cinematic pause to savor completion (0.4s)
        yield return new WaitForSeconds(0.4f);

        // Smooth cinematic fade to black (0.7s)
        yield return StartCoroutine(FadeRoutine(0f, 1f, 0.7f));

        Debug.Log($"ExitTrigger: Seamlessly transitioning to '{targetScene}'...");

        // Load via SceneManager asynchronously while screen is black
        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        if (op != null)
        {
            yield return op;
        }

        // Fade in from black in the new scene
        yield return StartCoroutine(FadeRoutine(1f, 0f, 0.6f));
    }

    private static void EnsureFaderCanvas()
    {
        if (faderCanvasInstance != null) return;

        faderCanvasInstance = new GameObject("CinematicFaderCanvas");
        DontDestroyOnLoad(faderCanvasInstance);

        Canvas canvas = faderCanvasInstance.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        faderCanvasInstance.AddComponent<CanvasScaler>();

        faderGroup = faderCanvasInstance.AddComponent<CanvasGroup>();
        faderGroup.alpha = 0f;
        faderGroup.blocksRaycasts = false;

        GameObject blackImg = new GameObject("BlackOverlay");
        blackImg.transform.SetParent(faderCanvasInstance.transform, false);

        Image img = blackImg.AddComponent<Image>();
        img.color = Color.black;

        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
    }

    private static IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
    {
        if (faderGroup == null) yield break;

        faderGroup.blocksRaycasts = toAlpha > 0.5f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Smooth step curve for movie-like ease in/out
            faderGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        faderGroup.alpha = toAlpha;
        faderGroup.blocksRaycasts = toAlpha > 0.5f;
    }

    private bool IsPlayer(Collider other)
    {
        // Explicitly reject Shadow entity
        if (other.name.ToLower().Contains("shadow") || 
            other.GetComponentInParent<IShadowController>() != null)
        {
            return false;
        }

        var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
        if (sm != null && sm.shadow != null && (other.transform == sm.shadow.transform || other.transform.IsChildOf(sm.shadow.transform)))
        {
            return false;
        }

        MonoBehaviour[] behaviours = other.GetComponentsInParent<MonoBehaviour>();
        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour is IPlayerController || behaviour is IPlayerAgent || behaviour is PlayerController)
            {
                return true;
            }
            if (behaviour != null && behaviour.GetType().Name == "ThirdPersonController" && !other.name.ToLower().Contains("shadow"))
            {
                return true;
            }
        }

        if (other.name.ToLower().Contains("playerarmature") || other.name.ToLower().Contains("player") || other.transform.root.name.ToLower().Contains("player"))
        {
            return true;
        }

        return other.CompareTag("Player");
    }

    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}

/// <summary>
/// Persistent runner attached to the DontDestroyOnLoad fader canvas.
/// Prevents coroutine termination during scene unloads and guarantees smooth fade in.
/// </summary>
public class CinematicTransitionRunner : MonoBehaviour
{
    private Coroutine activeTransitionCoroutine;

    public void StartTransition(string targetScene, CanvasGroup faderGroup)
    {
        if (activeTransitionCoroutine != null)
        {
            StopCoroutine(activeTransitionCoroutine);
        }
        activeTransitionCoroutine = StartCoroutine(TransitionRoutine(targetScene, faderGroup));
    }

    public void CancelTransition()
    {
        if (activeTransitionCoroutine != null)
        {
            StopCoroutine(activeTransitionCoroutine);
            activeTransitionCoroutine = null;
        }

        var faderGroup = GetComponentInChildren<CanvasGroup>();
        if (faderGroup != null)
        {
            faderGroup.alpha = 0f;
            faderGroup.blocksRaycasts = false;
        }
    }

    private IEnumerator TransitionRoutine(string targetScene, CanvasGroup faderGroup)
    {
        // 1. Brief pause to savor completion
        yield return new WaitForSeconds(0.4f);

        // 2. Smooth fade to black
        if (faderGroup != null)
        {
            faderGroup.blocksRaycasts = true;
            float elapsed = 0f;
            while (elapsed < 0.7f)
            {
                elapsed += Time.unscaledDeltaTime;
                faderGroup.alpha = Mathf.SmoothStep(0f, 1f, elapsed / 0.7f);
                yield return null;
            }
            faderGroup.alpha = 1f;
        }

        Debug.Log($"[CinematicTransition] Loading '{targetScene}'...");

        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        if (op != null)
        {
            while (!op.isDone)
            {
                yield return null;
            }
        }

        // 4. Brief hold in black in new scene
        yield return new WaitForSeconds(0.1f);

        // 5. Smooth fade in from black
        if (faderGroup != null)
        {
            float elapsed = 0f;
            while (elapsed < 0.6f)
            {
                elapsed += Time.unscaledDeltaTime;
                faderGroup.alpha = Mathf.SmoothStep(1f, 0f, elapsed / 0.6f);
                yield return null;
            }
            faderGroup.alpha = 0f;
            faderGroup.blocksRaycasts = false;
        }
    }
}
