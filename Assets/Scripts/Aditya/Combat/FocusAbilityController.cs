using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using StealMan.Combat;
using StealMan.Core;
using StealMan.Enemies;

namespace StealMan.Combat
{
    /// <summary>
    /// Rechargeable Focus Slow-Mo + Hitman Instinct ability controller:
    /// - 0–100 Focus meter (full at 100, drains ~22/sec, regenerates 4/sec)
    /// - Stealth rewards: +25 on Shadow Steal, +30 on Shadow Disarm, +25 on Suppressed Headshot
    /// - Smooth 0.35x world time scale ramp with Time.unscaledDeltaTime
    /// - Fixed physics timeScale synchronization (fixedDeltaTime = 0.02f * timeScale)
    /// - AudioLowPassFilter muffling + Camera FOV pull-in + Screen vignette
    /// - Hitman-style tactical pulses on nearby guards, stealables, and hazards
    /// - Bulletproof TimeScale restoration across pauses, death, and scene unloads
    /// </summary>
    public class FocusAbilityController : MonoBehaviour
    {
        public static FocusAbilityController Instance { get; private set; }

        [Header("Focus Meter")]
        [SerializeField] private float maxFocus = 100f;
        [SerializeField] private float currentFocus = 100f;
        [SerializeField] private float drainRate = 22f; // ~22/sec while active
        [SerializeField] private float regenRate = 4f;  // 4/sec when inactive
        [SerializeField] private float minActivationThreshold = 20f; // Requires >= 20% to activate

        [Header("Slow-Mo Settings")]
        [SerializeField] private float slowMoTimeScale = 0.35f;
        [SerializeField] private float rampSpeed = 6.67f; // ~0.15s transition (1 / 0.15)
        [SerializeField] private float targetFovOffset = -6.0f; // Slight FOV pull-in

        [Header("Audio Muffling")]
        [SerializeField] private float muffledFrequency = 900f;
        [SerializeField] private float normalFrequency = 22000f;

        private bool isFocusActive = false;
        private bool aimAutoSlowMo = false;
        public bool AllowAimAutoSlowMo { get; set; } = false;
        private float currentTimeScale = 1.0f;
        private float hitStopTimer = 0f;
        private float baseCameraFov = 60f;
        private Camera targetCamera;
        private AudioLowPassFilter lowPassFilter;
        private PlayerWeapon playerWeapon;
        private PlayerHealth playerHealth;
        private StealInteractor stealInteractor;

        // Instinct Tactical World Markers & Predictive Patrol Ribbons
        private readonly List<InstinctWorldMarker> activeMarkers = new List<InstinctWorldMarker>();
        private readonly List<LineRenderer> patrolRibbons = new List<LineRenderer>();
        private readonly Vector3[] routeBuffer = new Vector3[6];
        private Material ribbonMaterial;
        private bool externalSlowMoHold = false;
        private float nextMarkerScanTime = 0f;

        public float CurrentFocus => currentFocus;
        public float MaxFocus => maxFocus;
        public float FocusNormalized => Mathf.Clamp01(currentFocus / maxFocus);
        public bool IsFocusActive => isFocusActive;

        public static event Action<float, float> OnFocusChanged; // current, max
        public static event Action<bool> OnFocusStateChanged;   // isActive

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();

            PlayerWeapon.OnSuppressedHeadshot += HandleSuppressedHeadshot;
            GuardPerception.OnRadioCallIntercepted += HandleRadioIntercepted;
            if (stealInteractor != null)
            {
                stealInteractor.OnStealExecuted += HandleStealExecuted;
            }

            PlayerHealth.OnPlayerDeath += HandlePlayerDeath;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPaused += HandleGamePaused;
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            PlayerWeapon.OnSuppressedHeadshot -= HandleSuppressedHeadshot;
            GuardPerception.OnRadioCallIntercepted -= HandleRadioIntercepted;
            if (stealInteractor != null)
            {
                stealInteractor.OnStealExecuted -= HandleStealExecuted;
            }

            PlayerHealth.OnPlayerDeath -= HandlePlayerDeath;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPaused -= HandleGamePaused;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;

            ForceRestoreTimeScale();
            ClearInstinctMarkers();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ForceRestoreTimeScale();
            ClearInstinctMarkers();
        }

        private void Start()
        {
            ResolveReferences();
            currentFocus = maxFocus;
            OnFocusChanged?.Invoke(currentFocus, maxFocus);
            OnFocusStateChanged?.Invoke(false);
        }

        public void ResolveReferences()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera != null) baseCameraFov = targetCamera.fieldOfView;
            }

            if (lowPassFilter == null)
            {
                var listener = FindAnyObjectByType<AudioListener>();
                if (listener != null)
                {
                    lowPassFilter = listener.GetComponent<AudioLowPassFilter>();
                    if (lowPassFilter == null)
                    {
                        lowPassFilter = listener.gameObject.AddComponent<AudioLowPassFilter>();
                    }
                    lowPassFilter.cutoffFrequency = normalFrequency;
                    lowPassFilter.enabled = false;
                }
            }

            if (playerWeapon == null) playerWeapon = GetComponent<PlayerWeapon>();
            if (playerWeapon == null) playerWeapon = FindAnyObjectByType<PlayerWeapon>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (stealInteractor == null) stealInteractor = GetComponentInChildren<StealInteractor>();
            if (stealInteractor == null) stealInteractor = FindAnyObjectByType<StealInteractor>();

            if (GetComponent<PointShootingController>() == null)
            {
                gameObject.AddComponent<PointShootingController>();
            }
        }

        private void Update()
        {
            // Safety: if paused, do not modify Time.timeScale or drain focus
            if (GameManager.Instance != null && GameManager.Instance.IsPaused)
            {
                return;
            }

            // Keyboard shortcut (F key) for Editor QA testing
            if (Input.GetKeyDown(KeyCode.F))
            {
                ToggleFocus();
            }

            // Automatic slow-mo on Aim/Scope hold (if Focus >= 20%)
            CheckAimAutoSlowMo();

            // Meter drain / regen
            UpdateFocusMeter(Time.unscaledDeltaTime);

            // Smooth TimeScale and effects ramping
            UpdateTimeScaleRamp(Time.unscaledDeltaTime);

            // Update tactical instinct world highlights
            if (isFocusActive)
            {
                UpdateInstinctHighlights();
            }
        }

        private void CheckAimAutoSlowMo()
        {
            if (!AllowAimAutoSlowMo)
            {
                if (aimAutoSlowMo)
                {
                    aimAutoSlowMo = false;
                    SetFocusActive(false);
                }
                return;
            }

            if (playerWeapon != null && playerWeapon.gameObject.activeInHierarchy && playerWeapon.enabled)
            {
                bool isAimHold = Input.GetMouseButton(1) || playerWeapon.IsAiming;
                if (isAimHold)
                {
                    if (!isFocusActive && currentFocus >= minActivationThreshold)
                    {
                        aimAutoSlowMo = true;
                        SetFocusActive(true);
                    }
                }
                else if (aimAutoSlowMo)
                {
                    aimAutoSlowMo = false;
                    SetFocusActive(false);
                }
            }
            else if (aimAutoSlowMo)
            {
                aimAutoSlowMo = false;
                SetFocusActive(false);
            }
        }

        private void UpdateFocusMeter(float dt)
        {
            if (isFocusActive)
            {
                if (!externalSlowMoHold)
                {
                    currentFocus = Mathf.Max(0f, currentFocus - (drainRate * dt));
                    OnFocusChanged?.Invoke(currentFocus, maxFocus);
                }

                if (currentFocus <= 0f && !externalSlowMoHold)
                {
                    // Focus exhausted: deactivate slow-mo immediately
                    SetFocusActive(false);
                    StealMan.Audio.EspionageAudio.PlayRadioChirp();
                }
            }
            else
            {
                if (currentFocus < maxFocus)
                {
                    currentFocus = Mathf.Min(maxFocus, currentFocus + (regenRate * dt));
                    OnFocusChanged?.Invoke(currentFocus, maxFocus);
                }
            }
        }

        /// <summary>
        /// Triggers a brief tactile hit-stop on lethal headshots or takedowns.
        /// Seamlessly pauses time for unscaled duration without breaking slow-mo or timeScale states.
        /// </summary>
        public void TriggerHitStop(float duration = 0.05f)
        {
            hitStopTimer = duration;
            Time.timeScale = 0.02f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }

        private void UpdateTimeScaleRamp(float dt)
        {
            if (hitStopTimer > 0f)
            {
                hitStopTimer -= dt; // unscaled dt
                Time.timeScale = 0.02f;
                Time.fixedDeltaTime = 0.02f * Time.timeScale;
                return;
            }

            float targetTimeScale = isFocusActive ? slowMoTimeScale : 1.0f;
            currentTimeScale = Mathf.MoveTowards(currentTimeScale, targetTimeScale, rampSpeed * dt);

            // Only apply timeScale if game is not paused
            if (GameManager.Instance == null || !GameManager.Instance.IsPaused)
            {
                Time.timeScale = currentTimeScale;
                Time.fixedDeltaTime = 0.02f * Time.timeScale;
            }

            // Camera FOV pull-in
            if (targetCamera != null && SpectralPresentation.Instance == null)
            {
                float targetFov = isFocusActive ? (baseCameraFov + targetFovOffset) : baseCameraFov;
                targetCamera.fieldOfView = Mathf.MoveTowards(targetCamera.fieldOfView, targetFov, rampSpeed * 30f * dt);
            }

            // Audio low pass filter muffling
            if (lowPassFilter != null)
            {
                if (isFocusActive)
                {
                    lowPassFilter.enabled = true;
                    lowPassFilter.cutoffFrequency = Mathf.MoveTowards(lowPassFilter.cutoffFrequency, muffledFrequency, rampSpeed * 10000f * dt);
                }
                else
                {
                    lowPassFilter.cutoffFrequency = Mathf.MoveTowards(lowPassFilter.cutoffFrequency, normalFrequency, rampSpeed * 10000f * dt);
                    if (lowPassFilter.cutoffFrequency >= normalFrequency - 50f)
                    {
                        lowPassFilter.enabled = false;
                    }
                }
            }
        }

        public bool ToggleFocus()
        {
            if (isFocusActive)
            {
                SetFocusActive(false);
                return false;
            }
            else
            {
                if (currentFocus >= minActivationThreshold)
                {
                    SetFocusActive(true);
                    return true;
                }
                else
                {
                    Debug.Log($"[FocusAbilityController] Cannot activate Focus: {currentFocus:F0}% < {minActivationThreshold:F0}% required.");
                    return false;
                }
            }
        }

        public void SetFocusActive(bool active)
        {
            if (active && currentFocus < minActivationThreshold) return;
            if (isFocusActive == active) return;

            isFocusActive = active;
            OnFocusStateChanged?.Invoke(active);

            if (active)
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                ScanAndBuildInstinctMarkers();
            }
            else
            {
                ClearInstinctMarkers();
            }
        }

        public void SetExternalSlowMoHold(bool hold)
        {
            externalSlowMoHold = hold;
        }

        public bool ConsumeFocus(float amount)
        {
            if (amount <= 0f) return true;
            if (currentFocus < amount) return false;
            currentFocus = Mathf.Max(0f, currentFocus - amount);
            OnFocusChanged?.Invoke(currentFocus, maxFocus);
            return true;
        }

        public void AddFocus(float amount)
        {
            if (amount <= 0f) return;
            currentFocus = Mathf.Clamp(currentFocus + amount, 0f, maxFocus);
            OnFocusChanged?.Invoke(currentFocus, maxFocus);
            Debug.Log($"[FocusAbilityController] Reward added: +{amount:F0} Focus. Current: {currentFocus:F0}/{maxFocus:F0}");
        }

        private void HandleSuppressedHeadshot()
        {
            // +25 Focus reward on suppressed headshot
            AddFocus(25f);
        }

        private void HandleRadioIntercepted(GuardPerception guard)
        {
            // +15 Focus reward (+25 with Technique bonus applied via modifier)
            AddFocus(15f + bonusInterruptFocus);
        }

        private float bonusInterruptFocus = 0f;
        public void SetBonusInterruptFocus(float bonus) => bonusInterruptFocus = Mathf.Max(0f, bonus);

        private void HandleStealExecuted(StealableBase target)
        {
            if (target == null) return;

            if (target is StealableWeapon || target.GetComponent<StealableWeapon>() != null)
            {
                // +30 Focus reward on Shadow Disarm
                AddFocus(30f);
            }
            else
            {
                // +25 Focus reward on Shadow Steal
                AddFocus(25f);
            }
        }

        private void HandlePlayerDeath()
        {
            // Deactivate focus immediately on death
            SetFocusActive(false);
            ForceRestoreTimeScale();
        }

        private void HandleGamePaused(bool paused)
        {
            if (paused)
            {
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = isFocusActive ? currentTimeScale : 1f;
                Time.fixedDeltaTime = 0.02f * Time.timeScale;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ForceRestoreTimeScale();
            ClearInstinctMarkers();
            isFocusActive = false;
            currentFocus = maxFocus;
        }

        public void ForceRestoreTimeScale()
        {
            externalSlowMoHold = false;
            hitStopTimer = 0f;
            currentTimeScale = 1.0f;
            Time.timeScale = (GameManager.Instance != null && GameManager.Instance.IsPaused) ? 0f : 1f;
            Time.fixedDeltaTime = 0.02f;

            if (targetCamera != null && baseCameraFov > 0f)
            {
                targetCamera.fieldOfView = baseCameraFov;
            }

            if (lowPassFilter != null)
            {
                lowPassFilter.cutoffFrequency = normalFrequency;
                lowPassFilter.enabled = false;
            }
        }

        #region Hitman Instinct Tactical Highlights

        private void ScanAndBuildInstinctMarkers()
        {
            ClearInstinctMarkers();
            Vector3 playerPos = transform.position;

            // 1. Nearby Living Guards (Crimson / Amber threat)
            var guards = FindObjectsByType<SecurityGuard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var g in guards)
            {
                if (g != null && (g.Health == null || !g.Health.IsDead) && Vector3.Distance(playerPos, g.transform.position) <= 28f)
                {
                    var marker = CreateWorldMarker(g.transform, new Color(1.0f, 0.2f, 0.25f, 0.95f), "[GUARD]", 2.2f);
                    activeMarkers.Add(marker);
                }
            }

            // 2. Nearby Stealables (Cyan / Teal)
            var stealables = FindObjectsByType<StealableBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var s in stealables)
            {
                if (s != null && s.CanSteal() && Vector3.Distance(playerPos, s.transform.position) <= 24f)
                {
                    string label = (s is StealableWeapon || s.GetComponent<StealableWeapon>() != null) ? "[DISARM]" : "[STEAL]";
                    var marker = CreateWorldMarker(s.transform, new Color(0.0f, 0.95f, 1.0f, 0.95f), label, 1.2f);
                    activeMarkers.Add(marker);
                }
            }

            // 3. Nearby Sweeping Hazards (Amber / Yellow)
            var hazards = FindObjectsByType<SweepingHazard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var h in hazards)
            {
                if (h != null && Vector3.Distance(playerPos, h.transform.position) <= 24f)
                {
                    var marker = CreateWorldMarker(h.transform, new Color(1.0f, 0.8f, 0.1f, 0.95f), "[HAZARD]", 1.5f);
                    activeMarkers.Add(marker);
                }
            }

            // 4. Red Containment Hazards (DangerLight)
            var dangerLights = FindObjectsByType<DangerLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var dl in dangerLights)
            {
                if (dl != null && Vector3.Distance(playerPos, dl.transform.position) <= 28f)
                {
                    var marker = CreateWorldMarker(dl.transform, new Color(1.0f, 0.12f, 0.18f, 0.95f), "[RED TRAP]", 1.2f);
                    activeMarkers.Add(marker);
                }
            }

            // 5. Yellow Trap / Scanner Hazards (TrapLight)
            var trapLights = FindObjectsByType<TrapLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var tl in trapLights)
            {
                if (tl != null && Vector3.Distance(playerPos, tl.transform.position) <= 28f)
                {
                    var marker = CreateWorldMarker(tl.transform, new Color(1.0f, 0.85f, 0.08f, 0.95f), "[SCANNER TRAP]", 1.2f);
                    activeMarkers.Add(marker);
                }
            }

            // 6. Sector Power Switches (Unpowered Breakers)
            var switches = FindObjectsByType<StealMan.Environment.SectorPowerSwitch>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var sw in switches)
            {
                if (sw != null && !sw.IsPowered && Vector3.Distance(playerPos, sw.transform.position) <= 30f)
                {
                    var marker = CreateWorldMarker(sw.transform, new Color(0.1f, 0.95f, 1.0f, 0.95f), "[BREAKER]", 1.4f);
                    activeMarkers.Add(marker);
                }
            }
        }

        private InstinctWorldMarker CreateWorldMarker(Transform parentTarget, Color color, string label, float yOffset)
        {
            GameObject markerObj = new GameObject($"InstinctMarker_{label}");
            var marker = markerObj.AddComponent<InstinctWorldMarker>();
            marker.Initialize(parentTarget, color, label, yOffset);
            return marker;
        }

        private void UpdateInstinctHighlights()
        {
            if (Time.unscaledTime > nextMarkerScanTime)
            {
                nextMarkerScanTime = Time.unscaledTime + 0.8f;
                ScanAndBuildInstinctMarkers();
            }

            for (int i = activeMarkers.Count - 1; i >= 0; i--)
            {
                if (activeMarkers[i] == null || activeMarkers[i].Target == null)
                {
                    if (activeMarkers[i] != null) Destroy(activeMarkers[i].gameObject);
                    activeMarkers.RemoveAt(i);
                }
            }

            UpdatePredictivePatrolRibbons();
        }

        private void UpdatePredictivePatrolRibbons()
        {
            if (ribbonMaterial == null)
            {
                ribbonMaterial = new Material(Shader.Find("Sprites/Default"));
                ribbonMaterial.name = "InstinctPatrolRibbonMat";
            }

            int used = 0;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 playerPos = transform.position;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);

            for (int i = 0; i < guards.Count && used < 8; i++)
            {
                var g = guards[i];
                if (g == null || !g.IsActive || g.Brain == null) continue;
                if (Vector3.Distance(playerPos, g.transform.position) > 26f) continue;

                if (g.Brain.TryGetPredictiveRoute(routeBuffer, out int cornerCount) && cornerCount >= 2)
                {
                    LineRenderer lr = EnsurePatrolRibbon(used);
                    lr.enabled = true;
                    lr.positionCount = cornerCount;
                    for (int c = 0; c < cornerCount; c++)
                    {
                        lr.SetPosition(c, routeBuffer[c]);
                    }
                    lr.startColor = new Color(1f, 0.72f, 0.14f, 0.85f * pulse);
                    lr.endColor = new Color(1f, 0.45f, 0.08f, 0.08f);
                    used++;
                }
            }

            for (int i = used; i < patrolRibbons.Count; i++)
            {
                if (patrolRibbons[i] != null) patrolRibbons[i].enabled = false;
            }
        }

        private LineRenderer EnsurePatrolRibbon(int idx)
        {
            while (patrolRibbons.Count <= idx)
            {
                var go = new GameObject($"InstinctPatrolRibbon_{patrolRibbons.Count}");
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = ribbonMaterial;
                lr.useWorldSpace = true;
                lr.startWidth = 0.075f;
                lr.endWidth = 0.03f;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                patrolRibbons.Add(lr);
            }
            return patrolRibbons[idx];
        }

        private void ClearInstinctMarkers()
        {
            foreach (var m in activeMarkers)
            {
                if (m != null) Destroy(m.gameObject);
            }
            activeMarkers.Clear();

            for (int i = 0; i < patrolRibbons.Count; i++)
            {
                if (patrolRibbons[i] != null) Destroy(patrolRibbons[i].gameObject);
            }
            patrolRibbons.Clear();
        }

        #endregion
    }

    /// <summary>
    /// Lightweight world-space billboard marker displaying tactical Hitman-style Instinct icons
    /// with pulsing alpha/scale without requiring expensive URP render passes.
    /// </summary>
    public class InstinctWorldMarker : MonoBehaviour
    {
        public Transform Target { get; private set; }
        private float verticalOffset;
        private TMPro.TextMeshPro textMesh;
        private Color baseColor;

        public void Initialize(Transform target, Color color, string label, float yOffset)
        {
            Target = target;
            baseColor = color;
            verticalOffset = yOffset;

            textMesh = gameObject.AddComponent<TMPro.TextMeshPro>();
            textMesh.text = label;
            textMesh.fontSize = 3.6f;
            textMesh.fontStyle = TMPro.FontStyles.Bold;
            textMesh.alignment = TMPro.TextAlignmentOptions.Center;
            textMesh.color = color;
            textMesh.raycastTarget = false;
            if (textMesh.fontSharedMaterial != null)
            {
                textMesh.fontMaterial.renderQueue = 4000; // Overlay render queue
            }
            if (textMesh.renderer != null)
            {
                textMesh.renderer.sortingOrder = 50;
            }

            transform.position = target.position + Vector3.up * verticalOffset;
        }

        private void LateUpdate()
        {
            if (Target == null) return;

            transform.position = Target.position + Vector3.up * verticalOffset;

            // Billboard towards main camera
            var cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }

            // Pulse effect using unscaled time
            float pulse = 0.82f + (0.18f * Mathf.Sin(Time.unscaledTime * 7.5f));
            transform.localScale = Vector3.one * pulse;
            if (textMesh != null)
            {
                textMesh.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * pulse);
            }
        }
    }
}
