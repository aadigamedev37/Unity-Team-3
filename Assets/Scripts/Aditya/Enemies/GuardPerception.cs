using System;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Enemies
{
    /// <summary>
    /// Handles guard sightlines (focal + peripheral vision cone), physical player body detection,
    /// footstep & gunshot hearing, downed/disarmed ally sighting, stolen object awareness,
    /// and 1.2s radio call-in sequences. Zero GC allocations in update loops.
    /// </summary>
    public class GuardPerception : MonoBehaviour
    {
        [SerializeField] private Transform eyeTransform;
        [SerializeField] private float eyeHeight = 1.6f;

        [Header("Perception Cones")]
        [SerializeField] private float focalHalfAngle = 35f;       // 70 deg focal FOV
        [SerializeField] private float peripheralHalfAngle = 55f;  // 110 deg peripheral FOV
        [SerializeField] private float peripheralRangeFactor = 0.5f;

        [Header("Hearing & Radio")]
        [SerializeField] private float baseFootstepRadius = 5.0f;
        [SerializeField] private float radioCallDuration = 1.2f;

        private EncounterConfig config;
        private Transform playerTransform;
        private CharacterController playerController;
        private PlayerController playerMovementController;
        private PlayerHealth playerHealth;

        private float suspicionTimer = 0f;
        private float lostTimer = 0f;
        private float allyScanTimer = 0f;
        private float radioCallTimer = 0f;
        private bool isRadioCalling = false;
        private Vector3 lastKnownPosition;

        public GuardState CurrentState { get; private set; } = GuardState.Patrol;
        public float SuspicionNormalized => config != null && config.DetectionDwell > 0f 
            ? Mathf.Clamp01(suspicionTimer / config.DetectionDwell) 
            : 0f;

        public bool HasLineOfSight { get; private set; } = false;
        public bool IsInFocalCone { get; private set; } = false;
        public bool IsInPeripheralCone { get; private set; } = false;
        public bool IsRadioCalling => isRadioCalling;
        public float RadioCallProgress => isRadioCalling ? Mathf.Clamp01(1f - (radioCallTimer / radioCallDuration)) : 0f;

        public Vector3 TargetBodyCenter => playerController != null ? playerController.bounds.center : (playerTransform != null ? playerTransform.position + Vector3.up * 0.9f : Vector3.zero);
        public Vector3 LastKnownPosition => lastKnownPosition;

        public event Action<GuardState> OnStateChanged;
        public static event Action<GuardPerception> OnRadioCallIntercepted;

        private bool alertedOnCurrentEncounter = false;

        private void OnEnable()
        {
            StealableBase.OnAnyObjectStolen += HandleObjectStolen;
        }

        private void OnDisable()
        {
            StealableBase.OnAnyObjectStolen -= HandleObjectStolen;
        }

        public void Initialize(EncounterConfig encounterConfig, Transform authoritativePlayer)
        {
            config = encounterConfig;
            SetPlayer(authoritativePlayer);
        }

        public void SetPlayer(Transform player)
        {
            playerTransform = player;
            if (playerTransform != null)
            {
                playerController = playerTransform.GetComponent<CharacterController>() ?? playerTransform.GetComponentInChildren<CharacterController>();
                playerMovementController = playerTransform.GetComponent<PlayerController>() ?? playerTransform.GetComponentInChildren<PlayerController>();
                playerHealth = playerTransform.GetComponent<PlayerHealth>() ?? playerTransform.GetComponentInChildren<PlayerHealth>();
            }
        }

        private Vector3 GetEyePosition()
        {
            if (eyeTransform != null) return eyeTransform.position;
            return transform.position + Vector3.up * eyeHeight;
        }

        public bool CheckLineOfSight(out bool inFocal, out bool inPeripheral)
        {
            inFocal = false;
            inPeripheral = false;

            if (config == null || config.Mode == GuardMode.Spectator || playerTransform == null)
            {
                return false;
            }

            if (playerHealth != null && playerHealth.IsDead)
            {
                return false;
            }

            Vector3 eye = GetEyePosition();
            Vector3 target = TargetBodyCenter;
            Vector3 delta = target - eye;
            float distance = delta.magnitude;

            // Apply player crouch stealth visibility multiplier & blackout darkness scaling to effective sight range
            float effectiveSightRange = config.SightRange;
            if (playerMovementController != null)
            {
                effectiveSightRange *= playerMovementController.CrouchVisibilityMultiplier;
            }
            bool darkOrBlackout = StealMan.Environment.VisibilityProfile.IsDarkEnvironmentActive ||
                                  StealMan.Environment.SectorPowerSwitch.IsSectorBlackoutActive;
            if (darkOrBlackout)
            {
                var fl = StealMan.Lighting.PlayerFlashlight.Instance;
                bool flashlightOn = fl != null && fl.IsFlashlightActive;
                if (!flashlightOn)
                {
                    effectiveSightRange *= 0.65f;
                }
            }

            if (distance > effectiveSightRange)
            {
                return false;
            }

            // Check horizontal angle
            Vector3 forward = transform.forward;
            Vector3 horizontalDelta = delta;
            horizontalDelta.y = 0f;
            forward.y = 0f;

            float horizontalAngle = Vector3.Angle(forward, horizontalDelta);

            if (horizontalAngle <= focalHalfAngle)
            {
                inFocal = true;
            }
            else if (horizontalAngle <= peripheralHalfAngle && distance <= effectiveSightRange * peripheralRangeFactor)
            {
                inPeripheral = true;
            }
            else
            {
                return false;
            }

            // Raycast check: Must not hit walls or obstacles between eye and body
            if (CombatPhysics.Raycast(eye, delta.normalized, distance + 0.1f, transform, out RaycastHit hit))
            {
                if (hit.transform == playerTransform || hit.transform.IsChildOf(playerTransform))
                {
                    lastKnownPosition = target;
                    return true;
                }
            }

            return false;
        }

        public void UpdatePerception(float deltaTime)
        {
            if (CurrentState == GuardState.Dead)
                return;

            if (config == null || config.Mode == GuardMode.Spectator)
            {
                SetState(GuardState.Patrol);
                return;
            }

            if (CurrentState == GuardState.Disarmed)
                return; // Guard is disarmed, handled by Weapon / Brain

            // 1. Radio Call-in Countdown in Alert State
            if (CurrentState == GuardState.Alert && isRadioCalling)
            {
                radioCallTimer -= deltaTime;
                if (radioCallTimer <= 0f)
                {
                    isRadioCalling = false;
                    if (!alertedOnCurrentEncounter)
                    {
                        alertedOnCurrentEncounter = true;
                        SecurityGuard.RaiseAnyGuardAlerted();
                    }
                    Debug.Log($"[GuardPerception] {gameObject.name} radio call COMPLETE! Calling all guards within 15m.");
                    SecurityGuard.BroadcastRadioAlert(lastKnownPosition, 15f);
                    SetState(GuardState.Engaged);
                }
            }

            // 2. Line of Sight Evaluation (Focal vs Peripheral)
            bool seeTarget = CheckLineOfSight(out bool inFocal, out bool inPeripheral);
            HasLineOfSight = seeTarget;
            IsInFocalCone = inFocal;
            IsInPeripheralCone = inPeripheral;

            if (HasLineOfSight)
            {
                lostTimer = 0f;
                float fillRate = inFocal ? 1.0f : 0.5f;
                suspicionTimer += deltaTime * fillRate;

                if (suspicionTimer >= config.DetectionDwell)
                {
                    // Full detection triggers 1.2s radio call-in or immediate engagement
                    if (CurrentState != GuardState.Engaged && CurrentState != GuardState.Alert)
                    {
                        SetState(GuardState.Alert);
                    }
                }
                else
                {
                    if (CurrentState != GuardState.Alert && CurrentState != GuardState.Engaged)
                    {
                        SetState(GuardState.Suspicious);
                    }
                }
            }
            else
            {
                lostTimer += deltaTime;
                suspicionTimer = Mathf.Max(0f, suspicionTimer - deltaTime * 0.45f);

                // Check footsteps if player is moving nearby
                CheckFootsteps();

                if (CurrentState == GuardState.Engaged)
                {
                    if (lostTimer > 3.0f)
                    {
                        SetState(GuardState.Searching);
                    }
                }
                else if (CurrentState == GuardState.Alert && !isRadioCalling)
                {
                    if (lostTimer > 2.0f)
                    {
                        SetState(GuardState.Investigating);
                    }
                }
                else if (CurrentState == GuardState.Searching)
                {
                    if (lostTimer > 4.5f)
                    {
                        SetState(GuardState.Returning);
                    }
                }
                else if (CurrentState == GuardState.Suspicious)
                {
                    // If player broke line of sight while guard was suspicious, investigate stimulus
                    if (lostTimer > 0.8f && suspicionTimer > 0.15f)
                    {
                        SetState(GuardState.Investigating);
                    }
                    else if (suspicionTimer <= 0.05f)
                    {
                        SetState(GuardState.Patrol);
                    }
                }
                else if (CurrentState == GuardState.Investigating)
                {
                    if (lostTimer > 5.5f)
                    {
                        SetState(GuardState.Returning);
                    }
                }
            }

            // 3. Periodic Downed/Disarmed Ally Sightline Check (every 0.4s)
            allyScanTimer += deltaTime;
            if (allyScanTimer >= 0.4f)
            {
                allyScanTimer = 0f;
                CheckDownedOrDisarmedAllies();
            }
        }

        private void CheckFootsteps()
        {
            if (playerTransform == null || playerMovementController == null) return;
            if (CurrentState == GuardState.Alert || CurrentState == GuardState.Engaged) return;

            if (playerMovementController.CurrentSpeed > 1.2f)
            {
                float hearingDist = baseFootstepRadius * playerMovementController.CrouchFootstepRadiusMultiplier;
                float d = Vector3.Distance(transform.position, playerTransform.position);
                if (d <= hearingDist)
                {
                    lastKnownPosition = playerTransform.position;
                    lostTimer = 0f;
                    suspicionTimer = Mathf.Max(suspicionTimer, config != null ? config.DetectionDwell * 0.4f : 0.8f);
                    if (CurrentState == GuardState.Patrol)
                    {
                        Debug.Log($"[GuardPerception] {gameObject.name} heard footsteps at {d:F1}m! Turning suspicious.");
                        SetState(GuardState.Suspicious);
                    }
                }
            }
        }

        private void CheckDownedOrDisarmedAllies()
        {
            if (CurrentState == GuardState.Alert || CurrentState == GuardState.Engaged || CurrentState == GuardState.Dead)
                return;

            var guards = SecurityGuard.ActiveGuards;
            Vector3 eye = GetEyePosition();
            float sightDist = config != null ? config.SightRange : 8.0f;

            for (int i = 0; i < guards.Count; i++)
            {
                var ally = guards[i];
                if (ally == null || ally.gameObject == gameObject) continue;

                bool isAllyDowned = ally.Health != null && ally.Health.IsDead && !ally.IsBodyVeiled;
                bool isAllyDisarmed = ally.Perception != null && ally.Perception.CurrentState == GuardState.Disarmed;

                if (isAllyDowned || isAllyDisarmed)
                {
                    Vector3 delta = ally.transform.position - eye;
                    if (delta.sqrMagnitude <= sightDist * sightDist)
                    {
                        Vector3 forward = transform.forward;
                        Vector3 horizDelta = delta;
                        horizDelta.y = 0f;
                        forward.y = 0f;

                        if (Vector3.Angle(forward, horizDelta) <= peripheralHalfAngle)
                        {
                            if (CombatPhysics.Raycast(eye, delta.normalized, delta.magnitude, transform, out RaycastHit hit))
                            {
                                if (hit.transform == ally.transform || hit.transform.IsChildOf(ally.transform))
                                {
                                    Debug.LogWarning($"[GuardPerception] {gameObject.name} spotted downed/disarmed ally {ally.gameObject.name}! Triggering Radio Alert.");
                                    lastKnownPosition = ally.transform.position;
                                    SetState(GuardState.Alert);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        private void HandleObjectStolen(StealableBase stolen)
        {
            if (stolen == null || CurrentState == GuardState.Dead || CurrentState == GuardState.Disarmed || CurrentState == GuardState.Engaged)
                return;

            float dist = Vector3.Distance(transform.position, stolen.transform.position);
            if (dist <= 8.5f)
            {
                lastKnownPosition = stolen.transform.position;
                lostTimer = 0f;
                if (CurrentState == GuardState.Patrol || CurrentState == GuardState.Suspicious)
                {
                    Debug.Log($"[GuardPerception] {gameObject.name} noticed stolen object ({stolen.gameObject.name}) at {dist:F1}m! Investigating.");
                    SetState(GuardState.Investigating);
                }
            }
        }

        public void HearGunshot(Vector3 soundOrigin)
        {
            if (GetComponent<SecurityGuard>() == null || !GetComponent<SecurityGuard>().IsActive || CurrentState == GuardState.Dead || CurrentState == GuardState.Disarmed || config == null || config.Mode == GuardMode.Spectator)
                return;

            float dist = Vector3.Distance(transform.position, soundOrigin);
            if (dist <= config.HearingRadius)
            {
                lastKnownPosition = soundOrigin;
                lostTimer = 0f;
                if (CurrentState == GuardState.Patrol || CurrentState == GuardState.Returning)
                {
                    suspicionTimer = Mathf.Max(suspicionTimer, config.DetectionDwell * 0.45f);
                    Debug.Log($"[GuardPerception] {gameObject.name} heard gunshot at {dist:F1}m. Turning suspicious.");
                    SetState(GuardState.Suspicious);
                }
                else if (CurrentState == GuardState.Suspicious)
                {
                    SetState(GuardState.Investigating);
                }
            }
        }

        /// <summary>
        /// Draws an unaware or suspicious guard to investigate a Shadow Decoy Ping without triggering an Alert.
        /// </summary>
        public void HearDistractionPing(Vector3 pingOrigin)
        {
            var sg = GetComponent<SecurityGuard>();
            if (sg == null || !sg.IsActive || CurrentState == GuardState.Dead || CurrentState == GuardState.Disarmed || CurrentState == GuardState.Engaged || CurrentState == GuardState.Alert)
                return;

            lastKnownPosition = pingOrigin;
            lostTimer = 0f;
            suspicionTimer = Mathf.Max(suspicionTimer, config != null ? config.DetectionDwell * 0.25f : 0.4f);
            SetState(GuardState.Investigating);
        }

        public void ReceiveRadioAlert(Vector3 alertPosition)
        {
            if (CurrentState == GuardState.Dead || CurrentState == GuardState.Disarmed) return;

            lastKnownPosition = alertPosition;
            lostTimer = 0f;
            isRadioCalling = false; // already called by peer
            Debug.Log($"[GuardPerception] {gameObject.name} received radio call from squad! Engaging target at {alertPosition}.");
            SetState(GuardState.Engaged);
        }

        public void InterruptRadioCall(Vector3 hitPoint)
        {
            bool interruptedActiveCall = isRadioCalling;
            if (isRadioCalling)
            {
                isRadioCalling = false;
                radioCallTimer = 0f;
                Debug.LogWarning($"[GuardPerception] {gameObject.name} radio call-in INTERRUPTED by combat hit!");
                OnRadioCallIntercepted?.Invoke(this);
            }

            lastKnownPosition = hitPoint;
            lostTimer = 0f;
            if (CurrentState != GuardState.Dead && CurrentState != GuardState.Disarmed)
            {
                if (!interruptedActiveCall && !alertedOnCurrentEncounter)
                {
                    alertedOnCurrentEncounter = true;
                    SecurityGuard.RaiseAnyGuardAlerted();
                }
                SetState(GuardState.Engaged);
            }
        }

        public void SetDisarmed(bool disarmed)
        {
            if (CurrentState == GuardState.Dead) return;
            if (disarmed)
            {
                bool wasCalling = isRadioCalling;
                isRadioCalling = false;
                if (wasCalling)
                {
                    OnRadioCallIntercepted?.Invoke(this);
                }
                SetState(GuardState.Disarmed);
            }
            else
            {
                SetState(GuardState.Searching);
            }
        }

        public void SetDead()
        {
            bool wasCalling = isRadioCalling;
            isRadioCalling = false;
            if (wasCalling)
            {
                OnRadioCallIntercepted?.Invoke(this);
            }
            SetState(GuardState.Dead);
        }

        public void ResetPerception()
        {
            suspicionTimer = 0f;
            lostTimer = 0f;
            isRadioCalling = false;
            radioCallTimer = 0f;
            alertedOnCurrentEncounter = false;
            HasLineOfSight = false;
            IsInFocalCone = false;
            IsInPeripheralCone = false;
            SetState(GuardState.Patrol);
        }

        public void SetState(GuardState newState)
        {
            if (CurrentState == newState) return;
            var oldState = CurrentState;
            CurrentState = newState;

            // Tactical Espionage Audio Cues
            if (newState == GuardState.Patrol)
            {
                alertedOnCurrentEncounter = false;
            }
            else if (newState == GuardState.Suspicious && oldState == GuardState.Patrol)
            {
                StealMan.Audio.EspionageAudio.PlaySuspicionBlip();
            }
            else if (newState == GuardState.Alert)
            {
                // Start 1.2s radio call-in window (alert count only increments if call completes uninterrupted!)
                isRadioCalling = true;
                radioCallTimer = radioCallDuration;
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                Debug.Log($"[GuardPerception] {gameObject.name} started 1.2s Radio Call-In sequence.");
            }
            else if (newState == GuardState.Engaged && oldState != GuardState.Engaged)
            {
                StealMan.Audio.EspionageAudio.PlayAlertStinger();
            }

            OnStateChanged?.Invoke(newState);
        }
    }
}
