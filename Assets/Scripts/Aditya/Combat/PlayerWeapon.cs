using System;
using System.Collections;
using UnityEngine;
using StealMan.Combat;
using StealMan.Core;

namespace StealMan.Combat
{
    /// <summary>
    /// Authoritative Player Weapon handling aiming, firing, reloading, ammunition pools,
    /// obstacle occlusion checks (camera-then-muzzle raycasts), visual muzzle flash,
    /// bullet tracers, and spatial audio.
    /// Strictly disabled while controlling shadow or during pause/transitions.
    /// </summary>
    public class PlayerWeapon : MonoBehaviour
    {
        [Header("Weapon Stats")]
        [SerializeField] private float damage = 25f; // Unsuppressed base body damage
        [SerializeField] private float suppressedDamage = 15f; // Suppressed base body damage
        [SerializeField] private float headshotMultiplier = 3.0f; // 3.0x multiplier (45 dmg when suppressed)
        [SerializeField] private float suppressedAlertRadius = 3.5f;
        [SerializeField] private float loudAlertRadius = 18.0f;
        [SerializeField] private float staggerDuration = 0.5f;
        [SerializeField] private float fireRate = 0.22f; // Min seconds between shots
        [SerializeField] private int magazineCapacity = 12;
        [SerializeField] private int currentMagazine = 12;
        [SerializeField] private int reserveAmmo = 48;
        [SerializeField] private float reloadDuration = 1.5f;
        [SerializeField] private float maxRange = 35f;

        [Header("Sockets & Visuals")]
        [SerializeField] private Transform muzzleTransform;
        private ParticleSystem muzzleParticles;
        [SerializeField] private LineRenderer tracerRenderer;
        [SerializeField] private Light muzzleLight;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shotAudioClip;
        [SerializeField] private AudioClip reloadAudioClip;
        [SerializeField] private AudioClip emptyAudioClip;
        [SerializeField] private bool isSuppressed = false;

        private InputSystem inputSystem;
        private PlayerHealth playerHealth;
        private Camera playerCamera;
        private float nextFireTime = 0f;
        private bool isReloading = false;
        private bool isAiming = false;
        private bool eliteTracersEnabled = false;

        public int CurrentMagazine => currentMagazine;
        public int MagazineCapacity => magazineCapacity;
        public int ReserveAmmo => reserveAmmo;
        public bool IsReloading => isReloading;
        public bool IsAiming => isAiming || AimOverride;
        public bool AimOverride { get; set; } = false;
        public bool IsSuppressed { get => isSuppressed; set { isSuppressed = value; OnSuppressionChanged?.Invoke(value); } }

        public static event Action<int, int> OnAmmoChanged; // currentMag, reserve
        public static event Action OnWeaponFired;
        public static event Action<bool> OnTargetHit; // isFatal
        public static event Action OnSuppressedHeadshot;
        public static event Action OnReloadStarted;
        public static event Action OnReloadCompleted;
        public static event Action<bool> OnSuppressionChanged;

        private void Awake()
        {
            ResolveDependencies();
            SetupVisualsAndAudio();
            ResetAmmo();
        }

        private void OnEnable()
        {
            ResetAmmo();
        }

        private void ResolveDependencies()
        {
            if (inputSystem == null)
                inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);

            if (playerHealth == null)
                playerHealth = GetComponent<PlayerHealth>() ?? GetComponentInParent<PlayerHealth>();

            if (playerCamera == null)
                playerCamera = Camera.main;
        }

        private void SetupVisualsAndAudio()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.spatialBlend = 0.5f;
            audioSource.playOnAwake = false;

            if (tracerRenderer == null)
            {
                tracerRenderer = GetComponent<LineRenderer>();
                if (tracerRenderer == null)
                {
                    tracerRenderer = gameObject.AddComponent<LineRenderer>();
                    tracerRenderer.positionCount = 2;
                    tracerRenderer.startWidth = 0.04f;
                    tracerRenderer.endWidth = 0.015f;
                    tracerRenderer.material = new Material(Shader.Find("Sprites/Default"));
                    tracerRenderer.startColor = new Color(0.2f, 0.8f, 1f, 1f); // Sleek cyan-blue plasma tracer
                    tracerRenderer.endColor = new Color(1f, 1f, 1f, 0.3f);
                    tracerRenderer.enabled = false;
                }
            }

            if (muzzleTransform == null)
            {
                var foundMuzzle = transform.Find("Muzzle") ?? transform.Find("Barrel/Muzzle");
                if (foundMuzzle != null)
                {
                    muzzleTransform = foundMuzzle;
                }
                else
                {
                    GameObject mObj = new GameObject("Muzzle");
                    mObj.transform.SetParent(transform, false);
                    mObj.transform.localPosition = new Vector3(0.15f, 1.2f, 0.5f);
                    muzzleTransform = mObj.transform;
                }
            }

            if (muzzleLight == null && muzzleTransform != null)
            {
                muzzleLight = muzzleTransform.GetComponent<Light>();
                if (muzzleLight == null)
                {
                    muzzleLight = muzzleTransform.gameObject.AddComponent<Light>();
                    muzzleLight.color = new Color(0.4f, 0.8f, 1f);
                    muzzleLight.range = 3.5f;
                    muzzleLight.intensity = 0f;
                }
            }

            // Procedural sounds if audio clips missing
            if (shotAudioClip == null)
            {
                shotAudioClip = CreateProceduralAudio("PlayerShotSFX", 5512, 44100, (i) => Mathf.Sin(i * 0.15f) * Mathf.Exp(-i / 600f) * 0.7f);
            }
            if (reloadAudioClip == null)
            {
                reloadAudioClip = CreateProceduralAudio("PlayerReloadSFX", 11025, 44100, (i) => (float)(new System.Random(i).NextDouble() * 2 - 1) * 0.2f);
            }
            if (emptyAudioClip == null)
            {
                emptyAudioClip = CreateProceduralAudio("PlayerEmptySFX", 2205, 44100, (i) => Mathf.Sin(i * 0.6f) * Mathf.Exp(-i / 150f) * 0.4f);
            }
        }

        private AudioClip CreateProceduralAudio(string name, int sampleCount, int frequency, Func<int, float> generator)
        {
            AudioClip clip = AudioClip.Create(name, sampleCount, 1, frequency, false);
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = generator(i);
            }
            clip.SetData(samples, 0);
            return clip;
        }

        private void Update()
        {
            // Check conditions: Must be controlling physical player body
            if (inputSystem != null && inputSystem.ActiveTarget != InputTarget.Player)
                return;

            if (playerHealth != null && playerHealth.IsDead)
                return;

            if (Time.timeScale <= 0f)
                return;

            HandleInput();
        }

private void HandleInput()
{
    isAiming = AimOverride || (Input.touchCount == 0 && Input.GetMouseButton(1));
    if (Input.touchCount == 0 && Input.GetMouseButton(1))
    {
        Vector2 look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 15f;
        var focus = FindAnyObjectByType<ActiveEntityCameraFocus>();
        if (focus != null) focus.SetCombatAim(isAiming, look);
    }
    if (Input.GetKeyDown(KeyCode.R)) TryReload();
    if (Input.GetKeyDown(KeyCode.B)) { IsSuppressed = !IsSuppressed; StealMan.Audio.EspionageAudio.PlayRadioChirp(); }
    bool overUI = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
    if (Input.GetKeyDown(KeyCode.LeftControl))
    {
        if (PointShootingController.Instance == null || !PointShootingController.Instance.TryExecuteMarkedVolley())
            TryFire();
    }
    else if (!overUI && Input.GetMouseButtonDown(0))
    {
        // During Focus Instinct, tapping on screen marks targets for Point Shooting instead of blind hip-firing
        if (FocusAbilityController.Instance != null && FocusAbilityController.Instance.IsFocusActive)
            PointShootingController.Instance?.TryMarkAtScreenPosition(Input.mousePosition);
        else
            TryFire();
    }
}

public bool TryFire()
{
    if (!isActiveAndEnabled || !CombatPhysics.CanAct() || isReloading || Time.time < nextFireTime) return false;
    if (playerHealth == null || playerHealth.IsDead || inputSystem == null || inputSystem.ActiveTarget != InputTarget.Player) return false;
    if (currentMagazine <= 0) { TryReload(); return false; }
    nextFireTime = Time.time + fireRate;
    currentMagazine--;
    OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
    OnWeaponFired?.Invoke();
    ExecuteShot();
    StealMan.Core.MobileHaptics.TriggerHaptic();
    return true;
}

/// <summary>
/// Fires a single chained Point-Shooting round toward a marked world point.
/// Bypasses manual fireRate lock while preserving magazine, occlusion, tracer, and hit FX logic.
/// </summary>
public bool ExecutePointShotAtTarget(Vector3 worldAimPoint, Enemies.SecurityGuard markedGuard = null, bool preferredHeadshot = true)
{
    if (!isActiveAndEnabled || playerHealth == null || playerHealth.IsDead) return false;
    if (inputSystem == null || inputSystem.ActiveTarget != InputTarget.Player) return false;
    if (currentMagazine <= 0) return false;

    currentMagazine--;
    nextFireTime = Time.time + (fireRate * 0.5f);
    OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
    OnWeaponFired?.Invoke();
    ExecuteShotInternal(worldAimPoint, markedGuard, preferredHeadshot);
    StealMan.Core.MobileHaptics.TriggerHaptic();
    return true;
}

        /// <summary>
        /// Calculates the exact crosshair world point from camera viewport center, ignoring the player root.
        /// </summary>
        public static Vector3 GetCrosshairWorldPoint(Camera cam, float maxDist, Transform ownerRoot)
        {
            if (cam == null) cam = Camera.main;
            Ray camRay = cam != null
                ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : (ownerRoot != null ? new Ray(ownerRoot.position + Vector3.up * 1.5f, ownerRoot.forward) : new Ray(Vector3.zero, Vector3.forward));

            float bestDist = float.PositiveInfinity;
            Vector3 aimPoint = camRay.origin + camRay.direction * maxDist;

            RaycastHit[] hits = Physics.RaycastAll(camRay, maxDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (ownerRoot != null && (h.transform == ownerRoot || h.transform.IsChildOf(ownerRoot))) continue;
                if (h.collider.CompareTag("Player") || h.collider.CompareTag("Shadow")) continue;
                if (h.collider.GetComponentInParent<CharacterController>() != null && ownerRoot != null && h.collider.transform.root == ownerRoot) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    aimPoint = h.point;
                }
            }

            return aimPoint;
        }

        private void ExecuteShot()
        {
            if (playerCamera == null) playerCamera = Camera.main;
            Vector3 aimPoint = GetCrosshairWorldPoint(playerCamera, maxRange, transform.root);
            ExecuteShotInternal(aimPoint, null, false);
        }

        private void ExecuteShotInternal(Vector3 aimPoint, Enemies.SecurityGuard markedGuard, bool preferredHeadshot)
        {
            if (playerCamera == null) playerCamera = Camera.main;

            Vector3 muzzlePos = muzzleTransform != null ? muzzleTransform.position : transform.position + Vector3.up * 1.2f;

            // Face aim direction cleanly so Hand IK and muzzle align downrange during point-shoot sweeps
            Vector3 flatAim = aimPoint - transform.position;
            flatAim.y = 0f;
            if (markedGuard != null && flatAim.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.LookRotation(flatAim.normalized);
            }

            // 2. Muzzle-to-target path check (respects cover even if camera sees over it)
            Vector3 muzzleDirection = (aimPoint - muzzlePos).normalized;
            Vector3 hitPoint = aimPoint;
            IDamageable targetDamageable = null;
            Collider hitCollider = null;
            Vector3 sparkNormal = -muzzleDirection;
            bool isPointShotHeadshot = false;

            // Raycast from muzzle towards aim point
            if (CombatPhysics.Raycast(muzzlePos, muzzleDirection, maxRange, transform.root, out RaycastHit muzzleHit))
            {
                // Verify we didn't hit player's own collider
                if (muzzleHit.transform != transform.root && !muzzleHit.transform.IsChildOf(transform.root))
                {
                    hitPoint = muzzleHit.point;
                    hitCollider = muzzleHit.collider;
                    sparkNormal = muzzleHit.normal;
                    targetDamageable = hitCollider.GetComponentInParent<IDamageable>();
                    if (targetDamageable == null) targetDamageable = hitCollider.GetComponentInChildren<IDamageable>();
                }
            }

            // Point-Shooting snap guarantee when muzzle line is clear to the marked guard
            if (markedGuard != null && (targetDamageable == null || ReferenceEquals(targetDamageable, markedGuard.Health)))
            {
                float distToMark = Vector3.Distance(muzzlePos, aimPoint);
                if (muzzleHit.collider == null || muzzleHit.distance >= distToMark - 0.7f ||
                    (markedGuard != null && muzzleHit.transform.IsChildOf(markedGuard.transform)))
                {
                    if (markedGuard.Health != null && !markedGuard.Health.IsDead)
                    {
                        targetDamageable = markedGuard.Health;
                        hitPoint = aimPoint;
                        isPointShotHeadshot = preferredHeadshot;
                    }
                }
            }

            // 3. Alert nearby guards to gunshot sound (stealth radius when suppressed)
            float alertRadius = isSuppressed ? suppressedAlertRadius : loudAlertRadius;
            AlertNearbyGuards(muzzlePos, alertRadius);

            // 4. Apply damage if hit an enemy or damageable object
            if (targetDamageable != null && !targetDamageable.IsDead && targetDamageable.Team != CombatTeam.Player)
            {
                bool isHeadshot = isPointShotHeadshot || (hitCollider != null && IsHeadshot(muzzleHit, targetDamageable));
                float effectiveDmg;

                if (isSuppressed)
                {
                    effectiveDmg = isHeadshot ? (suppressedDamage * headshotMultiplier) : suppressedDamage;
                    if (isHeadshot)
                    {
                        OnSuppressedHeadshot?.Invoke();
                    }
                }
                else
                {
                    effectiveDmg = isHeadshot ? damage * headshotMultiplier : damage;

                    Enemies.SecurityGuard guard = markedGuard;
                    if (guard == null && hitCollider != null)
                    {
                        guard = hitCollider.GetComponentInParent<Enemies.SecurityGuard>();
                        if (guard == null) guard = hitCollider.GetComponentInChildren<Enemies.SecurityGuard>();
                    }
                    if (guard != null)
                    {
                        StartCoroutine(StaggerGuardRoutine(guard, muzzleDirection, staggerDuration));
                    }
                }

                DamageInfo dInfo = new DamageInfo(effectiveDmg, CombatTeam.Player, gameObject, hitPoint, muzzleDirection);
                targetDamageable.TakeDamage(dInfo);
                bool isFatal = targetDamageable.IsDead;
                OnTargetHit?.Invoke(isFatal);
                StealMan.Audio.EspionageAudio.PlayHitConfirm(isFatal || isHeadshot);

                // Spawn distinct impact spark VFX and audio on hit target
                CombatFeedbackJuice.SpawnImpactSpark(hitPoint, sparkNormal, isHeadshot);
                CombatFeedbackJuice.PlayDistinctImpactSound(hitPoint, isHeadshot);

                // Tactile 0.05s micro hit-stop on lethal headshots or final takedowns (skip mid-chain delay if explicitly controlled)
                if (markedGuard == null && (isFatal || isHeadshot))
                {
                    FocusAbilityController.Instance?.TriggerHitStop(0.06f);
                }

                Debug.Log($"[PlayerWeapon] Hit confirmed on {(hitCollider != null ? hitCollider.gameObject.name : markedGuard?.name)}! Dealt {effectiveDmg:F0} damage (Headshot: {isHeadshot}, Fatal: {isFatal}, Suppressed: {isSuppressed}).");
            }
            else if (hitCollider != null)
            {
                // Surface impact sparks and audio on environment / cover hit
                CombatFeedbackJuice.SpawnImpactSpark(hitPoint, sparkNormal, false);
                CombatFeedbackJuice.PlayDistinctImpactSound(hitPoint, false);
            }

            // Camera recoil kick on firing
            if (ActiveEntityCameraFocus.Instance != null && Camera.main != null)
            {
                ActiveEntityCameraFocus.Instance.AddCameraImpulse(-Camera.main.transform.forward * 0.06f + Vector3.up * 0.03f);
            }

            // 5. Audio and Visual Feedback
            if (isSuppressed)
            {
                StealMan.Audio.EspionageAudio.PlaySuppressedShot();
            }
            else
            {
                if (audioSource != null && shotAudioClip != null)
                {
                    audioSource.PlayOneShot(shotAudioClip, 1.0f);
                }
                else
                {
                    StealMan.Audio.EspionageAudio.PlayLoudShot();
                }
            }

            StartCoroutine(FlashMuzzleRoutine(isSuppressed ? 1.5f : 4.5f));
            StartCoroutine(DrawTracerRoutine(muzzlePos, hitPoint));
        }

        private bool IsHeadshot(RaycastHit hit, IDamageable target)
        {
            if (hit.collider == null) return false;

            // 1. Name or safe tag check on hit collider
            if (hit.collider.name.ToLower().Contains("head") || (hit.collider.gameObject.tag != null && hit.collider.gameObject.tag == "Head"))
                return true;

            // 2. Upper-hit fallback if no dedicated head collider exists on humanoid
            MonoBehaviour mb = target as MonoBehaviour;
            if (mb != null)
            {
                float relativeY = hit.point.y - mb.transform.position.y;
                if (relativeY >= 1.35f)
                    return true;
            }

            if (hit.collider.bounds.size.y > 1.2f)
            {
                float normY = (hit.point.y - hit.collider.bounds.min.y) / hit.collider.bounds.size.y;
                if (normY >= 0.75f)
                    return true;
            }

            return false;
        }

        private IEnumerator StaggerGuardRoutine(Enemies.SecurityGuard guard, Vector3 knockbackDir, float duration = 0.5f)
        {
            if (guard == null || guard.Health == null || guard.Health.IsDead) yield break;

            // Interrupt guard actions and ongoing weapon bursts
            guard.DeactivateGuard();

            var cc = guard.GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                cc.Move(knockbackDir * 0.25f);
            }
            else
            {
                guard.transform.position += knockbackDir * 0.2f;
            }

            var anim = guard.GetComponentInChildren<Animator>();
            float origSpeed = anim != null ? anim.speed : 1f;
            if (anim != null) anim.speed = 0.2f;

            yield return new WaitForSeconds(duration);

            if (anim != null) anim.speed = origSpeed;

            if (guard != null && guard.Health != null && !guard.Health.IsDead)
            {
                guard.ActivateGuard();
            }
        }

        private void AlertNearbyGuards(Vector3 soundOrigin, float radius)
        {
            var activeGuards = Enemies.SecurityGuard.ActiveGuards;
            for (int i = 0; i < activeGuards.Count; i++)
            {
                var guard = activeGuards[i];
                if (guard != null && guard.Perception != null && guard.IsActive)
                {
                    float d = Vector3.Distance(guard.transform.position, soundOrigin);
                    if (d <= radius)
                    {
                        guard.Perception.HearGunshot(soundOrigin);
                    }
                }
            }
        }

private IEnumerator FlashMuzzleRoutine(float intensity = 4f) {
    if(muzzleTransform != null && muzzleParticles == null) {
        var go=new GameObject("Muzzle corona");go.transform.SetParent(muzzleTransform,false);
        muzzleParticles=go.AddComponent<ParticleSystem>();muzzleParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=muzzleParticles.main;main.loop=false;main.playOnAwake=false;main.startLifetime=.035f;main.startSpeed=2.5f;main.startSize=.13f;main.maxParticles=12;
        main.startColor=new Color(5,2.8f,.5f,1);main.simulationSpace=ParticleSystemSimulationSpace.World;
        var emission=muzzleParticles.emission;emission.enabled=false;
        var shape=muzzleParticles.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=22;shape.radius=.015f;
        var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=tracerRenderer.sharedMaterial;
    }
    if(muzzleParticles!=null)muzzleParticles.Emit(7);
    if(muzzleLight != null) { muzzleLight.shadows = LightShadows.None; muzzleLight.intensity = intensity; }
    yield return new WaitForSecondsRealtime(0.04f);
    if(muzzleLight != null) muzzleLight.intensity = 0f;
}

        private IEnumerator DrawTracerRoutine(Vector3 start, Vector3 end)
        {
            if (tracerRenderer != null)
            {
                tracerRenderer.enabled = true;
                tracerRenderer.startWidth = eliteTracersEnabled ? 0.068f : 0.055f;
                tracerRenderer.endWidth = eliteTracersEnabled ? 0.024f : 0.02f;
                tracerRenderer.startColor = eliteTracersEnabled ? new Color(6f, 4.4f, 1.3f, 1f) : new Color(5f, 3.5f, 1.2f, 1f);
                tracerRenderer.endColor = eliteTracersEnabled ? new Color(1.0f, 0.72f, 0.15f, 0.9f) : new Color(1.0f, 0.5f, 0.1f, 0.8f);
                tracerRenderer.SetPosition(0, start);
                tracerRenderer.SetPosition(1, end);
                yield return new WaitForSecondsRealtime(0.06f);
                tracerRenderer.enabled = false;
            }
        }

public bool TryReload()
{
    if (!isActiveAndEnabled || !CombatPhysics.CanAct() || isReloading || playerHealth == null || playerHealth.IsDead ||
        inputSystem == null || inputSystem.ActiveTarget != InputTarget.Player || currentMagazine >= magazineCapacity || reserveAmmo <= 0) return false;
    StartCoroutine(ReloadRoutine()); return true;
}

        private IEnumerator ReloadRoutine()
        {
            isReloading = true;
            OnReloadStarted?.Invoke();

            if (audioSource != null && reloadAudioClip != null)
            {
                audioSource.PlayOneShot(reloadAudioClip, 0.8f);
            }

            yield return new WaitForSeconds(reloadDuration);

            int needed = magazineCapacity - currentMagazine;
            int loaded = Mathf.Min(needed, reserveAmmo);
            currentMagazine += loaded;
            reserveAmmo -= loaded;

            isReloading = false;
            OnReloadCompleted?.Invoke();
            OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
            Debug.Log($"[PlayerWeapon] Reloaded. Magazine: {currentMagazine}/{magazineCapacity}, Reserve: {reserveAmmo}");
        }

        public void AddReserveAmmo(int amount)
        {
            reserveAmmo += amount;
            OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
        }

        public void ApplyArsenalUpgrade(int magCap, float reloadSec, bool eliteTracers)
        {
            magazineCapacity = Mathf.Max(magazineCapacity, magCap);
            reloadDuration = Mathf.Min(reloadDuration, reloadSec);
            eliteTracersEnabled = eliteTracers;
            if (currentMagazine < magazineCapacity)
            {
                currentMagazine = magazineCapacity;
                OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
            }
        }

        
            public void ResetAmmo() {
 StopAllCoroutines(); nextFireTime = 0f;
            currentMagazine = magazineCapacity;
            reserveAmmo = 48;
            isReloading = false;
            if (tracerRenderer != null) tracerRenderer.enabled = false;
            if (muzzleLight != null) muzzleLight.intensity = 0f;
            OnAmmoChanged?.Invoke(currentMagazine, reserveAmmo);
        }
    

private void OnDisable() { StopAllCoroutines(); isReloading = false; isAiming = false; AimOverride = false; if (tracerRenderer != null) tracerRenderer.enabled = false; if (muzzleLight != null) muzzleLight.intensity = 0f; }


public void BindMuzzle(Transform muzzle) { if (muzzle == null) return; if (muzzleLight != null) muzzleLight.intensity = 0f; muzzleTransform = muzzle; muzzleLight = muzzle.GetComponent<Light>(); SetupVisualsAndAudio(); }


private void LateUpdate()
{
    if (!CombatPhysics.CanAct() || inputSystem == null || inputSystem.ActiveTarget != InputTarget.Player) { isAiming = false; return; }
    if (playerCamera != null && (isAiming || Time.time < nextFireTime + 0.35f))
    {
        Vector3 direction = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
        if (direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 720f * Time.deltaTime);
    }
}
}
}
