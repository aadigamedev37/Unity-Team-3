using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using StealMan.Combat;

namespace StealMan.UI
{
    /// <summary>
    /// Tactile 0.91x pointer down scale feedback + subtle spring pulse + haptic micro-feedback.
    /// </summary>
    public class TactileButtonFeedback : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        private Vector3 baseScale = Vector3.one;
        private Coroutine pulseRoutine;
        private Image buttonImage;
        private Color baseColor = Color.white;

        private void Awake()
        {
            baseScale = transform.localScale;
            buttonImage = GetComponent<Image>();
            if (buttonImage != null) baseColor = buttonImage.color;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            transform.localScale = baseScale * 0.91f;
            if (buttonImage != null)
            {
                baseColor = buttonImage.color;
                buttonImage.color = Color.Lerp(baseColor, new Color(0.4f, 1f, 1f, 1f), 0.35f);
            }
            StealMan.Core.MobileHaptics.TriggerHaptic();
        }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            if (gameObject.activeInHierarchy)
            {
                pulseRoutine = StartCoroutine(ReleaseSpringPulse());
            }
            else
            {
                transform.localScale = baseScale;
                if (buttonImage != null) buttonImage.color = baseColor;
            }
        }

        private System.Collections.IEnumerator ReleaseSpringPulse()
        {
            float elapsed = 0f;
            float duration = 0.16f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / duration;
                float s = 1.0f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                transform.localScale = baseScale * s;
                if (buttonImage != null)
                {
                    buttonImage.color = Color.Lerp(new Color(0.4f, 1f, 1f, 1f), baseColor, t);
                }
                yield return null;
            }
            transform.localScale = baseScale;
            if (buttonImage != null) buttonImage.color = baseColor;
            pulseRoutine = null;
        }

        private void OnDisable()
        {
            if (pulseRoutine != null) { StopCoroutine(pulseRoutine); pulseRoutine = null; }
            transform.localScale = baseScale;
            if (buttonImage != null) buttonImage.color = baseColor;
        }
    }

    /// <summary>
    /// Safe area adapter ensuring HUD anchors never clip behind notches or device edges.
    /// </summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        private Rect lastSafeArea = Rect.zero;
        private Vector2Int lastScreenSize = Vector2Int.zero;
        private RectTransform rectTransform;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void Update()
        {
            if (Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y || Screen.safeArea != lastSafeArea)
            {
                ApplySafeArea();
            }
        }

        public void ApplySafeArea()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            Rect safeArea = Screen.safeArea;
            lastSafeArea = safeArea;
            lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;

            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// AAA Mobile Combat HUD:
    /// - High-tech Biometric Vitality Gauge with hud_health_frame + hud_health_fill
    /// - Focus / Instinct gauge with hud_focus_frame + hud_focus_fill
    /// - Digital ammunition capsule display with hud_ammo_panel
    /// - Center reticle with hud_crosshair, hud_hitmarker, and hud_damage_arc
    /// - Ergonomic bottom-right combat cluster with AAA transparent PNG buttons:
    ///   btn_fire, btn_aim, btn_reload, btn_crouch, btn_jump, btn_silencer, btn_focus, btn_steal
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [Header("Canvas & Root")]
        [SerializeField] private Canvas combatCanvas;
        public Canvas CombatCanvas => combatCanvas;
        public Transform SafeAreaRoot => safeAreaRoot;

        [Header("Biometric Vitality UI (Top-Left)")]
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text statusBadgeText;

        [Header("Focus / Instinct UI (Top-Left)")]
        [SerializeField] private Slider focusSlider;
        [SerializeField] private Image focusFillImage;
        [SerializeField] private TMP_Text focusText;
        [SerializeField] private TMP_Text focusBadgeText;

        [Header("Tactical Ammo UI (Bottom-Right)")]
        [SerializeField] private RectTransform ammoPlateRoot;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text reloadPromptText;

        [Header("Reticle & Center Feedback")]
        [SerializeField] private RectTransform reticleRoot;
        [SerializeField] private Image crosshairImage;
        [SerializeField] private CanvasGroup hitMarkerGroup;
        [SerializeField] private Image hitMarkerImage;
        [SerializeField] private RectTransform damageIndicatorRoot;
        [SerializeField] private CanvasGroup damageIndicatorGroup;
        [SerializeField] private Image damageArcImage;

        [Header("Screen Vignettes")]
        [SerializeField] private Image damageFlashVignette;
        [SerializeField] private Image instinctVignette;

        [Header("Mobile Combat Controls (Bottom-Right Arc)")]
        [SerializeField] private Button mobileFireButton;
        [SerializeField] private Button mobileAimButton;
        [SerializeField] private Button mobileReloadButton;
        [SerializeField] private Button mobileCrouchButton;
        [SerializeField] private Button mobileJumpButton;
        [SerializeField] private Button mobileSprintButton;
        [SerializeField] private Button mobileDetachButton;
        [SerializeField] private Button mobileSilencerButton;
        [SerializeField] private Button mobileFocusButton;
        [SerializeField] private Button mobileStealButton;
        [SerializeField] private Button mobileStrikeButton;
        [SerializeField] private Button mobileFlashlightButton;
        [SerializeField] private Button pauseButton;

        public Button MobileFireButton => mobileFireButton;
        public Button MobileAimButton => mobileAimButton;
        public Button MobileReloadButton => mobileReloadButton;
        public Button MobileCrouchButton => mobileCrouchButton;
        public Button MobileJumpButton => mobileJumpButton;
        public Button MobileSprintButton => mobileSprintButton;
        public Button MobileDetachButton => mobileDetachButton;
        public Button MobileSilencerButton => mobileSilencerButton;
        public Button MobileFocusButton => mobileFocusButton;
        public Button MobileStealButton => mobileStealButton;
        public Button MobileStrikeButton => mobileStrikeButton;
        public Button MobileFlashlightButton => mobileFlashlightButton;
        public Button PauseButton => pauseButton ?? combatCanvas?.transform.Find("PauseButton")?.GetComponent<Button>();

        private Image aimBtnImage;
        private Image crouchBtnImage;
        private Image sprintBtnImage;
        private Image detachBtnImage;
        private Image silencerBtnImage;
        private Image focusBtnImage;
        private Transform safeAreaRoot;
        private Image stealBtnImage;
        private Image strikeBtnImage;
        private Image flashlightBtnImage;
        private TMPro.TMP_Text strikeLabelText;
        private TMPro.TMP_Text stealLabelText;
        private TMPro.TMP_Text tetherWarningText;

        public static CombatHUD Instance { get; private set; }

        private PlayerController playerController;
        private FocusAbilityController focusAbilityController;
        private PlayerWeapon playerWeapon;
        private PlayerMeleeCombat playerMeleeCombat;
        private PlayerShadowStateMachine stateMachine;
        private StealInteractor stealInteractor;
        private ContextualActionButton contextualActionButton;
        private Camera mainCamera;

        private Coroutine hitMarkerRoutine;
        private Coroutine damageFlashRoutine;
        private Coroutine damageIndicatorRoutine;

        private Color colorNominal = new Color(0.0f, 0.95f, 0.65f, 1.0f); // Emerald Cyan
        private Color colorCaution = new Color(1.0f, 0.70f, 0.10f, 1.0f); // Tactical Amber
        private Color colorCritical = new Color(1.0f, 0.15f, 0.25f, 1.0f); // Crimson Red

        public static Sprite LoadHudSprite(string spriteName)
        {
            var res = Resources.Load<Sprite>($"StealMan_HUD/{spriteName}");
            if (res != null) return res;
            res = Resources.Load<Sprite>($"UI/StealMan_HUD/{spriteName}");
            if (res != null) return res;
#if UNITY_EDITOR
            var s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/StealMan_HUD/{spriteName}.png");
            if (s != null) return s;
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/UI/StealMan_HUD/{spriteName}.png");
            if (s != null) return s;
#endif
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedStatic;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoadedStatic;
            EnsureCombatHUDForScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        private static void OnSceneLoadedStatic(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            EnsureCombatHUDForScene(scene);
        }

        public static void EnsureCombatHUDForScene(UnityEngine.SceneManagement.Scene scene)
        {
            bool isMenu = scene.name == "MainMenu" || scene.name == "LevelSelect";
            if (isMenu)
            {
                if (Instance != null)
                {
                    Instance.SetVisible(false);
                }
                return;
            }

            // In gameplay scenes (L01 through L10)
            if (Instance == null)
            {
                var existing = FindAnyObjectByType<CombatHUD>(FindObjectsInactive.Include);
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    var hudObj = new GameObject("CombatHUD");
                    Instance = hudObj.AddComponent<CombatHUD>();
                }
            }

            if (Instance != null)
            {
                Instance.EnsureCanvasAndElements();
                Instance.SetVisible(true);
                Instance.RebindToCurrentScene();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            EnsureCanvasAndElements();

            if (Application.isPlaying && combatCanvas != null)
            {
                DontDestroyOnLoad(combatCanvas.gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetVisible(bool visible)
        {
            if (combatCanvas != null)
            {
                combatCanvas.enabled = visible;
                combatCanvas.gameObject.SetActive(visible);
            }
            if (safeAreaRoot != null)
            {
                safeAreaRoot.gameObject.SetActive(visible);
                var cg = safeAreaRoot.GetComponent<CanvasGroup>();
                if (cg == null) cg = safeAreaRoot.gameObject.AddComponent<CanvasGroup>();
                float op = (Mohit.MetaSystems.SettingsManager.Instance != null) ? Mohit.MetaSystems.SettingsManager.Instance.HudOpacity : 1.0f;
                cg.alpha = visible ? Mathf.Clamp(op, 0.4f, 1.0f) : 0f;
                cg.interactable = visible;
                cg.blocksRaycasts = visible;
            }
        }

        public void RebindToCurrentScene()
        {
            mainCamera = Camera.main;

            // 1. Force full visibility and interactability
            SetVisible(true);

            // 2. Clear out any stray faders or blockers
            var fader = GameObject.Find("CinematicFaderCanvas");
            if (fader != null)
            {
                var faderGroup = fader.GetComponent<CanvasGroup>();
                if (faderGroup != null)
                {
                    faderGroup.alpha = 0f;
                    faderGroup.blocksRaycasts = false;
                }
            }

            // 3. Ensure exactly ONE active EventSystem in the new scene
            EnsureSingleEventSystem();

            // 4. Resolve dependencies from newly loaded scene
            playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (playerController != null)
            {
                playerController.enabled = true;
                playerController.Unfreeze();
            }
            playerWeapon = FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);
            playerMeleeCombat = FindAnyObjectByType<PlayerMeleeCombat>(FindObjectsInactive.Include);
            focusAbilityController = FindAnyObjectByType<FocusAbilityController>(FindObjectsInactive.Include);
            stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
            stealInteractor = StealInteractor.Instance ?? FindAnyObjectByType<StealInteractor>(FindObjectsInactive.Include);
            contextualActionButton = FindAnyObjectByType<ContextualActionButton>(FindObjectsInactive.Include);

            // Re-wire all buttons for the newly loaded scene
            WireAllButtons();

            // 5. Rebind VirtualJoystick & TouchLookPad
            if (combatCanvas != null)
            {
                var vj = combatCanvas.GetComponentInChildren<VirtualJoystick>(true);
                if (vj != null)
                {
                    vj.gameObject.SetActive(true);
                    vj.ResetJoystick();
                    var isys = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
                    if (isys != null)
                    {
                        isys.RegisterVirtualJoystick(vj);
                    }
                }

                var pad = combatCanvas.GetComponentInChildren<StealMan.TouchControls.TouchLookPad>(true);
                if (pad != null)
                {
                    pad.gameObject.SetActive(true);
                    pad.ResetPointer();
                }
            }

            // 6. Refresh health, focus, and weapon UI
            var health = FindAnyObjectByType<PlayerHealth>();
            if (health != null)
            {
                HandleHealthChanged(health.CurrentHealth, health.MaxHealth);
            }
            else
            {
                HandleHealthChanged(100f, 100f);
            }

            if (focusAbilityController != null)
            {
                HandleFocusChanged(focusAbilityController.CurrentFocus, focusAbilityController.MaxFocus);
                HandleFocusStateChanged(focusAbilityController.IsFocusActive);
            }
            else
            {
                HandleFocusChanged(100f, 100f);
                HandleFocusStateChanged(false);
            }

            UpdateSilencerVisuals(playerWeapon != null && playerWeapon.IsSuppressed);
            UpdateCrouchVisuals(playerController != null && playerController.IsCrouching);
            UpdateWeaponVisibility();
            UpdateStealButtonVisibility();
            UpdateStrikeButtonVisibility();
            UpdateFlashlightButtonVisibility();
            UpdateStrikeButtonVisibility();

            // 7. Re-wire Pause Button for newly loaded scene
            WirePauseButton();

            // 8. Reset timeScale if needed
            if (Time.timeScale == 0f && (StealMan.Core.GameManager.Instance == null || !StealMan.Core.GameManager.Instance.IsPaused))
            {
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        public static void EnsureSingleEventSystem()
        {
            var allES = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (allES == null || allES.Length == 0)
            {
                var esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(esObj);
                }
            }
            else if (allES.Length > 1)
            {
                EventSystem primary = null;
                for (int i = 0; i < allES.Length; i++)
                {
                    if (allES[i] != null && allES[i].isActiveAndEnabled && primary == null)
                    {
                        primary = allES[i];
                        continue;
                    }

                    if (allES[i] != null && allES[i] != primary)
                    {
                        if (Application.isPlaying)
                            Destroy(allES[i].gameObject);
                        else
                            DestroyImmediate(allES[i].gameObject);
                    }
                }
            }
        }

        public void WireAllButtons()
        {
            // 1. Mobile Fire (executes Point-Shooting volley if targets are marked)
            if (mobileFireButton != null)
            {
                mobileFireButton.onClick.RemoveAllListeners();
                mobileFireButton.onClick.AddListener(() =>
                {
                    if (PointShootingController.Instance != null && PointShootingController.Instance.TryExecuteMarkedVolley())
                        return;
                    ResolvePlayerWeapon();
                    if (playerWeapon != null) playerWeapon.TryFire();
                });
            }

            // 2. Mobile Jump
            if (mobileJumpButton != null)
            {
                mobileJumpButton.onClick.RemoveAllListeners();
                mobileJumpButton.onClick.AddListener(() =>
                {
                    if (playerController == null) playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                    if (playerController != null) playerController.Jump();
                });
            }

            // 3. Mobile Aim
            if (mobileAimButton != null)
            {
                mobileAimButton.onClick.RemoveAllListeners();
                mobileAimButton.onClick.AddListener(() =>
                {
                    ResolvePlayerWeapon();
                    if (playerWeapon != null)
                    {
                        playerWeapon.AimOverride = !playerWeapon.AimOverride;
                        UpdateAimVisuals(playerWeapon.AimOverride);
                    }
                });
            }

            // 4. Mobile Reload
            if (mobileReloadButton != null)
            {
                mobileReloadButton.onClick.RemoveAllListeners();
                mobileReloadButton.onClick.AddListener(() =>
                {
                    ResolvePlayerWeapon();
                    if (playerWeapon != null) playerWeapon.TryReload();
                });
            }

            // 5. Mobile Crouch
            if (mobileCrouchButton != null)
            {
                mobileCrouchButton.onClick.RemoveAllListeners();
                mobileCrouchButton.onClick.AddListener(() =>
                {
                    if (playerController == null) playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                    if (playerController != null)
                    {
                        playerController.ToggleCrouch();
                        UpdateCrouchVisuals(playerController.IsCrouching);
                        StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    }
                });
            }

            // 6. Mobile Detach / Shadow
            if (mobileDetachButton != null)
            {
                mobileDetachButton.onClick.RemoveAllListeners();
                mobileDetachButton.onClick.AddListener(() =>
                {
                    if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
                    if (stateMachine != null)
                    {
                        if (stateMachine.CurrentState == PlayerShadowState.Attached)
                            stateMachine.Detach();
                        else if (stateMachine.CurrentState == PlayerShadowState.Detached)
                            stateMachine.Recall();
                        else if (stateMachine.CurrentState == PlayerShadowState.Trapped)
                            stateMachine.Recover();
                        StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    }
                });
            }

            // 7. Mobile Steal / Restore
            if (mobileStealButton != null)
            {
                mobileStealButton.onClick.RemoveAllListeners();
                mobileStealButton.onClick.AddListener(() =>
                {
                    ExecuteStealOrRestore();
                });
            }

            // 8. Mobile Focus
            if (mobileFocusButton != null)
            {
                mobileFocusButton.onClick.RemoveAllListeners();
                mobileFocusButton.onClick.AddListener(() =>
                {
                    if (focusAbilityController == null) focusAbilityController = FindAnyObjectByType<FocusAbilityController>(FindObjectsInactive.Include);
                    if (focusAbilityController != null) focusAbilityController.ToggleFocus();
                });
            }

            // 9. Mobile Silencer
            if (mobileSilencerButton != null)
            {
                mobileSilencerButton.onClick.RemoveAllListeners();
                mobileSilencerButton.onClick.AddListener(() =>
                {
                    ResolvePlayerWeapon();
                    if (playerWeapon != null)
                    {
                        playerWeapon.IsSuppressed = !playerWeapon.IsSuppressed;
                        UpdateSilencerVisuals(playerWeapon.IsSuppressed);
                        StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    }
                });
            }

            // 9.5 Mobile CQC Strike
            if (mobileStrikeButton != null)
            {
                mobileStrikeButton.onClick.RemoveAllListeners();
                mobileStrikeButton.onClick.AddListener(() =>
                {
                    if (playerMeleeCombat == null) playerMeleeCombat = FindAnyObjectByType<PlayerMeleeCombat>(FindObjectsInactive.Include);
                    if (playerMeleeCombat != null) playerMeleeCombat.TryExecuteStrike();
                });
            }

            // 10. Pause Button
            WirePauseButton();
        }

        private void WirePauseButton()
        {
            if (combatCanvas == null) return;
            var pbObj = combatCanvas.transform.Find("PauseButton")?.gameObject;
            if (pbObj != null)
            {
                var pbBtn = pbObj.GetComponent<Button>();
                if (pbBtn != null)
                {
                    pauseButton = pbBtn;
                    pbBtn.onClick.RemoveAllListeners();
                    pbBtn.onClick.AddListener(() =>
                    {
                        var pmm = FindAnyObjectByType<Mohit.MetaSystems.PauseMenuManager>(FindObjectsInactive.Include);
                        if (pmm != null) pmm.TogglePause();
                        else if (StealMan.Core.GameManager.Instance != null) StealMan.Core.GameManager.Instance.TogglePause();
                    });
                }
            }
        }

        public bool ExecuteStealOrRestore()
        {
            if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
            if (stateMachine != null && stateMachine.CurrentState != PlayerShadowState.Detached)
            {
                Debug.LogWarning("[CombatHUD] Cannot steal in Human form. Human body cannot steal.");
                return false;
            }

            if (stealInteractor == null)
            {
                stealInteractor = StealInteractor.Instance ?? FindAnyObjectByType<StealInteractor>(FindObjectsInactive.Include);
            }

            bool success = false;
            if (stealInteractor != null)
            {
                success = stealInteractor.ExecuteStealOrRestore();
            }

            if (!success)
            {
                success = DirectShadowStealOrRestore();
            }

            if (success)
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                StealMan.Core.MobileHaptics.TriggerHaptic();
            }
            return success;
        }

        private bool DirectShadowStealOrRestore()
        {
            Transform shadowT = null;
            var sma = FindAnyObjectByType<ShadowMovementAdapter>(FindObjectsInactive.Include);
            if (sma != null && sma.gameObject.activeInHierarchy) shadowT = sma.transform;
            else
            {
                var sm = FindAnyObjectByType<ShadowManager>(FindObjectsInactive.Include);
                if (sm != null && sm.shadow != null && sm.shadow.activeInHierarchy) shadowT = sm.shadow.transform;
            }

            if (shadowT == null)
            {
                var shadowObj = GameObject.Find("AuthoritativeShadow") ?? GameObject.Find("Shadow");
                if (shadowObj != null && shadowObj.activeInHierarchy) shadowT = shadowObj.transform;
            }

            if (shadowT == null) return false;

            Vector3 pos = shadowT.position;
            var allStealables = FindObjectsByType<StealableBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            StealableBase closest = null;
            float closestDist = 5.0f;

            foreach (var s in allStealables)
            {
                if (s == null) continue;
                float d = Vector3.Distance(pos, s.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    closest = s;
                }
            }

            if (closest != null)
            {
                if (closest.CanSteal())
                {
                    closest.Steal();
                    sma?.TriggerSteal();
                    return true;
                }
                else if (!closest.IsSolid)
                {
                    closest.Restore();
                    sma?.TriggerSteal();
                    return true;
                }
            }

            return false;
        }

        private void OnEnable()
        {
            PlayerHealth.OnPlayerHealthChanged += HandleHealthChanged;
            PlayerHealth.OnPlayerDamaged += HandlePlayerDamaged;
            PlayerWeapon.OnAmmoChanged += HandleAmmoChanged;
            PlayerWeapon.OnWeaponFired += HandleWeaponFired;
            PlayerWeapon.OnReloadStarted += HandleReloadStarted;
            PlayerWeapon.OnReloadCompleted += HandleReloadCompleted;
            PlayerWeapon.OnTargetHit += HandleTargetHit;
            PlayerWeapon.OnSuppressionChanged += UpdateSilencerVisuals;
            FocusAbilityController.OnFocusChanged += HandleFocusChanged;
            FocusAbilityController.OnFocusStateChanged += HandleFocusStateChanged;
        }

        private void OnDisable()
        {
            PlayerHealth.OnPlayerHealthChanged -= HandleHealthChanged;
            PlayerHealth.OnPlayerDamaged -= HandlePlayerDamaged;
            PlayerWeapon.OnAmmoChanged -= HandleAmmoChanged;
            PlayerWeapon.OnWeaponFired -= HandleWeaponFired;
            PlayerWeapon.OnReloadStarted -= HandleReloadStarted;
            PlayerWeapon.OnReloadCompleted -= HandleReloadCompleted;
            PlayerWeapon.OnTargetHit -= HandleTargetHit;
            PlayerWeapon.OnSuppressionChanged -= UpdateSilencerVisuals;
            FocusAbilityController.OnFocusChanged -= HandleFocusChanged;
            FocusAbilityController.OnFocusStateChanged -= HandleFocusStateChanged;
        }

        private void Start()
        {
            mainCamera = Camera.main;
            ResolveDependencies();

            var health = FindAnyObjectByType<PlayerHealth>();
            if (health != null)
            {
                HandleHealthChanged(health.CurrentHealth, health.MaxHealth);
            }

            if (focusAbilityController != null)
            {
                HandleFocusChanged(focusAbilityController.CurrentFocus, focusAbilityController.MaxFocus);
                HandleFocusStateChanged(focusAbilityController.IsFocusActive);
            }
            else
            {
                HandleFocusChanged(100f, 100f);
                HandleFocusStateChanged(false);
            }

            UpdateSilencerVisuals(playerWeapon != null && playerWeapon.IsSuppressed);
            UpdateCrouchVisuals(playerController != null && playerController.IsCrouching);
            UpdateWeaponVisibility();

            if (Mohit.MetaSystems.SettingsManager.Instance != null)
            {
                SetHudOpacity(Mohit.MetaSystems.SettingsManager.Instance.HudOpacity);
            }
        }

        private void ResolveDependencies()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (focusAbilityController == null)
                focusAbilityController = FindAnyObjectByType<FocusAbilityController>(FindObjectsInactive.Include);
            if (stateMachine == null)
                stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
            if (contextualActionButton == null)
                contextualActionButton = FindAnyObjectByType<ContextualActionButton>(FindObjectsInactive.Include);

            ResolvePlayerWeapon();
        }

        private void ResolvePlayerWeapon()
        {
            if (playerWeapon == null)
            {
                playerWeapon = FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);
            }
            if (playerMeleeCombat == null)
            {
                playerMeleeCombat = FindAnyObjectByType<PlayerMeleeCombat>(FindObjectsInactive.Include);
            }

            if (playerWeapon != null)
            {
                HandleAmmoChanged(playerWeapon.CurrentMagazine, playerWeapon.ReserveAmmo);
            }
        }

        public static bool ShowButtonLabels
        {
            get => PlayerPrefs.GetInt("ShowButtonLabels", 1) == 1;
            set
            {
                PlayerPrefs.SetInt("ShowButtonLabels", value ? 1 : 0);
                PlayerPrefs.Save();
                if (Instance != null)
                {
                    Instance.RefreshLabelVisibility();
                }
            }
        }

        public static void SetHudOpacity(float opacity)
        {
            if (Instance != null)
            {
                var target = Instance.safeAreaRoot != null ? Instance.safeAreaRoot.gameObject : Instance.gameObject;
                var cg = target.GetComponent<CanvasGroup>();
                if (cg == null) cg = target.AddComponent<CanvasGroup>();
                cg.alpha = Mathf.Clamp(opacity, 0.4f, 1.0f);
            }
        }

        private void Update()
        {
            ResolveDependencies();

            if (playerController != null)
            {
                UpdateCrouchVisuals(playerController.IsCrouching);
                UpdateSprintVisuals(playerController.IsSprinting);
            }

            if (detachBtnImage != null && stateMachine != null)
            {
                detachBtnImage.color = (stateMachine.CurrentState == PlayerShadowState.Detached) 
                    ? new Color(0.2f, 0.9f, 1f, 1f) 
                    : Color.white;
            }

            UpdateWeaponVisibility();
            UpdateStealButtonVisibility();
            UpdateStrikeButtonVisibility();
            UpdateFlashlightButtonVisibility();

            // Keyboard QA shortcuts for gestures
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (focusAbilityController == null)
                    focusAbilityController = FindAnyObjectByType<FocusAbilityController>(FindObjectsInactive.Include);
                if (focusAbilityController != null)
                    focusAbilityController.ToggleFocus();
            }
            if (Input.GetKeyDown(KeyCode.B))
            {
                ResolvePlayerWeapon();
                if (playerWeapon != null)
                {
                    playerWeapon.IsSuppressed = !playerWeapon.IsSuppressed;
                    UpdateSilencerVisuals(playerWeapon.IsSuppressed);
                    StealMan.Audio.EspionageAudio.PlayRadioChirp();
                }
            }
        }

        private void UpdateStealButtonVisibility()
        {
            if (mobileStealButton == null) return;
            if (stateMachine == null || !stateMachine.gameObject.activeInHierarchy)
            {
                stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
            }

            bool isDetached = stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Detached;

            var cg = mobileStealButton.GetComponent<CanvasGroup>();
            if (cg == null) cg = mobileStealButton.gameObject.AddComponent<CanvasGroup>();

            if (!isDetached)
            {
                cg.alpha = Mathf.MoveTowards(cg.alpha, 0f, Time.unscaledDeltaTime * 12f);
                cg.interactable = false;
                cg.blocksRaycasts = false;
                if (cg.alpha < 0.01f && mobileStealButton.gameObject.activeSelf)
                {
                    mobileStealButton.gameObject.SetActive(false);
                }
                return;
            }

            if (!mobileStealButton.gameObject.activeSelf)
            {
                mobileStealButton.gameObject.SetActive(true);
            }

            if (stealInteractor == null)
            {
                stealInteractor = StealInteractor.Instance ?? FindAnyObjectByType<StealInteractor>(FindObjectsInactive.Include);
            }

            bool canAction = false;
            bool isRestore = false;
            bool isVeil = false;
            if (stealInteractor != null)
            {
                canAction = stealInteractor.CanStealOrRestore;
                isVeil = stealInteractor.HasVeilTarget && !stealInteractor.HasStealTarget;
                isRestore = stealInteractor.HasRestoreTarget && !stealInteractor.HasStealTarget && !isVeil;
            }

            // Target alpha: 1.0f when near target/veil/restore, 0.65f in open space (Decoy Ping ready)
            float targetAlpha = canAction ? 1.0f : 0.65f;
            cg.alpha = Mathf.MoveTowards(cg.alpha, targetAlpha, Time.unscaledDeltaTime * 8f);
            cg.interactable = true;
            cg.blocksRaycasts = true;

            if (stealBtnImage != null)
            {
                stealBtnImage.raycastTarget = true;
                stealBtnImage.color = canAction 
                    ? (isVeil ? new Color(0.55f, 0.92f, 1f, 1f) : (isRestore ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0f, 0.95f, 1f, 1f)))
                    : new Color(0.45f, 0.78f, 0.92f, 0.78f);
            }

            if (stealLabelText != null)
            {
                stealLabelText.text = isVeil ? "VEIL" : (isRestore ? "RESTORE" : (canAction ? "STEAL" : "PING"));
            }

            if (canAction)
            {
                float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 5f) * 0.08f;
                mobileStealButton.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
            else
            {
                mobileStealButton.transform.localScale = Vector3.one;
            }
        }

        private void UpdateStrikeButtonVisibility()
        {
            if (mobileStrikeButton == null) return;

            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool isGuardLevel = !(sceneName.Contains("L01") || sceneName.Contains("L02") || sceneName == "MainMenu" || sceneName == "LevelSelect");
            bool isDetached = stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Detached;

            var cg = mobileStrikeButton.GetComponent<CanvasGroup>();
            if (cg == null) cg = mobileStrikeButton.gameObject.AddComponent<CanvasGroup>();

            if (!isGuardLevel || isDetached)
            {
                cg.alpha = Mathf.MoveTowards(cg.alpha, 0f, Time.unscaledDeltaTime * 12f);
                cg.interactable = false;
                cg.blocksRaycasts = false;
                if (cg.alpha < 0.01f && mobileStrikeButton.gameObject.activeSelf)
                {
                    mobileStrikeButton.gameObject.SetActive(false);
                }
                return;
            }

            if (!mobileStrikeButton.gameObject.activeSelf)
            {
                mobileStrikeButton.gameObject.SetActive(true);
            }

            if (playerMeleeCombat == null)
            {
                playerMeleeCombat = FindAnyObjectByType<PlayerMeleeCombat>(FindObjectsInactive.Include);
            }

            bool isCounter = false;
            bool isStealth = false;
            bool inRange = false;
            if (playerMeleeCombat != null)
            {
                isCounter = playerMeleeCombat.HasCounterTargetInRange(out _);
                inRange = isCounter || playerMeleeCombat.HasMeleeTargetInRange(out _, out isStealth);
            }
            bool unarmedCombat = playerWeapon == null || !playerWeapon.enabled;

            float targetAlpha = inRange ? 1.0f : (unarmedCombat ? 0.90f : 0.62f);
            cg.alpha = Mathf.MoveTowards(cg.alpha, targetAlpha, Time.unscaledDeltaTime * 8f);
            cg.interactable = true;
            cg.blocksRaycasts = true;

            if (strikeBtnImage != null)
            {
                strikeBtnImage.color = isCounter
                    ? new Color(1.0f, 0.22f, 0.26f, 1.0f)
                    : (inRange
                        ? (isStealth ? new Color(0.15f, 1.0f, 0.72f, 1.0f) : new Color(1.0f, 0.72f, 0.20f, 1.0f))
                        : new Color(0.85f, 0.92f, 0.98f, 0.90f));
            }

            if (strikeLabelText != null)
            {
                if (isCounter)
                    strikeLabelText.text = "COUNTER!";
                else if (inRange && isStealth && PlayerCoverSystem.Instance != null && PlayerCoverSystem.Instance.AmbushTarget != null)
                    strikeLabelText.text = "AMBUSH";
                else if (inRange && isStealth)
                    strikeLabelText.text = "SUBDUE";
                else if (inRange && playerMeleeCombat != null && playerMeleeCombat.ComboStep > 0)
                    strikeLabelText.text = playerMeleeCombat.ComboStep == 2 ? "FINISHER" : "COMBO";
                else
                    strikeLabelText.text = "STRIKE";
            }

            if (inRange)
            {
                float pulseSpeed = isCounter ? 13f : 5.5f;
                float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * (isCounter ? 0.14f : 0.07f);
                mobileStrikeButton.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
            else
            {
                mobileStrikeButton.transform.localScale = Vector3.one;
            }
        }

        private void UpdateWeaponVisibility()
        {
            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool isUnarmedTutorial = sceneName.Contains("L01") || sceneName.Contains("L02") || sceneName.Contains("L03");
            bool isDetached = stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Detached;
            bool hasWeapon = !isUnarmedTutorial && !isDetached && playerWeapon != null && playerWeapon.gameObject.activeInHierarchy && playerWeapon.enabled;

            float targetAlpha = hasWeapon ? 1.0f : 0.0f;
            float dt = Time.unscaledDeltaTime * 7f;

            SetButtonFade(mobileFireButton, targetAlpha, dt);
            SetButtonFade(mobileAimButton, targetAlpha, dt);
            SetButtonFade(mobileReloadButton, targetAlpha, dt);
            SetButtonFade(mobileSilencerButton, targetAlpha, dt);
            if (ammoPlateRoot != null) SetTransformFade(ammoPlateRoot, targetAlpha, dt);
            if (reticleRoot != null) SetTransformFade(reticleRoot, targetAlpha, dt);
        }

        private void UpdateFlashlightButtonVisibility()
        {
            if (mobileFlashlightButton == null) return;
            bool isDetached = stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Detached;
            bool hasDarkContext = StealMan.Environment.VisibilityProfile.IsDarkEnvironmentActive ||
                                  StealMan.Environment.SectorPowerSwitch.IsSectorBlackoutActive ||
                                  FindAnyObjectByType<StealMan.Environment.SectorPowerSwitch>(FindObjectsInactive.Include) != null;

            bool shouldShow = hasDarkContext && !isDetached;
            var cg = mobileFlashlightButton.GetComponent<CanvasGroup>();
            if (cg == null) cg = mobileFlashlightButton.gameObject.AddComponent<CanvasGroup>();

            cg.alpha = Mathf.MoveTowards(cg.alpha, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            cg.interactable = cg.alpha > 0.1f;
            cg.blocksRaycasts = cg.alpha > 0.1f;

            if (!shouldShow && cg.alpha < 0.01f && mobileFlashlightButton.gameObject.activeSelf)
                mobileFlashlightButton.gameObject.SetActive(false);
            else if (shouldShow && !mobileFlashlightButton.gameObject.activeSelf)
                mobileFlashlightButton.gameObject.SetActive(true);

            if (flashlightBtnImage != null)
            {
                var fl = StealMan.Lighting.PlayerFlashlight.Instance;
                bool active = fl != null && fl.IsFlashlightActive;
                flashlightBtnImage.color = active
                    ? new Color(1.0f, 0.88f, 0.35f, 1f)
                    : new Color(0.75f, 0.85f, 0.92f, 0.88f);
            }

            if (tetherWarningText != null)
            {
                var walk = ShadowWalkAbility.Instance;
                var twRoot = tetherWarningText.transform.parent != null ? tetherWarningText.transform.parent.gameObject : tetherWarningText.gameObject;
                if (isDetached && walk != null)
                {
                    float norm = walk.NormalizedLeashDistance;
                    float curDist = norm * walk.MaxLeashLength;
                    bool warn = norm >= 0.78f;
                    twRoot.SetActive(true);
                    tetherWarningText.text = warn
                        ? $"<color=#FF7744>TETHER LEASH LIMIT: {curDist:F1}m / {walk.MaxLeashLength:F0}m</color>"
                        : $"<color=#2AF4FF>SHADOW TETHER: {curDist:F1}m / {walk.MaxLeashLength:F0}m</color>";
                }
                else if (twRoot.activeSelf)
                {
                    twRoot.SetActive(false);
                }
            }
        }

        private void SetButtonFade(Button btn, float targetAlpha, float rate)
        {
            if (btn == null) return;
            CanvasGroup cg = btn.GetComponent<CanvasGroup>();
            if (cg == null) cg = btn.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = Mathf.MoveTowards(cg.alpha, targetAlpha, rate);
            cg.interactable = cg.alpha > 0.05f;
            cg.blocksRaycasts = cg.alpha > 0.05f;
        }

        private void SetTransformFade(RectTransform rt, float targetAlpha, float rate)
        {
            if (rt == null) return;
            CanvasGroup cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = Mathf.MoveTowards(cg.alpha, targetAlpha, rate);
            cg.interactable = cg.alpha > 0.05f;
            cg.blocksRaycasts = cg.alpha > 0.05f;
        }

        private void EnsureCanvasAndElements()
        {
            if (combatCanvas == null)
            {
                var gh = GameObject.Find("GameplayHUD_Mobile")?.GetComponent<Canvas>();
                if (gh != null)
                {
                    combatCanvas = gh;
                }
                else
                {
                    combatCanvas = GetComponentInParent<Canvas>();
                }

                if (combatCanvas == null)
                {
                    var existingCanvas = GameObject.Find("CombatHUDCanvas")?.GetComponent<Canvas>();
                    if (existingCanvas != null)
                    {
                        combatCanvas = existingCanvas;
                    }
                    else
                    {
                        var canvasObj = new GameObject("CombatHUDCanvas");
                        combatCanvas = canvasObj.AddComponent<Canvas>();
                        combatCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                        combatCanvas.sortingOrder = 500; // Above background/comms, below pause menu

                        var scaler = canvasObj.AddComponent<CanvasScaler>();
                        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                        scaler.referenceResolution = new Vector2(1920, 1080);
                        scaler.matchWidthOrHeight = 0.5f;

                        canvasObj.AddComponent<GraphicRaycaster>();
                    }
                }
            }

            if (combatCanvas != null)
            {
                combatCanvas.sortingOrder = 500;
            }

            // Ensure exactly ONE active EventSystem exists across all scenes (L01-L10)
            EnsureSingleEventSystem();

            var cs = combatCanvas.GetComponent<CanvasScaler>();
            if (cs != null)
            {
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920, 1080);
                cs.matchWidthOrHeight = 0.5f;
            }

            // Clean legacy generated children, preserving core HUD elements
            for (int i = combatCanvas.transform.childCount - 1; i >= 0; i--)
            {
                var c = combatCanvas.transform.GetChild(i);
                string n = c.name;
                if (n == "SprintButton" || n == "ContextualActionButton" || n == "M1_HUD" || n == "LevelHeader")
                {
                    c.gameObject.SetActive(false); // Hide legacy debug/sprint/contextual buttons in favor of AAA HUD
                    continue;
                }
                if (n == "VirtualJoystick" || n == "PauseButton" || n == "SafeAreaRoot" || n.EndsWith("Panel"))
                {
                    continue;
                }
                DestroyImmediate(c.gameObject);
            }

            // Safe Area Root to guarantee zero notch clipping
            Transform root = combatCanvas.transform.Find("SafeAreaRoot");
            if (root == null)
            {
                var saObj = new GameObject("SafeAreaRoot", typeof(RectTransform));
                saObj.transform.SetParent(combatCanvas.transform, false);
                var saRt = (RectTransform)saObj.transform;
                saRt.anchorMin = Vector2.zero;
                saRt.anchorMax = Vector2.one;
                saRt.offsetMin = Vector2.zero;
                saRt.offsetMax = Vector2.zero;
                saObj.AddComponent<SafeAreaFitter>();
                root = saObj.transform;
            }
            else
            {
                for (int i = root.childCount - 1; i >= 0; i--)
                {
                    DestroyImmediate(root.GetChild(i).gameObject);
                }
            }
            safeAreaRoot = root;
            if (safeAreaRoot.GetComponent<CanvasGroup>() == null) safeAreaRoot.gameObject.AddComponent<CanvasGroup>();

            // 0. Transparent Multi-Touch Safe TouchLookPad (Right 55% of screen, sibling 0 behind buttons)
            var padObj = new GameObject("TouchLookPad", typeof(RectTransform));
            padObj.transform.SetParent(root, false);
            padObj.transform.SetAsFirstSibling();
            var padRt = (RectTransform)padObj.transform;
            padRt.anchorMin = new Vector2(0.45f, 0f);
            padRt.anchorMax = new Vector2(1f, 1f);
            padRt.offsetMin = Vector2.zero;
            padRt.offsetMax = Vector2.zero;
            var padImg = padObj.AddComponent<Image>();
            padImg.color = Color.clear;
            padImg.raycastTarget = true;
            var lookPad = padObj.AddComponent<StealMan.TouchControls.TouchLookPad>();

            // Clean any stale external joysticks and ensure fresh VirtualJoystick on root
            var allOldJoysticks = FindObjectsByType<VirtualJoystick>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var oj in allOldJoysticks)
            {
                if (oj != null && !oj.transform.IsChildOf(combatCanvas.transform))
                {
                    DestroyImmediate(oj.gameObject);
                }
            }

            var existingJoy = root.Find("VirtualJoystick");
            if (existingJoy != null)
            {
                DestroyImmediate(existingJoy.gameObject);
            }
            BuildVirtualJoystick(root);

            // Wire Pause Button
            var pbObj = combatCanvas.transform.Find("PauseButton")?.gameObject;
            if (pbObj != null)
            {
                var pbBtn = pbObj.GetComponent<Button>();
                if (pbBtn != null)
                {
                    pbBtn.onClick.RemoveAllListeners();
                    pbBtn.onClick.AddListener(() =>
                    {
                        var pmm = FindAnyObjectByType<Mohit.MetaSystems.PauseMenuManager>(FindObjectsInactive.Include);
                        if (pmm != null) pmm.TogglePause();
                        else if (StealMan.Core.GameManager.Instance != null) StealMan.Core.GameManager.Instance.TogglePause();
                    });
                }
            }

            // Load AAA Sprites
            var healthFrameSprite = LoadHudSprite("hud_health_frame");
            var healthFillSprite = LoadHudSprite("hud_health_fill");
            var focusFrameSprite = LoadHudSprite("hud_focus_frame");
            var focusFillSprite = LoadHudSprite("hud_focus_fill");
            var ammoPanelSprite = LoadHudSprite("hud_ammo_panel");
            var crosshairSprite = LoadHudSprite("hud_crosshair");
            var hitmarkerSprite = LoadHudSprite("hud_hitmarker");
            var damageArcSprite = LoadHudSprite("hud_damage_arc");

            var btnFireSprite = LoadHudSprite("btn_fire");
            var btnAimSprite = LoadHudSprite("btn_aim");
            var btnReloadSprite = LoadHudSprite("btn_reload");
            var btnCrouchSprite = LoadHudSprite("btn_crouch");
            var btnJumpSprite = LoadHudSprite("btn_jump");
            var btnSprintSprite = LoadHudSprite("btn_sprint");
            var btnSilencerSprite = LoadHudSprite("btn_silencer");
            var btnFocusSprite = LoadHudSprite("btn_focus");
            var btnDetachSprite = LoadHudSprite("btn_detach");
            var btnStealSprite = LoadHudSprite("btn_steal");

            // 1. Biometric Vitality Plate (Top-Left)
            var hpPlate = new GameObject("HP_BiometricPlate", typeof(RectTransform));
            hpPlate.transform.SetParent(root, false);
            var hpRt = (RectTransform)hpPlate.transform;
            hpRt.anchorMin = hpRt.anchorMax = hpRt.pivot = new Vector2(0f, 1f);
            hpRt.anchoredPosition = new Vector2(24f, -36f);
            hpRt.sizeDelta = new Vector2(320f, 48f);

            var hpFrameImg = hpPlate.AddComponent<Image>();
            hpFrameImg.sprite = healthFrameSprite;
            hpFrameImg.type = Image.Type.Sliced;
            hpFrameImg.color = Color.white;
            hpFrameImg.raycastTarget = false;

            // Slider & Horizontal Fill
            var sliderObj = new GameObject("Slider", typeof(RectTransform));
            sliderObj.transform.SetParent(hpPlate.transform, false);
            var sRt = (RectTransform)sliderObj.transform;
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(14f, 6f);
            sRt.offsetMax = new Vector2(-14f, -6f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            var faRt = (RectTransform)fillArea.transform;
            faRt.anchorMin = Vector2.zero;
            faRt.anchorMax = Vector2.one;
            faRt.sizeDelta = Vector2.zero;

            var fillObj = new GameObject("Fill", typeof(RectTransform));
            fillObj.transform.SetParent(fillArea.transform, false);
            var fRt = (RectTransform)fillObj.transform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.sizeDelta = Vector2.zero;

            healthFillImage = fillObj.AddComponent<Image>();
            healthFillImage.sprite = healthFillSprite;
            healthFillImage.type = Image.Type.Filled;
            healthFillImage.fillMethod = Image.FillMethod.Horizontal;
            healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            healthFillImage.color = Color.white;
            healthFillImage.raycastTarget = false;

            healthSlider = sliderObj.AddComponent<Slider>();
            healthSlider.fillRect = fRt;
            healthSlider.minValue = 0f;
            healthSlider.maxValue = 100f;
            healthSlider.value = 100f;
            healthSlider.interactable = false;

            // Badge & HP Readout Text
            var badgeObj = new GameObject("StatusBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(hpPlate.transform, false);
            var bRt = (RectTransform)badgeObj.transform;
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0.6f, 1f);
            bRt.pivot = new Vector2(0f, 0f);
            bRt.anchoredPosition = new Vector2(14f, 2f);
            bRt.sizeDelta = new Vector2(180f, 16f);
            statusBadgeText = badgeObj.AddComponent<TextMeshProUGUI>();
            statusBadgeText.fontSize = 10.5f;
            statusBadgeText.fontStyle = FontStyles.Bold;
            statusBadgeText.color = new Color(0f, 0.95f, 1f, 0.95f);
            statusBadgeText.text = "AGENT // BIO-VITALITY";
            var sbShadow = badgeObj.AddComponent<Shadow>();
            sbShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            sbShadow.effectDistance = new Vector2(1f, -1f);

            var hpTxtObj = new GameObject("HP_Text", typeof(RectTransform));
            hpTxtObj.transform.SetParent(hpPlate.transform, false);
            var htRt = (RectTransform)hpTxtObj.transform;
            htRt.anchorMin = new Vector2(0.6f, 1f);
            htRt.anchorMax = new Vector2(1f, 1f);
            htRt.pivot = new Vector2(1f, 0f);
            htRt.anchoredPosition = new Vector2(-14f, 2f);
            htRt.sizeDelta = new Vector2(120f, 16f);
            healthText = hpTxtObj.AddComponent<TextMeshProUGUI>();
            healthText.alignment = TextAlignmentOptions.Right;
            healthText.fontSize = 11.5f;
            healthText.fontStyle = FontStyles.Bold;
            healthText.color = Color.white;
            healthText.text = "100 / 100 HP";
            var htShadow = hpTxtObj.AddComponent<Shadow>();
            htShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            htShadow.effectDistance = new Vector2(1f, -1f);

            // 2. Focus / Instinct Plate (Top-Left below Health)
            var focusPlate = new GameObject("Focus_InstinctPlate", typeof(RectTransform));
            focusPlate.transform.SetParent(root, false);
            var focPlateRt = (RectTransform)focusPlate.transform;
            focPlateRt.anchorMin = focPlateRt.anchorMax = focPlateRt.pivot = new Vector2(0f, 1f);
            focPlateRt.anchoredPosition = new Vector2(24f, -94f);
            focPlateRt.sizeDelta = new Vector2(260f, 32f);

            var focFrameImg = focusPlate.AddComponent<Image>();
            focFrameImg.sprite = focusFrameSprite;
            focFrameImg.type = Image.Type.Sliced;
            focFrameImg.color = Color.white;
            focFrameImg.raycastTarget = true;

            var focBtn = focusPlate.AddComponent<Button>();
            focBtn.targetGraphic = focFrameImg;
            mobileFocusButton = focBtn;
            focusBtnImage = focFrameImg;
            focBtn.onClick.AddListener(() =>
            {
                if (focusAbilityController == null)
                    focusAbilityController = FindAnyObjectByType<FocusAbilityController>(FindObjectsInactive.Include);
                if (focusAbilityController != null)
                    focusAbilityController.ToggleFocus();
            });

            var focSliderObj = new GameObject("Slider", typeof(RectTransform));
            focSliderObj.transform.SetParent(focusPlate.transform, false);
            var focsRt = (RectTransform)focSliderObj.transform;
            focsRt.anchorMin = Vector2.zero;
            focsRt.anchorMax = Vector2.one;
            focsRt.offsetMin = new Vector2(10f, 4f);
            focsRt.offsetMax = new Vector2(-10f, -4f);

            var focFillArea = new GameObject("Fill Area", typeof(RectTransform));
            focFillArea.transform.SetParent(focSliderObj.transform, false);
            var focFaRt = (RectTransform)focFillArea.transform;
            focFaRt.anchorMin = Vector2.zero;
            focFaRt.anchorMax = Vector2.one;
            focFaRt.sizeDelta = Vector2.zero;

            var focFillObj = new GameObject("Fill", typeof(RectTransform));
            focFillObj.transform.SetParent(focFillArea.transform, false);
            var focfRt = (RectTransform)focFillObj.transform;
            focfRt.anchorMin = Vector2.zero;
            focfRt.anchorMax = Vector2.one;
            focfRt.sizeDelta = Vector2.zero;

            focusFillImage = focFillObj.AddComponent<Image>();
            focusFillImage.sprite = focusFillSprite;
            focusFillImage.type = Image.Type.Filled;
            focusFillImage.fillMethod = Image.FillMethod.Horizontal;
            focusFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            focusFillImage.color = Color.white;
            focusFillImage.raycastTarget = false;

            focusSlider = focSliderObj.AddComponent<Slider>();
            focusSlider.fillRect = focfRt;
            focusSlider.minValue = 0f;
            focusSlider.maxValue = 100f;
            focusSlider.value = 100f;
            focusSlider.interactable = false;

            var focBadgeObj = new GameObject("StatusBadge", typeof(RectTransform));
            focBadgeObj.transform.SetParent(focusPlate.transform, false);
            var fcbRt = (RectTransform)focBadgeObj.transform;
            fcbRt.anchorMin = new Vector2(0f, 1f);
            fcbRt.anchorMax = new Vector2(0.6f, 1f);
            fcbRt.pivot = new Vector2(0f, 0f);
            fcbRt.anchoredPosition = new Vector2(10f, 1f);
            fcbRt.sizeDelta = new Vector2(140f, 14f);
            focusBadgeText = focBadgeObj.AddComponent<TextMeshProUGUI>();
            focusBadgeText.fontSize = 9.5f;
            focusBadgeText.fontStyle = FontStyles.Bold;
            focusBadgeText.color = new Color(0f, 0.8f, 1f, 0.95f);
            focusBadgeText.text = "FOCUS // INSTINCT";
            var fbShadow = focBadgeObj.AddComponent<Shadow>();
            fbShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            fbShadow.effectDistance = new Vector2(1f, -1f);

            var focTxtObj = new GameObject("Focus_Text", typeof(RectTransform));
            focTxtObj.transform.SetParent(focusPlate.transform, false);
            var fctRt = (RectTransform)focTxtObj.transform;
            fctRt.anchorMin = new Vector2(0.6f, 1f);
            fctRt.anchorMax = new Vector2(1f, 1f);
            fctRt.pivot = new Vector2(1f, 0f);
            fctRt.anchoredPosition = new Vector2(-10f, 1f);
            fctRt.sizeDelta = new Vector2(80f, 14f);
            focusText = focTxtObj.AddComponent<TextMeshProUGUI>();
            focusText.alignment = TextAlignmentOptions.Right;
            focusText.fontSize = 10.5f;
            focusText.fontStyle = FontStyles.Bold;
            focusText.color = Color.white;
            focusText.text = "100%";
            var ftShadow = focTxtObj.AddComponent<Shadow>();
            ftShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            ftShadow.effectDistance = new Vector2(1f, -1f);

            // 2.5 Compact Shadow Tether Readout (visible only while detached)
            var twBgObj = new GameObject("TetherWarningRoot", typeof(RectTransform));
            twBgObj.transform.SetParent(root, false);
            var twBgRt = (RectTransform)twBgObj.transform;
            twBgRt.anchorMin = twBgRt.anchorMax = twBgRt.pivot = new Vector2(0f, 1f);
            twBgRt.anchoredPosition = new Vector2(24f, -130f);
            twBgRt.sizeDelta = new Vector2(300f, 22f);
            var twBg = twBgObj.AddComponent<Image>();
            twBg.color = new Color(0.02f, 0.05f, 0.09f, 0.68f);
            twBg.raycastTarget = false;

            var twObj = new GameObject("TetherWarningText", typeof(RectTransform));
            twObj.transform.SetParent(twBgObj.transform, false);
            var twRt = (RectTransform)twObj.transform;
            twRt.anchorMin = Vector2.zero;
            twRt.anchorMax = Vector2.one;
            twRt.offsetMin = new Vector2(8f, 0f);
            twRt.offsetMax = new Vector2(-8f, 0f);
            tetherWarningText = twObj.AddComponent<TextMeshProUGUI>();
            tetherWarningText.alignment = TextAlignmentOptions.Left;
            tetherWarningText.fontSize = 11.5f;
            tetherWarningText.fontStyle = FontStyles.Bold;
            tetherWarningText.color = Color.white;
            tetherWarningText.raycastTarget = false;
            twBgObj.SetActive(false);

            // 3. Center Reticle with Crosshair Sprite
            var rObj = new GameObject("CombatReticle", typeof(RectTransform));
            rObj.transform.SetParent(root, false);
            reticleRoot = (RectTransform)rObj.transform;
            reticleRoot.anchorMin = reticleRoot.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRoot.sizeDelta = new Vector2(44f, 44f);

            crosshairImage = rObj.AddComponent<Image>();
            crosshairImage.sprite = crosshairSprite;
            crosshairImage.color = new Color(0.2f, 0.95f, 1f, 0.85f);
            crosshairImage.raycastTarget = false;

            // X-Hit Marker
            var hmObj = new GameObject("HitMarker", typeof(RectTransform));
            hmObj.transform.SetParent(reticleRoot, false);
            var hmRt = (RectTransform)hmObj.transform;
            hmRt.anchorMin = hmRt.anchorMax = new Vector2(0.5f, 0.5f);
            hmRt.sizeDelta = new Vector2(48f, 48f);

            hitMarkerGroup = hmObj.AddComponent<CanvasGroup>();
            hitMarkerGroup.alpha = 0f;
            hitMarkerGroup.blocksRaycasts = false;
            hitMarkerGroup.interactable = false;

            hitMarkerImage = hmObj.AddComponent<Image>();
            hitMarkerImage.sprite = hitmarkerSprite;
            hitMarkerImage.color = Color.white;
            hitMarkerImage.raycastTarget = false;

            // Directional Red Damage Indicator Arc
            var indObj = new GameObject("DirectionalDamageIndicator", typeof(RectTransform));
            indObj.transform.SetParent(root, false);
            damageIndicatorRoot = (RectTransform)indObj.transform;
            damageIndicatorRoot.anchorMin = damageIndicatorRoot.anchorMax = new Vector2(0.5f, 0.5f);
            damageIndicatorRoot.sizeDelta = new Vector2(280f, 280f);

            damageIndicatorGroup = indObj.AddComponent<CanvasGroup>();
            damageIndicatorGroup.alpha = 0f;
            damageIndicatorGroup.blocksRaycasts = false;
            damageIndicatorGroup.interactable = false;

            damageArcImage = indObj.AddComponent<Image>();
            damageArcImage.sprite = damageArcSprite;
            damageArcImage.color = new Color(1f, 0.15f, 0.2f, 0.9f);
            damageArcImage.raycastTarget = false;

            // Hitman: Absolution screen-space directional sightline detection wedges
            var sightArcs = GetComponent<StealthSightlineArcs>();
            if (sightArcs == null) sightArcs = gameObject.AddComponent<StealthSightlineArcs>();
            sightArcs.Initialize(root, damageArcSprite);

            // Vignettes
            var vigObj = new GameObject("DamageFlashVignette", typeof(RectTransform));
            vigObj.transform.SetParent(root, false);
            var vigRt = (RectTransform)vigObj.transform;
            vigRt.anchorMin = Vector2.zero;
            vigRt.anchorMax = Vector2.one;
            vigRt.sizeDelta = Vector2.zero;
            damageFlashVignette = vigObj.AddComponent<Image>();
            damageFlashVignette.sprite = GetOrCreateVignetteSprite();
            damageFlashVignette.color = new Color(1f, 0f, 0f, 0f);
            damageFlashVignette.raycastTarget = false;

            var instObj = new GameObject("InstinctVignette", typeof(RectTransform));
            instObj.transform.SetParent(root, false);
            var instRt = (RectTransform)instObj.transform;
            instRt.anchorMin = Vector2.zero;
            instRt.anchorMax = Vector2.one;
            instRt.sizeDelta = Vector2.zero;
            instinctVignette = instObj.AddComponent<Image>();
            instinctVignette.sprite = GetOrCreateVignetteSprite();
            instinctVignette.color = new Color(0f, 0f, 0f, 0f);
            instinctVignette.raycastTarget = false;

            // 4. Tactical Ammo Panel (Bottom-Right, Tap/Swipe toggles Suppressor)
            var ammoPlate = new GameObject("Ammo_Plate", typeof(RectTransform));
            ammoPlate.transform.SetParent(root, false);
            ammoPlateRoot = (RectTransform)ammoPlate.transform;
            ammoPlateRoot.anchorMin = ammoPlateRoot.anchorMax = ammoPlateRoot.pivot = new Vector2(1f, 0f);
            ammoPlateRoot.anchoredPosition = new Vector2(-80f, 440f);
            ammoPlateRoot.sizeDelta = new Vector2(160f, 48f);

            var aImg = ammoPlate.AddComponent<Image>();
            aImg.sprite = ammoPanelSprite;
            aImg.type = Image.Type.Sliced;
            aImg.color = Color.white;
            aImg.raycastTarget = true;

            var aBtn = ammoPlate.AddComponent<Button>();
            aBtn.targetGraphic = aImg;
            mobileSilencerButton = aBtn;
            silencerBtnImage = aImg;
            aBtn.onClick.AddListener(() =>
            {
                ResolvePlayerWeapon();
                if (playerWeapon != null)
                {
                    playerWeapon.IsSuppressed = !playerWeapon.IsSuppressed;
                    UpdateSilencerVisuals(playerWeapon.IsSuppressed);
                    StealMan.Audio.EspionageAudio.PlayRadioChirp();
                }
            });

            var aObj = new GameObject("AmmoText", typeof(RectTransform));
            aObj.transform.SetParent(ammoPlate.transform, false);
            var aRt = (RectTransform)aObj.transform;
            aRt.anchorMin = Vector2.zero;
            aRt.anchorMax = Vector2.one;
            aRt.sizeDelta = Vector2.zero;
            ammoText = aObj.AddComponent<TextMeshProUGUI>();
            ammoText.alignment = TextAlignmentOptions.Center;
            ammoText.fontSize = 17f;
            ammoText.fontStyle = FontStyles.Bold;
            ammoText.color = Color.white;
            ammoText.raycastTarget = false;
            ammoText.text = "<color=#00F0FF>12</color> / 48";

            var promptObj = new GameObject("ReloadPrompt", typeof(RectTransform));
            promptObj.transform.SetParent(ammoPlate.transform, false);
            var pRt = (RectTransform)promptObj.transform;
            pRt.anchorMin = new Vector2(0f, 1f);
            pRt.anchorMax = new Vector2(1f, 1f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(0f, 2f);
            pRt.sizeDelta = new Vector2(150f, 16f);
            reloadPromptText = promptObj.AddComponent<TextMeshProUGUI>();
            reloadPromptText.alignment = TextAlignmentOptions.Center;
            reloadPromptText.fontSize = 10.5f;
            reloadPromptText.fontStyle = FontStyles.Bold;
            reloadPromptText.color = colorCaution;
            reloadPromptText.raycastTarget = false;
            reloadPromptText.text = "<color=#FFAA11>[LOUD - TAP TO SUPPRESS]</color>";

            // 5. Ergonomic Mobile Combat Cluster (Enlarged for 6-inch phone screens)
            // Primary Fire: 170x170 at natural lower-right thumb rest
            mobileFireButton = CreateTactileButton(root, "MobileFireTrigger", btnFireSprite,
                new Vector2(-95f, 95f), new Vector2(170f, 170f), () =>
                {
                    if (PointShootingController.Instance != null && PointShootingController.Instance.TryExecuteMarkedVolley())
                        return;
                    ResolvePlayerWeapon();
                    if (playerWeapon != null) playerWeapon.TryFire();
                }, "FIRE");
            mobileFireButton.gameObject.AddComponent<StealMan.TouchControls.FireButtonLookDragHandler>();

            // Jump: 120x120 directly above Fire
            mobileJumpButton = CreateTactileButton(root, "MobileJumpTrigger", btnJumpSprite,
                new Vector2(-95f, 290f), new Vector2(120f, 120f), () =>
                {
                    if (playerController == null) playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                    if (playerController != null) playerController.Jump();
                }, "JUMP");

            // Aim: 135x135 upper-left of Fire
            mobileAimButton = CreateTactileButton(root, "MobileAimTrigger", btnAimSprite,
                new Vector2(-260f, 250f), new Vector2(135f, 135f), () =>
                {
                    ResolvePlayerWeapon();
                    if (playerWeapon != null)
                    {
                        playerWeapon.AimOverride = !playerWeapon.AimOverride;
                        UpdateAimVisuals(playerWeapon.AimOverride);
                    }
                }, "AIM");
            aimBtnImage = mobileAimButton.GetComponent<Image>();
            mobileAimButton.gameObject.AddComponent<StealMan.TouchControls.AimButtonLookDragHandler>();

            // Reload: 110x110 left of Fire
            mobileReloadButton = CreateTactileButton(root, "MobileReloadTrigger", btnReloadSprite,
                new Vector2(-270f, 95f), new Vector2(110f, 110f), () =>
                {
                    ResolvePlayerWeapon();
                    if (playerWeapon != null) playerWeapon.TryReload();
                }, "RELOAD");

            // Crouch: 120x120 lower-left of Reload
            mobileCrouchButton = CreateTactileButton(root, "MobileCrouchToggle", btnCrouchSprite,
                new Vector2(-420f, 90f), new Vector2(120f, 120f), () =>
                {
                    if (playerController == null) playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                    if (playerController != null)
                    {
                        playerController.ToggleCrouch();
                        UpdateCrouchVisuals(playerController.IsCrouching);
                        StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    }
                }, "CROUCH");
            crouchBtnImage = mobileCrouchButton.GetComponent<Image>();

            // Detach / Shadow: 135x135 in secondary upper-left zone
            mobileDetachButton = CreateTactileButton(root, "MobileDetachToggle", btnDetachSprite,
                new Vector2(-425f, 240f), new Vector2(135f, 135f), () =>
                {
                    if (stateMachine == null) stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);
                    if (stateMachine != null)
                    {
                        if (stateMachine.CurrentState == PlayerShadowState.Attached)
                            stateMachine.Detach();
                        else if (stateMachine.CurrentState == PlayerShadowState.Detached)
                            stateMachine.Recall();
                        else if (stateMachine.CurrentState == PlayerShadowState.Trapped)
                            stateMachine.Recover();
                        StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    }
                }, "SHADOW");
            detachBtnImage = mobileDetachButton.GetComponent<Image>();

            // Steal Trigger: 170x170 in primary right thumb zone when in Detached Shadow form
            mobileStealButton = CreateTactileButton(root, "MobileStealTrigger", btnStealSprite,
                new Vector2(-95f, 95f), new Vector2(170f, 170f), () =>
                {
                    ExecuteStealOrRestore();
                }, "STEAL");
            stealBtnImage = mobileStealButton.GetComponent<Image>();
            stealLabelText = mobileStealButton.transform.Find("MicroLabel")?.GetComponent<TextMeshProUGUI>();
            if (stealBtnImage != null) stealBtnImage.raycastTarget = true;
            mobileStealButton.gameObject.SetActive(false);

            // CQC Strike Trigger: 108x108 cleanly positioned above Aim & left of AmmoPlate
            mobileStrikeButton = CreateTactileButton(root, "MobileStrikeTrigger", GetOrCreateStrikeIconSprite(),
                new Vector2(-275f, 405f), new Vector2(108f, 108f), () =>
                {
                    if (playerMeleeCombat == null) playerMeleeCombat = FindAnyObjectByType<PlayerMeleeCombat>(FindObjectsInactive.Include);
                    if (playerMeleeCombat != null) playerMeleeCombat.TryExecuteStrike();
                }, "STRIKE");
            strikeBtnImage = mobileStrikeButton.GetComponent<Image>();
            strikeLabelText = mobileStrikeButton.transform.Find("MicroLabel")?.GetComponent<TextMeshProUGUI>();
            if (strikeBtnImage != null) strikeBtnImage.raycastTarget = true;

            // Flashlight Toggle: 102x102 cleanly left of Strike & above Detach (only shown in dark/blackout sectors)
            mobileFlashlightButton = CreateTactileButton(root, "MobileFlashlightToggle", GetOrCreateFlashlightIconSprite(),
                new Vector2(-425f, 395f), new Vector2(102f, 102f), () =>
                {
                    var fl = StealMan.Lighting.PlayerFlashlight.Instance;
                    if (fl == null)
                    {
                        var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                        if (p != null)
                        {
                            fl = p.GetComponent<StealMan.Lighting.PlayerFlashlight>();
                            if (fl == null) fl = p.AddComponent<StealMan.Lighting.PlayerFlashlight>();
                        }
                    }
                    if (fl != null)
                    {
                        fl.ToggleFlashlight();
                        StealMan.UI.EspionageHandlerHUD.PostUpdate(fl.IsFlashlightActive
                            ? "TACTICAL FLASHLIGHT ON // NORMAL GUARD SIGHT RANGE"
                            : "FLASHLIGHT OFF // STEALTH ADVANTAGE IN DARKNESS (-35% SIGHT CONE)");
                    }
                }, "LIGHT");
            flashlightBtnImage = mobileFlashlightButton.GetComponent<Image>();
            if (flashlightBtnImage != null) flashlightBtnImage.raycastTarget = true;
            mobileFlashlightButton.gameObject.SetActive(false);

            WireAllButtons();
        }

        private void BuildVirtualJoystick(Transform parent)
        {
            // Touch Zone: Generous multi-touch receiver covering the bottom-left screen (0% to 42% width, 0% to 70% height)
            var joyObj = new GameObject("VirtualJoystick", typeof(RectTransform));
            joyObj.transform.SetParent(parent, false);
            var joyRt = (RectTransform)joyObj.transform;
            joyRt.anchorMin = Vector2.zero;
            joyRt.anchorMax = new Vector2(0.42f, 0.70f);
            joyRt.pivot = Vector2.zero;
            joyRt.offsetMin = Vector2.zero;
            joyRt.offsetMax = Vector2.zero;

            // Generous transparent touch receiver for left thumb
            var joyTouchImg = joyObj.AddComponent<Image>();
            joyTouchImg.color = Color.clear;
            joyTouchImg.raycastTarget = true;

            // Visual Ring placed at natural thumb rest position inside the touch zone
            var ringObj = new GameObject("JoystickRing", typeof(RectTransform));
            ringObj.transform.SetParent(joyObj.transform, false);
            var ringRt = (RectTransform)ringObj.transform;
            ringRt.anchorMin = ringRt.anchorMax = Vector2.zero;
            ringRt.pivot = new Vector2(0.5f, 0.5f);
            ringRt.anchoredPosition = new Vector2(175f, 175f);
            ringRt.sizeDelta = new Vector2(210f, 210f);

            var ringImg = ringObj.AddComponent<Image>();
            ringImg.sprite = LoadHudSprite("hud_joystick_ring");
            ringImg.color = new Color(1f, 1f, 1f, 0.55f);
            ringImg.raycastTarget = false;

            // Handle Knob
            var handleObj = new GameObject("JoystickHandle", typeof(RectTransform));
            handleObj.transform.SetParent(ringObj.transform, false);
            var handleRt = (RectTransform)handleObj.transform;
            handleRt.anchorMin = handleRt.anchorMax = handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.anchoredPosition = Vector2.zero;
            handleRt.sizeDelta = new Vector2(88f, 88f);

            var handleImg = handleObj.AddComponent<Image>();
            handleImg.sprite = LoadHudSprite("hud_joystick_knob");
            handleImg.color = Color.white;
            handleImg.raycastTarget = false;

            // Attach VirtualJoystick script and configure
            var vj = joyObj.AddComponent<VirtualJoystick>();
            vj.Configure(ringRt, handleRt);

            // Register directly with active InputSystem
            var isys = Object.FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
            if (isys != null)
            {
                isys.RegisterVirtualJoystick(vj);
            }
        }

        private Button CreateTactileButton(Transform parent, string name, Sprite sprite, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction action, string label = null, Vector2? customPivot = null)
        {
            var btnObj = new GameObject(name, typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            var rt = (RectTransform)btnObj.transform;
            Vector2 pivot = customPivot ?? new Vector2(1f, 0f);
            rt.anchorMin = rt.anchorMax = rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = btnObj.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.raycastTarget = true;

            btnObj.AddComponent<TactileButtonFeedback>();

            var btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(action);

            if (!string.IsNullOrEmpty(label))
            {
                AddButtonMicroLabel(btnObj.transform, label);
            }

            return btn;
        }

        private void AddButtonMicroLabel(Transform btnParent, string label)
        {
            var lblObj = new GameObject("MicroLabel", typeof(RectTransform));
            lblObj.transform.SetParent(btnParent, false);
            var rt = (RectTransform)lblObj.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -3f);
            rt.sizeDelta = new Vector2(120f, 16f);

            var tmp = lblObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 10f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.88f, 0.95f, 1.0f, 0.95f);
            tmp.raycastTarget = false;

            var shadow = lblObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);

            bool show = PlayerPrefs.GetInt("ShowButtonLabels", 1) == 1;
            lblObj.SetActive(show);
        }

        public void RefreshLabelVisibility()
        {
            bool show = PlayerPrefs.GetInt("ShowButtonLabels", 1) == 1;
            var labels = GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var l in labels)
            {
                if (l != null && l.gameObject != null && l.gameObject.name == "MicroLabel")
                {
                    l.gameObject.SetActive(show);
                }
            }
        }

        private void UpdateAimVisuals(bool aiming)
        {
            if (aimBtnImage != null)
            {
                aimBtnImage.color = aiming ? new Color(0f, 0.95f, 1f, 1f) : Color.white;
            }
        }

        public void HandleFocusChanged(float current, float max)
        {
            if (focusSlider != null)
            {
                focusSlider.maxValue = max;
                focusSlider.value = current;
            }
            if (focusText != null)
            {
                float pct = max > 0 ? (current / max * 100f) : 0f;
                focusText.text = $"{pct:F0}%";
            }
            if (focusFillImage != null)
            {
                focusFillImage.color = (current >= 20f) ? Color.white : new Color(1f, 0.4f, 0.4f, 0.95f);
            }
        }

        public void HandleFocusStateChanged(bool active)
        {
            if (focusBtnImage != null)
            {
                focusBtnImage.color = active ? new Color(0f, 0.9f, 1f, 1f) : Color.white;
            }
            if (instinctVignette != null)
            {
                instinctVignette.color = active ? new Color(0f, 0.55f, 1f, 0.14f) : new Color(0f, 0f, 0f, 0f);
            }
        }

        public void UpdateCrouchVisuals(bool crouching)
        {
            if (crouchBtnImage != null)
            {
                crouchBtnImage.color = crouching ? new Color(0f, 1f, 0.65f, 1f) : Color.white;
            }
        }

        public void UpdateSprintVisuals(bool sprinting)
        {
            if (sprintBtnImage != null)
            {
                sprintBtnImage.color = sprinting ? new Color(1.0f, 0.85f, 0.2f, 1.0f) : Color.white;
            }
        }

        public void UpdateSilencerVisuals(bool on)
        {
            if (silencerBtnImage != null)
            {
                silencerBtnImage.color = on ? new Color(0f, 1f, 0.65f, 1f) : Color.white;
            }
            if (reloadPromptText != null && (playerWeapon == null || !playerWeapon.IsReloading))
            {
                reloadPromptText.text = on ? "<color=#00F0FF>[SUPPRESSED]</color>" : "<color=#FFAA11>[LOUD - TAP TO SUPPRESS]</color>";
            }
        }

        private void HandleWeaponFired()
        {
            if (crosshairImage != null)
            {
                StartCoroutine(CrosshairBloomPulse());
            }
        }

        private IEnumerator CrosshairBloomPulse()
        {
            if (reticleRoot == null) yield break;
            reticleRoot.localScale = new Vector3(1.3f, 1.3f, 1f);
            float elapsed = 0f;
            while (elapsed < 0.15f)
            {
                elapsed += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(1.3f, 1.0f, elapsed / 0.15f);
                reticleRoot.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            reticleRoot.localScale = Vector3.one;
        }

        private void HandleHealthChanged(float currentHealth, float maxHealth)
        {
            if (healthSlider != null)
            {
                healthSlider.maxValue = maxHealth;
                healthSlider.value = currentHealth;
            }

            float pct = maxHealth > 0 ? currentHealth / maxHealth : 0f;
            Color targetColor;
            string statusStr;

            if (pct > 0.50f)
            {
                targetColor = colorNominal;
                statusStr = "AGENT // OPTIMAL";
            }
            else if (pct > 0.25f)
            {
                targetColor = colorCaution;
                statusStr = "AGENT // WARNING";
            }
            else
            {
                targetColor = colorCritical;
                statusStr = "AGENT // CRITICAL";
                StealMan.Audio.EspionageAudio.PlayHeartbeat();
            }

            if (healthFillImage != null)
            {
                healthFillImage.color = (pct <= 0.25f) ? colorCritical : Color.white;
            }

            if (healthText != null)
            {
                healthText.text = $"{(int)Mathf.Max(0f, currentHealth)} / {(int)maxHealth} HP";
                healthText.color = targetColor;
            }

            if (statusBadgeText != null)
            {
                statusBadgeText.text = statusStr;
                statusBadgeText.color = targetColor;
            }
        }

        private void HandlePlayerDamaged(DamageInfo info)
        {
            if (damageFlashRoutine != null) StopCoroutine(damageFlashRoutine);
            damageFlashRoutine = StartCoroutine(DamageFlashSequence());

            if (damageIndicatorRoot != null && damageIndicatorGroup != null)
            {
                Transform playerT = (playerController != null) ? playerController.transform : transform;
                Vector3 playerPos = playerT.position;
                Vector3 sourcePos = (info.Instigator != null) ? info.Instigator.transform.position : info.ImpactPoint;
                if (sourcePos == Vector3.zero && info.ImpactDirection != Vector3.zero)
                {
                    sourcePos = playerPos - info.ImpactDirection;
                }

                if (sourcePos != Vector3.zero)
                {
                    if (mainCamera == null) mainCamera = Camera.main;
                    if (mainCamera != null)
                    {
                        Vector3 toSource = sourcePos - playerPos;
                        toSource.y = 0f;
                        Vector3 camFwd = mainCamera.transform.forward;
                        camFwd.y = 0f;

                        if (toSource.sqrMagnitude > 0.01f && camFwd.sqrMagnitude > 0.01f)
                        {
                            float angle = Vector3.SignedAngle(camFwd.normalized, toSource.normalized, Vector3.up);
                            damageIndicatorRoot.localEulerAngles = new Vector3(0f, 0f, -angle);

                            if (damageIndicatorRoutine != null) StopCoroutine(damageIndicatorRoutine);
                            damageIndicatorRoutine = StartCoroutine(DamageIndicatorSequence());
                        }
                    }
                }
            }
        }

        private IEnumerator DamageFlashSequence()
        {
            if (damageFlashVignette == null) yield break;

            damageFlashVignette.color = new Color(1f, 0f, 0f, 0.40f);
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = Mathf.Lerp(0.40f, 0f, elapsed / 0.35f);
                damageFlashVignette.color = new Color(1f, 0f, 0f, alpha);
                yield return null;
            }
            damageFlashVignette.color = new Color(1f, 0f, 0f, 0f);
        }

        private IEnumerator DamageIndicatorSequence()
        {
            if (damageIndicatorGroup == null) yield break;

            damageIndicatorGroup.alpha = 0.95f;
            float duration = 0.7f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                damageIndicatorGroup.alpha = Mathf.Lerp(0.95f, 0f, elapsed / duration);
                yield return null;
            }

            damageIndicatorGroup.alpha = 0f;
        }

        private void HandleAmmoChanged(int currentMag, int reserve)
        {
            if (ammoText != null)
            {
                string magColor = currentMag <= 3 ? "#FFAA00" : "#00F0FF";
                if (currentMag == 0) magColor = "#FF2244";
                ammoText.text = $"<color={magColor}>{currentMag}</color> <color=#668899>/</color> <size=14>{reserve}</size>";
            }

            if (reloadPromptText != null)
            {
                if (currentMag == 0 && reserve > 0)
                {
                    reloadPromptText.text = "PRESS RELOAD";
                    reloadPromptText.color = colorCritical;
                }
                else if (currentMag <= 3 && reserve > 0)
                {
                    reloadPromptText.text = "LOW AMMO";
                    reloadPromptText.color = colorCaution;
                }
                else
                {
                    reloadPromptText.text = "";
                }
            }
        }

        private void HandleReloadStarted()
        {
            if (reloadPromptText != null)
            {
                reloadPromptText.text = "RELOADING...";
                reloadPromptText.color = new Color(0.3f, 0.8f, 1f);
            }
        }

        private void HandleReloadCompleted()
        {
            if (reloadPromptText != null)
            {
                reloadPromptText.text = "";
            }
        }

        public void TriggerHitMarker(bool isFatal)
        {
            HandleTargetHit(isFatal);
        }

        private void HandleTargetHit(bool isFatal)
        {
            if (hitMarkerRoutine != null) StopCoroutine(hitMarkerRoutine);
            hitMarkerRoutine = StartCoroutine(HitMarkerSequence(isFatal));
        }

        private IEnumerator HitMarkerSequence(bool isFatal)
        {
            if (hitMarkerGroup == null) yield break;

            if (hitMarkerImage != null)
            {
                hitMarkerImage.color = isFatal ? colorCritical : Color.white;
            }

            hitMarkerGroup.alpha = 1.0f;
            float duration = isFatal ? 0.22f : 0.12f;
            float elapsed = 0f;
            float startScale = isFatal ? 1.35f : 1.15f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = elapsed / duration;
                hitMarkerGroup.alpha = Mathf.Lerp(1.0f, 0f, progress);
                float curScale = Mathf.Lerp(startScale, 1.0f, progress);
                hitMarkerGroup.transform.localScale = new Vector3(curScale, curScale, 1f);
                yield return null;
            }

            hitMarkerGroup.alpha = 0f;
            hitMarkerGroup.transform.localScale = Vector3.one;
        }

        private static Sprite cachedStrikeSprite;
        private static Sprite GetOrCreateStrikeIconSprite()
        {
            if (cachedStrikeSprite != null) return cachedStrikeSprite;

            var custom = LoadHudSprite("btn_melee") ?? LoadHudSprite("btn_strike");
            if (custom != null) { cachedStrikeSprite = custom; return cachedStrikeSprite; }

            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float outerR = size * 0.46f;
            float ringInner = size * 0.415f;

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    Vector2 d = p - c;
                    float r = d.magnitude;
                    if (r > outerR) { px[y * size + x] = Color.clear; continue; }

                    float edgeAlpha = Mathf.Clamp01((outerR - r) * 1.4f);
                    bool isRing = r >= ringInner && r <= outerR;

                    // Crisp stylized CQC strike slash + forward impact chevrons
                    float u = d.x / outerR;
                    float v = d.y / outerR;
                    bool slash = Mathf.Abs((u + v * 0.75f)) < 0.14f && Mathf.Abs(v - u * 0.75f) < 0.52f;
                    bool chev1 = Mathf.Abs(Mathf.Abs(v) - (0.36f - u * 0.65f)) < 0.08f && u > -0.15f && u < 0.48f;
                    bool knuckle = (u * u + v * v) < 0.085f;

                    Color col = new Color(0.05f, 0.11f, 0.17f, 0.82f * edgeAlpha);
                    if (isRing)
                    {
                        col = new Color(0.10f, 0.90f, 1.0f, 0.96f * edgeAlpha);
                    }
                    else if (slash || chev1 || knuckle)
                    {
                        col = new Color(0.92f, 0.98f, 1.0f, 0.98f * edgeAlpha);
                    }
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedStrikeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return cachedStrikeSprite;
        }

        private static Sprite cachedFlashlightSprite;
        private static Sprite GetOrCreateFlashlightIconSprite()
        {
            if (cachedFlashlightSprite != null) return cachedFlashlightSprite;

            var custom = LoadHudSprite("btn_flashlight") ?? LoadHudSprite("btn_light");
            if (custom != null) { cachedFlashlightSprite = custom; return cachedFlashlightSprite; }

            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float outerR = size * 0.46f;
            float ringInner = size * 0.415f;

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 d = new Vector2(x, y) - c;
                    float r = d.magnitude;
                    if (r > outerR) { px[y * size + x] = Color.clear; continue; }

                    float edgeAlpha = Mathf.Clamp01((outerR - r) * 1.4f);
                    bool isRing = r >= ringInner && r <= outerR;
                    float u = d.x / outerR;
                    float v = d.y / outerR;

                    // Stylized beam cone + torch handle
                    bool handle = Mathf.Abs(v) < 0.14f && u > -0.52f && u < -0.05f;
                    bool head = Mathf.Abs(v) < 0.22f && u >= -0.05f && u < 0.12f;
                    bool beam = u >= 0.16f && u < 0.58f && Mathf.Abs(v) < (0.14f + (u - 0.16f) * 0.65f);

                    Color col = new Color(0.05f, 0.11f, 0.17f, 0.82f * edgeAlpha);
                    if (isRing) col = new Color(1.0f, 0.84f, 0.28f, 0.96f * edgeAlpha);
                    else if (handle || head) col = new Color(0.95f, 0.98f, 1.0f, 0.98f * edgeAlpha);
                    else if (beam) col = new Color(1.0f, 0.92f, 0.52f, 0.88f * edgeAlpha);
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            cachedFlashlightSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return cachedFlashlightSprite;
        }

        private static Sprite cachedVignetteSprite;
        private static Sprite GetOrCreateVignetteSprite()
        {
            if (cachedVignetteSprite != null) return cachedVignetteSprite;
            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float maxDist = size * 0.5f * 1.4142f;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                    // Center 50% is 100% transparent so aiming and screen center stay crystal clear.
                    // Only the outer edges and corners have a soft fade.
                    float a = Mathf.Clamp01((dist - 0.50f) / 0.50f);
                    a = a * a; // Soft quadratic curve
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            cachedVignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return cachedVignetteSprite;
        }
    }
}
