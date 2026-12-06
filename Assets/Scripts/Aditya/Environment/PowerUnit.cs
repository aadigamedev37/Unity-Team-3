using System;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Environment
{
    /// <summary>
    /// Shootable electrical power unit. Taking damage disables linked security lights or hazards.
    /// Fully restorable on level restart.
    /// </summary>
    public class PowerUnit : MonoBehaviour, IDamageable
    {
        [Header("Power Unit Stats")]
        [SerializeField] private float maxHealth = 25f;
        [SerializeField] private float currentHealth = 25f;

        [Header("Linked Devices & Hazards")]
        [SerializeField] private GameObject[] linkedObjects;
        [SerializeField] private Behaviour[] linkedComponents;

        [Header("Visual & Feedback")]
        [SerializeField] private Light statusLight;
        [SerializeField] private Renderer statusRenderer;
        [SerializeField] private ParticleSystem disableParticles;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hitAudioClip;
        [SerializeField] private AudioClip disableAudioClip;

        private bool isDead = false;
        private Collider unitCollider;

        public CombatTeam Team => CombatTeam.Neutral;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;

        public event Action OnPowerUnitDisabled;

        private void Awake()
        {
            unitCollider = GetComponent<Collider>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            ResetUnit();
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (isDead) return;

            currentHealth = Mathf.Max(0f, currentHealth - damageInfo.Amount);

            if (audioSource != null && hitAudioClip != null)
            {
                audioSource.PlayOneShot(hitAudioClip);
            }

            if (currentHealth <= 0f)
            {
                DisableUnit();
            }
        }

        private void DisableUnit()
        {
            if (isDead) return;
            isDead = true;

            Debug.Log($"[PowerUnit] {gameObject.name} disabled! Shutting down {linkedObjects?.Length ?? 0} linked devices.");

            if (linkedObjects != null)
            {
                foreach (var obj in linkedObjects)
                {
                    if (obj != null) obj.SetActive(false);
                }
            }

            if (linkedComponents != null)
            {
                foreach (var comp in linkedComponents)
                {
                    if (comp != null) comp.enabled = false;
                }
            }

            if (statusLight != null)
            {
                statusLight.color = Color.black;
                statusLight.intensity = 0f;
            }

            if (statusRenderer != null)
            {
                statusRenderer.material.color = Color.gray;
            }

            if (disableParticles != null)
            {
                disableParticles.Play();
            }

            if (audioSource != null && disableAudioClip != null)
            {
                audioSource.PlayOneShot(disableAudioClip);
            }

            OnPowerUnitDisabled?.Invoke();
        }

        public void ResetUnit()
        {
            isDead = false;
            currentHealth = maxHealth;

            if (linkedObjects != null)
            {
                foreach (var obj in linkedObjects)
                {
                    if (obj != null) obj.SetActive(true);
                }
            }

            if (linkedComponents != null)
            {
                foreach (var comp in linkedComponents)
                {
                    if (comp != null) comp.enabled = true;
                }
            }

            if (statusLight != null)
            {
                statusLight.color = Color.green;
                statusLight.intensity = 2f;
            }

            if (statusRenderer != null)
            {
                statusRenderer.material.color = Color.green;
            }

            if (unitCollider != null)
            {
                unitCollider.enabled = true;
            }
        }
    }
}
