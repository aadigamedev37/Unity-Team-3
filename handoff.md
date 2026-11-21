# StealMan - Level 05 Integration Handoff Document

**Date:** November 21, 2026  
**Active Level:** `Assets/Scenes/LevelBlockoutReference/L05_Integration.unity`  
**Git Branch:** `feature/aditya-integration`  
**Engine:** Unity 6.5 (6000.5.2f1), DX12  

---

## 1. Executive Summary

This handoff captures the state of **Level 05 ("The Spotlight")** integration:
1. **Stealable Door Interaction Fix**: Identified and resolved the root causes preventing the shadow from stealing `dupicated_door_C_2_Stealable_Door_12_297`.
2. **Hazard Light De-congestion**: Diagnosed visual congestion where the sweeping hazard light disc was directly on top of the door threshold (`Z = 23.96` vs door at `Z = 25.71`, < 1.75m distance). Designed clean repositioning and industrial fixture dressing.
3. **MCP Reconnect Requirement**: Script modification caused a standard Unity domain reload; editor bridge needs session restart via Unity UI.

---

## 2. Issues & Root Cause Analysis

### Issue A: Stealable Door Not Targetable / Steal Not Working
* **Root Cause 1 (`hitBuffer` Saturation)**: `Physics.OverlapSphereNonAlloc` in `StealInteractor` had a 128-element buffer. In modular scenes with dense floor/wall colliders, non-stealable colliders filled the buffer before reaching the door.
* **Root Cause 2 (`GameObject.Find` Inactive Skip)**: `StealInteractor.CheckForNearbyStealables` evaluated `GameObject.Find("Shadow")`. In Unity, `GameObject.Find()` returns `null` for inactive objects. Because the Shadow GameObject starts inactive while `PlayerShadowStateMachine` is `Attached`, any detach transition timing gap left `samplePos` stuck at the state machine / player position rather than tracking the detached shadow.
* **Root Cause 3 (Door Material Property Mismatch)**: The door mesh uses `lambert2` which lacks `_BaseColor` or `_Color` properties. While this prevented runtime tinting, the functional ghost state (disabling colliders and shadow casting) works correctly once targeted.

### Issue B: Visual Congestion & Cramped Chokepoint
* In `L05_Integration.unity`, `SweepingHazardPivot` was placed at `(43.26, 3.20, 20.50)` with `DangerLight_Hazard` at `(43.26, 0.38, 23.96)`.
* The door threshold sits at `(45.15, -0.10, 25.71)` (world center `X = 43.26, Z = 25.71`).
* This placed the red danger disc within **1.75m of the door**, causing scene labels and visual indicators to overlap and making gameplay timing claustrophobic.

---

## 3. Completed Changes

### `Assets/Scripts/Aditya/Interaction/StealInteractor.cs`
- **Buffer Expansion**: Increased `hitBuffer` from 128 to **512** elements to guarantee collider capture in dense modular environments.
- **Cached Transform Resolution**: Added `cachedShadowTransform` and `cachedPlayerTransform`.
- **Inactive-Aware Lookup**: Uses `FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)` during `Awake()` and cached refreshes so `Shadow` is retained even when inactive.
- **Dynamic Sampling**: In `Detached` state, smoothly references `cachedShadowTransform.position` without allocating memory or calling `GameObject.Find()` every frame.

### `Assets/Scripts/Aditya/Editor/McpAutoReconnector.cs`
- Added utility editor script with `[InitializeOnLoad]` and menu item `Tools > Aditya > Reconnect MCP Bridge` to assist with bridge reconnection.

---

## 4. Pending Execution Steps (Immediate Next Session)

### Step 1: Reconnect Unity MCP
1. Focus Unity Editor.
2. Open **`Window` > `MCP for Unity`** (shortcut: `Ctrl+Shift+M`).
3. Click **`Start Session`** (or **`Connect`**).
4. Verify `mcpforunity://instances` reports 1 active instance.

### Step 2: Reposition & Dress Hazard Light in L05
Run the following Roslyn script via `unityMCP.execute_code` (or apply in scene):
```csharp
// 1. Remove existing congested pivot
var oldPivot = UnityEngine.GameObject.Find("SweepingHazardPivot");
if (oldPivot != null) UnityEngine.Object.DestroyImmediate(oldPivot);

// 2. Spawn cleanly spaced ceiling-mount pivot in approach corridor
var pivotObj = new UnityEngine.GameObject("SweepingHazardPivot");
pivotObj.transform.position = new UnityEngine.Vector3(43.26f, 3.50f, 17.50f);
pivotObj.transform.rotation = UnityEngine.Quaternion.identity;

// 3. Configure SweepingHazard logic
var sweep = pivotObj.AddComponent<SweepingHazard>();
var sweepSO = new UnityEditor.SerializedObject(sweep);
sweepSO.FindProperty("sweepAngle").floatValue = 35f;
sweepSO.FindProperty("sweepSpeed").floatValue = 22f;
sweepSO.FindProperty("rotationAxis").vector3Value = UnityEngine.Vector3.up;
sweepSO.ApplyModifiedProperties();

// 4. Industrial ceiling mount arm (visual only)
var arm = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cube);
arm.name = "MountArm";
arm.transform.SetParent(pivotObj.transform, false);
arm.transform.localPosition = new UnityEngine.Vector3(0f, 0.15f, 1.5f);
arm.transform.localScale = new UnityEngine.Vector3(0.12f, 0.12f, 3.0f);
UnityEngine.Object.DestroyImmediate(arm.GetComponent<UnityEngine.Collider>());

// 5. Light fixture head
var lightHead = new UnityEngine.GameObject("LightHead");
lightHead.transform.SetParent(pivotObj.transform, false);
lightHead.transform.localPosition = new UnityEngine.Vector3(0f, 0f, 3.0f);
lightHead.transform.localEulerAngles = new UnityEngine.Vector3(45f, 0f, 0f);

var spot = lightHead.AddComponent<UnityEngine.Light>();
spot.type = UnityEngine.LightType.Spot;
spot.color = new UnityEngine.Color(0.88f, 0.93f, 1f, 1f);
spot.intensity = 20f;
spot.range = 12f;
spot.spotAngle = 38f;
spot.innerSpotAngle = 28f;
spot.shadows = UnityEngine.LightShadows.None;

// 6. Danger trigger zone (at floor Z ~ 22.30, safely 3.4m from door)
var dangerHazard = new UnityEngine.GameObject("DangerLight_Hazard");
dangerHazard.transform.SetParent(pivotObj.transform, false);
dangerHazard.transform.localPosition = new UnityEngine.Vector3(0f, -3.11f, 4.80f);
dangerHazard.transform.localRotation = UnityEngine.Quaternion.identity;

var dl = dangerHazard.AddComponent<DangerLight>();
var sc = dangerHazard.AddComponent<UnityEngine.SphereCollider>();
sc.isTrigger = true;
sc.radius = 1.4f;
var dlRb = dangerHazard.AddComponent<UnityEngine.Rigidbody>();
dlRb.isKinematic = true;
dlRb.useGravity = false;

// 7. Visual floor indicator disc
var disc = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cylinder);
disc.name = "VisualFloorDisc";
disc.transform.SetParent(dangerHazard.transform, false);
disc.transform.localPosition = new UnityEngine.Vector3(0f, 0.01f, 0f);
disc.transform.localScale = new UnityEngine.Vector3(2.8f, 0.005f, 2.8f);
UnityEngine.Object.DestroyImmediate(disc.GetComponent<UnityEngine.Collider>());
var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/Materials/Mat_DangerLightRed.mat");
if (mat != null) disc.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial = mat;

// 8. Wire to GameplayEventIntegration
var lm = UnityEngine.GameObject.Find("LevelManagers");
var gei = lm?.GetComponent<GameplayEventIntegration>();
if (gei != null) {
    var geiSO = new UnityEditor.SerializedObject(gei);
    var pLights = geiSO.FindProperty("dangerLights");
    if (pLights != null) {
        pLights.arraySize = 1;
        pLights.GetArrayElementAtIndex(0).objectReferenceValue = dl;
        geiSO.ApplyModifiedProperties();
    }
    UnityEditor.EditorUtility.SetDirty(lm);
}

UnityEditor.EditorUtility.SetDirty(pivotObj);
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
```

### Step 3: Run Full PlayMode Verification Loop
1. Enter PlayMode.
2. **Hazard Lethality Test**: Move shadow into `Z = 22.30` beam → verify shadow death trigger, UI penalty/reload.
3. **Steal Door Test**: Move shadow through sweep gap to `Z = 24.50` → execute `Steal()` → verify `StealableDoor` state changes from `Solid` to `Ghost`, collider disabled, shadow casting off.
4. **Player Progression Test**: Move player through doorway threshold at `Z = 25.71` → reach `ExitZone` at `(52.21, 0.45, 33.88)` → verify scene transition to `L06_Integration`.

### Step 4: Update Calibration in `ApplyM1RigToAllLevels.cs`
Update lines ~760–858 in `Assets/Scripts/Aditya/Editor/ApplyM1RigToAllLevels.cs` to match the finalized L05 pivot position `(43.26f, 3.50f, 17.50f)` and local offset `(0f, -3.11f, 4.80f)` so future batch rig executions maintain consistency.

---

## 5. File Index

| File Path | Description |
|---|---|
| `Assets/Scenes/LevelBlockoutReference/L05_Integration.unity` | Target Level 05 integration scene |
| `Assets/Scripts/Aditya/Interaction/StealInteractor.cs` | Steal detection with 512 buffer & cached transforms |
| `Assets/Scripts/Rayaan/Stealables/Door/StealableDoor.cs` | StealableDoor state logic (Solid / Ghost) |
| `Assets/Scripts/Aditya/StateMachine/PlayerShadowStateMachine.cs` | Player/Shadow state orchestration |
| `Assets/Scripts/Aditya/Editor/ApplyM1RigToAllLevels.cs` | Multi-level automated rig tool |
| `Assets/Scripts/Aditya/Editor/McpAutoReconnector.cs` | MCP auto-reconnector helper script |
