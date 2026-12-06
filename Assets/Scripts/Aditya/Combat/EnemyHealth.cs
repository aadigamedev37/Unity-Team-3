using System;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Combat
{
    /// <summary>
    /// Health component for enemy guards. Tracks hit reactions, state, and death.
    /// Resets on level restart.
    /// </summary>
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 75f;
        [SerializeField] private float currentHealth = 75f;

        private bool isDead = false;

        public CombatTeam Team => CombatTeam.Enemy;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float HealthNormalized => Mathf.Clamp01(currentHealth / maxHealth);

        public event Action<float, float> OnHealthChanged;
        public event Action<DamageInfo> OnDamaged;
        public event Action<DamageInfo> OnDeath;

        private void Awake()
        {
            ResetHealth();
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (isDead) return;
            if (damageInfo.AttackerTeam == CombatTeam.Enemy) return; // Ignore enemy friendly fire

            var warden = GetComponent<StealMan.Enemies.VaultWardenController>();
            if (warden != null)
            {
                damageInfo = warden.FilterDamage(damageInfo);
            }

            currentHealth = Mathf.Max(0f, currentHealth - damageInfo.Amount);
            Debug.Log($"[EnemyHealth] {gameObject.name} took {damageInfo.Amount} damage. Health: {currentHealth}/{maxHealth}");

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamaged?.Invoke(damageInfo);

            if (currentHealth <= 0f)
            {
                Die(damageInfo);
            }
        }

        private void Die(DamageInfo killerInfo)
        {
            if (isDead) return;
            isDead = true;
            Debug.Log($"[EnemyHealth] {gameObject.name} eliminated by {(killerInfo.Instigator != null ? killerInfo.Instigator.name : "Player")}.");

            OnDeath?.Invoke(killerInfo);
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;
            isDead = false;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void ConfigureMaxHealth(float newMax)
        {
            maxHealth = Mathf.Max(1f, newMax);
            currentHealth = maxHealth;
            isDead = false;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }
    }
}
