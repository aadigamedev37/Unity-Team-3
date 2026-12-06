using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Core;

namespace StealMan.Combat
{
    /// <summary>
    /// Authoritative Player health system. All enemy weapons, environmental hazards,
    /// and damage sources damage this single component.
    /// Provides damage immunity frames, damage direction event, and centralized death/retry flow.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;
        [SerializeField] private float damageImmunityDuration = 0.4f;

        private float immunityTimer = 0f;
        private bool isDead = false;
        private bool lowHealthCommsFired = false;

        public CombatTeam Team => CombatTeam.Player;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float HealthNormalized => Mathf.Clamp01(currentHealth / maxHealth);

        public static event Action<float, float> OnPlayerHealthChanged;
        public static event Action<DamageInfo> OnPlayerDamaged;
        public static event Action OnPlayerDeath;

        private void Awake()
        {
            ResetHealth();
        }

        private void OnEnable()
        {
            ResetHealth();
        }

        private void Update()
        {
            if (immunityTimer > 0f)
            {
                immunityTimer -= Time.deltaTime;
            }
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (isDead || !CombatPhysics.CanAct() || damageInfo.Amount <= 0f || float.IsNaN(damageInfo.Amount) || float.IsInfinity(damageInfo.Amount)) return;
            if (damageInfo.AttackerTeam == CombatTeam.Player) return; // Friendly fire protection
            if (immunityTimer > 0f) return;

            immunityTimer = damageImmunityDuration;
            currentHealth = Mathf.Max(0f, currentHealth - damageInfo.Amount);
            Debug.Log($"[PlayerHealth] Took {damageInfo.Amount} damage from {(damageInfo.Instigator != null ? damageInfo.Instigator.name : "Hazard/Enemy")}. Health: {currentHealth}/{maxHealth}");

            OnPlayerHealthChanged?.Invoke(currentHealth, maxHealth);
            OnPlayerDamaged?.Invoke(damageInfo);

            // Tactile camera jerk impulse on taking damage
            if (ActiveEntityCameraFocus.Instance != null && Camera.main != null)
            {
                Vector3 kickDir = -Camera.main.transform.forward * 0.16f + UnityEngine.Random.insideUnitSphere * 0.08f;
                ActiveEntityCameraFocus.Instance.AddCameraImpulse(kickDir);
            }

            // Consciousness safety net: If physical body takes damage while detached, snap consciousness back immediately!
            var sm = FindAnyObjectByType<PlayerShadowStateMachine>();
            if (sm != null && (sm.CurrentState == PlayerShadowState.Detached || sm.CurrentState == PlayerShadowState.Trapped))
            {
                Debug.LogWarning("[PlayerHealth] Physical body under attack while detached! Snapping consciousness back to human body.");
                sm.ResetToAttached();
            }

            if (currentHealth <= 0f)
            {
                Die(damageInfo);
            }
            else if (currentHealth <= 30f && !lowHealthCommsFired)
            {
                lowHealthCommsFired = true;
                var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
                if (comms != null) comms.PlayEventComms("event_low_health");
            }
        }

        private void Die(DamageInfo killerInfo)
        {
            if (isDead) return;
            isDead = true;
            CombatPhysics.TerminalState = true;
            Debug.LogWarning("[PlayerHealth] Player killed in combat! Dispatching failure.");

            OnPlayerDeath?.Invoke();

            var pc = GetComponent<PlayerController>() ?? GetComponentInParent<PlayerController>();
            if (pc != null) pc.Freeze();

            var restart = FindAnyObjectByType<RestartSystem>();
            if (restart != null)
            {
                restart.RestartCurrentLevel();
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.FailLevel("Player eliminated in combat");
            }
        }

        public void Heal(float amount)
        {
            if (isDead) return;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnPlayerHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;
            isDead = false;
            lowHealthCommsFired = false;
            immunityTimer = 0f;
            OnPlayerHealthChanged?.Invoke(currentHealth, maxHealth);
        }
    }
}
