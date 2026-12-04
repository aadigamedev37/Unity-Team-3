using System.Collections.Generic;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Environment
{
    public enum TimedHazardState
    {
        Safe,
        Warning,
        ActiveDanger
    }

    /// <summary>
    /// Timed environmental machinery/steam hazard with predictable, configurable timings:
    /// Safe -> Warning -> ActiveDanger -> Safe.
    /// Deals deterministic damage to IDamageable bodies in trigger zone.
    /// Resets attempt-local timer on restart.
    /// </summary>
    public class TimedHazard : MonoBehaviour
    {
        [Header("Timing Cycle (Seconds)")]
        [SerializeField] private float safeDuration = 2.5f;
        [SerializeField] private float warningDuration = 1.0f;
        [SerializeField] private float dangerDuration = 1.5f;

        [Header("Damage")]
        [SerializeField] private float damagePerHit = 25f;
        [SerializeField] private float damageTickInterval = 0.5f;

        [Header("Feedback")]
        [SerializeField] private Light hazardLight;
        [SerializeField] private ParticleSystem steamParticles;
        [SerializeField] private Collider dangerCollider;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip warningSFX;
        [SerializeField] private AudioClip dangerSFX;

        private TimedHazardState currentState = TimedHazardState.Safe;
        private float stateTimer = 0f;
        private float nextDamageTime = 0f;
        private readonly Dictionary<Collider, IDamageable> overlappingTargets = new Dictionary<Collider, IDamageable>();

        public TimedHazardState CurrentState => currentState;

        private void Awake()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            ResetHazard();
        }

        private void OnEnable()
        {
            ResetHazard();
        }

        private void Update()
        {
            stateTimer += Time.deltaTime;

            switch (currentState)
            {
                case TimedHazardState.Safe:
                    if (stateTimer >= safeDuration)
                    {
                        SetState(TimedHazardState.Warning);
                    }
                    break;

                case TimedHazardState.Warning:
                    if (stateTimer >= warningDuration)
                    {
                        SetState(TimedHazardState.ActiveDanger);
                    }
                    break;

                case TimedHazardState.ActiveDanger:
                    ApplyDangerDamage();
                    if (stateTimer >= dangerDuration)
                    {
                        SetState(TimedHazardState.Safe);
                    }
                    break;
            }
        }

        private void SetState(TimedHazardState newState)
        {
            currentState = newState;
            stateTimer = 0f;

            switch (newState)
            {
                case TimedHazardState.Safe:
                    if (hazardLight != null) { hazardLight.color = Color.green; hazardLight.intensity = 0.8f; }
                    if (steamParticles != null) steamParticles.Stop();
                    if (dangerCollider != null) { dangerCollider.isTrigger = true; dangerCollider.enabled = true; }
                    break;

                case TimedHazardState.Warning:
                    if (hazardLight != null) { hazardLight.color = new Color(1f, 0.5f, 0f); hazardLight.intensity = 2f; }
                    if (audioSource != null && warningSFX != null) audioSource.PlayOneShot(warningSFX);
                    break;

                case TimedHazardState.ActiveDanger:
                    if (hazardLight != null) { hazardLight.color = Color.red; hazardLight.intensity = 3.5f; }
                    if (steamParticles != null) steamParticles.Play();
                    if (dangerCollider != null) dangerCollider.enabled = true;
                    if (audioSource != null && dangerSFX != null) audioSource.PlayOneShot(dangerSFX);
                    nextDamageTime = Time.time;
                    break;
            }
        }

private void ApplyDangerDamage()
{
    if (!CombatPhysics.CanAct() || Time.time < nextDamageTime) return;
    nextDamageTime = Time.time + Mathf.Max(0.05f, damageTickInterval);
    var damaged = new HashSet<IDamageable>();
    foreach (var pair in new Dictionary<Collider, IDamageable>(overlappingTargets))
    {
        if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy) { overlappingTargets.Remove(pair.Key); continue; }
        var target = pair.Value;
        if (target is UnityEngine.Object obj && obj != null && !target.IsDead && damaged.Add(target))
            target.TakeDamage(new DamageInfo(damagePerHit, CombatTeam.Environmental, gameObject, transform.position, Vector3.up));
    }
}

private void OnTriggerEnter(Collider other) { var target = other.GetComponentInParent<IDamageable>(); if (target != null && other.GetComponentInParent<IShadowController>() == null) overlappingTargets[other] = target; }

private void OnTriggerExit(Collider other) { overlappingTargets.Remove(other); }

        public void ResetHazard()
        {
            overlappingTargets.Clear();
            SetState(TimedHazardState.Safe);
        }
    

private void OnTriggerStay(Collider other) { OnTriggerEnter(other); }
}
}
