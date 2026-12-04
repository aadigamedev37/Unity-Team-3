using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

public class VirtualJoystick : MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler,
    IDragHandler
{
    [SerializeField] private RectTransform joystickArea;
    [SerializeField] private RectTransform joystickHandle;

    public Vector2 Direction { get; private set; }
    public bool IsSprintLocked { get; private set; }

    private float radius = 105f;
    private const float Deadzone = 0.08f;
    private const float LockTriggerDistance = 185f; // Well above outer ring (~105px radius + 80px gap)

    private Vector2 targetDirection = Vector2.zero;
    private int activePointerId = -1;
    private bool isPointerHeld = false;
    private Vector2 defaultRingPosition = new Vector2(175f, 175f);

    private PlayerController playerController;
    private StealMan.Combat.PlayerWeapon playerWeapon;

    // Redesigned Sprint Lock Visuals
    private RectTransform sprintLockRoot;
    private CanvasGroup sprintLockCanvasGroup;
    private Image sprintLockIcon;
    private Image sprintTrackGuide;
    private TextMeshProUGUI sprintLockText;

    public void Configure(RectTransform area, RectTransform handle)
    {
        joystickArea = area;
        joystickHandle = handle;
        if (joystickArea != null)
        {
            defaultRingPosition = joystickArea.anchoredPosition;
            radius = joystickArea.rect.width > 0f ? joystickArea.rect.width * 0.5f : 105f;
        }
        EnsureSprintLockVisuals();
    }

    private void Awake()
    {
        Direction = Vector2.zero;
        targetDirection = Vector2.zero;
        IsSprintLocked = false;
        activePointerId = -1;
        isPointerHeld = false;

        if (joystickArea == null)
        {
            joystickArea = (RectTransform)transform.Find("JoystickRing") ?? (RectTransform)transform;
        }
        if (joystickHandle == null && joystickArea != null)
        {
            joystickHandle = (RectTransform)joystickArea.Find("JoystickHandle");
        }

        if (joystickArea != null)
        {
            defaultRingPosition = joystickArea.anchoredPosition;
            radius = joystickArea.rect.width > 0f ? joystickArea.rect.width * 0.5f : 105f;
        }

        EnsureSprintLockVisuals();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (StealMan.Core.GameManager.Instance != null)
        {
            StealMan.Core.GameManager.Instance.OnPaused += HandleGamePaused;
        }
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (StealMan.Core.GameManager.Instance != null)
        {
            StealMan.Core.GameManager.Instance.OnPaused -= HandleGamePaused;
        }
        ResetJoystick();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetJoystick();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus) ResetJoystick();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CancelSprintLock();
        ResetJoystick();
        ResolveControllers();
    }

    private void HandleGamePaused(bool paused)
    {
        if (paused) ResetJoystick();
    }

    private void Start()
    {
        ResolveControllers();
    }

    private void ResolveControllers()
    {
        if (playerController == null)
            playerController = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (playerWeapon == null)
            playerWeapon = Object.FindAnyObjectByType<StealMan.Combat.PlayerWeapon>(FindObjectsInactive.Include);
    }

    private void EnsureSprintLockVisuals()
    {
        if (joystickArea == null) return;

        Transform existing = joystickArea.Find("SprintLockRoot");
        if (existing != null)
        {
            sprintLockRoot = (RectTransform)existing;
            sprintLockCanvasGroup = existing.GetComponent<CanvasGroup>();
            sprintLockIcon = existing.Find("LockIcon")?.GetComponent<Image>();
            sprintTrackGuide = existing.Find("TrackGuide")?.GetComponent<Image>();
            sprintLockText = existing.Find("LockLabel")?.GetComponent<TextMeshProUGUI>();
            return;
        }

        // 1. Root Container for Sprint Lock Guide
        var rootObj = new GameObject("SprintLockRoot", typeof(RectTransform));
        rootObj.transform.SetParent(joystickArea, false);
        sprintLockRoot = (RectTransform)rootObj.transform;
        sprintLockRoot.anchorMin = new Vector2(0.5f, 0.5f);
        sprintLockRoot.anchorMax = new Vector2(0.5f, 0.5f);
        sprintLockRoot.pivot = new Vector2(0.5f, 0.5f);
        sprintLockRoot.anchoredPosition = Vector2.zero;
        sprintLockRoot.sizeDelta = Vector2.zero;

        sprintLockCanvasGroup = rootObj.AddComponent<CanvasGroup>();
        sprintLockCanvasGroup.alpha = 0f; // Hidden until pushed forward >65%
        sprintLockCanvasGroup.blocksRaycasts = false;
        sprintLockCanvasGroup.interactable = false;

        // 2. Upward Swipe-Track Guide (Chevron Track connecting joystick top to lock)
        var trackObj = new GameObject("TrackGuide", typeof(RectTransform));
        trackObj.transform.SetParent(rootObj.transform, false);
        var trackRt = (RectTransform)trackObj.transform;
        trackRt.anchorMin = new Vector2(0.5f, 0.5f);
        trackRt.anchorMax = new Vector2(0.5f, 0.5f);
        trackRt.pivot = new Vector2(0.5f, 0f);
        trackRt.anchoredPosition = new Vector2(0f, radius + 8f);
        trackRt.sizeDelta = new Vector2(24f, 85f);

        sprintTrackGuide = trackObj.AddComponent<Image>();
        sprintTrackGuide.color = new Color(0f, 0.85f, 1f, 0.28f);
        sprintTrackGuide.raycastTarget = false;

        // Chevron track label
        var chevObj = new GameObject("ChevronText", typeof(RectTransform));
        chevObj.transform.SetParent(trackObj.transform, false);
        var cRt = (RectTransform)chevObj.transform;
        cRt.anchorMin = Vector2.zero;
        cRt.anchorMax = Vector2.one;
        cRt.sizeDelta = Vector2.zero;
        var cTxt = chevObj.AddComponent<TextMeshProUGUI>();
        cTxt.text = "▲\n▲\n▲";
        cTxt.fontSize = 12f;
        cTxt.lineSpacing = -20f;
        cTxt.alignment = TextAlignmentOptions.Center;
        cTxt.color = new Color(0f, 0.95f, 1f, 0.55f);
        cTxt.raycastTarget = false;

        // 3. Sprint Lock Icon Badge (Noticeably higher: 230px above joystick center)
        var iconObj = new GameObject("LockIcon", typeof(RectTransform));
        iconObj.transform.SetParent(rootObj.transform, false);
        var iconRt = (RectTransform)iconObj.transform;
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(0f, 225f);
        iconRt.sizeDelta = new Vector2(50f, 50f);

        sprintLockIcon = iconObj.AddComponent<Image>();
        var sprintSprite = Resources.Load<Sprite>("StealMan_HUD/btn_sprint")
                        ?? Resources.Load<Sprite>("UI/StealMan_HUD/btn_sprint");
        if (sprintSprite != null) sprintLockIcon.sprite = sprintSprite;
        sprintLockIcon.color = new Color(0f, 0.85f, 1f, 0.40f);
        sprintLockIcon.raycastTarget = false;

        // 4. Sleek Lock Label
        var lblObj = new GameObject("LockLabel", typeof(RectTransform));
        lblObj.transform.SetParent(iconObj.transform, false);
        var lblRt = (RectTransform)lblObj.transform;
        lblRt.anchorMin = new Vector2(0f, 0f);
        lblRt.anchorMax = new Vector2(1f, 0f);
        lblRt.pivot = new Vector2(0.5f, 1f);
        lblRt.anchoredPosition = new Vector2(0f, -4f);
        lblRt.sizeDelta = new Vector2(90f, 16f);

        sprintLockText = lblObj.AddComponent<TextMeshProUGUI>();
        sprintLockText.text = "SWIPE TO LOCK";
        sprintLockText.fontSize = 8.5f;
        sprintLockText.fontStyle = FontStyles.Bold;
        sprintLockText.alignment = TextAlignmentOptions.Center;
        sprintLockText.color = new Color(0f, 0.95f, 1f, 0.65f);
        sprintLockText.raycastTarget = false;
    }

    private void Update()
    {
        if (playerController == null || playerWeapon == null)
        {
            ResolveControllers();
        }

        // Cancel sprint lock on crouch or aim
        if (IsSprintLocked)
        {
            if (playerController != null && playerController.IsCrouching)
            {
                CancelSprintLock();
            }
            else if (playerWeapon != null && playerWeapon.IsAiming)
            {
                CancelSprintLock();
            }
        }

        // Smooth input interpolation for butter-smooth Rockstar / BGMI analog response
        float dt = Time.unscaledDeltaTime;
        if (IsSprintLocked && !isPointerHeld)
        {
            Direction = Vector2.up;
        }
        else
        {
            Direction = Vector2.MoveTowards(Direction, targetDirection, 28f * dt);
        }

        UpdateVisuals(dt);
    }

    private void UpdateVisuals(float dt)
    {
        if (sprintLockCanvasGroup == null) return;

        if (IsSprintLocked)
        {
            // Fully active locked state: 100% opacity, glowing cyan, subtle pulse
            sprintLockCanvasGroup.alpha = Mathf.MoveTowards(sprintLockCanvasGroup.alpha, 1.0f, dt * 8f);
            float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f;
            if (sprintLockIcon != null)
            {
                sprintLockIcon.transform.localScale = new Vector3(pulse, pulse, 1f);
                sprintLockIcon.color = new Color(0f, 1f, 0.7f, 1.0f);
            }
            if (sprintLockText != null)
            {
                sprintLockText.text = "SPRINT LOCKED";
                sprintLockText.color = new Color(0f, 1f, 0.7f, 1.0f);
            }
            if (sprintTrackGuide != null)
            {
                sprintTrackGuide.color = new Color(0f, 1f, 0.7f, 0.55f);
            }
        }
        else if (isPointerHeld && targetDirection.y > 0.65f)
        {
            // Approaching lock: subtle translucent guide ~35% opacity
            float targetAlpha = Mathf.Lerp(0.35f, 0.75f, (targetDirection.y - 0.65f) / 0.35f);
            sprintLockCanvasGroup.alpha = Mathf.MoveTowards(sprintLockCanvasGroup.alpha, targetAlpha, dt * 6f);

            if (sprintLockIcon != null)
            {
                sprintLockIcon.transform.localScale = Vector3.one;
                sprintLockIcon.color = new Color(0f, 0.85f, 1f, 0.45f);
            }
            if (sprintLockText != null)
            {
                sprintLockText.text = "SWIPE TO LOCK";
                sprintLockText.color = new Color(0f, 0.95f, 1f, 0.65f);
            }
            if (sprintTrackGuide != null)
            {
                sprintTrackGuide.color = new Color(0f, 0.85f, 1f, 0.30f);
            }
        }
        else
        {
            // Hidden / faded out when joystick is neutral or moving sideways/backwards
            sprintLockCanvasGroup.alpha = Mathf.MoveTowards(sprintLockCanvasGroup.alpha, 0f, dt * 6f);
            if (sprintLockIcon != null)
            {
                sprintLockIcon.transform.localScale = Vector3.one;
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != -1) return;
        activePointerId = eventData.pointerId;
        isPointerHeld = true;

        if (joystickArea != null && transform is RectTransform rootRt)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, eventData.position, eventData.pressEventCamera, out Vector2 localTouchInRoot))
            {
                // Smoothly center joystick ring under thumb if touched in the generous zone, clamped to safe boundaries
                float clampedX = Mathf.Clamp(localTouchInRoot.x, 120f, 340f);
                float clampedY = Mathf.Clamp(localTouchInRoot.y, 120f, 280f);
                joystickArea.anchoredPosition = new Vector2(clampedX, clampedY);
            }
        }

        ProcessPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;
        ProcessPointer(eventData);
    }

    private void ProcessPointer(PointerEventData eventData)
    {
        if (radius <= 0f && joystickArea != null)
        {
            radius = joystickArea.rect.width > 0f ? joystickArea.rect.width * 0.5f : 105f;
        }

        if (joystickArea == null || joystickHandle == null || radius <= 0f) return;

        Vector2 localPos;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            joystickArea, eventData.position, eventData.pressEventCamera, out localPos))
        {
            return;
        }

        // Clamp handle to visual radius
        Vector2 clampedHandlePos = Vector2.ClampMagnitude(localPos, radius);
        joystickHandle.anchoredPosition = clampedHandlePos;

        // Radial response with clean deadzone
        float dist = localPos.magnitude;
        if (dist < radius * Deadzone)
        {
            targetDirection = Vector2.zero;
        }
        else
        {
            float normDist = Mathf.Clamp01((dist - radius * Deadzone) / (radius * (1f - Deadzone)));
            float curved = Mathf.Pow(normDist, 1.15f);
            targetDirection = localPos.normalized * curved;
        }

        // High-Offset Swipe-to-Lock: thumb must be swiped all the way up past LockTriggerDistance
        if (localPos.y >= LockTriggerDistance && Mathf.Abs(localPos.x) < radius * 0.95f)
        {
            if (!IsSprintLocked)
            {
                IsSprintLocked = true;
                if (playerController != null) playerController.SetSprint(true);
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                StealMan.Core.MobileHaptics.TriggerHaptic();
            }
        }
        else if (IsSprintLocked && localPos.y < -20f)
        {
            // Pulling backward cancels sprint lock
            CancelSprintLock();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;

        activePointerId = -1;
        isPointerHeld = false;

        if (IsSprintLocked)
        {
            // Retain forward auto-sprint when thumb lifts
            targetDirection = Vector2.up;
            Direction = Vector2.up;
            if (joystickHandle != null)
            {
                joystickHandle.anchoredPosition = new Vector2(0f, radius * 0.85f);
            }
        }
        else
        {
            targetDirection = Vector2.zero;
            Direction = Vector2.zero;
            if (joystickHandle != null)
            {
                joystickHandle.anchoredPosition = Vector2.zero;
            }
            if (joystickArea != null)
            {
                joystickArea.anchoredPosition = defaultRingPosition;
            }
        }
    }

    public void CancelSprintLock()
    {
        if (!IsSprintLocked) return;
        IsSprintLocked = false;
        targetDirection = Vector2.zero;
        Direction = Vector2.zero;
        if (joystickHandle != null)
        {
            joystickHandle.anchoredPosition = Vector2.zero;
        }
        if (joystickArea != null)
        {
            joystickArea.anchoredPosition = defaultRingPosition;
        }
        if (playerController != null)
        {
            playerController.SetSprint(false);
        }
    }

    public void ResetJoystick()
    {
        activePointerId = -1;
        isPointerHeld = false;
        if (!IsSprintLocked)
        {
            targetDirection = Vector2.zero;
            Direction = Vector2.zero;
            if (joystickHandle != null)
            {
                joystickHandle.anchoredPosition = Vector2.zero;
            }
            if (joystickArea != null)
            {
                joystickArea.anchoredPosition = defaultRingPosition;
            }
        }
    }
}
