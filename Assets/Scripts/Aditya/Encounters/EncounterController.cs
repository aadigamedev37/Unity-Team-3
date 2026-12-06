using System;
using UnityEngine;
using StealMan.Enemies;
using StealMan.Environment;

namespace StealMan.Encounters
{
    [System.Serializable]
    public class EncounterStage
    {
        public string stageName = "Stage";
        public SecurityGuard[] guardsToActivate;
        
        [Header("Event Triggers (Any non-null trigger can advance to this stage)")]
        public StealableDrawbridge triggerBridge;
        public StealableDoor triggerDoor;
        public RestoreTrigger triggerPassage;
        public EncounterTriggerZone triggerZone;
        public SecurityAlarm triggerAlarm;

        [Header("Stage Conditions")]
        public bool requirePreviousEnemiesDefeated = false;

        [HideInInspector] public bool isActivated = false;
        [HideInInspector] public bool hadActiveCombat = false;
        [HideInInspector] public bool recoveryGranted = false;
    }

    /// <summary>
    /// Reusable scene-configured Encounter Controller.
    /// Drives level combat progression through real gameplay events (door passed, bridge lowered,
    /// area entered, alarm tripped, or previous wave defeated), and grants bounded post-encounter
    /// recovery beats once all sentries in a stage are cleared.
    /// </summary>
    public class EncounterController : MonoBehaviour
    {
        [Header("Level Encounter Stages")]
        [SerializeField] private EncounterStage[] stages;

        [Header("Post-Encounter Recovery")]
        [SerializeField] private bool grantRecoveryOnClear = true;
        [SerializeField] private float clearHealthRecovery = 30f;
        [SerializeField] private float clearFocusRecovery = 25f;
        [SerializeField] private int clearAmmoRecovery = 12;

        private int currentStageIndex = -1;

        public int ActiveStageIndex => currentStageIndex;
        public event Action<int, string> OnStageActivated;
        public event Action<int, string> OnStageCleared;

        private void Start()
        {
            InitializeEncounters();
        }

        public void InitializeEncounters()
        {
            currentStageIndex = -1;
            if (stages == null || stages.Length == 0) return;

            // Deactivate all staged guards initially unless they belong to stage 0 with no prerequisites
            for (int i = 0; i < stages.Length; i++)
            {
                stages[i].isActivated = false;
                stages[i].hadActiveCombat = false;
                stages[i].recoveryGranted = false;
                if (stages[i].guardsToActivate != null)
                {
                    foreach (var g in stages[i].guardsToActivate)
                    {
                        if (g != null)
                        {
                            g.DeactivateGuard();
                        }
                    }
                }
            }

            // Activate initial stage 0 if it has no event triggers
            if (stages.Length > 0 && HasNoTriggers(stages[0]))
            {
                ActivateStage(0);
            }
        }

        private bool HasNoTriggers(EncounterStage stage)
        {
            return stage.triggerBridge == null &&
                   stage.triggerDoor == null &&
                   stage.triggerPassage == null &&
                   stage.triggerZone == null &&
                   stage.triggerAlarm == null &&
                   !stage.requirePreviousEnemiesDefeated;
        }

        private void Update()
        {
            if (stages == null) return;

            for (int i = 0; i < stages.Length; i++)
            {
                if (!stages[i].isActivated)
                {
                    if (EvaluateStagePrerequisites(stages[i], i))
                    {
                        ActivateStage(i);
                    }
                    continue;
                }

                EvaluateStageRecovery(stages[i], i);
            }
        }

        private void EvaluateStageRecovery(EncounterStage stage, int index)
        {
            if (!grantRecoveryOnClear || stage.recoveryGranted || stage.guardsToActivate == null || stage.guardsToActivate.Length == 0)
                return;

            bool anyValidGuard = false;
            bool allDead = true;
            for (int g = 0; g < stage.guardsToActivate.Length; g++)
            {
                var guard = stage.guardsToActivate[g];
                if (guard == null) continue;
                anyValidGuard = true;
                if (guard.Health == null || !guard.Health.IsDead)
                {
                    allDead = false;
                    if (guard.Perception != null && (guard.Perception.CurrentState == GuardState.Alert || guard.Perception.CurrentState == GuardState.Engaged))
                    {
                        stage.hadActiveCombat = true;
                    }
                }
            }

            if (!anyValidGuard || !allDead) return;

            stage.recoveryGranted = true;
            OnStageCleared?.Invoke(index, stage.stageName);

            var health = FindAnyObjectByType<StealMan.Combat.PlayerHealth>();
            if (health != null && !health.IsDead)
            {
                float healAmt = health.CurrentHealth < 40f ? Mathf.Max(clearHealthRecovery, 45f) : clearHealthRecovery;
                float before = health.CurrentHealth;
                health.Heal(healAmt);
                StealMan.Combat.FocusAbilityController.Instance?.AddFocus(clearFocusRecovery);

                var weapon = FindAnyObjectByType<StealMan.Combat.PlayerWeapon>();
                if (weapon != null && weapon.enabled)
                {
                    weapon.AddReserveAmmo(clearAmmoRecovery);
                }

                StealMan.Audio.EspionageAudio.PlayRecoveryChime();
                bool hasNextStage = index < stages.Length - 1;
                if (hasNextStage || before < health.MaxHealth - 5f || stage.hadActiveCombat)
                {
                    StealMan.UI.EspionageHandlerHUD.PostUpdate("KAI // SECTOR CLEAR — Vitals stabilized (+HP, +Focus, +Ammo). Advance when ready.");
                }
            }
        }

private bool EvaluateStagePrerequisites(EncounterStage stage, int index)
{
    if (Time.timeScale <= 0f) return false;
    if (index > 0 && !stages[index - 1].isActivated) return false;
    if (stage.requirePreviousEnemiesDefeated && index > 0)
        foreach (var g in stages[index - 1].guardsToActivate ?? new SecurityGuard[0])
            if (g != null && (g.Health == null || !g.Health.IsDead)) return false;
    bool hasEvent = stage.triggerBridge != null || stage.triggerDoor != null || stage.triggerPassage != null || stage.triggerZone != null || stage.triggerAlarm != null;
    if (!hasEvent) return index == 0 || stage.requirePreviousEnemiesDefeated;
    return (stage.triggerBridge != null && stage.triggerBridge.HasBeenStolen && stage.triggerBridge.IsBridgeReady)
        || (stage.triggerDoor != null && stage.triggerDoor.HasBeenStolen)
        || (stage.triggerPassage != null && stage.triggerPassage.HasBeenPassed)
        || (stage.triggerZone != null && stage.triggerZone.HasBeenTriggered)
        || (stage.triggerAlarm != null && stage.triggerAlarm.IsAlarmActive);
}

        public void ActivateStage(int stageIndex)
        {
            if (stageIndex < 0 || stageIndex >= stages.Length) return;
            if (stages[stageIndex].isActivated) return;

            stages[stageIndex].isActivated = true;
            currentStageIndex = stageIndex;
            string name = stages[stageIndex].stageName;

            Debug.Log($"[EncounterController] Activating Encounter Stage {stageIndex}: '{name}'");

            if (stages[stageIndex].guardsToActivate != null)
            {
                foreach (var guard in stages[stageIndex].guardsToActivate)
                {
                    if (guard != null)
                    {
                        guard.ActivateGuard();
                    }
                }
            }

            OnStageActivated?.Invoke(stageIndex, name);
            if(stageIndex > 0) StealMan.UI.EspionageHandlerHUD.PostUpdate("KAI // " + name);
        }

        public void ResetEncounters()
        {
            currentStageIndex = -1;
            if (stages != null)
            {
                foreach (var stage in stages)
                {
                    stage.isActivated = false;
                    stage.hadActiveCombat = false;
                    stage.recoveryGranted = false;
                    if (stage.guardsToActivate != null)
                    {
                        foreach (var g in stage.guardsToActivate)
                        {
                            if (g != null)
                            {
                                g.ResetGuard();
                            }
                        }
                    }
                    if (stage.triggerZone != null)
                    {
                        stage.triggerZone.ResetZone();
                    }
                }
            }
            InitializeEncounters();
        }
    }
}
