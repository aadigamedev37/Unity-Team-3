using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using StealMan.Audio;
using StealMan.Core;
using StealMan.Enemies;
using StealMan.UI;

namespace StealMan.Combat
{
    /// <summary>
    /// Hitman: Absolution Point-Shooting controller operating inside Focus slow-mo.
    /// Allows locking up to MaxMarks enemies via screen tap OR crosshair sweep while Focus is active,
    /// rendering pulsing reticle lock brackets and executing a chained slow-mo burst on FIRE.
    /// </summary>
    public class PointShootingController : MonoBehaviour
    {
        public static PointShootingController Instance { get; private set; }

        [System.Serializable]
        private struct PointMark
        {
            public SecurityGuard Guard;
            public bool IsHeadshot;
            public float LockTime;
        }

        [Header("Point Shooting Tuning")]
        [SerializeField] private int baseMaxMarks = 3;
        [SerializeField] private float baseFocusCostPerMark = 20f;
        [SerializeField] private float shotChainInterval = 0.12f;
        [SerializeField] private float crosshairAutoLockAngle = 4.2f;
        [SerializeField] private float crosshairDwellTime = 0.14f;
        [SerializeField] private float maxLockDistance = 34f;

        private readonly List<PointMark> activeMarks = new List<PointMark>(4);
        private PlayerWeapon playerWeapon;
        private PlayerHealth playerHealth;
        private InputSystem inputSystem;
        private FocusAbilityController focusController;
        private Camera mainCamera;

        private bool isExecutingVolley = false;
        private SecurityGuard hoverCandidate;
        private float hoverElapsed = 0f;

        // Screen-space Point-Shoot UI Overlay
        private Canvas overlayCanvas;
        private readonly RectTransform[] markFrames = new RectTransform[4];
        private readonly TMP_Text[] markLabels = new TMP_Text[4];
        private readonly Image[] markImages = new Image[4];
        private GameObject promptBanner;
        private TMP_Text promptText;

        private int bonusMaxMarks = 0;
        private float markCostMultiplier = 1f;

        public bool HasMarks => activeMarks.Count > 0;
        public int MarkCount => activeMarks.Count;
        public bool IsExecutingVolley => isExecutingVolley;
        public int MaxMarks => Mathf.Clamp(baseMaxMarks + bonusMaxMarks, 1, 4);

        public void ApplyTechniqueModifiers(int extraMarks, float costMultiplier)
        {
            bonusMaxMarks = Mathf.Max(0, extraMarks);
            markCostMultiplier = Mathf.Clamp(costMultiplier, 0.35f, 1.5f);
        }

        public static event Action<int> OnPointShootChainCompleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            ResolveDependencies();
            BuildOverlayUI();
        }

        private void OnEnable()
        {
            FocusAbilityController.OnFocusStateChanged += HandleFocusStateChanged;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            FocusAbilityController.OnFocusStateChanged -= HandleFocusStateChanged;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            AbortAndClear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
        }

        private void ResolveDependencies()
        {
            if (playerWeapon == null) playerWeapon = GetComponent<PlayerWeapon>();
            if (playerWeapon == null) playerWeapon = FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (inputSystem == null) inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
            if (focusController == null) focusController = GetComponent<FocusAbilityController>();
            if (mainCamera == null) mainCamera = Camera.main;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            AbortAndClear();
            mainCamera = null;
            ResolveDependencies();
        }

        private void HandleFocusStateChanged(bool active)
        {
            if (!active && !isExecutingVolley)
            {
                ClearMarks();
            }
            UpdateMarkOverlayUI();
        }

        private void AbortAndClear()
        {
            StopAllCoroutines();
            if (isExecutingVolley && focusController != null)
            {
                focusController.ForceRestoreTimeScale();
            }
            isExecutingVolley = false;
            ClearMarks();
            UpdateMarkOverlayUI();
        }

        public void ClearMarks()
        {
            activeMarks.Clear();
            hoverCandidate = null;
            hoverElapsed = 0f;
            UpdateMarkOverlayUI();
        }

        private bool CanMarkTargets()
        {
            if (isExecutingVolley || Time.timeScale <= 0f) return false;
            ResolveDependencies();
            if (focusController == null || !focusController.IsFocusActive) return false;
            if (playerHealth != null && playerHealth.IsDead) return false;
            if (playerWeapon == null || !playerWeapon.enabled || !playerWeapon.gameObject.activeInHierarchy) return false;
            if (playerWeapon.CurrentMagazine <= 0) return false;
            if (inputSystem != null && inputSystem.ActiveTarget != InputTarget.Player) return false;
            return true;
        }

        private void Update()
        {
            if (isExecutingVolley)
            {
                UpdateMarkOverlayUI();
                return;
            }

            if (!CanMarkTargets())
            {
                if (activeMarks.Count > 0 && (focusController == null || !focusController.IsFocusActive))
                    ClearMarks();
                else
                    UpdateMarkOverlayUI();
                return;
            }

            PruneDeadMarks();
            HandleTouchMarkInput();
            UpdateCrosshairSweepAutoMark(Time.unscaledDeltaTime);

            // Optional keyboard execute for desktop testing
            if (HasMarks && Input.GetKeyDown(KeyCode.X))
            {
                TryExecuteMarkedVolley();
            }

            UpdateMarkOverlayUI();
        }

        private void PruneDeadMarks()
        {
            for (int i = activeMarks.Count - 1; i >= 0; i--)
            {
                var g = activeMarks[i].Guard;
                if (g == null || !g.IsActive || g.Health == null || g.Health.IsDead)
                    activeMarks.RemoveAt(i);
            }
        }

        private void HandleTouchMarkInput()
        {
            if (Input.touchCount <= 0) return;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Began) continue;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId)) continue;
                TryMarkAtScreenPosition(touch.position);
            }
        }

        /// <summary>
        /// Attempts to lock a Point-Shooting mark at a screen pixel coordinate (sphere-assisted for mobile accuracy).
        /// </summary>
        public bool TryMarkAtScreenPosition(Vector2 screenPos)
        {
            if (!CanMarkTargets()) return false;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return false;

            Ray ray = mainCamera.ScreenPointToRay(screenPos);
            SecurityGuard bestGuard = null;
            float bestScore = float.MaxValue;
            bool bestHeadshot = true;

            var guards = SecurityGuard.ActiveGuards;
            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.IsActive || g.Health == null || g.Health.IsDead) continue;

                Vector3 chest = g.transform.position + Vector3.up * 1.35f;
                Vector3 toGuard = chest - ray.origin;
                float dist = toGuard.magnitude;
                if (dist > maxLockDistance) continue;

                float rayDist = Vector3.Cross(ray.direction, toGuard).magnitude;
                if (rayDist > 1.35f) continue;

                if (HasLineOfSightToGuard(g))
                {
                    if (rayDist < bestScore)
                    {
                        bestScore = rayDist;
                        bestGuard = g;
                        bestHeadshot = true;
                    }
                }
            }

            return bestGuard != null && MarkTarget(bestGuard, bestHeadshot);
        }

        private void UpdateCrosshairSweepAutoMark(float dt)
        {
            if (activeMarks.Count >= MaxMarks || activeMarks.Count >= playerWeapon.CurrentMagazine)
            {
                hoverCandidate = null;
                hoverElapsed = 0f;
                return;
            }
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return;

            SecurityGuard hovered = null;
            float bestAngle = crosshairAutoLockAngle;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.IsActive || g.Health == null || g.Health.IsDead) continue;
                if (IsAlreadyMarked(g)) continue;

                Vector3 targetPt = g.transform.position + Vector3.up * 1.45f;
                Vector3 dir = targetPt - camPos;
                float dist = dir.magnitude;
                if (dist > maxLockDistance || dist < 0.8f) continue;

                float ang = Vector3.Angle(camFwd, dir);
                if (ang <= bestAngle && HasLineOfSightToGuard(g))
                {
                    bestAngle = ang;
                    hovered = g;
                }
            }

            if (hovered != null)
            {
                if (hoverCandidate == hovered)
                {
                    hoverElapsed += dt;
                    if (hoverElapsed >= crosshairDwellTime)
                    {
                        MarkTarget(hovered, true);
                        hoverCandidate = null;
                        hoverElapsed = 0f;
                    }
                }
                else
                {
                    hoverCandidate = hovered;
                    hoverElapsed = 0f;
                }
            }
            else
            {
                hoverCandidate = null;
                hoverElapsed = 0f;
            }
        }

        private bool IsAlreadyMarked(SecurityGuard g)
        {
            for (int i = 0; i < activeMarks.Count; i++)
                if (activeMarks[i].Guard == g) return true;
            return false;
        }

        private bool HasLineOfSightToGuard(SecurityGuard guard)
        {
            if (guard == null || mainCamera == null) return false;
            Vector3 origin = mainCamera.transform.position;
            Vector3 target = guard.transform.position + Vector3.up * 1.45f;
            Vector3 delta = target - origin;
            float dist = delta.magnitude;
            if (dist < 0.4f) return true;

            if (CombatPhysics.Raycast(origin, delta.normalized, dist, transform.root, out RaycastHit hit))
            {
                return hit.transform == guard.transform || hit.transform.IsChildOf(guard.transform);
            }
            return true;
        }

        public bool MarkTarget(SecurityGuard guard, bool preferHeadshot = true)
        {
            if (guard == null || !guard.IsActive || guard.Health == null || guard.Health.IsDead) return false;
            if (IsAlreadyMarked(guard)) return false;
            if (activeMarks.Count >= MaxMarks) return false;
            if (playerWeapon == null || activeMarks.Count >= playerWeapon.CurrentMagazine) return false;
            float effectiveCost = baseFocusCostPerMark * markCostMultiplier;
            if (focusController == null || !focusController.ConsumeFocus(effectiveCost)) return false;

            activeMarks.Add(new PointMark
            {
                Guard = guard,
                IsHeadshot = preferHeadshot,
                LockTime = Time.unscaledTime
            });

            EspionageAudio.PlayHitConfirm(true);
            MobileHaptics.TriggerHaptic();
            UpdateMarkOverlayUI();
            return true;
        }

        /// <summary>
        /// Fires through all currently locked marks in rapid slow-motion burst sequence.
        /// Returns false if no marks exist so normal firing runs cleanly instead.
        /// </summary>
        public bool TryExecuteMarkedVolley()
        {
            if (isExecutingVolley || activeMarks.Count == 0) return false;
            ResolveDependencies();
            if (playerWeapon == null || !playerWeapon.enabled || playerWeapon.CurrentMagazine <= 0 ||
                (playerHealth != null && playerHealth.IsDead) ||
                (inputSystem != null && inputSystem.ActiveTarget != InputTarget.Player))
            {
                Debug.LogWarning($"[PointShootingController] Volley skipped while {activeMarks.Count} marks locked: wep={(playerWeapon != null && playerWeapon.enabled)} mag={(playerWeapon != null ? playerWeapon.CurrentMagazine : -1)} dead={(playerHealth != null && playerHealth.IsDead)} target={(inputSystem != null ? inputSystem.ActiveTarget.ToString() : "null")}");
                return false;
            }

            StartCoroutine(ExecuteVolleyRoutine());
            return true;
        }

        private IEnumerator ExecuteVolleyRoutine()
        {
            isExecutingVolley = true;
            if (focusController != null) focusController.SetExternalSlowMoHold(true);

            var snapshot = new List<PointMark>(activeMarks);
            activeMarks.Clear();
            UpdateMarkOverlayUI();

            int chainKills = 0;
            Time.timeScale = 0.25f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (playerHealth != null && playerHealth.IsDead) break;
                if (playerWeapon == null || playerWeapon.CurrentMagazine <= 0) break;

                var mark = snapshot[i];
                if (mark.Guard == null || mark.Guard.Health == null || mark.Guard.Health.IsDead) continue;

                // Rotate Player & Camera Focus cleanly toward the next marked target
                Vector3 targetAim = mark.Guard.transform.position + Vector3.up * (mark.IsHeadshot ? 1.56f : 1.1f);
                Vector3 flatDir = targetAim - transform.position;
                flatDir.y = 0f;
                if (flatDir.sqrMagnitude > 0.04f)
                {
                    float yaw = Quaternion.LookRotation(flatDir).eulerAngles.y;
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    if (ActiveEntityCameraFocus.Instance != null)
                    {
                        ActiveEntityCameraFocus.Instance.AddCameraImpulse((targetAim - transform.position).normalized * 0.14f + Vector3.up * 0.04f);
                    }
                }

                bool wasDeadBefore = mark.Guard.Health.IsDead;
                playerWeapon.ExecutePointShotAtTarget(targetAim, mark.Guard, mark.IsHeadshot);
                if (!wasDeadBefore && mark.Guard.Health.IsDead)
                {
                    chainKills++;
                }

                if (i < snapshot.Count - 1)
                {
                    yield return new WaitForSecondsRealtime(shotChainInterval);
                }
            }

            if (chainKills > 0)
            {
                FocusAbilityController.Instance?.TriggerHitStop(0.055f);
                yield return new WaitForSecondsRealtime(0.06f);
            }

            isExecutingVolley = false;
            if (focusController != null)
            {
                focusController.SetExternalSlowMoHold(false);
                focusController.SetFocusActive(false);
                focusController.ForceRestoreTimeScale();
            }

            OnPointShootChainCompleted?.Invoke(chainKills);
            UpdateMarkOverlayUI();
        }

        private void BuildOverlayUI()
        {
            var cObj = new GameObject("PointShootingOverlayCanvas");
            cObj.transform.SetParent(transform, false);
            overlayCanvas = cObj.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 480; // Above 3D world, below HUD buttons (500)

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            Sprite diamond = CreateLockReticleSprite();

            for (int i = 0; i < 4; i++)
            {
                var mObj = new GameObject($"PS_Mark_{i}", typeof(RectTransform));
                mObj.transform.SetParent(overlayCanvas.transform, false);
                var rt = (RectTransform)mObj.transform;
                rt.sizeDelta = new Vector2(58f, 58f);

                var img = mObj.AddComponent<Image>();
                img.sprite = diamond;
                img.color = new Color(1f, 0.22f, 0.26f, 0.96f);
                img.raycastTarget = false;

                var lblObj = new GameObject("Tag", typeof(RectTransform));
                lblObj.transform.SetParent(mObj.transform, false);
                var lRt = (RectTransform)lblObj.transform;
                lRt.anchorMin = lRt.anchorMax = new Vector2(0.5f, 1f);
                lRt.anchoredPosition = new Vector2(0f, 14f);
                lRt.sizeDelta = new Vector2(120f, 24f);

                var txt = lblObj.AddComponent<TextMeshProUGUI>();
                txt.alignment = TextAlignmentOptions.Center;
                txt.fontSize = 14f;
                txt.fontStyle = FontStyles.Bold;
                txt.color = new Color(1f, 0.85f, 0.25f, 1f);
                txt.raycastTarget = false;
                txt.text = $"[{i + 1}] MARK";

                markFrames[i] = rt;
                markImages[i] = img;
                markLabels[i] = txt;
                mObj.SetActive(false);
            }

            // Bottom center Point-Shoot status pill
            promptBanner = new GameObject("PointShootBanner", typeof(RectTransform));
            promptBanner.transform.SetParent(overlayCanvas.transform, false);
            var pRt = (RectTransform)promptBanner.transform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(0f, 34f);
            pRt.sizeDelta = new Vector2(460f, 34f);

            var bg = promptBanner.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.04f, 0.06f, 0.85f);
            bg.raycastTarget = false;

            var ptObj = new GameObject("PromptText", typeof(RectTransform));
            ptObj.transform.SetParent(promptBanner.transform, false);
            var ptRt = (RectTransform)ptObj.transform;
            ptRt.anchorMin = Vector2.zero;
            ptRt.anchorMax = Vector2.one;
            ptRt.sizeDelta = Vector2.zero;

            promptText = ptObj.AddComponent<TextMeshProUGUI>();
            promptText.alignment = TextAlignmentOptions.Center;
            promptText.fontSize = 14f;
            promptText.fontStyle = FontStyles.Bold;
            promptText.color = new Color(1f, 0.35f, 0.38f, 1f);
            promptText.raycastTarget = false;
            promptBanner.SetActive(false);
        }

        private void UpdateMarkOverlayUI()
        {
            if (overlayCanvas == null) return;
            if (mainCamera == null) mainCamera = Camera.main;

            bool focusOn = focusController != null && focusController.IsFocusActive && CanMarkTargets();

            for (int i = 0; i < 4; i++)
            {
                if (i < activeMarks.Count && activeMarks[i].Guard != null && mainCamera != null)
                {
                    Vector3 worldPos = activeMarks[i].Guard.transform.position + Vector3.up * (activeMarks[i].IsHeadshot ? 1.62f : 1.1f);
                    Vector3 screenPos = mainCamera.WorldToScreenPoint(worldPos);
                    if (screenPos.z > 0.1f)
                    {
                        markFrames[i].gameObject.SetActive(true);
                        markFrames[i].position = new Vector3(screenPos.x, screenPos.y, 0f);
                        float pulse = 0.92f + 0.12f * Mathf.Sin(Time.unscaledTime * 14f + i);
                        markFrames[i].localScale = Vector3.one * pulse;
                        markLabels[i].text = activeMarks[i].IsHeadshot ? $"[{i + 1}] HEAD" : $"[{i + 1}] LOCK";
                        continue;
                    }
                }
                if (markFrames[i] != null) markFrames[i].gameObject.SetActive(false);
            }

            if (promptBanner != null)
            {
                bool showBanner = (focusOn && !isExecutingVolley) || HasMarks;
                promptBanner.SetActive(showBanner);
                if (showBanner && promptText != null)
                {
                    promptText.text = HasMarks
                        ? $"POINT SHOOT: {activeMarks.Count}/{MaxMarks} LOCKED — TAP FIRE TO EXECUTE"
                        : $"INSTINCT ACTIVE: AIM OR TAP GUARDS TO MARK ({MaxMarks} MAX)";
                }
            }
        }

        private static Sprite CreateLockReticleSprite()
        {
            int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            var cols = new Color32[sz * sz];
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = Mathf.Abs(x - c);
                    float dy = Mathf.Abs(y - c);
                    float manhattan = dx + dy;
                    bool diamondRing = manhattan >= 22f && manhattan <= 27f;
                    bool crossPip = (dx < 2f && dy >= 8f && dy <= 16f) || (dy < 2f && dx >= 8f && dx <= 16f);
                    cols[y * sz + x] = (diamondRing || crossPip) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "PointShootReticle";
            return sp;
        }
    }
}
