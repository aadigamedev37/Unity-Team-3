using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Enemies;

namespace StealMan.Environment
{
    /// <summary>
    /// Security alarm with telegraphed countdown, shootable/interactive disable mechanism,
    /// and a single bounded reinforcement spawn event upon timeout.
    /// Never spawns infinite waves. Fully restorable on level restart.
    /// </summary>
    public class SecurityAlarm : MonoBehaviour, IDamageable
    {
        [Header("Alarm Settings")]
        [SerializeField] private float countdownDuration = 5.0f;
        [SerializeField] private bool autoTriggerOnProximity = false;
        [SerializeField] private float proximityRadius = 5.0f;

        [Header("Reinforcement Target")]
        [SerializeField] private SecurityGuard reinforcementGuard;
        [SerializeField] private Transform reinforcementSpawnPoint;

        [Header("Feedback")]
        [SerializeField] private Light alarmLight;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip sirenClip;
        [SerializeField] private AudioClip disabledClip;

        private float currentCountdown = 0f;
        private bool isTriggered = false;
        private bool isAlarmActive = false;
        private bool isAlarmDisabled = false;
        private bool hasSpawnedReinforcement = false;

        public CombatTeam Team => CombatTeam.Neutral;
        public bool IsDead => isAlarmDisabled;
        public float CountdownRemaining => Mathf.Max(0f, currentCountdown);
        public bool IsAlarmActive => isAlarmActive;

        public event Action OnAlarmTriggered;
        public event Action OnAlarmDisabled;
        public event Action OnReinforcementDispatched;

        private void Awake()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            ResetAlarm();
        }

        private void Update()
        {
            if (isAlarmDisabled || hasSpawnedReinforcement) return;

            // Proximity check if configured
            if (autoTriggerOnProximity && !isTriggered)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null && Vector3.Distance(transform.position, player.transform.position) <= proximityRadius)
                {
                    TriggerAlarm();
                }
            }

            if (isAlarmActive)
            {
                currentCountdown -= Time.deltaTime;

                // Blinking red light
                if (alarmLight != null)
                {
                    alarmLight.intensity = Mathf.PingPong(Time.time * 6f, 3f);
                }

                if (currentCountdown <= 0f)
                {
                    DispatchReinforcement();
                }
            }
        }

        public void TriggerAlarm()
        {
            if (isTriggered || isAlarmDisabled) return;

            isTriggered = true;
            isAlarmActive = true;
            currentCountdown = countdownDuration;

            if (alarmLight != null)
            {
                alarmLight.enabled = true;
                alarmLight.color = Color.red;
            }

            if (audioSource != null && sirenClip != null)
            {
                audioSource.clip = sirenClip;
                audioSource.loop = true;
                audioSource.Play();
            }

            Debug.LogWarning($"[SecurityAlarm] {gameObject.name} TRIGGERED! {countdownDuration:F1}s until reinforcement arrives.");
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("L06"))
            {
                StealMan.UI.EspionageHandlerHUD.TriggerVoiceComms(
                    "BLACK-SITE PA // DIRECTOR VANCE",
                    "Security alarm tripped in Sector 06. Tactical response dispatched—seal the corridor!",
                    null,
                    3.0f);
            }
            OnAlarmTriggered?.Invoke();
        }

        public void DisableAlarm()
        {
            if (isAlarmDisabled) return;

            isAlarmDisabled = true;
            isAlarmActive = false;

            if (alarmLight != null)
            {
                alarmLight.color = Color.blue;
                alarmLight.intensity = 1.0f;
            }

            if (audioSource != null)
            {
                audioSource.Stop();
                if (disabledClip != null) audioSource.PlayOneShot(disabledClip);
            }

            Debug.Log($"[SecurityAlarm] {gameObject.name} successfully DISABLED by player!");
            OnAlarmDisabled?.Invoke();
        }

        private void DispatchReinforcement()
        {
            if (hasSpawnedReinforcement) return;
            hasSpawnedReinforcement = true;
            isAlarmActive = false;

            if (alarmLight != null)
            {
                alarmLight.intensity = 1.0f;
            }

            if (audioSource != null)
            {
                audioSource.Stop();
            }

            if (reinforcementGuard != null)
            {
                if (reinforcementSpawnPoint != null)
                {
                    reinforcementGuard.transform.position = reinforcementSpawnPoint.position;
                    reinforcementGuard.transform.rotation = reinforcementSpawnPoint.rotation;
                }
                reinforcementGuard.ActivateGuard();
                Debug.LogWarning($"[SecurityAlarm] Reinforcement guard {reinforcementGuard.name} dispatched to encounter!");
            }

            OnReinforcementDispatched?.Invoke();
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            // Shooting the alarm box disables it!
            if (!isAlarmDisabled)
            {
                DisableAlarm();
            }
        }

        public void ResetAlarm()
        {
            isTriggered = false;
            isAlarmActive = false;
            isAlarmDisabled = false;
            hasSpawnedReinforcement = false;
            currentCountdown = countdownDuration;

            if (alarmLight != null)
            {
                alarmLight.enabled = false;
                alarmLight.color = Color.red;
            }

            if (audioSource != null)
            {
                audioSource.Stop();
            }

            if (reinforcementGuard != null)
            {
                reinforcementGuard.DeactivateGuard();
                reinforcementGuard.ResetGuard();
            }
        }
    }
}
