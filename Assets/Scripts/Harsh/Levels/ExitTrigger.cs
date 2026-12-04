using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using StealMan.Core;
using Mohit.MetaSystems;

/// <summary>
/// Detects the Player entering the level exit extraction portal,
/// evaluates mission objectives with bulletproof failsafes, provides clear visual/auditory
/// extraction beacon feedback, and executes seamless cinematic transitions to subsequent levels.
/// </summary>
public class ExitTrigger : MonoBehaviour
{
    [Header("Level Settings")]
    [SerializeField] private int levelId = 1;
    [SerializeField] private bool isLocked = false;

    [Header("Mission Objective Bindings (Explicitly bound per level)")]
    [SerializeField] private bool allowAlternativeRoutes = false;
    [SerializeField] private StealableDoor[] requiredDoors;
    [SerializeField] private StealableDrawbridge[] requiredBridges;
    [SerializeField] private RestoreTrigger[] requiredPassageTriggers;

    private LevelManager levelManager;
    private bool hasTriggered = false;

    public int LevelId { get => levelId; set => levelId = value; }
    public bool IsLocked { get => isLocked; set => isLocked = value; }
    public System.Action OnLockedExitAttempted;

    // Visual Extraction Pad
    private Transform visualPadRoot;
    private MeshRenderer padRenderer;
    private Light beaconLight;
    private Material padMaterial;
    private Color lockedColor = new Color(1.0f, 0.4f, 0.1f, 0.8f);   // Amber-Orange
    private Color readyColor = new Color(0.1f, 1.0f, 0.5f, 0.9f);    // Emerald Green

    public void SetRequiredObjectives(StealableDoor[] doors, StealableDrawbridge[] bridges, RestoreTrigger[] passageTriggers)
    {
        requiredDoors = doors;
        requiredBridges = bridges;
        requiredPassageTriggers = passageTriggers;
    }

    // Singleton fader canvas for seamless cinematic cross-scene fade
    private static GameObject faderCanvasInstance;
    private static CanvasGroup faderGroup;

    private void Awake()
    {
        EnsureFaderCanvas();
        SyncLevelId();
        SetupVisualExtractionPad();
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

    private void SetupVisualExtractionPad()
    {
        visualPadRoot = transform.Find("ExtractionVisualPad");
        if (visualPadRoot == null)
        {
            GameObject padObj = new GameObject("ExtractionVisualPad");
            padObj.transform.SetParent(transform, false);
            padObj.transform.localPosition = Vector3.zero;

            // Floor Disc
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "FloorDisc";
            disc.transform.SetParent(padObj.transform, false);
            // Floor Disc: inspect all downward hits to snap to highest walkable floor tile (skipping portal frames/lips)
            float floorY = transform.position.y + 0.02f;
            var floorHits = Physics.RaycastAll(transform.position + Vector3.up * 0.25f, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            float bestTileY = float.MinValue;
            float bestFlatY = float.MinValue;
            for (int i = 0; i < floorHits.Length; i++)
            {
                var h = floorHits[i];
                if (h.collider == null || h.normal.y < 0.7f) continue;
                string n = h.collider.name.ToLowerInvariant();
                if (n.Contains("portal") || n.Contains("exitpad")) continue;
                if (n.Contains("floor") || n.Contains("plane") || n.Contains("tile") || n.Contains("ground"))
                {
                    if (h.point.y > bestTileY) bestTileY = h.point.y;
                }
                else if (h.point.y > bestFlatY)
                {
                    bestFlatY = h.point.y;
                }
            }
            if (bestTileY > float.MinValue) floorY = bestTileY + 0.03f;
            else if (bestFlatY > float.MinValue) floorY = bestFlatY + 0.03f;
            disc.transform.position = new Vector3(transform.position.x, floorY, transform.position.z);
            disc.transform.localScale = new Vector3(2.5f, 0.02f, 2.5f);
            var col = disc.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            padMaterial = new Material(shader);
            padMaterial.color = lockedColor;
            if (padMaterial.HasProperty("_EmissionColor"))
            {
                padMaterial.EnableKeyword("_EMISSION");
                padMaterial.SetColor("_EmissionColor", lockedColor * 1.5f);
            }
            disc.GetComponent<MeshRenderer>().material = padMaterial;
            padRenderer = disc.GetComponent<MeshRenderer>();

            // Beacon Point Light
            GameObject lightObj = new GameObject("BeaconLight");
            lightObj.transform.SetParent(padObj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            beaconLight = lightObj.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.range = 6f;
            beaconLight.intensity = 1.8f;
            beaconLight.color = lockedColor;

            visualPadRoot = padObj.transform;
        }
        else
        {
            var disc = visualPadRoot.Find("FloorDisc");
            if (disc != null) padRenderer = disc.GetComponent<MeshRenderer>();
            var lightObj = visualPadRoot.Find("BeaconLight");
            if (lightObj != null) beaconLight = lightObj.GetComponent<Light>();
        }
    }

    private void Update()
    {
        if (hasTriggered) return;

        bool isReady = EvaluateObjectivePredicates();
        Color targetColor = isReady ? readyColor : lockedColor;
        float pulseSpeed = isReady ? 4.0f : 2.0f;
        float pulse = 0.8f + 0.3f * Mathf.Sin(Time.time * pulseSpeed);

        if (padRenderer != null && padRenderer.material != null)
        {
            padRenderer.material.color = targetColor;
            if (padRenderer.material.HasProperty("_EmissionColor"))
            {
                padRenderer.material.SetColor("_EmissionColor", targetColor * pulse * 2.0f);
            }
        }

        if (beaconLight != null)
        {
            beaconLight.color = targetColor;
            beaconLight.intensity = (isReady ? 2.5f : 1.5f) * pulse;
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
        if (!hasTriggered)
        {
            TryCompleteLevel(other);
        }
    }

    private void TryCompleteLevel(Collider other)
    {
        if (hasTriggered) return;

        // Strict rule: Only the physical Player body completes the level, NOT the Shadow!
        if (!IsPlayer(other)) return;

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

        // Latch completion once (atomic guard against duplicate execution)
        hasTriggered = true;
        StealMan.Combat.CombatPhysics.TerminalState = true;
        Debug.Log($"[ExitTrigger] Level {levelId} validated & completed successfully! Transitioning to next mission...");
        StealMan.Audio.EspionageAudio.PlayExtractionFanfare();

        // Notify systems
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

        // Persist progress
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.CompleteLevel(levelId);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetCurrentLevelId(levelId);
        }

        // Select Destination
        string targetScene = GetDestinationScene();

        // Execute Transition
        if (levelId < 10)
        {
            EnsureFaderCanvas();
            try
            {
                if (faderCanvasInstance != null)
                {
                    var runner = faderCanvasInstance.GetComponent<CinematicTransitionRunner>();
                    if (runner == null) runner = faderCanvasInstance.AddComponent<CinematicTransitionRunner>();
                    runner.StartTransition(targetScene, faderGroup, levelId);
                    return;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ExitTrigger] Fader transition exception: {ex.Message}. Falling back to direct load.");
            }

            // Bulletproof guaranteed fallback: Load target scene directly
            Time.timeScale = 1.0f;
            SceneManager.LoadScene(targetScene);
        }
        else
        {
            Debug.Log("[ExitTrigger] Level 10 Campaign Complete! Running final escape beat before Mastery Debrief.");
            StartCoroutine(FinalCampaignEscapeRoutine(other != null ? other.transform.root : null));
        }
    }

    private IEnumerator FinalCampaignEscapeRoutine(Transform playerRoot)
    {
        if (ActiveEntityCameraFocus.Instance != null && playerRoot != null)
        {
            ActiveEntityCameraFocus.Instance.StartCinematicOrbit(playerRoot, 26f, 2.35f, 1.45f);
        }

        if (StealMan.Audio.CommsVoiceDatabase.Instance != null)
        {
            StealMan.Audio.CommsVoiceDatabase.Instance.PlayEventComms("escape");
        }
        else
        {
            StealMan.UI.EspionageHandlerHUD.PostUpdate("WE MADE IT! Surface breach confirmed — escaping off the grid!");
        }

        Time.timeScale = 0.35f;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
        yield return new WaitForSecondsRealtime(0.45f);
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        yield return new WaitForSecondsRealtime(1.05f);

        if (ActiveEntityCameraFocus.Instance != null)
        {
            ActiveEntityCameraFocus.Instance.StopCinematicOrbit();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.CompleteLevel(levelId);
        }
    }

    public bool EvaluateObjectivePredicates()
    {
        var health = FindAnyObjectByType<StealMan.Combat.PlayerHealth>();
        if (health != null && health.IsDead) return false;
        if (levelId <= 2) return true;
        if (isLocked) return false;

        int totalDoors = requiredDoors != null ? requiredDoors.Length : 0;
        int totalBridges = requiredBridges != null ? requiredBridges.Length : 0;
        if (totalDoors == 0 && totalBridges == 0) return true;

        bool anyDoorSolved = false;
        bool allDoorsSolved = true;
        if (totalDoors > 0)
        {
            foreach (var door in requiredDoors)
            {
                if (door != null && (door.HasBeenStolen || door.IsGhost))
                {
                    anyDoorSolved = true;
                }
                else
                {
                    allDoorsSolved = false;
                }
            }
        }

        bool anyBridgeSolved = false;
        bool allBridgesSolved = true;
        if (totalBridges > 0)
        {
            foreach (var bridge in requiredBridges)
            {
                if (bridge != null && (bridge.HasBeenStolen || bridge.IsBridgeReady || bridge.IsGhost))
                {
                    anyBridgeSolved = true;
                }
                else
                {
                    allBridgesSolved = false;
                }
            }
        }

        // Branching levels or alternative paths (e.g. L06, L09, L10):
        // Clearing ANY valid infiltration route unlocks extraction
        if (allowAlternativeRoutes || totalDoors > 1 || (totalDoors > 0 && totalBridges > 0))
        {
            if (anyDoorSolved || anyBridgeSolved) return true;
        }

        // Single-path levels (e.g. L03, L05, L07, L08):
        if (totalDoors == 1 && !anyDoorSolved) return false;
        if (totalBridges == 1 && !anyBridgeSolved) return false;

        return true;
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
        yield return new WaitForSecondsRealtime(0.4f);
        yield return StartCoroutine(FadeRoutine(0f, 1f, 0.7f));

        Debug.Log($"ExitTrigger: Seamlessly transitioning to '{targetScene}'...");
        Time.timeScale = 1.0f;
        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        if (op != null)
        {
            yield return op;
        }
        yield return StartCoroutine(FadeRoutine(1f, 0f, 0.6f));
    }

    private static void EnsureFaderCanvas()
    {
        if (faderCanvasInstance != null)
        {
            try
            {
                if (faderCanvasInstance.activeInHierarchy || faderCanvasInstance.transform != null)
                    return;
            }
            catch
            {
                faderCanvasInstance = null;
            }
        }

        var existing = GameObject.Find("CinematicFaderCanvas");
        if (existing != null)
        {
            faderCanvasInstance = existing;
            faderGroup = existing.GetComponent<CanvasGroup>();
            return;
        }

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
            faderGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        faderGroup.alpha = toAlpha;
        faderGroup.blocksRaycasts = toAlpha > 0.5f;
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null) return false;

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
/// Prevents coroutine termination during scene unloads, executes interactive cinematic orbit,
/// preloads destination scene asynchronously (allowSceneActivation = false), and triggers incoming comms.
/// </summary>
public class CinematicTransitionRunner : MonoBehaviour
{
    public void StartTransition(string targetScene, CanvasGroup faderGroup, int levelId = 1)
    {
        StartCoroutine(TransitionRoutine(targetScene, faderGroup, levelId));
    }

    private IEnumerator TransitionRoutine(string targetScene, CanvasGroup faderGroup, int levelId)
    {
        // 1. Play extraction fanfare
        StealMan.Audio.EspionageAudio.PlayExtractionFanfare();

        // 2. Preload destination scene asynchronously with allowSceneActivation = false
        Debug.Log($"[CinematicTransition] Pre-loading '{targetScene}' asynchronously...");
        Time.timeScale = 1.0f;
        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        if (op != null)
        {
            op.allowSceneActivation = false;
        }

        // 3. Freeze player locomotion so operative holds cool idle pose at extraction door
        var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (player != null)
        {
            var pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;
        }

        // 4. Begin smooth interactive orbit around operative via ActiveEntityCameraFocus
        if (ActiveEntityCameraFocus.Instance != null && player != null)
        {
            ActiveEntityCameraFocus.Instance.StartCinematicOrbit(player.transform, 18f, 2.0f);
        }

        // 5. Trigger incoming voice comms call for next sector (use real voiced transition clips on L02-L09)
        string exitKey = levelId >= 2 && levelId <= 9
            ? (levelId % 2 == 0 ? "event_transition_01" : "event_transition_02")
            : $"l{(levelId < 10 ? "0" : "")}{levelId}_exit";
        if (StealMan.Audio.CommsVoiceDatabase.Instance != null)
        {
            StealMan.Audio.CommsVoiceDatabase.Instance.PlayEventComms(exitKey);
        }
        else
        {
            string fallbackSubtitle = levelId == 4
                ? "Airlock cycling... incoming sentries in Sector 05. Arm carbine and maintain low profile."
                : $"Airlock cycling to Sector 0{levelId + 1}. Stand by for perimeter breach.";
            StealMan.UI.EspionageHandlerHUD.PostUpdate(fallbackSubtitle);
        }

        // 6. Interactive cinematic beat: minimum 2.5s, allowing player to gently pan around operative
        float cinematicDuration = 2.6f;
        float elapsed = 0f;

        while (elapsed < cinematicDuration || (op != null && op.progress < 0.9f))
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // 7. Subtle 0.15s shutter flash / iris transition into the preloaded scene
        if (faderGroup != null)
        {
            faderGroup.blocksRaycasts = true;
            float fadeElapsed = 0f;
            while (fadeElapsed < 0.15f)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                faderGroup.alpha = Mathf.SmoothStep(0f, 0.95f, fadeElapsed / 0.15f);
                yield return null;
            }
            faderGroup.alpha = 0.95f;
        }

        if (ActiveEntityCameraFocus.Instance != null)
        {
            ActiveEntityCameraFocus.Instance.StopCinematicOrbit();
        }

        // 8. Seamless instant activation of preloaded scene (zero frozen-screen pause)
        if (op != null)
        {
            op.allowSceneActivation = true;
            while (!op.isDone)
            {
                yield return null;
            }
        }

        // 9. Quick 0.2s reveal in new level
        if (faderGroup != null)
        {
            float revealElapsed = 0f;
            while (revealElapsed < 0.20f)
            {
                revealElapsed += Time.unscaledDeltaTime;
                faderGroup.alpha = Mathf.SmoothStep(0.95f, 0f, revealElapsed / 0.20f);
                yield return null;
            }
            faderGroup.alpha = 0f;
            faderGroup.blocksRaycasts = false;
        }
    }
}
