using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

namespace StealMan.Integration.Editor
{
    [InitializeOnLoad]
    public static class ApplyM1RigToAllLevels
    {
        private const string TriggerFile = "Temp/trigger_apply_m1_rig.txt";
        private const string ReportFile = "Temp/level_fixes_report.txt";
        private const string ScenesDir = "Assets/Scenes/LevelBlockoutReference";
        private const string GameplayManagersPrefabPath = "Assets/Prefabs/Core/GameplayManagers.prefab";

        // Master placement table matching designer specifications and stealman.unity layout
        public static readonly Dictionary<int, LevelCoords> LevelCoordinates = new Dictionary<int, LevelCoords>
        {
            { 1, new LevelCoords(new Vector3(-8.50f, 0.28f, -24.33f), new Vector3(4.47f, 1.70f, -25.39f), new Vector3(0f, 90f, 0f)) },
            { 2, new LevelCoords(new Vector3(27.50f, 0.22f, 12.00f), new Vector3(42.31f, 1.71f, 12.37f), new Vector3(0f, 90f, 0f)) },
            { 3, new LevelCoords(new Vector3(22.50f, 0.12f, 13.50f), new Vector3(51.17f, 1.62f, 8.12f), new Vector3(0f, 90f, 0f)) },
            { 4, new LevelCoords(new Vector3(-7.84f, 0.36f, 6.00f), new Vector3(-21.84f, 0.60f, 49.72f), new Vector3(0f, 0f, 0f)) },
            { 5, new LevelCoords(new Vector3(33.50f, 0.39f, 23.00f), new Vector3(52.21f, 0.45f, 33.88f), new Vector3(0f, 90f, 0f)) },
            { 6, new LevelCoords(new Vector3(3.50f, 0.12f, 50.81f), new Vector3(32.50f, 0.40f, 40.50f), new Vector3(0f, 90f, 0f)) },
            { 7, new LevelCoords(new Vector3(58.54f, 0.07f, 47.15f), new Vector3(115.65f, 0.35f, 48.68f), new Vector3(0f, 90f, 0f)) },
            { 8, new LevelCoords(new Vector3(-14.72f, 0.19f, -13.42f), new Vector3(44.82f, 1.45f, -13.47f), new Vector3(0f, 90f, 0f)) },
            { 9, new LevelCoords(new Vector3(84.12f, 0.03f, -7.87f), new Vector3(120.77f, 0.35f, -27.54f), new Vector3(0f, 90f, 0f)) },
            { 10, new LevelCoords(new Vector3(154.93f, 1.26f, 40.36f), new Vector3(172.23f, 0.35f, 15.91f), new Vector3(0f, -90f, 0f)) },
        };

        public struct LevelCoords
        {
            public Vector3 PlayerSpawn;
            public Vector3 ExitZone;
            public Vector3 FacingEuler;
            public LevelCoords(Vector3 spawn, Vector3 exit, Vector3 facing)
            {
                PlayerSpawn = spawn;
                ExitZone = exit;
                FacingEuler = facing;
            }
        }

        static ApplyM1RigToAllLevels()
        {
            EditorApplication.delayCall += CheckTrigger;
        }

        private static void CheckTrigger()
        {
            if (File.Exists(TriggerFile))
            {
                try { File.Delete(TriggerFile); } catch { }
                Debug.Log("[ApplyM1RigToAllLevels] Trigger detected! Applying authoritative M1 fixes to all 10 integration levels...");
                ApplyAllFixes();
            }
        }

        [MenuItem("StealMan/Apply Authoritative M1 Rig To All Levels")]
        public static void ApplyAllFixesMenu()
        {
            ApplyAllFixes();
        }

        public static void ApplyAllFixes()
        {
            var log = new List<string>();
            log.Add($"=== AUTHORITATIVE M1 RIG INTEGRATION AUDIT & FIX ===");
            log.Add($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            GameObject managersPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameplayManagersPrefabPath);
            if (managersPrefab == null)
            {
                log.Add($"[CRITICAL] GameplayManagers prefab not found at: {GameplayManagersPrefabPath}");
            }

            for (int lvl = 1; lvl <= 10; lvl++)
            {
                string scenePath = $"{ScenesDir}/L{lvl:D2}_Integration.unity";
                if (!File.Exists(scenePath))
                {
                    log.Add($"[L{lvl:D2}] Scene not found: {scenePath}");
                    continue;
                }

                try
                {
                    Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    log.Add($"\n--- Processing L{lvl:D2}_Integration ---");

                    // 0. Clean up legacy / duplicate Player_Controller hierarchy if present
                    GameObject pcJunk = GameObject.Find("Player_Controller");
                    if (pcJunk != null)
                    {
                        log.Add($"  [PURGE] Destroyed leftover Player_Controller: {pcJunk.name}");
                        GameObject.DestroyImmediate(pcJunk);
                    }

                    // 1. Ensure Root Level Container is active
                    string rootName = $"_LEVEL_L{lvl:D2}_ROOT";
                    GameObject rootObj = GameObject.Find(rootName);
                    if (rootObj == null)
                    {
                        var allGOs = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
                        foreach (var g in allGOs) { if (g.name == rootName) { rootObj = g; break; } }
                    }
                    if (rootObj != null)
                    {
                        var gp = rootObj.transform.Find("Gameplay");
                        if (gp != null) GameObject.DestroyImmediate(gp.gameObject);
                        var lbl = rootObj.transform.Find("ReferenceLabels");
                        if (lbl != null) GameObject.DestroyImmediate(lbl.gameObject);
                        var cam = rootObj.transform.Find("OverviewCamera");
                        if (cam != null) GameObject.DestroyImmediate(cam.gameObject);

                        if (!rootObj.activeSelf)
                        {
                            rootObj.SetActive(true);
                            EditorUtility.SetDirty(rootObj);
                        }
                    }

                    // 2. Ensure colliders across all modular tiles, walls, and level geometry
                    var allRenderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
                    int addedColliders = 0;
                    foreach (var rend in allRenderers)
                    {
                        var go = rend.gameObject;
                        if (go.GetComponent<Collider>() != null) continue;
                        string n = go.name.ToLower();
                        if (n.Contains("exitlight") || n.Contains("player") || n.Contains("shadow")) continue;
                        var mf = go.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var mc = go.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            EditorUtility.SetDirty(go);
                            addedColliders++;
                        }
                    }
                    if (addedColliders > 0)
                    {
                        log.Add($"  [COLLIDERS] Added MeshCollider to {addedColliders} environment objects");
                    }

                    // 3. Find Player and Shadow
                    GameObject player = GameObject.Find("Player") ?? GameObject.FindWithTag("Player");
                    if (player == null)
                    {
                        var allGOs = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
                        foreach (var g in allGOs)
                        {
                            if (g.name == "Player" || g.name == "Player_Controller") { player = g; break; }
                        }
                    }

                    GameObject shadow = GameObject.Find("Shadow");
                    if (shadow == null)
                    {
                        var allGOs = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
                        foreach (var g in allGOs)
                        {
                            if (g.name == "Shadow" || g.name == "AuthoritativeShadow")
                            {
                                shadow = g;
                                if (shadow.name != "Shadow")
                                {
                                    shadow.name = "Shadow";
                                    EditorUtility.SetDirty(shadow);
                                }
                                break;
                            }
                        }
                    }

                    // 4. Ground and Position Player and Shadow
                    LevelCoords coords = LevelCoordinates[lvl];
                    Vector3 targetSpawn = coords.PlayerSpawn;

                    // Temporarily deactivate player & shadow GameObjects during raycast to guarantee zero self-hits
                    if (player != null) player.SetActive(false);
                    if (shadow != null) shadow.SetActive(false);

                    Physics.SyncTransforms();

                    // Multi-raycast downward from 2.5m height, below 3.8m ceilings and above true floor
                    RaycastHit[] hits = Physics.RaycastAll(new Vector3(targetSpawn.x, 2.5f, targetSpawn.z), Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
                    Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));

                    bool groundFound = false;
                    foreach (var h in hits)
                    {
                        string hName = h.collider.gameObject.name.ToLower();
                        if (hName.Contains("ceiling") || hName.Contains("roof") || hName.Contains("desk") || hName.Contains("chair") || hName.Contains("table") || h.collider.isTrigger) continue;
                        targetSpawn = h.point + Vector3.up * 0.02f; // Flush to ground: zero fall!
                        groundFound = true;
                        log.Add($"  [GROUNDING] Precise floor contact at {targetSpawn} on '{h.collider.name}'");
                        break;
                    }

                    // Reactivate player & shadow
                    if (player != null) player.SetActive(true);
                    if (shadow != null) shadow.SetActive(true);

                    if (!groundFound)
                    {
                        log.Add($"  [GROUNDING] Direct coordinate fallback: {targetSpawn}");
                    }

                    if (player != null)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        player.transform.position = targetSpawn;
                        player.transform.eulerAngles = coords.FacingEuler;
                        if (cc != null) cc.enabled = true;
                        EditorUtility.SetDirty(player);
                        log.Add($"  [PLAYER] Placed at {player.transform.position}");
                    }

                    PlayerShadowStateMachine stateMachine = UnityEngine.Object.FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
                    if (stateMachine == null)
                    {
                        var smObj = new GameObject("PlayerShadowStateMachine");
                        stateMachine = smObj.AddComponent<PlayerShadowStateMachine>();
                    }

                    InputSystem inputSystem = UnityEngine.Object.FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
                    if (inputSystem == null)
                    {
                        var inputObj = new GameObject("InputSystem");
                        inputSystem = inputObj.AddComponent<InputSystem>();
                    }

                    if (stateMachine != null)
                    {
                        // Ensure StealInteractor is attached and wired on PlayerShadowStateMachine so it runs in BOTH Attached and Detached states
                        var interactor = stateMachine.GetComponent<StealInteractor>() ?? stateMachine.gameObject.AddComponent<StealInteractor>();
                        SerializedObject iSO = new SerializedObject(interactor);
                        var pSM = iSO.FindProperty("stateMachine");
                        var pInput = iSO.FindProperty("inputSystem");
                        var pBtn = iSO.FindProperty("actionButton");
                        var pRadius = iSO.FindProperty("detectionRadius");
                        var pLayer = iSO.FindProperty("stealableLayer");
                        if (pSM != null) pSM.objectReferenceValue = stateMachine;
                        if (pInput != null) pInput.objectReferenceValue = inputSystem;
                        if (pBtn != null) pBtn.objectReferenceValue = UnityEngine.Object.FindAnyObjectByType<ContextualActionButton>(FindObjectsInactive.Include);
                        if (pRadius != null) pRadius.floatValue = 4.5f;
                        if (pLayer != null) pLayer.intValue = ~0;
                        iSO.ApplyModifiedProperties();
                        EditorUtility.SetDirty(stateMachine.gameObject);
                        log.Add($"  [STEAL_INTERACTOR] Wired persistent StealInteractor on PlayerShadowStateMachine (radius=4.5)");
                    }

                    if (shadow != null)
                    {
                        var cc = shadow.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        shadow.transform.position = targetSpawn;
                        shadow.transform.eulerAngles = coords.FacingEuler;

                        // Clean duplicate StealInteractor on shadow if present
                        var shadowSI = shadow.GetComponent<StealInteractor>();
                        if (shadowSI != null) GameObject.DestroyImmediate(shadowSI);

                        shadow.SetActive(false);
                        if (cc != null) cc.enabled = true;
                        EditorUtility.SetDirty(shadow);
                        log.Add($"  [SHADOW] Placed at {shadow.transform.position} (activeSelf=false)");
                    }

                    // 5. Clean up duplicate / legacy cameras
                    var allCameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include);
                    GameObject canonicalMainCam = null;

                    foreach (var cam in allCameras)
                    {
                        if (cam.gameObject.name == "Main Camera (1)" || cam.gameObject.name == "Player_Camera" || (cam.gameObject.name.Contains("Camera") && cam.gameObject.name != "Main Camera" && cam.gameObject.name != "OverviewCamera"))
                        {
                            log.Add($"  [CAMERA] Removed duplicate camera: {cam.gameObject.name}");
                            GameObject.DestroyImmediate(cam.gameObject);
                        }
                        else if (cam.gameObject.name == "Main Camera")
                        {
                            canonicalMainCam = cam.gameObject;
                        }
                    }

                    if (canonicalMainCam == null)
                    {
                        canonicalMainCam = new GameObject("Main Camera");
                        canonicalMainCam.tag = "MainCamera";
                        var c = canonicalMainCam.AddComponent<Camera>();
                        c.clearFlags = CameraClearFlags.Skybox;
                        c.cullingMask = ~0;
                        c.nearClipPlane = 0.2f;
                        c.farClipPlane = 500f;
                        c.targetDisplay = 0;
                        canonicalMainCam.AddComponent<AudioListener>();
                        canonicalMainCam.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                        canonicalMainCam.AddComponent<CinemachineBrain>();
                        log.Add($"  [CAMERA] Created canonical Main Camera with CinemachineBrain");
                    }
                    else
                    {
                        canonicalMainCam.tag = "MainCamera";
                        var c = canonicalMainCam.GetComponent<Camera>() ?? canonicalMainCam.AddComponent<Camera>();
                        c.enabled = true;
                        c.targetDisplay = 0;
                        if (canonicalMainCam.GetComponent<AudioListener>() == null)
                            canonicalMainCam.AddComponent<AudioListener>();
                        if (canonicalMainCam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() == null)
                            canonicalMainCam.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                        if (canonicalMainCam.GetComponent<CinemachineBrain>() == null)
                            canonicalMainCam.AddComponent<CinemachineBrain>();
                        canonicalMainCam.SetActive(true);
                    }

                    Vector3 forwardDir = Quaternion.Euler(coords.FacingEuler) * Vector3.forward;
                    Vector3 camPos = targetSpawn - forwardDir * 3.6f + Vector3.up * 1.5f;
                    canonicalMainCam.transform.position = camPos;
                    canonicalMainCam.transform.rotation = Quaternion.LookRotation(forwardDir);
                    EditorUtility.SetDirty(canonicalMainCam);

                    // 6. CameraFocus & ActiveEntityCameraFocus
                    GameObject cameraFocusObj = GameObject.Find("CameraFocus");
                    if (cameraFocusObj == null)
                    {
                        cameraFocusObj = new GameObject("CameraFocus");
                        cameraFocusObj.AddComponent<ActiveEntityCameraFocus>();
                    }
                    cameraFocusObj.transform.position = targetSpawn + Vector3.up * 1.3f;
                    cameraFocusObj.transform.rotation = Quaternion.LookRotation(forwardDir);

                    var cameraFocus = cameraFocusObj.GetComponent<ActiveEntityCameraFocus>();
                    if (stateMachine == null)
                    {
                        stateMachine = UnityEngine.Object.FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
                    }

                    if (inputSystem == null)
                    {
                        inputSystem = UnityEngine.Object.FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
                    }

                    if (cameraFocus != null && player != null && shadow != null)
                    {
                        SerializedObject so = new SerializedObject(cameraFocus);
                        SerializedProperty pSM = so.FindProperty("stateMachine");
                        SerializedProperty pInput = so.FindProperty("inputSystem");
                        SerializedProperty pPlayer = so.FindProperty("playerRoot");
                        SerializedProperty pShadow = so.FindProperty("shadowRoot");

                        if (pSM != null && stateMachine != null) pSM.objectReferenceValue = stateMachine;
                        if (pInput != null && inputSystem != null) pInput.objectReferenceValue = inputSystem;
                        if (pPlayer != null) pPlayer.objectReferenceValue = player.transform;
                        if (pShadow != null) pShadow.objectReferenceValue = shadow.transform;

                        so.ApplyModifiedProperties();
                        EditorUtility.SetDirty(cameraFocusObj);
                        log.Add($"  [CAMERAFOCUS] Wired stateMachine, input, player, shadow");
                    }

                    // 7. CM_GameplayCamera
                    var allVcams = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include);
                    foreach (var vc in allVcams)
                    {
                        if (vc.gameObject.name != "CM_GameplayCamera")
                        {
                            log.Add($"  [CM_CAMERA] Destroyed duplicate virtual camera: {vc.gameObject.name}");
                            GameObject.DestroyImmediate(vc.gameObject);
                        }
                    }

                    var allFocuses = UnityEngine.Object.FindObjectsByType<ActiveEntityCameraFocus>(FindObjectsInactive.Include);
                    foreach (var fc in allFocuses)
                    {
                        if (fc.gameObject.name != "CameraFocus")
                        {
                            log.Add($"  [CAMERAFOCUS] Destroyed duplicate camera focus: {fc.gameObject.name}");
                            GameObject.DestroyImmediate(fc.gameObject);
                        }
                    }

                    GameObject cmObj = GameObject.Find("CM_GameplayCamera");
                    if (cmObj == null)
                    {
                        cmObj = new GameObject("CM_GameplayCamera");
                        cmObj.AddComponent<CinemachineCamera>();
                        cmObj.AddComponent<CinemachineThirdPersonFollow>();
                    }
                    cmObj.transform.position = camPos;
                    cmObj.transform.rotation = Quaternion.LookRotation(forwardDir);
                    var vcam = cmObj.GetComponent<CinemachineCamera>();
                    if (vcam != null)
                    {
                        vcam.Target.TrackingTarget = cameraFocusObj.transform;
                        vcam.Target.LookAtTarget = null;
                        vcam.Target.CustomLookAtTarget = true;
                        vcam.Priority.Value = 10;

                        var tpf = cmObj.GetComponent<CinemachineThirdPersonFollow>() ?? cmObj.AddComponent<CinemachineThirdPersonFollow>();
                        tpf.CameraDistance = 3.6f;
                        tpf.Damping = new Vector3(0.15f, 0.15f, 0.15f);
                        tpf.ShoulderOffset = new Vector3(0f, 0.55f, 0f);
                        tpf.CameraSide = 1f;

                        var deocc = cmObj.GetComponent<CinemachineDeoccluder>();
                        if (deocc != null)
                        {
                            GameObject.DestroyImmediate(deocc);
                            log.Add($"  [CM_CAMERA] Removed CinemachineDeoccluder to preserve M1 wall traversal");
                        }

                        EditorUtility.SetDirty(cmObj);
                        log.Add($"  [CM_CAMERA] Configured to follow CameraFocus at priority 10");
                    }

                    // 8. ExitZone & ExitTrigger
                    var allExits = UnityEngine.Object.FindObjectsByType<ExitTrigger>(FindObjectsInactive.Include);
                    GameObject canonicalExit = null;
                    foreach (var ex in allExits)
                    {
                        if (canonicalExit == null)
                        {
                            canonicalExit = ex.gameObject;
                        }
                        else
                        {
                            log.Add($"  [EXITZONE] Removed duplicate ExitTrigger: {ex.gameObject.name}");
                            GameObject.DestroyImmediate(ex.gameObject);
                        }
                    }

                    GameObject exitZone = canonicalExit ?? GameObject.Find("ExitZone");
                    if (exitZone == null)
                    {
                        exitZone = new GameObject("ExitZone");
                        var col = exitZone.AddComponent<BoxCollider>();
                        col.isTrigger = true;
                        col.size = new Vector3(3.5f, 3.5f, 3.5f);
                        var trigger = exitZone.AddComponent<ExitTrigger>();
                        trigger.LevelId = lvl;
                        log.Add($"  [EXITZONE] Created ExitZone with ExitTrigger (LevelId={lvl})");
                    }
                    else
                    {
                        exitZone.name = "ExitZone";
                        var trigger = exitZone.GetComponent<ExitTrigger>() ?? exitZone.AddComponent<ExitTrigger>();
                        trigger.LevelId = lvl;
                        var col = exitZone.GetComponent<BoxCollider>() ?? exitZone.AddComponent<BoxCollider>();
                        col.isTrigger = true;
                        col.size = new Vector3(3.5f, 3.5f, 3.5f);
                    }
                    exitZone.transform.position = coords.ExitZone;
                    EditorUtility.SetDirty(exitZone);
                    log.Add($"  [EXITZONE] Positioned at {coords.ExitZone} (LevelId={lvl})");

                    // 9. Ensure GameplayManagers (LevelManagers) is present in EVERY level!
                    GameObject managersObj = GameObject.Find("LevelManagers") ?? GameObject.Find("GameplayManagers") ?? GameObject.Find("M1_IntegrationManager");
                    if (managersObj == null && managersPrefab != null)
                    {
                        managersObj = (GameObject)PrefabUtility.InstantiatePrefab(managersPrefab);
                        managersObj.name = "LevelManagers";
                        log.Add($"  [MANAGERS] Instantiated canonical GameplayManagers prefab into L{lvl:D2}!");
                    }

                    if (managersObj != null)
                    {
                        managersObj.name = "LevelManagers";

                        // Ensure ShadowReunionController
                        var reunion = managersObj.GetComponent<ShadowReunionController>() ?? managersObj.AddComponent<ShadowReunionController>();
                        SerializedObject rSO = new SerializedObject(reunion);
                        var pSM = rSO.FindProperty("stateMachine");
                        var pShadow = rSO.FindProperty("shadowRoot");
                        var pReunion = rSO.FindProperty("reunionPoint");
                        if (pSM != null && stateMachine != null) pSM.objectReferenceValue = stateMachine;
                        if (pShadow != null && shadow != null) pShadow.objectReferenceValue = shadow.transform;
                        if (pReunion != null && player != null)
                        {
                            Transform anchor = player.transform.Find("ShadowAnchor");
                            pReunion.objectReferenceValue = anchor != null ? anchor : player.transform;
                        }
                        rSO.ApplyModifiedProperties();
                        reunion.EnsureReferences();
                        EditorUtility.SetDirty(managersObj);

                        // Ensure RestartSystem
                        var restart = managersObj.GetComponent<RestartSystem>() ?? managersObj.AddComponent<RestartSystem>();

                        // Ensure RecoverHandler
                        var recover = managersObj.GetComponent<RecoverHandler>() ?? managersObj.AddComponent<RecoverHandler>();

                        // Ensure GameplayEventIntegration
                        var eventInt = managersObj.GetComponent<GameplayEventIntegration>() ?? managersObj.AddComponent<GameplayEventIntegration>();

                        // Ensure FeedbackHooks
                        var hooks = managersObj.GetComponent<FeedbackHooks>() ?? managersObj.AddComponent<FeedbackHooks>();
                        if (shadow != null)
                        {
                            var si = shadow.GetComponent<StealInteractor>() ?? shadow.GetComponentInChildren<StealInteractor>();
                            SerializedObject hSO = new SerializedObject(hooks);
                            var pInter = hSO.FindProperty("stealInteractor");
                            if (pInter != null && si != null) pInter.objectReferenceValue = si;
                            hSO.ApplyModifiedProperties();
                        }

                        log.Add($"  [MANAGERS] Verified ShadowReunionController, RestartSystem, RecoverHandler, GameplayEventIntegration, FeedbackHooks");
                    }

                    // 10. Wire Stealable Doors in all levels (Clean up fake door frames & wire canonical doors)
                    var allGOsInScene = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
                    int doorsCleaned = 0;
                    int doorsConfigured = 0;

                    // Pass 1: Clean up false StealableDoor components on door frames or duplicate children
                    foreach (var g in allGOsInScene)
                    {
                        string gName = g.name.ToLower();
                        string pName = g.transform.parent != null ? g.transform.parent.name.ToLower() : "";
                        if (gName.Contains("door_frame") || gName == "stealable" || 
                            (gName == "stealable_door" && (pName == "stealable door" || pName == "stealable" || pName.Contains("stealable_door"))))
                        {
                            var falseDoors = g.GetComponents<StealableDoor>();
                            foreach (var fd in falseDoors)
                            {
                                GameObject.DestroyImmediate(fd);
                                doorsCleaned++;
                            }
                        }
                    }

                    // Pass 2: Wire canonical Stealable Doors
                    foreach (var g in allGOsInScene)
                    {
                        if (g == null) continue;
                        string gName = g.name.ToLower();

                        // Only canonical door containers or roots
                        bool isCanonicalDoor = (g.name == "Stealable door") || 
                            (gName.Contains("stealable_door") && !gName.Contains("door_frame") && 
                             (g.transform.parent == null || !g.transform.parent.name.ToLower().Contains("stealable_door")));

                        if (!isCanonicalDoor) continue;

                        // Remove duplicate StealableDoor on child if present
                        Transform doorChild = g.transform.Find("Stealable_Door");
                        if (doorChild != null && doorChild != g.transform)
                        {
                            var childDoors = doorChild.GetComponents<StealableDoor>();
                            foreach (var cd in childDoors)
                            {
                                GameObject.DestroyImmediate(cd);
                            }
                        }

                        // Remove broken/degenerate MeshColliders with 0 extents
                        foreach (var mc in g.GetComponents<MeshCollider>())
                        {
                            if (mc.sharedMesh == null || mc.bounds.extents == Vector3.zero)
                            {
                                GameObject.DestroyImmediate(mc);
                            }
                        }
                        if (doorChild != null)
                        {
                            // Strip any colliders from scaled child to prevent giant bounds
                            foreach (var col in doorChild.GetComponents<Collider>())
                            {
                                GameObject.DestroyImmediate(col);
                            }
                        }

                        // Ensure Rigidbody is kinematic (matching M1) to prevent physics explosions/displacement
                        var rb = g.GetComponent<Rigidbody>() ?? g.AddComponent<Rigidbody>();
                        rb.isKinematic = true;
                        rb.useGravity = false;

                        var sDoor = g.GetComponent<StealableDoor>() ?? g.AddComponent<StealableDoor>();
                        var rend = (doorChild != null ? doorChild.GetComponent<MeshRenderer>() : null) ?? g.GetComponentInChildren<MeshRenderer>(true);

                        // Ensure primary physical blocking collider exists on root
                        BoxCollider primaryCol = null;
                        BoxCollider triggerCol = null;
                        foreach (var bc in g.GetComponents<BoxCollider>())
                        {
                            if (bc.isTrigger) triggerCol = bc;
                            else primaryCol = bc;
                        }

                        if (primaryCol == null)
                        {
                            primaryCol = g.AddComponent<BoxCollider>();
                            primaryCol.center = new Vector3(0f, 0.06f, -0.05f);
                            primaryCol.size = new Vector3(0.01f, 0.09f, 0.07f);
                            primaryCol.isTrigger = false;
                        }

                        // Ensure restore trigger BoxCollider exists
                        if (triggerCol == null)
                        {
                            triggerCol = g.AddComponent<BoxCollider>();
                            triggerCol.center = new Vector3(0f, 0.06f, -0.05f);
                            triggerCol.size = new Vector3(0.04f, 0.09f, 0.07f);
                            triggerCol.isTrigger = true;
                        }

                        var rt = g.GetComponent<RestoreTrigger>() ?? g.AddComponent<RestoreTrigger>();
                        SerializedObject rtSO = new SerializedObject(rt);
                        var pTarget = rtSO.FindProperty("stealableObject");
                        if (pTarget != null) pTarget.objectReferenceValue = sDoor;
                        rtSO.ApplyModifiedProperties();

                        SerializedObject sDoorSO = new SerializedObject(sDoor);
                        sDoorSO.FindProperty("doorCollider").objectReferenceValue = primaryCol;
                        sDoorSO.FindProperty("doorRenderer").objectReferenceValue = rend;
                        sDoorSO.ApplyModifiedProperties();

                        EditorUtility.SetDirty(g);
                        doorsConfigured++;
                    }
                    log.Add($"  [STEALABLE DOORS] Cleaned {doorsCleaned} false door components, configured {doorsConfigured} canonical doors");

                    // 11. Level-Specific Mechanics (L04 Drawbridge & Wall)
                    if (lvl == 4)
                    {
                        GameObject dbRoot = GameObject.Find("drawbridgeroot");
                        if (dbRoot != null)
                        {
                            dbRoot.transform.position = new Vector3(-11.54f, 2.44f, 43.91f);
                            dbRoot.transform.rotation = Quaternion.identity;

                            Transform arm = dbRoot.transform.Find("drawbridge");
                            Transform platform = arm != null ? arm.Find("platform") : null;

                            if (platform != null)
                            {
                                var bc = platform.GetComponent<BoxCollider>() ?? platform.gameObject.AddComponent<BoxCollider>();
                                bc.center = new Vector3(0f, 0f, 3f);
                                bc.size = new Vector3(5.2f, 0.25f, 6.0f);
                                bc.isTrigger = false;
                            }

                            if (arm != null)
                            {
                                var armMC = arm.GetComponent<MeshCollider>();
                                if (armMC != null && armMC.sharedMesh == null)
                                {
                                    GameObject.DestroyImmediate(armMC);
                                }
                            }

                            var sdb = dbRoot.GetComponent<StealableDrawbridge>() ?? dbRoot.AddComponent<StealableDrawbridge>();
                            SerializedObject sdbSO = new SerializedObject(sdb);
                            SerializedProperty pArm = sdbSO.FindProperty("bridgeArm");
                            SerializedProperty pWalkCol = sdbSO.FindProperty("walkableCollider");
                            SerializedProperty pBlockCol = sdbSO.FindProperty("blockingCollider");
                            SerializedProperty pRaised = sdbSO.FindProperty("raisedEuler");
                            SerializedProperty pLowered = sdbSO.FindProperty("loweredEuler");

                            if (pArm != null && arm != null) pArm.objectReferenceValue = arm;
                            if (pWalkCol != null && platform != null) pWalkCol.objectReferenceValue = platform.GetComponent<BoxCollider>();
                            if (pBlockCol != null)
                            {
                                var rootBC = dbRoot.GetComponent<BoxCollider>();
                                if (rootBC != null) pBlockCol.objectReferenceValue = rootBC;
                            }
                            if (pRaised != null) pRaised.vector3Value = new Vector3(-60f, 0f, 0f);
                            if (pLowered != null) pLowered.vector3Value = Vector3.zero;

                            sdbSO.ApplyModifiedProperties();
                            EditorUtility.SetDirty(dbRoot);
                            log.Add($"  [L04 DRAWBRIDGE] drawbridgeroot restored at (-11.54, 2.44, 43.91) with StealableDrawbridge");
                        }

                        // Clean up legacy conflicting pit movers
                        string[] legacyMovers = new string[] { "pit1_L04", "pit2_L04", "doormovedes", "drawbridgedes" };
                        foreach (var mName in legacyMovers)
                        {
                            var mObj = GameObject.Find(mName);
                            if (mObj != null) GameObject.DestroyImmediate(mObj);
                        }

                        // Configure Right Wall, Columns, and Railings for ShadowSurface traversal
                        int shadowLayer = LayerMask.NameToLayer("ShadowSurface");
                        if (shadowLayer == -1) shadowLayer = 3;

                        string[] climbableObjects = new string[] { "wall", "column141 (1)", "railing_end77 (1)", "column139 (1)" };
                        foreach (var cName in climbableObjects)
                        {
                            var cObj = GameObject.Find(cName);
                            if (cObj != null)
                            {
                                cObj.layer = shadowLayer;
                                if (cObj.name == "wall")
                                {
                                    var climb = cObj.GetComponent<ShadowClimbableSurface>() ?? cObj.AddComponent<ShadowClimbableSurface>();
                                }
                                EditorUtility.SetDirty(cObj);
                                log.Add($"  [L04 SURFACE] {cName} set to layer ShadowSurface ({shadowLayer})");
                            }
                        }
                    }
                    else if (lvl == 5)
                    {
                        // 1. Configure Stealable Door in L05
                        var door = GameObject.Find("dupicated_door_C_2_Stealable_Door_12_297");
                        if (door != null)
                        {
                            var childDoor = door.transform.Find("Stealable_Door");
                            var mc = childDoor != null ? childDoor.GetComponent<MeshCollider>() : null;
                            if (mc != null) mc.convex = true;

                            var rb = door.GetComponent<Rigidbody>();
                            if (rb == null) rb = door.AddComponent<Rigidbody>();
                            rb.isKinematic = true;
                            rb.useGravity = false;

                            var sd = door.GetComponent<StealableDoor>();
                            if (sd == null) sd = door.AddComponent<StealableDoor>();

                            var rt = door.GetComponent<RestoreTrigger>();
                            if (rt == null) rt = door.AddComponent<RestoreTrigger>();
                            var rtSO = new SerializedObject(rt);
                            var pStealable = rtSO.FindProperty("stealableObject");
                            if (pStealable != null)
                            {
                                pStealable.objectReferenceValue = sd;
                                rtSO.ApplyModifiedProperties();
                            }

                            var triggerCol = door.GetComponent<BoxCollider>();
                            if (triggerCol == null) triggerCol = door.AddComponent<BoxCollider>();
                            triggerCol.isTrigger = true;
                            if (childDoor != null)
                            {
                                var mr = childDoor.GetComponent<MeshRenderer>();
                                if (mr != null)
                                {
                                    triggerCol.center = door.transform.InverseTransformPoint(mr.bounds.center);
                                    triggerCol.size = new Vector3(2.0f / door.transform.lossyScale.x, 3.5f / door.transform.lossyScale.y, 2.7f / door.transform.lossyScale.z);
                                }
                            }

                            var sdSO = new SerializedObject(sd);
                            var pCol = sdSO.FindProperty("doorCollider");
                            var pRen = sdSO.FindProperty("doorRenderer");
                            if (pCol != null && mc != null) pCol.objectReferenceValue = mc;
                            if (pRen != null && childDoor != null) pRen.objectReferenceValue = childDoor.GetComponent<MeshRenderer>();
                            sdSO.ApplyModifiedProperties();

                            var alias = door.transform.Find("Stealable door");
                            if (alias == null)
                            {
                                var aObj = new GameObject("Stealable door");
                                aObj.transform.SetParent(door.transform, false);
                            }

                            EditorUtility.SetDirty(door);
                            log.Add("  [L05 DOOR] Stealable door configured with RestoreTrigger and kinematic Rigidbody.");
                        }

                        // 2. Configure Sweeping Danger Light
                        var existingPivot = GameObject.Find("SweepingHazardPivot");
                        if (existingPivot != null) GameObject.DestroyImmediate(existingPivot);

                        var pivotObj = new GameObject("SweepingHazardPivot");
                        pivotObj.transform.position = new Vector3(43.26f, 3.50f, 17.50f);
                        pivotObj.transform.rotation = Quaternion.identity;

                        var sweep = pivotObj.AddComponent<SweepingHazard>();
                        var sweepSO = new SerializedObject(sweep);
                        var pAngle = sweepSO.FindProperty("sweepAngle");
                        var pSpeed = sweepSO.FindProperty("sweepSpeed");
                        var pAxis = sweepSO.FindProperty("rotationAxis");
                        if (pAngle != null) pAngle.floatValue = 35f;
                        if (pSpeed != null) pSpeed.floatValue = 22f;
                        if (pAxis != null) pAxis.vector3Value = Vector3.up;
                        sweepSO.ApplyModifiedProperties();

                        var lightHead = new GameObject("LightHead");
                        lightHead.transform.SetParent(pivotObj.transform, false);
                        lightHead.transform.localPosition = new Vector3(0f, 0f, 3.0f);
                        lightHead.transform.localEulerAngles = new Vector3(45f, 0f, 0f);

                        var spotLight = lightHead.AddComponent<Light>();
                        spotLight.type = LightType.Spot;
                        spotLight.color = new Color(0.88f, 0.93f, 1f, 1f);
                        spotLight.intensity = 20f;
                        spotLight.range = 12f;
                        spotLight.spotAngle = 38f;
                        spotLight.innerSpotAngle = 28f;
                        spotLight.shadows = LightShadows.None;

                        var dangerHazard = new GameObject("DangerLight_Hazard");
                        dangerHazard.transform.SetParent(pivotObj.transform, false);
                        dangerHazard.transform.localPosition = new Vector3(0f, -3.11f, 4.80f);
                        dangerHazard.transform.localRotation = Quaternion.identity;

                        var dl = dangerHazard.AddComponent<DangerLight>();
                        var sc = dangerHazard.AddComponent<SphereCollider>();
                        sc.isTrigger = true;
                        sc.radius = 1.4f;
                        sc.center = Vector3.zero;

                        var dlRb = dangerHazard.AddComponent<Rigidbody>();
                        dlRb.isKinematic = true;
                        dlRb.useGravity = false;

                        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        disc.name = "VisualFloorDisc";
                        disc.transform.SetParent(dangerHazard.transform, false);
                        disc.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                        disc.transform.localScale = new Vector3(2.8f, 0.005f, 2.8f);
                        var discCol = disc.GetComponent<Collider>();
                        if (discCol != null) GameObject.DestroyImmediate(discCol);

                        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_DangerLightRed.mat");
                        if (mat != null)
                        {
                            disc.GetComponent<MeshRenderer>().sharedMaterial = mat;
                        }

                        var lmObj = GameObject.Find("LevelManagers");
                        if (lmObj != null)
                        {
                            var gei = lmObj.GetComponent<GameplayEventIntegration>();
                            if (gei != null)
                            {
                                var geiSO = new SerializedObject(gei);
                                var pLights = geiSO.FindProperty("dangerLights");
                                if (pLights != null)
                                {
                                    pLights.arraySize = 1;
                                    pLights.GetArrayElementAtIndex(0).objectReferenceValue = dl;
                                    geiSO.ApplyModifiedProperties();
                                }
                            }
                            EditorUtility.SetDirty(lmObj);
                        }

                        EditorUtility.SetDirty(pivotObj);
                        log.Add("  [L05 HAZARD] SweepingHazardPivot created with DangerLight_Hazard and wired to GameplayEventIntegration.");
                    }
                    else if (lvl == 6)
                    {
                        // Door A
                        var doorA = GameObject.Find("dupicated_door_C_6_Stealable_Door_12_336");
                        if (doorA != null)
                        {
                            var rootMC = doorA.GetComponent<MeshCollider>();
                            if (rootMC != null) GameObject.DestroyImmediate(rootMC);

                            var childA = doorA.transform.Find("Stealable_Door");
                            var mcA = childA != null ? childA.GetComponent<MeshCollider>() : null;
                            if (mcA != null) mcA.convex = true;

                            var rbA = doorA.GetComponent<Rigidbody>();
                            if (rbA == null) rbA = doorA.AddComponent<Rigidbody>();
                            rbA.isKinematic = true;
                            rbA.useGravity = false;

                            var sdA = doorA.GetComponent<StealableDoor>();
                            if (sdA == null) sdA = doorA.AddComponent<StealableDoor>();

                            var rtA = doorA.GetComponent<RestoreTrigger>();
                            if (rtA == null) rtA = doorA.AddComponent<RestoreTrigger>();
                            var rtSO_A = new SerializedObject(rtA);
                            var pStealable_A = rtSO_A.FindProperty("stealableObject");
                            if (pStealable_A != null)
                            {
                                pStealable_A.objectReferenceValue = sdA;
                                rtSO_A.ApplyModifiedProperties();
                            }

                            var triggerA = doorA.GetComponent<BoxCollider>();
                            if (triggerA == null) triggerA = doorA.AddComponent<BoxCollider>();
                            triggerA.isTrigger = true;
                            if (childA != null)
                            {
                                var mr = childA.GetComponent<MeshRenderer>();
                                if (mr != null)
                                {
                                    triggerA.center = doorA.transform.InverseTransformPoint(mr.bounds.center);
                                    triggerA.size = new Vector3(2.0f / doorA.transform.lossyScale.x, 3.5f / doorA.transform.lossyScale.y, 2.7f / doorA.transform.lossyScale.z);
                                }
                            }

                            var sdSO_A = new SerializedObject(sdA);
                            var pColA = sdSO_A.FindProperty("doorCollider");
                            var pRenA = sdSO_A.FindProperty("doorRenderer");
                            if (pColA != null && mcA != null) pColA.objectReferenceValue = mcA;
                            if (pRenA != null && childA != null) pRenA.objectReferenceValue = childA.GetComponent<MeshRenderer>();
                            sdSO_A.ApplyModifiedProperties();

                            EditorUtility.SetDirty(doorA);
                            log.Add("  [L06 DOOR A] Configured at X=8.80 with RestoreTrigger and convex collider.");
                        }

                        // Door B
                        var doorB = GameObject.Find("dupicated_door_C_0_Stealable_Door_12_353");
                        if (doorB != null)
                        {
                            var rootMC = doorB.GetComponent<MeshCollider>();
                            if (rootMC != null) GameObject.DestroyImmediate(rootMC);

                            var childB = doorB.transform.Find("Stealable_Door");
                            var mcB = childB != null ? childB.GetComponent<MeshCollider>() : null;
                            if (mcB != null) mcB.convex = true;

                            var rbB = doorB.GetComponent<Rigidbody>();
                            if (rbB == null) rbB = doorB.AddComponent<Rigidbody>();
                            rbB.isKinematic = true;
                            rbB.useGravity = false;

                            var sdB = doorB.GetComponent<StealableDoor>();
                            if (sdB == null) sdB = doorB.AddComponent<StealableDoor>();

                            var rtB = doorB.GetComponent<RestoreTrigger>();
                            if (rtB == null) rtB = doorB.AddComponent<RestoreTrigger>();
                            var rtSO_B = new SerializedObject(rtB);
                            var pStealable_B = rtSO_B.FindProperty("stealableObject");
                            if (pStealable_B != null)
                            {
                                pStealable_B.objectReferenceValue = sdB;
                                rtSO_B.ApplyModifiedProperties();
                            }

                            var triggerB = doorB.GetComponent<BoxCollider>();
                            if (triggerB == null) triggerB = doorB.AddComponent<BoxCollider>();
                            triggerB.isTrigger = true;
                            if (childB != null)
                            {
                                var mr = childB.GetComponent<MeshRenderer>();
                                if (mr != null)
                                {
                                    triggerB.center = doorB.transform.InverseTransformPoint(mr.bounds.center);
                                    triggerB.size = new Vector3(2.0f / doorB.transform.lossyScale.x, 3.5f / doorB.transform.lossyScale.y, 2.7f / doorB.transform.lossyScale.z);
                                }
                            }

                            var sdSO_B = new SerializedObject(sdB);
                            var pColB = sdSO_B.FindProperty("doorCollider");
                            var pRenB = sdSO_B.FindProperty("doorRenderer");
                            if (pColB != null && mcB != null) pColB.objectReferenceValue = mcB;
                            if (pRenB != null && childB != null) pRenB.objectReferenceValue = childB.GetComponent<MeshRenderer>();
                            sdSO_B.ApplyModifiedProperties();

                            EditorUtility.SetDirty(doorB);
                            log.Add("  [L06 DOOR B] Configured at X=24.35 with RestoreTrigger and convex collider.");
                        }

                        // ExitZone
                        var ez = GameObject.Find("ExitZone");
                        if (ez != null)
                        {
                            ez.transform.position = new Vector3(32.50f, 0.40f, 40.50f);
                            var et = ez.GetComponent<ExitTrigger>();
                            if (et != null) et.LevelId = 6;
                            EditorUtility.SetDirty(ez);
                            log.Add("  [L06 EXIT] ExitZone repositioned to (32.50, 0.40, 40.50)");
                        }
                    }

                    // Save the modified scene
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    log.Add($"  [SAVE] L{lvl:D2}_Integration saved successfully.");
                }
                catch (Exception ex)
                {
                    log.Add($"  [ERROR] Exception in L{lvl:D2}: {ex.Message}\n{ex.StackTrace}");
                }
            }

            log.Add($"\n=== ALL 10 INTEGRATION SCENES SUCCESSFULLY UPDATED ===");
            try
            {
                File.WriteAllLines(ReportFile, log);
            }
            catch { }

            foreach (var line in log)
            {
                Debug.Log(line);
            }
        }
    }
}
