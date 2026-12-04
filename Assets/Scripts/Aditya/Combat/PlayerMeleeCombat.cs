using System;
using UnityEngine;
using StealMan.Audio;
using StealMan.Core;
using StealMan.Enemies;
using StealMan.UI;

namespace StealMan.Combat
{
    public enum CqcMoveType
    {
        Combo1Jab,
        Combo2Cross,
        Combo3Finisher,
        StealthSubdue,
        CoverAmbush,
        CounterParry
    }

    /// <summary>
    /// Hitman: Absolution 4-move Close-Quarters Combat (CQC) & Animation System:
    /// 1) Stealth Rear Subdue (sleeper chokehold drop, 0 noise)
    /// 2) Cover Corner Ambush (pull & drop behind low cover)
    /// 3) 3-Hit Absolution Combo (Left Jab -> Cross Hook -> Rising Knee/Kick Finisher)
    /// 4) Counter Parry (deflect & crush an adjacent guard's telegraphed rifle bash)
    /// Plays real Humanoid Animator CQC states when compiled into the character AnimatorController,
    /// with coordinated full-body procedural fallback when Animator CQC layers are absent.
    /// </summary>
    public class PlayerMeleeCombat : MonoBehaviour
    {
        [Header("CQC Tuning")]
        [SerializeField] private float meleeRange = 2.55f;
        [SerializeField] private float promptRange = 2.80f;
        [SerializeField] private float comboBufferWindow = 0.62f;
        [SerializeField] private float meleeCooldownAfterFinisher = 0.42f;
        [SerializeField] private float lungeDistance = 0.36f;

        private CharacterController characterController;
        private PlayerController playerController;
        private PlayerHealth playerHealth;
        private PlayerWeapon playerWeapon;
        private InputSystem inputSystem;
        private Animator animator;
        private int cqcLayerIndex = -1;

        // Cached humanoid bones for fallback solver
        private Transform hips;
        private Transform spine;
        private Transform upperChest;
        private Transform rightUpperArm;
        private Transform rightLowerArm;
        private Transform leftUpperArm;
        private Transform leftLowerArm;
        private Transform rightUpperLeg;
        private Transform rightLowerLeg;
        private bool bonesResolved = false;

        private float nextStrikeTime = 0f;
        private float strikeElapsed = -1f;
        private float activeStrikeDuration = 0.34f;
        private float activeImpactTime = 0.11f;
        private bool impactEvaluated = false;
        private bool activeUsingAnimatorClip = false;

        private CqcMoveType activeMove = CqcMoveType.Combo1Jab;
        private int comboStep = 0;
        private float comboResetDeadline = -1f;
        private float bonusStealthFocus = 0f;

        private Vector3 strikeLungeDir;
        private float lungeApplied;
        private SecurityGuard queuedVictim;

        private bool coverOverrideActive = false;
        private SecurityGuard coverAmbushCandidate;

        public bool IsExecutingStrike => strikeElapsed >= 0f && strikeElapsed < activeStrikeDuration;
        public CqcMoveType ActiveMove => activeMove;
        public int ComboStep => comboStep;

        public static event Action<bool> OnMeleeStrikeExecuted; // true if stealth takedown / ambush
        public static event Action<CqcMoveType, SecurityGuard, bool> OnCqcMoveCompleted; // move, victim, fatal

        public void SetBonusStealthFocus(float bonus) => bonusStealthFocus = Mathf.Max(0f, bonus);

        public void SetInCoverOverride(bool inCover, SecurityGuard ambushTarget)
        {
            coverOverrideActive = inCover;
            coverAmbushCandidate = ambushTarget;
        }

        private void Awake() => ResolveDependencies();
        private void Start() => ResolveDependencies();

        private void ResolveDependencies()
        {
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (playerWeapon == null) playerWeapon = GetComponent<PlayerWeapon>();
            if (inputSystem == null) inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
            if (animator == null) animator = GetComponentInChildren<Animator>(true);

            if (animator != null)
            {
                cqcLayerIndex = -1;
                for (int i = 0; i < animator.layerCount; i++)
                {
                    if (animator.GetLayerName(i) == "CQC")
                    {
                        cqcLayerIndex = i;
                        break;
                    }
                }
            }

            if (!bonesResolved && animator != null && animator.isHuman)
            {
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                bonesResolved = spine != null && rightUpperArm != null;
            }
        }

        private void Update()
        {
            if (!CanAttemptStrike())
            {
                BlendCqcLayerWeight(0f, Time.unscaledDeltaTime * 12f);
                return;
            }

            if (Input.GetKeyDown(KeyCode.V))
            {
                TryExecuteStrike();
            }

            if (Time.time > comboResetDeadline && !IsExecutingStrike)
            {
                comboStep = 0;
            }

            if (strikeElapsed >= 0f)
            {
                strikeElapsed += Time.deltaTime;

                // Crisp forward lunge during opening 40% of move
                if (characterController != null && characterController.enabled && strikeElapsed < activeStrikeDuration * 0.40f)
                {
                    float moveLen = (activeMove == CqcMoveType.StealthSubdue || activeMove == CqcMoveType.CoverAmbush) ? lungeDistance * 1.15f : lungeDistance;
                    float targetLunge = moveLen * Mathf.Clamp01(strikeElapsed / (activeStrikeDuration * 0.40f));
                    float step = targetLunge - lungeApplied;
                    if (step > 0.001f)
                    {
                        characterController.Move(strikeLungeDir * step);
                        lungeApplied = targetLunge;
                    }
                }

                if (!impactEvaluated && strikeElapsed >= activeImpactTime)
                {
                    impactEvaluated = true;
                    EvaluateStrikeHit();
                }

                if (strikeElapsed >= activeStrikeDuration)
                {
                    strikeElapsed = -1f;
                    activeUsingAnimatorClip = false;
                }
            }

            float desiredWeight = (IsExecutingStrike && activeUsingAnimatorClip) ? 1.0f : 0.0f;
            BlendCqcLayerWeight(desiredWeight, Time.deltaTime * (desiredWeight > 0.5f ? 22f : 12f));
        }

        private void BlendCqcLayerWeight(float target, float step)
        {
            if (animator != null && cqcLayerIndex >= 0 && cqcLayerIndex < animator.layerCount)
            {
                animator.SetLayerWeight(cqcLayerIndex, Mathf.MoveTowards(animator.GetLayerWeight(cqcLayerIndex), target, step));
            }
        }

        private void LateUpdate()
        {
            if (!IsExecutingStrike || activeUsingAnimatorClip) return;
            if (!bonesResolved) ResolveDependencies();
            if (!bonesResolved) return;

            float t = Mathf.Clamp01(strikeElapsed / Mathf.Max(0.05f, activeStrikeDuration));
            float windup = t < 0.25f ? Mathf.Sin((t / 0.25f) * Mathf.PI) : 0f;
            float snap = t < 0.20f ? 0f : (t < 0.52f ? Mathf.SmoothStep(0f, 1f, (t - 0.20f) / 0.32f) : Mathf.SmoothStep(1f, 0f, (t - 0.52f) / 0.48f));

            switch (activeMove)
            {
                case CqcMoveType.StealthSubdue:
                case CqcMoveType.CoverAmbush:
                    // Forward sleeper wrap -> pull back & lock
                    float hold = Mathf.Sin(Mathf.Clamp01(t * 1.1f) * Mathf.PI);
                    if (spine != null) spine.localRotation *= Quaternion.Euler(14f * hold, -14f * hold, 0f);
                    if (upperChest != null) upperChest.localRotation *= Quaternion.Euler(10f * hold, 18f * hold, 0f);
                    if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-52f * hold, 38f * hold, 12f * hold);
                    if (leftLowerArm != null) leftLowerArm.localRotation *= Quaternion.Euler(0f, -75f * hold, 0f);
                    if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-48f * hold, -34f * hold, -12f * hold);
                    if (rightLowerArm != null) rightLowerArm.localRotation *= Quaternion.Euler(0f, -68f * hold, 0f);
                    break;

                case CqcMoveType.CounterParry:
                    float parry = t < 0.45f ? Mathf.Sin((t / 0.45f) * Mathf.PI) : 0f;
                    float counterPunch = t >= 0.40f ? Mathf.Sin(((t - 0.40f) / 0.60f) * Mathf.PI) : 0f;
                    if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-65f * parry, 30f * parry, 28f * parry);
                    if (leftLowerArm != null) leftLowerArm.localRotation *= Quaternion.Euler(0f, -85f * parry, 0f);
                    if (spine != null) spine.localRotation *= Quaternion.Euler(8f * counterPunch, -24f * parry + 32f * counterPunch, 0f);
                    if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-74f * counterPunch, -22f * counterPunch, 0f);
                    break;

                case CqcMoveType.Combo1Jab:
                    // Snappy Left Jab (or barrel check)
                    if (spine != null) spine.localRotation *= Quaternion.Euler(-5f * windup + 12f * snap, 18f * windup - 30f * snap, 0f);
                    if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(22f * windup - 78f * snap, -18f * windup + 14f * snap, 10f * snap);
                    if (leftLowerArm != null) leftLowerArm.localRotation *= Quaternion.Euler(0f, -72f * windup + 6f * snap, 0f);
                    if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-38f * snap, -14f * snap, 0f);
                    break;

                case CqcMoveType.Combo2Cross:
                    // Heavy Cross Hook with full chest torque
                    if (spine != null) spine.localRotation *= Quaternion.Euler(-8f * windup + 16f * snap, -22f * windup + 42f * snap, 0f);
                    if (upperChest != null) upperChest.localRotation *= Quaternion.Euler(8f * snap, 24f * snap, 0f);
                    if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(26f * windup - 70f * snap, 28f * windup - 42f * snap, -16f * snap);
                    if (rightLowerArm != null) rightLowerArm.localRotation *= Quaternion.Euler(0f, -80f * windup - 18f * snap, 0f);
                    if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-45f * snap, 22f * snap, 0f);
                    break;

                case CqcMoveType.Combo3Finisher:
                    // Absolution Rising Knee / Elbow Finisher
                    if (hips != null) hips.localRotation *= Quaternion.Euler(-8f * snap, 18f * snap, 0f);
                    if (spine != null) spine.localRotation *= Quaternion.Euler(-12f * windup + 20f * snap, 36f * snap, 0f);
                    if (rightUpperLeg != null) rightUpperLeg.localRotation *= Quaternion.Euler(-78f * snap, 0f, 8f * snap);
                    if (rightLowerLeg != null) rightLowerLeg.localRotation *= Quaternion.Euler(95f * snap, 0f, 0f);
                    if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-52f * snap, -25f * snap, -20f * snap);
                    if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-40f * snap, 32f * snap, 18f * snap);
                    break;
            }
        }

        private bool CanAttemptStrike()
        {
            if (!CombatPhysics.CanAct() || Time.timeScale <= 0f) return false;
            if (playerHealth != null && playerHealth.IsDead) return false;
            if (inputSystem == null) inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
            if (inputSystem != null && inputSystem.ActiveTarget != InputTarget.Player) return false;
            return true;
        }

        public bool HasCounterTargetInRange(out SecurityGuard counterGuard)
        {
            counterGuard = null;
            float bestDist = promptRange;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 myPos = transform.position;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.gameObject.activeInHierarchy || g.Health == null || g.Health.IsDead) continue;
                if (g.Weapon != null && g.Weapon.IsWindingUpMeleeBash)
                {
                    float d = Vector3.Distance(myPos, g.transform.position);
                    if (d <= bestDist)
                    {
                        bestDist = d;
                        counterGuard = g;
                    }
                }
            }
            return counterGuard != null;
        }

        public bool HasMeleeTargetInRange(out SecurityGuard nearest, out bool isStealthTakedown)
        {
            nearest = null;
            isStealthTakedown = false;

            if (HasCounterTargetInRange(out var counter))
            {
                nearest = counter;
                isStealthTakedown = false;
                return true;
            }

            if (coverOverrideActive && coverAmbushCandidate != null && coverAmbushCandidate.Health != null && !coverAmbushCandidate.Health.IsDead)
            {
                nearest = coverAmbushCandidate;
                isStealthTakedown = true;
                return true;
            }

            float bestDist = promptRange;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 myPos = transform.position;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.gameObject.activeInHierarchy || g.Health == null || g.Health.IsDead) continue;

                float d = Vector3.Distance(myPos, g.transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    nearest = g;
                }
            }

            if (nearest != null)
            {
                isStealthTakedown = IsStealthOpportunity(nearest);
                return true;
            }
            return false;
        }

        private bool IsStealthOpportunity(SecurityGuard guard)
        {
            if (guard == null || guard.Perception == null) return true;
            GuardState state = guard.Perception.CurrentState;
            if (state == GuardState.Patrol || state == GuardState.Suspicious || state == GuardState.Investigating ||
                state == GuardState.Returning || state == GuardState.Disarmed)
            {
                return true;
            }

            Vector3 toGuard = guard.transform.position - transform.position;
            toGuard.y = 0f;
            Vector3 guardFwd = guard.transform.forward;
            guardFwd.y = 0f;
            if (toGuard.sqrMagnitude > 0.01f && guardFwd.sqrMagnitude > 0.01f)
            {
                return Vector3.Dot(guardFwd.normalized, toGuard.normalized) > 0.25f;
            }
            return false;
        }

        public bool TryExecuteStrike()
        {
            if (!CanAttemptStrike()) return false;
            if (Time.time < nextStrikeTime || IsExecutingStrike) return false;

            ResolveDependencies();
            queuedVictim = null;

            // Select move contextually (Counter > Cover Ambush > Stealth Subdue > 3-Hit Combo)
            bool hasCounter = HasCounterTargetInRange(out var counterGuard);
            bool stealthOpp = false;
            SecurityGuard lockTarget = null;
            if (!hasCounter)
            {
                HasMeleeTargetInRange(out lockTarget, out stealthOpp);
            }
            else
            {
                lockTarget = counterGuard;
            }

            if (hasCounter)
            {
                activeMove = CqcMoveType.CounterParry;
                activeStrikeDuration = 0.40f;
                activeImpactTime = 0.11f;
                comboStep = 0;
            }
            else if (coverOverrideActive && lockTarget != null)
            {
                activeMove = CqcMoveType.CoverAmbush;
                activeStrikeDuration = 0.70f;
                activeImpactTime = 0.18f;
                comboStep = 0;
            }
            else if (stealthOpp && lockTarget != null)
            {
                activeMove = CqcMoveType.StealthSubdue;
                activeStrikeDuration = 0.72f;
                activeImpactTime = 0.18f;
                comboStep = 0;
            }
            else
            {
                if (Time.time > comboResetDeadline) comboStep = 0;
                comboStep = (comboStep % 3) + 1;
                if (comboStep == 1)
                {
                    activeMove = CqcMoveType.Combo1Jab;
                    activeStrikeDuration = 0.28f;
                    activeImpactTime = 0.09f;
                }
                else if (comboStep == 2)
                {
                    activeMove = CqcMoveType.Combo2Cross;
                    activeStrikeDuration = 0.34f;
                    activeImpactTime = 0.11f;
                }
                else
                {
                    activeMove = CqcMoveType.Combo3Finisher;
                    activeStrikeDuration = 0.44f;
                    activeImpactTime = 0.14f;
                }
            }

            queuedVictim = lockTarget;
            strikeElapsed = 0f;
            impactEvaluated = false;
            lungeApplied = 0f;

            // Cooldown scales cleanly so Beats 1->2 chain fast while Finishers recover decisively
            nextStrikeTime = Time.time + (comboStep > 0 && comboStep < 3 ? 0.24f : meleeCooldownAfterFinisher);
            comboResetDeadline = Time.time + activeStrikeDuration + comboBufferWindow;

            Vector3 faceDir = transform.forward;
            if (lockTarget != null)
            {
                Vector3 delta = lockTarget.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.04f)
                {
                    faceDir = delta.normalized;
                    transform.rotation = Quaternion.LookRotation(faceDir);
                }

                // Trigger matched defender reaction slightly before impact apex for Subdue/Counter
                if (activeMove == CqcMoveType.StealthSubdue || activeMove == CqcMoveType.CoverAmbush)
                {
                    var gAnim = lockTarget.GetComponentInChildren<GuardAnimation>(true);
                    gAnim?.TriggerSubdueDrop(activeStrikeDuration);
                    lockTarget.DeactivateGuard();
                }
            }
            strikeLungeDir = faceDir;

            PlayAnimatorCqcState(GetAnimatorStateName(activeMove));
            if (activeMove == CqcMoveType.CounterParry)
                EspionageAudio.PlayCounterParry();
            else
                EspionageAudio.PlayMeleeWhoosh();

            MobileHaptics.TriggerHaptic();
            return true;
        }

        private string GetAnimatorStateName(CqcMoveType move)
        {
            switch (move)
            {
                case CqcMoveType.StealthSubdue:
                case CqcMoveType.CoverAmbush: return "CQC_StealthSubdue";
                case CqcMoveType.CounterParry: return "CQC_CounterParry";
                case CqcMoveType.Combo2Cross: return "CQC_CrossHook";
                case CqcMoveType.Combo3Finisher: return "CQC_FinisherKneeKick";
                default: return "CQC_Jab";
            }
        }

        private void PlayAnimatorCqcState(string stateName)
        {
            activeUsingAnimatorClip = false;
            if (animator == null || cqcLayerIndex < 0) return;

            int stateHash = Animator.StringToHash(stateName);
            if (animator.HasState(cqcLayerIndex, stateHash))
            {
                animator.SetLayerWeight(cqcLayerIndex, 1.0f);
                animator.CrossFadeInFixedTime(stateHash, 0.05f, cqcLayerIndex, 0f);
                activeUsingAnimatorClip = true;
            }
        }

        private void EvaluateStrikeHit()
        {
            Vector3 myPos = transform.position;
            Vector3 myFwd = transform.forward;
            myFwd.y = 0f;
            if (myFwd.sqrMagnitude > 0.001f) myFwd.Normalize();

            SecurityGuard bestGuard = queuedVictim;
            if (bestGuard == null || bestGuard.Health == null || bestGuard.Health.IsDead || Vector3.Distance(myPos, bestGuard.transform.position) > meleeRange + 0.45f)
            {
                bestGuard = FindBestStrikeTarget(myPos, myFwd);
            }

            if (bestGuard != null)
            {
                bool stealthType = activeMove == CqcMoveType.StealthSubdue || activeMove == CqcMoveType.CoverAmbush;
                float dmg;
                if (activeMove == CqcMoveType.CounterParry)
                {
                    dmg = 65f;
                    bestGuard.Weapon?.CancelMeleeBash();
                }
                else if (stealthType)
                {
                    dmg = 95f;
                }
                else
                {
                    dmg = activeMove == CqcMoveType.Combo3Finisher ? 48f : (activeMove == CqcMoveType.Combo2Cross ? 28f : 22f);
                }

                Vector3 hitPoint = bestGuard.transform.position + Vector3.up * (stealthType ? 1.55f : 1.18f);
                Vector3 dir = (bestGuard.transform.position - myPos).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;

                if (stealthType) bestGuard.ActivateGuard(); // ensure Health death dispatch works cleanly
                DamageInfo info = new DamageInfo(dmg, CombatTeam.Player, gameObject, hitPoint, dir);
                bestGuard.Health.TakeDamage(info);

                bool fatal = bestGuard.Health.IsDead;
                CombatFeedbackJuice.SpawnImpactSpark(hitPoint, -dir, fatal || activeMove == CqcMoveType.Combo3Finisher);
                if (activeMove == CqcMoveType.CounterParry)
                    EspionageAudio.PlayCounterParry();
                else
                    EspionageAudio.PlayMeleeHit(fatal || stealthType || activeMove == CqcMoveType.Combo3Finisher);

                CombatHUD.Instance?.TriggerHitMarker(fatal);

                if (ActiveEntityCameraFocus.Instance != null)
                {
                    ActiveEntityCameraFocus.Instance.TriggerMeleeShoulderAccent(dir, fatal || stealthType || activeMove == CqcMoveType.Combo3Finisher);
                }

                if (fatal)
                {
                    FocusAbilityController.Instance?.TriggerHitStop(0.055f);
                    float focusGain = stealthType ? (20f + bonusStealthFocus) : (activeMove == CqcMoveType.CounterParry ? 20f : 12f);
                    FocusAbilityController.Instance?.AddFocus(focusGain);
                }
                else
                {
                    var warden = bestGuard.GetComponent<VaultWardenController>();
                    if (warden == null || warden.AllowsStagger(info))
                    {
                        var gAnim = bestGuard.GetComponentInChildren<GuardAnimation>(true);
                        gAnim?.TriggerHitStagger(dir, 0.55f, comboStep);
                        CombatFeedbackJuice.ApplyGuardStagger(bestGuard, dir, activeMove == CqcMoveType.Combo3Finisher ? 1.15f : 0.72f);
                    }
                    FocusAbilityController.Instance?.TriggerHitStop(activeMove == CqcMoveType.Combo3Finisher ? 0.045f : 0.025f);
                }

                MobileHaptics.TriggerHaptic();
                OnMeleeStrikeExecuted?.Invoke(stealthType);
                OnCqcMoveCompleted?.Invoke(activeMove, bestGuard, fatal);
                return;
            }

            // Also hit breakable SecurityAlarms in melee range
            var alarms = FindObjectsByType<StealMan.Environment.SecurityAlarm>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var alarm in alarms)
            {
                if (alarm != null && !alarm.IsDead && Vector3.Distance(myPos, alarm.transform.position) <= meleeRange)
                {
                    alarm.TakeDamage(new DamageInfo(50f, CombatTeam.Player, gameObject, alarm.transform.position, transform.forward));
                    CombatFeedbackJuice.SpawnImpactSpark(alarm.transform.position, -transform.forward, false);
                    EspionageAudio.PlayMeleeHit(false);
                    OnMeleeStrikeExecuted?.Invoke(false);
                    return;
                }
            }
        }

        private SecurityGuard FindBestStrikeTarget(Vector3 myPos, Vector3 myFwd)
        {
            SecurityGuard bestGuard = null;
            float bestDist = meleeRange;
            var guards = SecurityGuard.ActiveGuards;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.gameObject.activeInHierarchy || g.Health == null || g.Health.IsDead) continue;

                Vector3 delta = g.transform.position - myPos;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d > meleeRange) continue;

                float dot = d > 0.2f ? Vector3.Dot(myFwd, delta / d) : 1f;
                if (dot >= 0.3f || d <= 1.35f)
                {
                    Vector3 chestOrigin = myPos + Vector3.up * 1.1f;
                    Vector3 targetChest = g.transform.position + Vector3.up * 1.1f;
                    if (!Physics.Raycast(chestOrigin, (targetChest - chestOrigin).normalized, out RaycastHit wallHit, d, ~0, QueryTriggerInteraction.Ignore)
                        || wallHit.transform.IsChildOf(g.transform) || wallHit.transform == g.transform)
                    {
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bestGuard = g;
                        }
                    }
                }
            }
            return bestGuard;
        }
    }
}
