using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealMan.Audio;

namespace StealMan.UI
{
    /// <summary>
    /// James Bond / MI6 Espionage Handler Comms HUD:
    /// - Delivers dynamic tactical voice-over/text transmissions from "HQ // HANDLER OVERWATCH"
    /// - Holographic glassmorphic transmission card with animated typewriter effect and procedural radio ear-comm stingers
    /// - Intelligent objective tracking for L01-L10 with interactive minimized tactical pill
    /// - Informs the player of what to do next with espionage suspense and atmosphere
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [RequireComponent(typeof(AudioHighPassFilter))]
    [RequireComponent(typeof(AudioLowPassFilter))]
    public class EspionageHandlerHUD : MonoBehaviour
    {
        private static EspionageHandlerHUD instance;

        [Header("Canvas & Root")]
        private Canvas commsCanvas;
        private RectTransform cardRoot;
        private CanvasGroup cardCanvasGroup;

        [Header("UI Elements")]
        private TMP_Text headerText;
        private TMP_Text frequencyText;
        private TMP_Text bodyText;
        private Image cardBackground;
        private Image statusDotImage;

        [Header("Watch Dogs 2 Voice Waveform")]
        private RectTransform waveformRoot;
        private Image[] waveformBars;
        private const int WaveformBarCount = 6;

        [Header("Tactical Comms Audio (Radio-Earpiece Filtered)")]
        private AudioSource commsAudioSource;
        private AudioHighPassFilter commsHighPass;
        private AudioLowPassFilter commsLowPass;

        [Header("Tactical Pill (Minimized State)")]
        private RectTransform pillRoot;
        private TMP_Text pillText;
        private CanvasGroup pillCanvasGroup;
        private Button pillButton;

        private Coroutine transmissionRoutine;
        private Coroutine pulseRoutine;
        private Coroutine pillPulseRoutine;
        private bool isCardExpanded = true;
        private int currentLevelNumber = 1;
        private string activeShortObjective;
        private string activeDetailedObjective;

        public static EspionageHandlerHUD Instance
        {
            get
            {
                if (instance == null)
                {
                    var existing = FindAnyObjectByType<EspionageHandlerHUD>();
                    if (existing != null)
                    {
                        instance = existing;
                    }
                    else
                    {
                        var go = new GameObject("EspionageHandlerHUD");
                        instance = go.AddComponent<EspionageHandlerHUD>();
                    }
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            EnsureInScene(scene);
        }

        private static void EnsureInScene(UnityEngine.SceneManagement.Scene scene)
        {
            var match = Regex.Match(scene.name, @"^L(\d+)");
            if (!match.Success) return;

            if (FindAnyObjectByType<EspionageHandlerHUD>() == null)
            {
                var go = new GameObject("EspionageHandlerHUD");
                go.AddComponent<EspionageHandlerHUD>();
            }
        }

        private void Awake()
        {
            instance = this;
            BuildCommsUI();
        }

        private void Start()
        {
            var legacyHeader = GameObject.Find("GameplayHUD_Mobile/LevelHeader") ?? GameObject.Find("LevelHeader");
            if (legacyHeader != null)
            {
                legacyHeader.SetActive(false);
            }

            string sceneName = gameObject.scene.name;
            var match = Regex.Match(sceneName, @"L(\d+)");
            currentLevelNumber = match.Success && int.TryParse(match.Groups[1].Value, out int id) ? id : 1;
            activeShortObjective = GetShortObjective(currentLevelNumber);
            activeDetailedObjective = GetLevelBriefing(currentLevelNumber);
            if (pillText != null) pillText.text = $"DIRECTIVE | {activeShortObjective} >";

            if (CommsVoiceDatabase.Instance != null)
            {
                CommsVoiceDatabase.Instance.PlayLevelComms(currentLevelNumber, isIntro: true);
            }
            else
            {
                TransmitBriefing(activeDetailedObjective);
            }

            pulseRoutine = StartCoroutine(StatusDotPulse());
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                ToggleDirective();
            }
        }

        public void ToggleDirective()
        {
            if (!isCardExpanded)
            {
                TransmitBriefing(!string.IsNullOrEmpty(activeDetailedObjective) ? activeDetailedObjective : GetLevelBriefing(currentLevelNumber));
            }
            else
            {
                if (transmissionRoutine != null) StopCoroutine(transmissionRoutine);
                if (cardCanvasGroup != null)
                {
                    cardCanvasGroup.alpha = 0f;
                    cardCanvasGroup.blocksRaycasts = false;
                }
                if (pillCanvasGroup != null)
                {
                    pillCanvasGroup.alpha = 1f;
                    pillCanvasGroup.blocksRaycasts = true;
                }
                isCardExpanded = false;
                RefreshPillText();
            }
        }

        private static Sprite LoadSprite(string name)
        {
            var res = Resources.Load<Sprite>($"StealMan_HUD/{name}");
            if (res != null) return res;
            res = Resources.Load<Sprite>($"UI/StealMan_HUD/{name}");
            if (res != null) return res;
#if UNITY_EDITOR
            var s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/StealMan_HUD/{name}.png");
            if (s != null) return s;
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/UI/StealMan_HUD/{name}.png");
            if (s != null) return s;
#endif
            return null;
        }

        private void BuildCommsUI()
        {
            // 1. Ensure Canvas with Scale With Screen Size (1920x1080, match 0.5)
            commsCanvas = GetComponent<Canvas>();
            if (commsCanvas == null)
            {
                commsCanvas = gameObject.AddComponent<Canvas>();
                commsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                commsCanvas.sortingOrder = 450; // Below combat controls (500), above world

                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                gameObject.AddComponent<GraphicRaycaster>();
            }

            var cs = commsCanvas.GetComponent<CanvasScaler>();
            if (cs != null)
            {
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920, 1080);
                cs.matchWidthOrHeight = 0.5f;
            }

            // Safe Area Root to guarantee zero notch / camera cutout clipping
            Transform root = transform.Find("SafeAreaRoot");
            if (root == null)
            {
                var saObj = new GameObject("SafeAreaRoot", typeof(RectTransform));
                saObj.transform.SetParent(transform, false);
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

            // 2. Holographic Directive Card (Top Center - hud_directive_panel 9-slice)
            var cardObj = new GameObject("HandlerBriefingCard", typeof(RectTransform));
            cardObj.transform.SetParent(root, false);
            cardRoot = (RectTransform)cardObj.transform;
            cardRoot.anchorMin = new Vector2(0.5f, 1f);
            cardRoot.anchorMax = new Vector2(0.5f, 1f);
            cardRoot.pivot = new Vector2(0.5f, 1f);
            cardRoot.anchoredPosition = new Vector2(0f, -25f);
            cardRoot.sizeDelta = new Vector2(660f, 82f);

            cardCanvasGroup = cardObj.AddComponent<CanvasGroup>();

            // AAA Directive Panel Sprite
            cardBackground = cardObj.AddComponent<Image>();
            cardBackground.raycastTarget = false;
            var dirPanelSprite = LoadSprite("hud_directive_panel");
            if (dirPanelSprite != null)
            {
                cardBackground.sprite = dirPanelSprite;
                cardBackground.type = Image.Type.Sliced;
                cardBackground.color = Color.white;
            }
            else
            {
                cardBackground.color = new Color(0.03f, 0.06f, 0.10f, 0.85f);
            }

            // Audio Comms with Tactical Bandpass Filter
            commsAudioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
            commsAudioSource.playOnAwake = false;
            commsAudioSource.spatialBlend = 0f;
            commsAudioSource.volume = 0.95f;

            commsHighPass = GetComponent<AudioHighPassFilter>() ?? gameObject.AddComponent<AudioHighPassFilter>();
            commsHighPass.cutoffFrequency = 450f; // Radio earpiece high-pass

            commsLowPass = GetComponent<AudioLowPassFilter>() ?? gameObject.AddComponent<AudioLowPassFilter>();
            commsLowPass.cutoffFrequency = 3200f; // Radio earpiece low-pass

            // Blinking Status Dot
            var dotObj = new GameObject("StatusDot", typeof(RectTransform));
            dotObj.transform.SetParent(cardObj.transform, false);
            var dotRt = (RectTransform)dotObj.transform;
            dotRt.anchorMin = new Vector2(0f, 1f);
            dotRt.anchorMax = new Vector2(0f, 1f);
            dotRt.pivot = new Vector2(0f, 1f);
            dotRt.anchoredPosition = new Vector2(24f, -16f);
            dotRt.sizeDelta = new Vector2(10f, 10f);
            statusDotImage = dotObj.AddComponent<Image>();
            statusDotImage.raycastTarget = false;
            statusDotImage.color = new Color(0f, 1f, 0.6f, 1f);

            // Header Text (Watch Dogs 2 Caller ID)
            var hdrObj = new GameObject("HeaderText", typeof(RectTransform));
            hdrObj.transform.SetParent(cardObj.transform, false);
            var hRt = (RectTransform)hdrObj.transform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(0.55f, 1f);
            hRt.pivot = new Vector2(0f, 1f);
            hRt.anchoredPosition = new Vector2(42f, -14f);
            hRt.sizeDelta = new Vector2(340f, 22f);
            headerText = hdrObj.AddComponent<TextMeshProUGUI>();
            headerText.raycastTarget = false;
            headerText.fontSize = 12.5f;
            headerText.fontStyle = FontStyles.Bold;
            headerText.color = new Color(0f, 0.95f, 1f, 1f);
            headerText.text = "KAI // OUTSIDE LINE";

            // Watch Dogs 2 Animated Waveform Bars
            var waveObj = new GameObject("WaveformBars", typeof(RectTransform));
            waveObj.transform.SetParent(cardObj.transform, false);
            waveformRoot = (RectTransform)waveObj.transform;
            waveformRoot.anchorMin = new Vector2(0.56f, 1f);
            waveformRoot.anchorMax = new Vector2(0.68f, 1f);
            waveformRoot.pivot = new Vector2(0.5f, 1f);
            waveformRoot.anchoredPosition = new Vector2(0f, -14f);
            waveformRoot.sizeDelta = new Vector2(60f, 20f);

            waveformBars = new Image[WaveformBarCount];
            for (int i = 0; i < WaveformBarCount; i++)
            {
                var barObj = new GameObject($"WaveBar_{i}", typeof(RectTransform));
                barObj.transform.SetParent(waveformRoot, false);
                var bRt = (RectTransform)barObj.transform;
                bRt.anchorMin = new Vector2(0f, 0.5f);
                bRt.anchorMax = new Vector2(0f, 0.5f);
                bRt.pivot = new Vector2(0.5f, 0.5f);
                bRt.anchoredPosition = new Vector2(i * 9f + 6f, 0f);
                bRt.sizeDelta = new Vector2(4f, 6f);

                var img = barObj.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = new Color(0f, 0.95f, 1f, 0.95f);
                waveformBars[i] = img;
            }

            // Frequency / Anomaly Log Display
            var freqObj = new GameObject("FrequencyText", typeof(RectTransform));
            freqObj.transform.SetParent(cardObj.transform, false);
            var fRt = (RectTransform)freqObj.transform;
            fRt.anchorMin = new Vector2(0.7f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(1f, 1f);
            fRt.anchoredPosition = new Vector2(-24f, -14f);
            fRt.sizeDelta = new Vector2(200f, 22f);
            frequencyText = freqObj.AddComponent<TextMeshProUGUI>();
            frequencyText.raycastTarget = false;
            frequencyText.alignment = TextAlignmentOptions.Right;
            frequencyText.fontSize = 11f;
            frequencyText.color = new Color(0.5f, 0.7f, 0.85f, 0.8f);
            frequencyText.text = "ANOMALY SECTOR // LOG";

            // Body Directive Text (Typewriter target with generous safe margins)
            var bodyObj = new GameObject("BodyText", typeof(RectTransform));
            bodyObj.transform.SetParent(cardObj.transform, false);
            var boRt = (RectTransform)bodyObj.transform;
            boRt.anchorMin = new Vector2(0f, 0f);
            boRt.anchorMax = new Vector2(1f, 1f);
            boRt.offsetMin = new Vector2(24f, 8f);
            boRt.offsetMax = new Vector2(-24f, -32f);
            bodyText = bodyObj.AddComponent<TextMeshProUGUI>();
            bodyText.raycastTarget = false;
            bodyText.fontSize = 12f;
            bodyText.enableWordWrapping = true;
            bodyText.overflowMode = TextOverflowModes.Ellipsis;
            bodyText.color = Color.white;
            bodyText.text = "";

            // 3. Minimized Tactical Pill (Clean Ergonomic Badge with 0.94x press feedback)
            var pillObj = new GameObject("TacticalObjectivePill", typeof(RectTransform));
            pillObj.transform.SetParent(root, false);
            pillRoot = (RectTransform)pillObj.transform;
            pillRoot.anchorMin = new Vector2(0.5f, 1f);
            pillRoot.anchorMax = new Vector2(0.5f, 1f);
            pillRoot.pivot = new Vector2(0.5f, 1f);
            pillRoot.anchoredPosition = new Vector2(0f, -25f);
            pillRoot.sizeDelta = new Vector2(520f, 44f);

            pillCanvasGroup = pillObj.AddComponent<CanvasGroup>();
            pillCanvasGroup.alpha = 0f;
            pillCanvasGroup.blocksRaycasts = false;

            var pBg = pillObj.AddComponent<Image>();
            pBg.raycastTarget = false;
            pBg.color = new Color(0.03f, 0.07f, 0.12f, 0.82f);

            var pBorder = new GameObject("PillBorder", typeof(RectTransform));
            pBorder.transform.SetParent(pillObj.transform, false);
            var pbRt = (RectTransform)pBorder.transform;
            pbRt.anchorMin = Vector2.zero;
            pbRt.anchorMax = Vector2.one;
            pbRt.sizeDelta = Vector2.zero;
            var pbImg = pBorder.AddComponent<Image>();
            pbImg.raycastTarget = false;
            pbImg.color = new Color(0f, 0.85f, 1f, 0.28f);

            var ptObj = new GameObject("PillText", typeof(RectTransform));
            ptObj.transform.SetParent(pillObj.transform, false);
            var ptRt = (RectTransform)ptObj.transform;
            ptRt.anchorMin = Vector2.zero;
            ptRt.anchorMax = Vector2.one;
            ptRt.offsetMin = new Vector2(14f, 0f);
            ptRt.offsetMax = new Vector2(-14f, 0f);
            pillText = ptObj.AddComponent<TextMeshProUGUI>();
            pillText.raycastTarget = false;
            pillText.alignment = TextAlignmentOptions.Center;
            pillText.fontSize = 12f;
            pillText.fontStyle = FontStyles.Bold;
            pillText.color = new Color(0.2f, 0.95f, 0.8f, 1f);
            pillText.text = "DIRECTIVE | INFILTRATE & EXTRACT >";

            pillObj.AddComponent<TactileButtonFeedback>();

            pillButton = pillObj.AddComponent<Button>();
            pillButton.onClick.AddListener(() =>
            {
                if (!isCardExpanded)
                {
                    TransmitBriefing(!string.IsNullOrEmpty(activeDetailedObjective) ? activeDetailedObjective : GetLevelBriefing(currentLevelNumber));
                }
            });
        }

        private IEnumerator StatusDotPulse()
        {
            while (true)
            {
                if (statusDotImage != null)
                {
                    float alpha = 0.4f + 0.6f * Mathf.PingPong(Time.unscaledTime * 3f, 1f);
                    Color c = statusDotImage.color;
                    c.a = alpha;
                    statusDotImage.color = c;
                }
                yield return null;
            }
        }

        public static bool IsVoiceAudioPlaying =>
            instance != null && instance.commsAudioSource != null && instance.commsAudioSource.isPlaying;

        public void TransmitBriefing(string message, float lingerSeconds = 4.5f)
        {
            TriggerVoice("KAI // OUTSIDE LINE", message, null, lingerSeconds);
        }

        public static void TriggerVoiceComms(string callerId, string subtitle, AudioClip clip, float lingerSeconds = 1.5f)
        {
            if (Instance != null)
            {
                Instance.TriggerVoice(callerId, subtitle, clip, lingerSeconds);
            }
        }

        private void TriggerVoice(string callerId, string subtitle, AudioClip clip, float lingerSeconds)
        {
            if (transmissionRoutine != null)
            {
                StopCoroutine(transmissionRoutine);
            }
            transmissionRoutine = StartCoroutine(VoiceCommsRoutine(callerId, subtitle, clip, lingerSeconds));
        }

        private IEnumerator VoiceCommsRoutine(string callerId, string fullText, AudioClip voiceClip, float lingerSeconds)
        {
            isCardExpanded = true;

            if (headerText != null && !string.IsNullOrEmpty(callerId))
            {
                headerText.text = callerId;
            }

            // Play voice clip through radio-filtered comms audio source, or procedural radio chirp
            if (voiceClip != null && commsAudioSource != null)
            {
                commsAudioSource.clip = voiceClip;
                commsAudioSource.Play();
            }
            else
            {
                EspionageAudio.PlayRadioChirp();
            }

            // Hide pill, reveal card
            if (pillCanvasGroup != null)
            {
                pillCanvasGroup.alpha = 0f;
                pillCanvasGroup.blocksRaycasts = false;
            }
            if (cardCanvasGroup != null)
            {
                cardCanvasGroup.alpha = 1f;
                cardCanvasGroup.blocksRaycasts = true;
            }

            if (bodyText != null) bodyText.text = "";

            // Typewriter effect synced with speech
            float speechDuration = voiceClip != null ? voiceClip.length : Mathf.Max(2.5f, fullText.Length * 0.035f);
            float charDelay = Mathf.Clamp(speechDuration / Mathf.Max(1, fullText.Length), 0.015f, 0.045f);

            int charIndex = 0;
            float elapsedSpeech = 0f;

            while (elapsedSpeech < speechDuration || charIndex < fullText.Length)
            {
                elapsedSpeech += Time.unscaledDeltaTime;

                // Advance typewriter text
                int targetChar = Mathf.Min(fullText.Length, Mathf.FloorToInt(elapsedSpeech / charDelay));
                if (targetChar > charIndex && bodyText != null)
                {
                    charIndex = targetChar;
                    bodyText.text = fullText.Substring(0, charIndex) + "<color=#00F0FF>_</color>";
                }

                // Animate Watch Dogs 2 Waveform visualizer bars
                if (waveformBars != null)
                {
                    bool isPlayingAudio = (commsAudioSource != null && commsAudioSource.isPlaying) || (elapsedSpeech < speechDuration);
                    for (int b = 0; b < waveformBars.Length; b++)
                    {
                        if (waveformBars[b] != null)
                        {
                            float barH = 5f;
                            if (isPlayingAudio)
                            {
                                float wave = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f + b * 1.15f));
                                barH = 6f + 18f * wave * (0.6f + Mathf.PingPong(Time.unscaledTime * 4f + b, 0.4f));
                            }
                            waveformBars[b].rectTransform.sizeDelta = new Vector2(4f, barH);
                        }
                    }
                }

                yield return null;
            }

            if (bodyText != null) bodyText.text = fullText;

            // Reset waveform bars to idle resting height
            if (waveformBars != null)
            {
                for (int b = 0; b < waveformBars.Length; b++)
                {
                    if (waveformBars[b] != null) waveformBars[b].rectTransform.sizeDelta = new Vector2(4f, 5f);
                }
            }

            // Linger
            yield return new WaitForSecondsRealtime(lingerSeconds);

            // Minimize card smoothly into tactical pill
            float animTime = 0.35f;
            float elapsed = 0f;
            while (elapsed < animTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / animTime);
                if (cardCanvasGroup != null) cardCanvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
                if (pillCanvasGroup != null) pillCanvasGroup.alpha = Mathf.Lerp(0f, 1f, t);
                yield return null;
            }

            if (cardCanvasGroup != null)
            {
                cardCanvasGroup.alpha = 0f;
                cardCanvasGroup.blocksRaycasts = false;
            }

            if (pillCanvasGroup != null)
            {
                pillCanvasGroup.alpha = 1f;
                pillCanvasGroup.blocksRaycasts = true;
            }
            isCardExpanded = false;

            RefreshPillText();
        }

        public void RefreshPillText()
        {
            if (pillText != null)
            {
                string obj = !string.IsNullOrEmpty(activeShortObjective) ? activeShortObjective : GetShortObjective(currentLevelNumber);
                pillText.text = $"DIRECTIVE | {obj} >";
            }
        }

        public static void SetPersistentObjective(string shortObjective, string detailedObjective = null, bool pulsePill = true)
        {
            if (Instance != null)
            {
                Instance.ApplyPersistentObjective(shortObjective, detailedObjective, pulsePill);
            }
        }

        public void ApplyPersistentObjective(string shortObjective, string detailedObjective = null, bool pulsePill = true)
        {
            if (!string.IsNullOrWhiteSpace(shortObjective))
            {
                activeShortObjective = shortObjective;
            }
            if (!string.IsNullOrWhiteSpace(detailedObjective))
            {
                activeDetailedObjective = detailedObjective;
            }
            RefreshPillText();

            if (pulsePill && pillRoot != null && gameObject.activeInHierarchy)
            {
                if (pillPulseRoutine != null) StopCoroutine(pillPulseRoutine);
                pillPulseRoutine = StartCoroutine(PulsePillRoutine());
            }
        }

        private IEnumerator PulsePillRoutine()
        {
            if (pillRoot == null) yield break;
            float elapsed = 0f;
            float duration = 0.4f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float s = 1f + Mathf.Sin((elapsed / duration) * Mathf.PI) * 0.08f;
                pillRoot.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            pillRoot.localScale = Vector3.one;
            pillPulseRoutine = null;
        }

        public static void PostUpdate(string updateMessage)
        {
            TriggerVoiceComms("KAI // OUTSIDE LINE", updateMessage, null, 2.5f);
        }

        private string GetLevelBriefing(int level)
        {
            switch (level)
            {
                case 1:
                    return "Fell into the experimental test pit during the heist... The facility is locking down. Move through the corridor and find the exit portal.";
                case 2:
                    return "Something changed down here... Your shadow is moving independently. Tap SHADOW to detach, scout through the grate, recall, and extract.";
                case 3:
                    return "Your shadow can rip silhouettes into the void. Detach your shadow, steal the blast door to phase through, recall, and escape.";
                case 4:
                    return "Armed security patrols the gantry. Use CQC Strike or Shadow Disarm to take down the guard, secure the carbine, lower the drawbridge, and extract.";
                case 5:
                    return "Hostile wing ahead. Cut the power junction with your shadow or silence sentries with CQC / suppressed headshots to reach Extraction.";
                case 6:
                    return "Containment alarm grid online. Steal the first gate, stay hidden behind cover, disable or outlast any alarm, and breach the extraction chamber.";
                case 7:
                    return "Sector 7 is in complete blackout. Use your flashlight, send your shadow to flip the power breaker, lower the bridge, and extract.";
                case 8:
                    return "Sweeping red containment lasers block the transit wing. Sabotage the power junction with your shadow, clear sentries, and breach the exit door.";
                case 9:
                    return "Black-site perimeter checkpoint with four sentries. Take the high or low cover route, clear convergence, lower the drawbridge, and escape.";
                case 10:
                    return "Central vault breakout! Fight through the courtyard, lower the bridge, breach the inner bulkhead, survive Lockdown, and hit the extraction portal!";
                default:
                    return "Containment breach active. Clear facility obstacles and escape the sector.";
            }
        }

        private string GetShortObjective(int level)
        {
            switch (level)
            {
                case 1: return "Follow Corridor to Exit Portal";
                case 2: return "Tap SHADOW to Detach & Scout";
                case 3: return "Steal Blast Door & Escape";
                case 4: return "Take Carbine & Lower Bridge";
                case 5: return "Sabotage Junction & Breach";
                case 6: return "Breach Gates & Evade Alarm";
                case 7: return "Flip Power Breaker (Shadow)";
                case 8: return "Cut Laser Junction & Breach";
                case 9: return "Infiltrate Hall & Lower Bridge";
                case 10: return "Breach Vault & Escape Lockdown";
                default: return "Break Out of Facility";
            }
        }
    }
}
