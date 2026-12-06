using System.Collections;
using UnityEngine;
using StealMan.Core;
using StealMan.Encounters;
using StealMan.Enemies;
using StealMan.Environment;
using StealMan.Audio;
using StealMan.UI;

namespace StealMan.Levels
{
    /// <summary>
    /// Coordinates the climactic breakout sequence of Level 10:
    /// Stage 0/1: Player fights or slips through Courtyard & Bridge into Inner Corridor.
    /// Lockdown Trigger: Breaching the inner bulkhead door (dupicated_door_C_8) or advancing past Z <= 19
    /// into the East extraction wing triggers full facility lockdown strobes, activates final
    /// defenders, lights a vertical Extraction Beacon over the portal, and unlocks extraction.
    /// </summary>
    public class L10_BreakoutDirector : MonoBehaviour
    {
        [Header("Extraction & Thresholds")]
        [SerializeField] private ExitTrigger finalExit;
        [SerializeField] private RestoreTrigger innerBulkheadPassage;
        [SerializeField] private StealableDoor innerBulkheadDoor;

        [Header("Lockdown Feedback")]
        [SerializeField] private SecurityAlarm securityAlarm;
        [SerializeField] private Light[] facilityLights;
        [SerializeField] private Color emergencyRed = new Color(1f, 0.12f, 0.12f, 1f);

        private bool lockdownTriggered = false;
        private Coroutine strobeRoutine;
        private Transform playerTransform;
        private GameObject beaconPillar;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            SetupStages();
        }

        private void ResolveReferences()
        {
            if (finalExit == null)
            {
                finalExit = FindAnyObjectByType<ExitTrigger>(FindObjectsInactive.Include);
            }

            if (innerBulkheadDoor == null)
            {
                var d = GameObject.Find("dupicated_door_C_8_Stealable_Door_12_693");
                if (d != null) innerBulkheadDoor = d.GetComponent<StealableDoor>();
            }
            if (innerBulkheadPassage == null && innerBulkheadDoor != null)
            {
                innerBulkheadPassage = innerBulkheadDoor.GetComponent<RestoreTrigger>();
            }

            if (securityAlarm == null)
            {
                securityAlarm = FindAnyObjectByType<SecurityAlarm>(FindObjectsInactive.Include);
            }

            if (facilityLights == null || facilityLights.Length == 0)
            {
                facilityLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }

            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null) playerTransform = p.transform;
        }

        private void SetupStages()
        {
            // Lock final extraction until inner bulkhead breach / corridor advance triggers Lockdown
            if (finalExit != null)
            {
                finalExit.IsLocked = true;
            }
        }

        private void Update()
        {
            if (lockdownTriggered) return;

            if (playerTransform == null)
            {
                var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
            }

            bool doorBreached = (innerBulkheadPassage != null && innerBulkheadPassage.HasBeenPassed)
                             || (innerBulkheadDoor != null && innerBulkheadDoor.HasBeenStolen);

            bool enteredFinalCorridor = playerTransform != null && (
                (playerTransform.position.z <= 19.0f && playerTransform.position.x >= 163.5f) ||
                (finalExit != null && Vector3.Distance(playerTransform.position, finalExit.transform.position) <= 13.5f)
            );

            if (doorBreached || enteredFinalCorridor)
            {
                TriggerStage1Clear();
            }
        }

        public void TriggerStage1Clear()
        {
            if (lockdownTriggered) return;
            lockdownTriggered = true;

            Debug.Log("[L10_BreakoutDirector] INNER BULKHEAD BREACHED! Initiating Facility Lockdown & Final Extraction Climax.");

            // 1. Alert audio + Handler urgency call + persistent pill update
            EspionageAudio.PlayAlertStinger();
            CampaignObjectiveTracker.Instance?.NotifyLockdownTriggered();

            if (StealMan.Audio.CommsVoiceDatabase.Instance != null)
            {
                StealMan.Audio.CommsVoiceDatabase.Instance.PlayEventComms("lockdown_alert");
            }
            else
            {
                EspionageHandlerHUD.PostUpdate("CRITICAL ALERT // FACILITY LOCKDOWN // PUSH TO THE EXTRACTION PORTAL!");
            }

            // 2. Trigger facility alarm & emergency crimson strobes
            if (securityAlarm != null)
            {
                securityAlarm.TriggerAlarm();
            }

            // Ensure ExitDefender and AlarmReinforcement actively converge/defend exit
            var enc = FindAnyObjectByType<EncounterController>(FindObjectsInactive.Include);
            if (enc != null)
            {
                for (int s = 0; s < 3; s++) enc.ActivateStage(s);
            }
            var guards = FindObjectsByType<SecurityGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var g in guards)
            {
                if (g != null && (g.name.Contains("ExitDefender") || g.name.Contains("AlarmReinforcement")))
                {
                    g.ActivateGuard();
                    if (g.Health != null && !g.Health.IsDead && playerTransform != null)
                    {
                        g.ReceiveRadioAlert(playerTransform.position);
                    }
                }
            }

            if (strobeRoutine != null) StopCoroutine(strobeRoutine);
            strobeRoutine = StartCoroutine(LockdownStrobeSequence());
            StartCoroutine(DelayedDirectorLockdownPA());

            // 3. Unlock & illuminate Final Extraction Pad with dramatic vertical beacon (once inner wing lockdown starts, any breach route extracts cleanly)
            if (finalExit != null)
            {
                finalExit.SetRequiredObjectives(null, null, null);
                finalExit.IsLocked = false;
                finalExit.gameObject.SetActive(true);
                SpawnExtractionBeacon(finalExit.transform.position);
            }
        }

        private void SpawnExtractionBeacon(Vector3 exitPos)
        {
            if (beaconPillar != null) return;
            beaconPillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beaconPillar.name = "FinalExtractionBeacon";
            beaconPillar.transform.position = exitPos + Vector3.up * 2.5f;
            beaconPillar.transform.localScale = new Vector3(1.15f, 3.0f, 1.15f);
            var col = beaconPillar.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mr = beaconPillar.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                var mat = new Material(shader);
                mat.color = new Color(0.0f, 1.0f, 0.65f, 0.22f);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private IEnumerator LockdownStrobeSequence()
        {
            while (true)
            {
                float pulse = 0.8f + (Mathf.PingPong(Time.time * 3.5f, 1f) * 2.2f);
                if (facilityLights != null)
                {
                    for (int i = 0; i < facilityLights.Length; i++)
                    {
                        var l = facilityLights[i];
                        if (l != null && l.type == LightType.Point && !l.transform.IsChildOf(finalExit != null ? finalExit.transform : transform))
                        {
                            l.color = emergencyRed;
                            l.intensity = pulse;
                        }
                    }
                }
                if (beaconPillar != null)
                {
                    float s = 1.0f + Mathf.Sin(Time.time * 5f) * 0.12f;
                    beaconPillar.transform.localScale = new Vector3(1.15f * s, 3.0f, 1.15f * s);
                }
                yield return null;
            }
        }

        private IEnumerator DelayedDirectorLockdownPA()
        {
            yield return new WaitForSecondsRealtime(4.8f);
            EspionageHandlerHUD.TriggerVoiceComms(
                "BLACK-SITE PA // DIRECTOR VANCE",
                "Code Red in Central Vault! Seal every blast door and neutralize Subject Zero on sight!",
                null,
                3.0f);
        }
    }
}
