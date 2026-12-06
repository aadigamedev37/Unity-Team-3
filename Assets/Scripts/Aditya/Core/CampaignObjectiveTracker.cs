using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using StealMan.Combat;
using StealMan.Encounters;
using StealMan.Enemies;
using StealMan.Environment;
using StealMan.UI;

namespace StealMan.Core
{
    /// <summary>
    /// Event-driven persistent campaign objective tracker across L01-L10.
    /// Ensures the EspionageHandlerHUD tactical pill always displays accurate,
    /// live next-step objectives that persist cleanly after radio transmissions.
    /// </summary>
    public class CampaignObjectiveTracker : MonoBehaviour
    {
        public static CampaignObjectiveTracker Instance { get; private set; }

        private int levelNumber = 1;
        private float nextScanTime = 0f;
        private string lastShortObjective = "";

        private Transform playerTransform;
        private PlayerShadowStateMachine stateMachine;
        private PlayerWeapon playerWeapon;
        private ExitTrigger exitTrigger;
        private SectorPowerSwitch sectorPowerSwitch;
        private StealablePowerJunction powerJunction;
        private SecurityAlarm securityAlarm;
        private EncounterController encounterController;
        private readonly List<StealableDoor> doors = new List<StealableDoor>();
        private readonly List<RestoreTrigger> restoreTriggers = new List<RestoreTrigger>();
        private readonly List<StealableDrawbridge> bridges = new List<StealableDrawbridge>();

        private Vector3 startPos;
        private bool l01Moved = false;
        private bool l02Detached = false;
        private bool l02Reunited = false;
        private bool l10LockdownActive = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            AttachToScene(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AttachToScene(scene);
        }

        private static void AttachToScene(Scene scene)
        {
            var match = Regex.Match(scene.name, @"^L(\d+)");
            if (!match.Success) return;

            if (Instance != null && Instance.gameObject != null)
            {
                if (Application.isPlaying) Destroy(Instance.gameObject);
                else DestroyImmediate(Instance.gameObject);
                Instance = null;
            }

            var go = new GameObject("CampaignObjectiveTracker");
            SceneManager.MoveGameObjectToScene(go, scene);
            var tracker = go.AddComponent<CampaignObjectiveTracker>();
            tracker.levelNumber = int.Parse(match.Groups[1].Value);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            CacheSceneObjects();
            EvaluateAndPushObjective(force: true);
        }

        public void NotifyLockdownTriggered()
        {
            l10LockdownActive = true;
            EvaluateAndPushObjective(force: true);
        }

        private void CacheSceneObjects()
        {
            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null)
            {
                playerTransform = p.transform;
                startPos = playerTransform.position;
                playerWeapon = p.GetComponent<PlayerWeapon>() ?? p.GetComponentInChildren<PlayerWeapon>(true);
            }

            stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
            exitTrigger = FindAnyObjectByType<ExitTrigger>(FindObjectsInactive.Include);
            sectorPowerSwitch = FindAnyObjectByType<SectorPowerSwitch>(FindObjectsInactive.Include);
            powerJunction = FindAnyObjectByType<StealablePowerJunction>(FindObjectsInactive.Include);
            securityAlarm = FindAnyObjectByType<SecurityAlarm>(FindObjectsInactive.Include);
            encounterController = FindAnyObjectByType<EncounterController>(FindObjectsInactive.Include);

            doors.Clear();
            doors.AddRange(FindObjectsByType<StealableDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            restoreTriggers.Clear();
            restoreTriggers.AddRange(FindObjectsByType<RestoreTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            bridges.Clear();
            bridges.AddRange(FindObjectsByType<StealableDrawbridge>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime) return;
            nextScanTime = Time.unscaledTime + 0.25f;

            if (playerTransform == null) CacheSceneObjects();
            EvaluateAndPushObjective(force: false);
        }

        private void EvaluateAndPushObjective(bool force)
        {
            string shortObj;
            string detailObj;
            ComputeObjective(out shortObj, out detailObj);

            if (force || shortObj != lastShortObjective)
            {
                lastShortObjective = shortObj;
                EspionageHandlerHUD.SetPersistentObjective(shortObj, detailObj, pulsePill: !force);
            }
        }

        private bool AnyDoorGhost()
        {
            for (int i = 0; i < doors.Count; i++)
                if (doors[i] != null && doors[i].IsGhost) return true;
            return false;
        }

        private bool AllRequiredDoorsPassed()
        {
            if (restoreTriggers.Count == 0) return false;
            for (int i = 0; i < restoreTriggers.Count; i++)
                if (restoreTriggers[i] != null && restoreTriggers[i].HasBeenPassed) return true;
            return false;
        }

        private int CountPassedDoors()
        {
            int count = 0;
            for (int i = 0; i < restoreTriggers.Count; i++)
                if (restoreTriggers[i] != null && restoreTriggers[i].HasBeenPassed) count++;
            return count;
        }

        private bool AnyBridgeReady()
        {
            for (int i = 0; i < bridges.Count; i++)
                if (bridges[i] != null && (bridges[i].IsBridgeReady || bridges[i].HasBeenStolen)) return true;
            return false;
        }

        private bool AreAllGuardsCleared()
        {
            var guards = SecurityGuard.ActiveGuards;
            if (guards.Count == 0) return false;
            for (int i = 0; i < guards.Count; i++)
                if (guards[i] != null && guards[i].Health != null && !guards[i].Health.IsDead) return false;
            return true;
        }

        private void ComputeObjective(out string shortObj, out string detailObj)
        {
            bool detached = stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Attached;
            bool nearExit = playerTransform != null && exitTrigger != null && Vector3.Distance(playerTransform.position, exitTrigger.transform.position) < 6f;

            switch (levelNumber)
            {
                case 1:
                    if (playerTransform != null && Vector3.Distance(playerTransform.position, startPos) > 1.2f) l01Moved = true;
                    if (nearExit) { shortObj = "Step into Extraction Portal"; detailObj = "Move onto the illuminated Extraction Pad to cycle into Sector 02."; }
                    else if (l01Moved) { shortObj = "Follow Corridor to Extraction"; detailObj = "Follow the corridor to the glowing Extraction Portal at the far end."; }
                    else { shortObj = "Move Down the Corridor"; detailObj = "Use the left thumbstick (or WASD) to move down the corridor toward the exit."; }
                    break;

                case 2:
                    if (detached) l02Detached = true;
                    if (l02Detached && !detached) l02Reunited = true;
                    if (detached) { shortObj = "Scout Grate & Tap SHADOW to Recall"; detailObj = "Slip through the security grate with your Shadow, then tap SHADOW again to return to your body."; }
                    else if (l02Reunited || nearExit) { shortObj = "Proceed to Extraction Portal"; detailObj = "Path understood. Head down the corridor into the Extraction Portal."; }
                    else { shortObj = "Tap SHADOW to Detach & Scout"; detailObj = "Tap the SHADOW button (or E) to project your Shadow independently and scout ahead."; }
                    break;

                case 3:
                    bool doorPassed3 = AllRequiredDoorsPassed();
                    bool doorGhost3 = AnyDoorGhost();
                    if (doorPassed3) { shortObj = "Reach Extraction Portal"; detailObj = "Blast door cleared! Slip past or neutralize the observation guard with CQC Strike and extract."; }
                    else if (doorGhost3) { shortObj = detached ? "Recall Shadow & Walk Through" : "Pass Through Phased Door"; detailObj = "Door shadow stolen! Recall your Shadow and walk your physical body through the translucent barrier."; }
                    else if (detached) { shortObj = "Move to Blast Door & Tap STEAL"; detailObj = "Fly your Shadow up to the solid blast door and tap STEAL to strip its shadow."; }
                    else { shortObj = "Detach Shadow at Blast Door"; detailObj = "Approach the blast door, tap SHADOW to detach, and use STEAL to phase it open."; }
                    break;

                case 4:
                    bool hasGun4 = playerWeapon != null && playerWeapon.enabled;
                    bool bridgeReady4 = AnyBridgeReady();
                    bool doorPassed4 = AllRequiredDoorsPassed();
                    bool doorGhost4 = AnyDoorGhost();
                    if (bridgeReady4) { shortObj = detached ? "Recall Shadow & Cross Bridge" : "Cross Bridge to Extraction"; detailObj = "Drawbridge lowered! Push across the gantry, engage or sneak past the patrol, and hit the Exit Portal."; }
                    else if (doorPassed4 && !hasGun4) { shortObj = "Take Rifle or Lower Drawbridge"; detailObj = "Grab the SEC-Carbine pickup, disarm the sentry with Shadow Steal, or knock him down with CQC Strike before lowering the bridge."; }
                    else if (doorPassed4) { shortObj = "Climb / Shadow-Steal Drawbridge"; detailObj = "Advance past the first sentry and use your Shadow at the chasm edge to steal the Drawbridge mechanism."; }
                    else if (doorGhost4) { shortObj = detached ? "Recall Shadow & Pass Gate" : "Enter Gantry Courtyard"; detailObj = "Gate phased — return to your body and move through."; }
                    else { shortObj = "Breach Gate with Shadow STEAL"; detailObj = "Detach your Shadow to steal the entrance blast door, then secure the carbine ahead."; }
                    break;

                case 5:
                    bool doorPassed5 = AllRequiredDoorsPassed();
                    bool juncSabotaged5 = powerJunction != null && powerJunction.HasBeenStolen;
                    if (doorPassed5) { shortObj = "Clear Sentries & Reach Extraction"; detailObj = "Corridor breached. Neutralize or sneak past remaining sentries to reach the Sector 05 Exit."; }
                    else if (juncSabotaged5) { shortObj = "Hazards Cut — Steal Exit Door"; detailObj = "Security power disrupted! Advance quickly and steal the security door."; }
                    else { shortObj = "Cut Junction or Breach Door"; detailObj = "Use your Shadow to sabotage the Power Junction and neutralize patrol hazards, then breach the blast door."; }
                    break;

                case 6:
                    int passedCount6 = CountPassedDoors();
                    bool alarmTripped6 = securityAlarm != null && securityAlarm.IsAlarmActive;
                    if (alarmTripped6) { shortObj = "Disable Alarm or Breach Gate 2"; detailObj = "Security Alarm counting down! Shoot or CQC-strike the red alarm box, or rush through Door 2 to Extraction."; }
                    else if (passedCount6 >= 2) { shortObj = "Neutralize Exit Guard & Extract"; detailObj = "Final chamber cleared — push into the Extraction Portal."; }
                    else if (passedCount6 == 1) { shortObj = "Keep in Cover & Steal Gate 2"; detailObj = "Inside the alarm hall. Stay low behind cover, bypass the patrol, and steal the second blast door."; }
                    else { shortObj = "Steal Gate 1 to Infiltrate Hall"; detailObj = "Detach Shadow to steal the outer security door and enter the alarm grid chamber."; }
                    break;

                case 7:
                    bool powered7 = sectorPowerSwitch != null && sectorPowerSwitch.IsPowered;
                    bool bridgeReady7 = AnyBridgeReady();
                    if (powered7 && bridgeReady7) { shortObj = "Cross Bridge to Unlocked Exit"; detailObj = "Power is restored and the bridge is down — clear the far guards and step onto the Extraction Portal."; }
                    else if (powered7) { shortObj = "Power ON — Lower Drawbridge"; detailObj = "Sector power restored and exit unsealed! Lower the drawbridge with your Shadow to cross."; }
                    else { shortObj = "Flip Power Breaker (Shadow STEAL)"; detailObj = "Sector 7 is in blackout. Follow the emergency glow, send your Shadow up to the breaker, and tap STEAL to restore power."; }
                    break;

                case 8:
                    bool lasersCut8 = powerJunction != null && !powerJunction.IsSolid;
                    bool doorPassed8 = AllRequiredDoorsPassed();
                    if (doorPassed8) { shortObj = "Clear Sentries & Reach Exit"; detailObj = "Laser wing cleared! Handle the guards past the doorway and enter the Sector 09 Lift."; }
                    else if (lasersCut8) { shortObj = "Lasers Down — Breach Exit Door"; detailObj = "Red laser sweep disabled temporarily! Move through the corridor and steal the security door."; }
                    else { shortObj = "Sabotage Power Junction (Shadow)"; detailObj = "Send your Shadow to steal the glowing Power Junction to shut down the sweeping red lasers."; }
                    break;

                case 9:
                    bool bridgeReady9 = AnyBridgeReady();
                    bool stage1Active9 = encounterController != null && encounterController.ActiveStageIndex >= 1;
                    if (bridgeReady9 || AreAllGuardsCleared()) { shortObj = "Breach Convergence & Extract"; detailObj = "Exit defenders exposed! Push across the convergence hall into the Sector 09 Extraction Portal."; }
                    else if (stage1Active9) { shortObj = "Clear Convergence & Lower Bridge"; detailObj = "Guards converging ahead. Use tactical cover and lower the drawbridge to reach the exit."; }
                    else { shortObj = "Pick High/Low Route & Infiltrate"; detailObj = "Four sentries guard this hall. Use waist-high cover, suppressed fire, or CQC to advance toward Convergence."; }
                    break;

                case 10:
                    bool bridgeReady10 = AnyBridgeReady();
                    if (l10LockdownActive)
                    {
                        shortObj = AreAllGuardsCleared()
                            ? "EXTRACT NOW — Step Onto Final Portal!"
                            : "LOCKDOWN ACTIVE — Push to Exit Portal!";
                        detailObj = "Facility lockdown triggered! Fight or sprint past final defenders into the illuminated Extraction Portal!";
                    }
                    else if (AllRequiredDoorsPassed())
                    {
                        shortObj = "Inner Bulkhead Cleared — Push East!";
                        detailObj = "Move down the east hall into the Extraction Wing!";
                    }
                    else if (bridgeReady10)
                    {
                        shortObj = "Cross Courtyard & Breach Bulkhead";
                        detailObj = "Cross the bridge, engage inner corridor security, and steal the bulkhead door.";
                    }
                    else
                    {
                        shortObj = "Clear Courtyard & Lower Bridge";
                        detailObj = "Take down or slip past courtyard patrols and use your Shadow to lower the drawbridge.";
                    }
                    break;

                default:
                    shortObj = "Break Out of Facility";
                    detailObj = "Eliminate threats and reach the illuminated Extraction Portal.";
                    break;
            }
        }
    }
}
