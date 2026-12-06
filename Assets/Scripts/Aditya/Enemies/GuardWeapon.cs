using System;
using System.Collections;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Enemies
{
    /// <summary>
    /// Handles enemy guard weapon firing, burst patterns, raycasts with obstacle cover checks,
    /// damage application to PlayerHealth (via IDamageable), disarm states from shadow steals,
    /// and visual/audio feedback.
    /// </summary>
    public class GuardWeapon : MonoBehaviour
    {
        [Header("Muzzle & Visuals")]
        [SerializeField] private Transform muzzleTransform;
        [SerializeField] private LineRenderer tracerRenderer;
        [SerializeField] private Light muzzleLight;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shotAudioClip;

        private EncounterConfig config;
        private GuardPerception perception;
        private float shotCooldown = 0f;
        private float flashDuration = 0f;
        private float disarmTimer = 0f;
        private int currentBurstShots = 0;
        private bool isBursting = false;
        private bool isDisarmed = false;

        [Header("Close-Quarters Bash Counter Window")]
        [SerializeField] private float meleeBashRange = 2.15f;
        [SerializeField] private float meleeBashWindup = 0.64f;
        [SerializeField] private float meleeBashCooldown = 2.75f;
        [SerializeField] private float meleeBashDamage = 18f;
        private float bashCooldownTimer = 0.8f;
        private float bashWindupTimer = 0f;
        private bool isWindingUpMeleeBash = false;
        private GuardAnimation guardAnimation;

        public bool IsDisarmed => isDisarmed;
        public bool IsWindingUpMeleeBash => isWindingUpMeleeBash;
        public float BashWindowProgress => isWindingUpMeleeBash ? Mathf.Clamp01(1f - (bashWindupTimer / meleeBashWindup)) : 0f;

        public event Action OnFired;
        public event Action<bool> OnDisarmStateChanged;

        public void Initialize(EncounterConfig encounterConfig, GuardPerception guardPerception)
        {
            config = encounterConfig;
            perception = guardPerception;
            guardAnimation = GetComponentInChildren<GuardAnimation>(true);
            SetupDefaults();
        }

        private void SetupDefaults()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>(); if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 22.0f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;

            if (tracerRenderer == null)
            {
                tracerRenderer = GetComponent<LineRenderer>();
                if (tracerRenderer == null)
                {
                    tracerRenderer = gameObject.AddComponent<LineRenderer>();
                    tracerRenderer.positionCount = 2;
                    tracerRenderer.startWidth = 0.035f;
                    tracerRenderer.endWidth = 0.015f;
                    tracerRenderer.material = new Material(Shader.Find("Sprites/Default"));
                    tracerRenderer.startColor = Color.yellow;
                    tracerRenderer.endColor = new Color(1f, 0.35f, 0f);
                    tracerRenderer.enabled = false;
                }
            }

            if (muzzleTransform == null)
            {
                var foundMuzzle = transform.Find("VisualRoot/Skeleton/Hips/Spine/Chest/UpperChest/Right_Shoulder/Right_UpperArm/Right_LowerArm/Right_Hand/SecurityCarbine/Muzzle")
                               ?? transform.Find("SecurityCarbine/Muzzle");
                if (foundMuzzle != null) muzzleTransform = foundMuzzle;
            }

            if (muzzleTransform != null && muzzleLight == null)
            {
                muzzleLight = muzzleTransform.GetComponent<Light>();
                if (muzzleLight == null)
                {
                    muzzleLight = muzzleTransform.gameObject.AddComponent<Light>();
                    muzzleLight.color = new Color(1f, 0.7f, 0.2f);
                    muzzleLight.range = 3.0f;
                    muzzleLight.intensity = 0f;
                }
            }

            if (shotAudioClip == null)
            {
                shotAudioClip = AudioClip.Create("GuardShotSFX", 5512, 1, 22050, false);
                var samples = new float[5512];
                var rnd = new System.Random(42);
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] = (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-i / 500f) * 0.7f;
                }
                shotAudioClip.SetData(samples, 0);
            }
        }

        public void UpdateWeapon(float deltaTime)
        {
            if (flashDuration > 0f)
            {
                flashDuration -= deltaTime;
                if (flashDuration <= 0f)
                {
                    if (tracerRenderer != null) tracerRenderer.enabled = false;
                    if (muzzleLight != null) muzzleLight.intensity = 0f;
                }
            }

            if (isDisarmed)
            {
                disarmTimer -= deltaTime;
                if (disarmTimer <= 0f)
                {
                    RestoreWeapon();
                }
                return;
            }

            if (shotCooldown > 0f)
            {
                shotCooldown -= deltaTime;
            }
            if (bashCooldownTimer > 0f)
            {
                bashCooldownTimer -= deltaTime;
            }

            if (isWindingUpMeleeBash)
            {
                if (isDisarmed || perception == null || perception.CurrentState == GuardState.Dead)
                {
                    CancelMeleeBash();
                    return;
                }
                bashWindupTimer -= deltaTime;
                if (bashWindupTimer <= 0f)
                {
                    ExecuteMeleeBashImpact();
                }
                return;
            }

            if (config != null && config.Mode == GuardMode.Combat && perception != null)
            {
                if (perception.CurrentState == GuardState.Engaged && !isDisarmed && perception.CurrentState != GuardState.Dead)
                {
                    float distToPlayer = Vector3.Distance(transform.position, perception.TargetBodyCenter);
                    if (distToPlayer <= meleeBashRange && bashCooldownTimer <= 0f && !isBursting)
                    {
                        StartMeleeBashWindup();
                    }
                    else if (shotCooldown <= 0f && !isBursting)
                    {
                        StartCoroutine(ExecuteBurstRoutine());
                    }
                }
            }
        }

        private void StartMeleeBashWindup()
        {
            isWindingUpMeleeBash = true;
            bashWindupTimer = meleeBashWindup;
            bashCooldownTimer = meleeBashCooldown;
            if (guardAnimation == null) guardAnimation = GetComponentInChildren<GuardAnimation>(true);
            guardAnimation?.PlayMeleeBash(meleeBashWindup + 0.1f);
            StealMan.Audio.EspionageAudio.PlaySuspicionBlip();
        }

        private void ExecuteMeleeBashImpact()
        {
            isWindingUpMeleeBash = false;
            if (perception == null || perception.CurrentState == GuardState.Dead || isDisarmed) return;
            float dist = Vector3.Distance(transform.position, perception.TargetBodyCenter);
            if (dist <= meleeBashRange + 0.65f)
            {
                var ph = FindAnyObjectByType<PlayerHealth>();
                if (ph != null && !ph.IsDead)
                {
                    Vector3 dir = (ph.transform.position - transform.position).normalized;
                    ph.TakeDamage(new DamageInfo(meleeBashDamage, CombatTeam.Enemy, gameObject, ph.transform.position + Vector3.up, dir));
                    StealMan.Audio.EspionageAudio.PlayMeleeHit(false);
                }
            }
        }

        public void CancelMeleeBash()
        {
            isWindingUpMeleeBash = false;
            bashWindupTimer = 0f;
            bashCooldownTimer = meleeBashCooldown;
            guardAnimation?.ClearReaction();
        }

        private IEnumerator ExecuteBurstRoutine()
        {
            isBursting = true;
            int shots = config != null ? config.BurstCount : 3;
            float interval = config != null ? config.BurstShotInterval : 0.25f;

            for (int i = 0; i < shots; i++)
            {
                if (isDisarmed || perception == null || perception.CurrentState == GuardState.Dead || !perception.HasLineOfSight)
                {
                    break;
                }

                TryFireSingleShot();
                yield return new WaitForSeconds(interval);
            }

            shotCooldown = config != null ? config.BurstCooldown : 1.2f;
            isBursting = false;
        }

        
            public bool TryFireSingleShot() {
 var owner = GetComponent<SecurityGuard>();
 if (!CombatPhysics.CanAct() || owner == null || !owner.IsActive || owner.Health == null || owner.Health.IsDead || perception == null || !perception.HasLineOfSight || perception.CurrentState != GuardState.Engaged) return false;
            if (config == null || config.Mode == GuardMode.Spectator || isDisarmed)
                return false;

            if (perception == null || perception.CurrentState == GuardState.Dead)
                return false;

            Vector3 origin = muzzleTransform != null ? muzzleTransform.position : transform.position + Vector3.up * 1.5f;
            Vector3 target = perception.TargetBodyCenter;
            Vector3 direction = (target - origin).normalized;
            float maxDist = config.SightRange + 1.5f;

            // Flash visual feedback
            flashDuration = 0.08f;
            if (muzzleLight != null) muzzleLight.intensity = 3.0f;
            if (audioSource != null && shotAudioClip != null) audioSource.PlayOneShot(shotAudioClip);
            OnFired?.Invoke();

            // Raycast shot from muzzle
            Vector3 hitPoint = origin + direction * maxDist;
            bool hitSolid = CombatPhysics.Raycast(origin, direction, maxDist, transform, out RaycastHit hit);

            if (hitSolid)
            {
                // Verify hit object isn't guard's own collider
                if (hit.transform != transform && !hit.transform.IsChildOf(transform))
                {
                    hitPoint = hit.point;

                    // Apply damage to IDamageable on player (or environmental target)
                    var damageable = hit.collider.GetComponentInParent<IDamageable>() ?? hit.collider.GetComponentInChildren<IDamageable>();
                    if (damageable != null && damageable.Team == CombatTeam.Player)
                    {
                        float dmg = config.EnemyBulletDamage;
                        DamageInfo dInfo = new DamageInfo(dmg, CombatTeam.Enemy, gameObject, hitPoint, direction);
                        damageable.TakeDamage(dInfo);
                        Debug.Log($"[GuardWeapon] Guard shot hit player! Dealt {dmg} damage.");
                    }
                }
            }

            if (tracerRenderer != null)
            {
                tracerRenderer.enabled = true;
                tracerRenderer.SetPosition(0, origin);
                tracerRenderer.SetPosition(1, hitPoint);
            }

            return true;
        }

        public void Disarm(float duration)
        {
            isDisarmed = true;
            disarmTimer = duration;
            isBursting = false;
            StopAllCoroutines();
            if (tracerRenderer != null) tracerRenderer.enabled = false;
            if (muzzleLight != null) muzzleLight.intensity = 0f;

            if (perception != null) perception.SetDisarmed(true);
            OnDisarmStateChanged?.Invoke(true);
            Debug.Log($"[GuardWeapon] {gameObject.name} disarmed for {duration} seconds!");
        }

        public void RestoreWeapon()
        {
            isDisarmed = false;
            disarmTimer = 0f;
            if (perception != null) perception.SetDisarmed(false);
            OnDisarmStateChanged?.Invoke(false);
            Debug.Log($"[GuardWeapon] {gameObject.name} recovered weapon.");
        }

        public void ResetWeapon()
        {
            shotCooldown = 0f;
            flashDuration = 0f;
            isDisarmed = false;
            disarmTimer = 0f;
            isBursting = false;
            isWindingUpMeleeBash = false;
            bashWindupTimer = 0f;
            bashCooldownTimer = 0.8f;
            StopAllCoroutines();
            if (tracerRenderer != null) tracerRenderer.enabled = false;
            if (muzzleLight != null) muzzleLight.intensity = 0f;
        }

        public void PauseFiring(float duration)
        {
            isBursting = false;
            isWindingUpMeleeBash = false;
            bashWindupTimer = 0f;
            shotCooldown = Mathf.Max(shotCooldown, duration);
            StopAllCoroutines();
            if (tracerRenderer != null) tracerRenderer.enabled = false;
            if (muzzleLight != null) muzzleLight.intensity = 0f;
        }
    

private void OnDisable() { ResetWeapon(); }
}
}
