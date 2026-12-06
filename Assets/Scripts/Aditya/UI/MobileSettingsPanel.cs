using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Mohit.MetaSystems;

namespace StealMan.UI
{
    /// <summary>
    /// AAA Dark-Glass + Cyan Mobile Settings Panel matching StealMan_HUD aesthetic.
    /// Provides 4 clean tabs: AUDIO, CONTROLS, GRAPHICS, GAMEPLAY.
    /// Live immediate application + PlayerPrefs persistence via SettingsManager.
    /// </summary>
    public class MobileSettingsPanel : MonoBehaviour
    {
        public static MobileSettingsPanel Instance { get; private set; }

        private GameObject panelRoot;
        private CanvasGroup canvasGroup;
        private Action onCloseCallback;

        // Tabs
        private readonly List<Button> tabButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> tabTexts = new List<TextMeshProUGUI>();
        private readonly List<GameObject> tabPages = new List<GameObject>();
        private int currentTabIndex = 0;

        // Sprites
        private Sprite panelSprite;

        // UI Controls references for live updates
        private Slider masterSlider, sfxSlider, musicSlider;
        private TextMeshProUGUI masterValText, sfxValText, musicValText;
        private Button muteToggleBtn;
        private TextMeshProUGUI muteToggleText;

        private Slider camSensSlider, aimSensSlider, hudOpacitySlider;
        private TextMeshProUGUI camSensValText, aimSensValText, hudOpacityValText;
        private Button invertYToggleBtn, buttonLabelsToggleBtn, autoSprintToggleBtn;
        private TextMeshProUGUI invertYToggleText, buttonLabelsToggleText, autoSprintToggleText;

        private readonly List<Button> qualityButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> qualityTexts = new List<TextMeshProUGUI>();
        private readonly List<Button> fpsButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> fpsTexts = new List<TextMeshProUGUI>();
        private Button shadowsToggleBtn;
        private TextMeshProUGUI shadowsToggleText;

        private Button slowMoToggleBtn, hapticsToggleBtn;
        private TextMeshProUGUI slowMoToggleText, hapticsToggleText;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            LoadSprites();
        }

        private void LoadSprites()
        {
            panelSprite = Resources.Load<Sprite>("StealMan_HUD/hud_directive_panel");
            if (panelSprite == null)
                panelSprite = Resources.Load<Sprite>("UI/StealMan_HUD/hud_directive_panel");
#if UNITY_EDITOR
            if (panelSprite == null)
                panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/StealMan_HUD/hud_directive_panel.png");
            if (panelSprite == null)
                panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/StealMan_HUD/hud_directive_panel.png");
#endif
        }

        public void Open(Action onClose = null)
        {
            onCloseCallback = onClose;

            if (panelRoot == null)
            {
                BuildSettingsUI();
            }

            RefreshAllControlValues();
            SelectTab(currentTabIndex);

            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        public void Close()
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.Save();
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            onCloseCallback?.Invoke();
            onCloseCallback = null;
        }

        private void BuildSettingsUI()
        {
            // Root full-screen overlay
            panelRoot = new GameObject("MobileSettingsPanel_Root", typeof(RectTransform));
            panelRoot.transform.SetParent(transform, false);

            var rootRt = (RectTransform)panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.sizeDelta = Vector2.zero;

            var bgImg = panelRoot.AddComponent<Image>();
            bgImg.color = new Color(0.02f, 0.04f, 0.08f, 0.88f);

            canvasGroup = panelRoot.AddComponent<CanvasGroup>();

            // Center Window Card (Portrait Optimized: 740 x 620)
            var cardObj = new GameObject("SettingsCard", typeof(RectTransform));
            cardObj.transform.SetParent(panelRoot.transform, false);
            var cardRt = (RectTransform)cardObj.transform;
            cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(740f, 620f);

            var cardImg = cardObj.AddComponent<Image>();
            if (panelSprite != null)
            {
                cardImg.sprite = panelSprite;
                cardImg.type = Image.Type.Sliced;
                cardImg.color = Color.white;
            }
            else
            {
                cardImg.color = new Color(0.04f, 0.08f, 0.14f, 0.96f);
            }

            // Top Header: Status dot + Title + Close Button
            var dotObj = new GameObject("StatusDot", typeof(RectTransform));
            dotObj.transform.SetParent(cardObj.transform, false);
            var dRt = (RectTransform)dotObj.transform;
            dRt.anchorMin = dRt.anchorMax = dRt.pivot = new Vector2(0f, 1f);
            dRt.anchoredPosition = new Vector2(24f, -22f);
            dRt.sizeDelta = new Vector2(10f, 10f);
            var dotImg = dotObj.AddComponent<Image>();
            dotImg.color = new Color(0f, 1f, 0.6f, 1f);

            var titleObj = new GameObject("HeaderTitle", typeof(RectTransform));
            titleObj.transform.SetParent(cardObj.transform, false);
            var tRt = (RectTransform)titleObj.transform;
            tRt.anchorMin = tRt.anchorMax = tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(44f, -18f);
            tRt.sizeDelta = new Vector2(480f, 26f);
            var tTmp = titleObj.AddComponent<TextMeshProUGUI>();
            tTmp.fontSize = 15f;
            tTmp.fontStyle = FontStyles.Bold;
            tTmp.color = new Color(0f, 0.95f, 1f, 1f);
            tTmp.text = "OPERATIVE SYSTEM // CONFIGURATION";

            // Close Button [X]
            var closeObj = new GameObject("CloseButton", typeof(RectTransform));
            closeObj.transform.SetParent(cardObj.transform, false);
            var cRt = (RectTransform)closeObj.transform;
            cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-20f, -14f);
            cRt.sizeDelta = new Vector2(40f, 34f);
            var cBtn = closeObj.AddComponent<Button>();
            var cImg = closeObj.AddComponent<Image>();
            cImg.color = new Color(0.12f, 0.22f, 0.32f, 0.8f);
            var cTextObj = new GameObject("XText", typeof(RectTransform));
            cTextObj.transform.SetParent(closeObj.transform, false);
            var cxRt = (RectTransform)cTextObj.transform;
            cxRt.anchorMin = Vector2.zero;
            cxRt.anchorMax = Vector2.one;
            cxRt.sizeDelta = Vector2.zero;
            var cxTmp = cTextObj.AddComponent<TextMeshProUGUI>();
            cxTmp.alignment = TextAlignmentOptions.Center;
            cxTmp.fontSize = 14f;
            cxTmp.fontStyle = FontStyles.Bold;
            cxTmp.color = Color.white;
            cxTmp.text = "X";
            cBtn.onClick.AddListener(() =>
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                Close();
            });

            // Tab Bar (Horizontal, 4 Tabs)
            var tabRoot = new GameObject("TabBar", typeof(RectTransform));
            tabRoot.transform.SetParent(cardObj.transform, false);
            var trRt = (RectTransform)tabRoot.transform;
            trRt.anchorMin = trRt.anchorMax = trRt.pivot = new Vector2(0.5f, 1f);
            trRt.anchoredPosition = new Vector2(0f, -54f);
            trRt.sizeDelta = new Vector2(680f, 40f);

            string[] tabNames = { "AUDIO", "CONTROLS", "GRAPHICS", "GAMEPLAY" };
            float tabWidth = 680f / tabNames.Length;

            for (int i = 0; i < tabNames.Length; i++)
            {
                int tabIdx = i;
                var tabObj = new GameObject($"Tab_{tabNames[i]}", typeof(RectTransform));
                tabObj.transform.SetParent(tabRoot.transform, false);
                var tbRt = (RectTransform)tabObj.transform;
                tbRt.anchorMin = tbRt.anchorMax = new Vector2(0f, 0.5f);
                tbRt.pivot = new Vector2(0.5f, 0.5f);
                tbRt.anchoredPosition = new Vector2(i * tabWidth + tabWidth * 0.5f, 0f);
                tbRt.sizeDelta = new Vector2(tabWidth - 6f, 36f);

                var tbImg = tabObj.AddComponent<Image>();
                tbImg.color = new Color(0.06f, 0.12f, 0.20f, 0.9f);

                var tbBtn = tabObj.AddComponent<Button>();
                var txtObj = new GameObject("TabText", typeof(RectTransform));
                txtObj.transform.SetParent(tabObj.transform, false);
                var txRt = (RectTransform)txtObj.transform;
                txRt.anchorMin = Vector2.zero;
                txRt.anchorMax = Vector2.one;
                txRt.sizeDelta = Vector2.zero;
                var txTmp = txtObj.AddComponent<TextMeshProUGUI>();
                txTmp.alignment = TextAlignmentOptions.Center;
                txTmp.fontSize = 12f;
                txTmp.fontStyle = FontStyles.Bold;
                txTmp.color = Color.white;
                txTmp.text = tabNames[i];

                tbBtn.onClick.AddListener(() =>
                {
                    StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    SelectTab(tabIdx);
                });

                tabButtons.Add(tbBtn);
                tabTexts.Add(txTmp);
            }

            // Tab Content Host Container
            var contentHost = new GameObject("TabContentHost", typeof(RectTransform));
            contentHost.transform.SetParent(cardObj.transform, false);
            var chRt = (RectTransform)contentHost.transform;
            chRt.anchorMin = Vector2.zero;
            chRt.anchorMax = Vector2.one;
            chRt.offsetMin = new Vector2(24f, 36f);
            chRt.offsetMax = new Vector2(-24f, -100f);

            // Build Individual Tab Pages
            tabPages.Add(BuildAudioPage(contentHost.transform));
            tabPages.Add(BuildControlsPage(contentHost.transform));
            tabPages.Add(BuildGraphicsPage(contentHost.transform));
            tabPages.Add(BuildGameplayPage(contentHost.transform));

            // Bottom Footer
            var footerObj = new GameObject("FooterText", typeof(RectTransform));
            footerObj.transform.SetParent(cardObj.transform, false);
            var fRt = (RectTransform)footerObj.transform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 10f);
            fRt.sizeDelta = new Vector2(732f, 20f);
            var fTmp = footerObj.AddComponent<TextMeshProUGUI>();
            fTmp.alignment = TextAlignmentOptions.Center;
            fTmp.fontSize = 10f;
            fTmp.color = new Color(0.4f, 0.65f, 0.85f, 0.8f);
            fTmp.text = "SETTINGS APPLIED LIVE // PERSISTED AUTOMATICALLY";
        }

        private GameObject BuildAudioPage(Transform parent)
        {
            var page = CreatePageRoot(parent, "AudioPage");

            masterSlider = CreateSliderRow(page.transform, 0, "MASTER VOLUME", (v) =>
            {
                SettingsManager.Instance?.SetMasterVolume(v);
                if (masterValText != null) masterValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            }, out masterValText);

            sfxSlider = CreateSliderRow(page.transform, 1, "SFX VOLUME", (v) =>
            {
                SettingsManager.Instance?.SetSfxVolume(v);
                if (sfxValText != null) sfxValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            }, out sfxValText);

            musicSlider = CreateSliderRow(page.transform, 2, "MUSIC / AMBIENCE", (v) =>
            {
                SettingsManager.Instance?.SetMusicVolume(v);
                if (musicValText != null) musicValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            }, out musicValText);

            muteToggleBtn = CreateToggleRow(page.transform, 3, "MUTE ALL AUDIO", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetMuted(!SettingsManager.Instance.IsMuted);
                    UpdateToggleVisual(muteToggleBtn, muteToggleText, SettingsManager.Instance.IsMuted);
                }
            }, out muteToggleText);

            return page;
        }

        private GameObject BuildControlsPage(Transform parent)
        {
            var page = CreatePageRoot(parent, "ControlsPage");

            camSensSlider = CreateSliderRow(page.transform, 0, "CAMERA SENSITIVITY", (v) =>
            {
                SettingsManager.Instance?.SetCameraSensitivity(v);
                if (camSensValText != null) camSensValText.text = $"{v:0.0}x";
            }, out camSensValText, 0.4f, 2.5f);

            aimSensSlider = CreateSliderRow(page.transform, 1, "AIM / SCOPE SENSITIVITY", (v) =>
            {
                SettingsManager.Instance?.SetAimSensitivity(v);
                if (aimSensValText != null) aimSensValText.text = $"{v:0.0}x";
            }, out aimSensValText, 0.3f, 2.0f);

            hudOpacitySlider = CreateSliderRow(page.transform, 2, "HUD OPACITY", (v) =>
            {
                SettingsManager.Instance?.SetHudOpacity(v);
                if (hudOpacityValText != null) hudOpacityValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            }, out hudOpacityValText, 0.4f, 1.0f);

            invertYToggleBtn = CreateToggleRow(page.transform, 3, "INVERT Y-AXIS", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetInvertY(!SettingsManager.Instance.InvertY);
                    UpdateToggleVisual(invertYToggleBtn, invertYToggleText, SettingsManager.Instance.InvertY);
                }
            }, out invertYToggleText);

            buttonLabelsToggleBtn = CreateToggleRow(page.transform, 4, "SHOW BUTTON LABELS", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetShowButtonLabels(!SettingsManager.Instance.ShowButtonLabels);
                    UpdateToggleVisual(buttonLabelsToggleBtn, buttonLabelsToggleText, SettingsManager.Instance.ShowButtonLabels);
                }
            }, out buttonLabelsToggleText);

            autoSprintToggleBtn = CreateToggleRow(page.transform, 5, "AUTO-SPRINT (JOYSTICK OUTER RING)", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetAutoSprint(!SettingsManager.Instance.AutoSprint);
                    UpdateToggleVisual(autoSprintToggleBtn, autoSprintToggleText, SettingsManager.Instance.AutoSprint);
                }
            }, out autoSprintToggleText);

            return page;
        }

        private GameObject BuildGraphicsPage(Transform parent)
        {
            var page = CreatePageRoot(parent, "GraphicsPage");

            // Quality Presets (Low, Medium, High)
            CreateSegmentedRow(page.transform, 0, "GRAPHICS PRESET", new[] { "LOW", "MEDIUM", "HIGH" }, (idx) =>
            {
                SettingsManager.Instance?.SetQuality(idx);
                RefreshQualityButtons(idx);
            }, qualityButtons, qualityTexts);

            // Target Frame Rate (30 FPS / 60 FPS)
            CreateSegmentedRow(page.transform, 1, "TARGET FRAME RATE", new[] { "30 FPS", "60 FPS" }, (idx) =>
            {
                bool fps60 = idx == 1;
                SettingsManager.Instance?.SetFps60(fps60);
                RefreshFpsButtons(fps60);
            }, fpsButtons, fpsTexts);

            // Dynamic Shadows
            shadowsToggleBtn = CreateToggleRow(page.transform, 2, "DYNAMIC SHADOWS", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetShadowsEnabled(!SettingsManager.Instance.ShadowsEnabled);
                    UpdateToggleVisual(shadowsToggleBtn, shadowsToggleText, SettingsManager.Instance.ShadowsEnabled);
                }
            }, out shadowsToggleText);

            return page;
        }

        private GameObject BuildGameplayPage(Transform parent)
        {
            var page = CreatePageRoot(parent, "GameplayPage");

            slowMoToggleBtn = CreateToggleRow(page.transform, 0, "AIM AUTO SLOW-MO", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetAimAutoSlowMo(!SettingsManager.Instance.AimAutoSlowMo);
                    UpdateToggleVisual(slowMoToggleBtn, slowMoToggleText, SettingsManager.Instance.AimAutoSlowMo);
                }
            }, out slowMoToggleText);

            hapticsToggleBtn = CreateToggleRow(page.transform, 1, "VIBRATION / HAPTICS", () =>
            {
                if (SettingsManager.Instance != null)
                {
                    SettingsManager.Instance.SetHapticsEnabled(!SettingsManager.Instance.HapticsEnabled);
                    UpdateToggleVisual(hapticsToggleBtn, hapticsToggleText, SettingsManager.Instance.HapticsEnabled);
                }
            }, out hapticsToggleText);

            // Reset to defaults button
            var resetObj = new GameObject("ResetDefaultsBtn", typeof(RectTransform));
            resetObj.transform.SetParent(page.transform, false);
            var rRt = (RectTransform)resetObj.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, -170f);
            rRt.sizeDelta = new Vector2(340f, 48f);

            var rImg = resetObj.AddComponent<Image>();
            rImg.color = new Color(0.6f, 0.15f, 0.15f, 0.9f);
            var rBtn = resetObj.AddComponent<Button>();

            var rTxtObj = new GameObject("ResetText", typeof(RectTransform));
            rTxtObj.transform.SetParent(resetObj.transform, false);
            var rtxRt = (RectTransform)rTxtObj.transform;
            rtxRt.anchorMin = Vector2.zero;
            rtxRt.anchorMax = Vector2.one;
            rtxRt.sizeDelta = Vector2.zero;
            var rTmp = rTxtObj.AddComponent<TextMeshProUGUI>();
            rTmp.alignment = TextAlignmentOptions.Center;
            rTmp.fontSize = 12.5f;
            rTmp.fontStyle = FontStyles.Bold;
            rTmp.color = Color.white;
            rTmp.text = "RESET TO DEFAULTS";

            rBtn.onClick.AddListener(() =>
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                SettingsManager.Instance?.ResetToDefaults();
                RefreshAllControlValues();
            });

            return page;
        }

        private GameObject CreatePageRoot(Transform parent, string name)
        {
            var page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            var rt = (RectTransform)page.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            return page;
        }

        private Slider CreateSliderRow(Transform parent, int index, string label, Action<float> onValueChanged, out TextMeshProUGUI valueTextOut, float min = 0f, float max = 1f)
        {
            float rowY = -index * 58f - 10f;

            var rowObj = new GameObject($"Row_{label}", typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            var rRt = (RectTransform)rowObj.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, rowY);
            rRt.sizeDelta = new Vector2(680f, 48f);

            // Label
            var lObj = new GameObject("Label", typeof(RectTransform));
            lObj.transform.SetParent(rowObj.transform, false);
            var lRt = (RectTransform)lObj.transform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.42f, 1f);
            lRt.sizeDelta = Vector2.zero;
            lRt.anchoredPosition = Vector2.zero;
            var lTmp = lObj.AddComponent<TextMeshProUGUI>();
            lTmp.fontSize = 11.5f;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.color = Color.white;
            lTmp.text = label;
            lTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // Slider
            var sObj = new GameObject("Slider", typeof(RectTransform));
            sObj.transform.SetParent(rowObj.transform, false);
            var sRt = (RectTransform)sObj.transform;
            sRt.anchorMin = new Vector2(0.44f, 0.2f);
            sRt.anchorMax = new Vector2(0.86f, 0.8f);
            sRt.sizeDelta = Vector2.zero;

            var sBg = sObj.AddComponent<Image>();
            sBg.color = new Color(0.1f, 0.16f, 0.24f, 0.9f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sObj.transform, false);
            var faRt = (RectTransform)fillArea.transform;
            faRt.anchorMin = Vector2.zero;
            faRt.anchorMax = Vector2.one;
            faRt.sizeDelta = Vector2.zero;

            var fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = (RectTransform)fill.transform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.sizeDelta = Vector2.zero;
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0f, 0.95f, 1f, 0.9f);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sObj.transform, false);
            var haRt = (RectTransform)handleArea.transform;
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.sizeDelta = Vector2.zero;

            var handle = new GameObject("Handle", typeof(RectTransform));
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = (RectTransform)handle.transform;
            hRt.sizeDelta = new Vector2(24f, 24f);
            var hImg = handle.AddComponent<Image>();
            hImg.color = Color.white;

            var slider = sObj.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.minValue = min;
            slider.maxValue = max;
            slider.onValueChanged.AddListener((v) => onValueChanged?.Invoke(v));

            // Value text
            var vObj = new GameObject("ValueText", typeof(RectTransform));
            vObj.transform.SetParent(rowObj.transform, false);
            var vRt = (RectTransform)vObj.transform;
            vRt.anchorMin = new Vector2(0.88f, 0f);
            vRt.anchorMax = new Vector2(1f, 1f);
            vRt.sizeDelta = Vector2.zero;
            var vTmp = vObj.AddComponent<TextMeshProUGUI>();
            vTmp.fontSize = 11.5f;
            vTmp.fontStyle = FontStyles.Bold;
            vTmp.color = new Color(0f, 0.95f, 1f, 1f);
            vTmp.alignment = TextAlignmentOptions.MidlineRight;
            valueTextOut = vTmp;

            return slider;
        }

        private Button CreateToggleRow(Transform parent, int index, string label, Action onToggle, out TextMeshProUGUI toggleTextOut)
        {
            float rowY = -index * 58f - 10f;

            var rowObj = new GameObject($"Row_{label}", typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            var rRt = (RectTransform)rowObj.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, rowY);
            rRt.sizeDelta = new Vector2(680f, 48f);

            // Label
            var lObj = new GameObject("Label", typeof(RectTransform));
            lObj.transform.SetParent(rowObj.transform, false);
            var lRt = (RectTransform)lObj.transform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.68f, 1f);
            lRt.sizeDelta = Vector2.zero;
            var lTmp = lObj.AddComponent<TextMeshProUGUI>();
            lTmp.fontSize = 11.5f;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.color = Color.white;
            lTmp.text = label;
            lTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // Toggle Button (width 140, height 38)
            var tObj = new GameObject("ToggleBtn", typeof(RectTransform));
            tObj.transform.SetParent(rowObj.transform, false);
            var tRt = (RectTransform)tObj.transform;
            tRt.anchorMin = tRt.anchorMax = new Vector2(1f, 0.5f);
            tRt.pivot = new Vector2(1f, 0.5f);
            tRt.anchoredPosition = Vector2.zero;
            tRt.sizeDelta = new Vector2(140f, 38f);

            var tImg = tObj.AddComponent<Image>();
            tImg.color = new Color(0.08f, 0.16f, 0.24f, 0.95f);
            var tBtn = tObj.AddComponent<Button>();

            var txtObj = new GameObject("ToggleText", typeof(RectTransform));
            txtObj.transform.SetParent(tObj.transform, false);
            var txRt = (RectTransform)txtObj.transform;
            txRt.anchorMin = Vector2.zero;
            txRt.anchorMax = Vector2.one;
            txRt.sizeDelta = Vector2.zero;
            var txTmp = txtObj.AddComponent<TextMeshProUGUI>();
            txTmp.alignment = TextAlignmentOptions.Center;
            txTmp.fontSize = 11f;
            txTmp.fontStyle = FontStyles.Bold;
            toggleTextOut = txTmp;

            tBtn.onClick.AddListener(() =>
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                onToggle?.Invoke();
            });

            return tBtn;
        }

        private void CreateSegmentedRow(Transform parent, int index, string label, string[] options, Action<int> onSelected, List<Button> buttonsList, List<TextMeshProUGUI> textsList)
        {
            float rowY = -index * 58f - 10f;

            var rowObj = new GameObject($"Row_{label}", typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            var rRt = (RectTransform)rowObj.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, rowY);
            rRt.sizeDelta = new Vector2(680f, 48f);

            var lObj = new GameObject("Label", typeof(RectTransform));
            lObj.transform.SetParent(rowObj.transform, false);
            var lRt = (RectTransform)lObj.transform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.45f, 1f);
            lRt.sizeDelta = Vector2.zero;
            var lTmp = lObj.AddComponent<TextMeshProUGUI>();
            lTmp.fontSize = 11.5f;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.color = Color.white;
            lTmp.text = label;
            lTmp.alignment = TextAlignmentOptions.MidlineLeft;

            var segGroup = new GameObject("SegGroup", typeof(RectTransform));
            segGroup.transform.SetParent(rowObj.transform, false);
            var sgRt = (RectTransform)segGroup.transform;
            sgRt.anchorMin = sgRt.anchorMax = new Vector2(1f, 0.5f);
            sgRt.pivot = new Vector2(1f, 0.5f);
            sgRt.anchoredPosition = Vector2.zero;
            sgRt.sizeDelta = new Vector2(360f, 38f);

            float optWidth = 360f / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int optIdx = i;
                var optObj = new GameObject($"Opt_{options[i]}", typeof(RectTransform));
                optObj.transform.SetParent(segGroup.transform, false);
                var oRt = (RectTransform)optObj.transform;
                oRt.anchorMin = oRt.anchorMax = new Vector2(0f, 0.5f);
                oRt.pivot = new Vector2(0.5f, 0.5f);
                oRt.anchoredPosition = new Vector2(i * optWidth + optWidth * 0.5f, 0f);
                oRt.sizeDelta = new Vector2(optWidth - 4f, 36f);

                var oImg = optObj.AddComponent<Image>();
                oImg.color = new Color(0.08f, 0.16f, 0.24f, 0.95f);
                var oBtn = optObj.AddComponent<Button>();

                var txtObj = new GameObject("Text", typeof(RectTransform));
                txtObj.transform.SetParent(optObj.transform, false);
                var txRt = (RectTransform)txtObj.transform;
                txRt.anchorMin = Vector2.zero;
                txRt.anchorMax = Vector2.one;
                txRt.sizeDelta = Vector2.zero;
                var txTmp = txtObj.AddComponent<TextMeshProUGUI>();
                txTmp.alignment = TextAlignmentOptions.Center;
                txTmp.fontSize = 11f;
                txTmp.fontStyle = FontStyles.Bold;
                txTmp.color = Color.white;
                txTmp.text = options[i];

                oBtn.onClick.AddListener(() =>
                {
                    StealMan.Audio.EspionageAudio.PlayRadioChirp();
                    onSelected?.Invoke(optIdx);
                });

                buttonsList.Add(oBtn);
                textsList.Add(txTmp);
            }
        }

        public void SelectTab(int index)
        {
            currentTabIndex = Mathf.Clamp(index, 0, tabPages.Count - 1);

            for (int i = 0; i < tabPages.Count; i++)
            {
                bool active = i == currentTabIndex;
                if (tabPages[i] != null) tabPages[i].SetActive(active);

                if (i < tabButtons.Count && tabButtons[i] != null)
                {
                    var img = tabButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = active ? new Color(0f, 0.45f, 0.65f, 0.95f) : new Color(0.06f, 0.12f, 0.20f, 0.9f);
                    }
                }
                if (i < tabTexts.Count && tabTexts[i] != null)
                {
                    tabTexts[i].color = active ? new Color(0f, 0.95f, 1f, 1f) : new Color(0.6f, 0.75f, 0.9f, 0.8f);
                }
            }
        }

        private void RefreshAllControlValues()
        {
            var s = SettingsManager.Instance;
            if (s == null) return;

            // Audio
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(s.MasterVolume);
            if (masterValText != null) masterValText.text = $"{Mathf.RoundToInt(s.MasterVolume * 100f)}%";
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(s.SfxVolume);
            if (sfxValText != null) sfxValText.text = $"{Mathf.RoundToInt(s.SfxVolume * 100f)}%";
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(s.MusicVolume);
            if (musicValText != null) musicValText.text = $"{Mathf.RoundToInt(s.MusicVolume * 100f)}%";
            UpdateToggleVisual(muteToggleBtn, muteToggleText, s.IsMuted);

            // Controls
            if (camSensSlider != null) camSensSlider.SetValueWithoutNotify(s.CameraSensitivity);
            if (camSensValText != null) camSensValText.text = $"{s.CameraSensitivity:0.0}x";
            if (aimSensSlider != null) aimSensSlider.SetValueWithoutNotify(s.AimSensitivity);
            if (aimSensValText != null) aimSensValText.text = $"{s.AimSensitivity:0.0}x";
            if (hudOpacitySlider != null) hudOpacitySlider.SetValueWithoutNotify(s.HudOpacity);
            if (hudOpacityValText != null) hudOpacityValText.text = $"{Mathf.RoundToInt(s.HudOpacity * 100f)}%";
            UpdateToggleVisual(invertYToggleBtn, invertYToggleText, s.InvertY);
            UpdateToggleVisual(buttonLabelsToggleBtn, buttonLabelsToggleText, s.ShowButtonLabels);
            UpdateToggleVisual(autoSprintToggleBtn, autoSprintToggleText, s.AutoSprint);

            // Graphics
            RefreshQualityButtons(s.QualityLevel);
            RefreshFpsButtons(s.Fps60);
            UpdateToggleVisual(shadowsToggleBtn, shadowsToggleText, s.ShadowsEnabled);

            // Gameplay
            UpdateToggleVisual(slowMoToggleBtn, slowMoToggleText, s.AimAutoSlowMo);
            UpdateToggleVisual(hapticsToggleBtn, hapticsToggleText, s.HapticsEnabled);
        }

        private void UpdateToggleVisual(Button btn, TextMeshProUGUI text, bool enabled)
        {
            if (btn != null)
            {
                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.color = enabled ? new Color(0f, 0.45f, 0.65f, 0.95f) : new Color(0.12f, 0.18f, 0.25f, 0.9f);
                }
            }
            if (text != null)
            {
                text.text = enabled ? "ENABLED" : "DISABLED";
                text.color = enabled ? new Color(0f, 0.95f, 1f, 1f) : new Color(0.6f, 0.7f, 0.8f, 0.7f);
            }
        }

        private void RefreshQualityButtons(int activeLevel)
        {
            for (int i = 0; i < qualityButtons.Count; i++)
            {
                bool active = i == activeLevel;
                if (qualityButtons[i] != null)
                {
                    var img = qualityButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = active ? new Color(0f, 0.5f, 0.7f, 1f) : new Color(0.08f, 0.16f, 0.24f, 0.95f);
                    }
                }
                if (i < qualityTexts.Count && qualityTexts[i] != null)
                {
                    qualityTexts[i].color = active ? Color.white : new Color(0.6f, 0.75f, 0.85f, 0.8f);
                }
            }
        }

        private void RefreshFpsButtons(bool fps60)
        {
            int activeIdx = fps60 ? 1 : 0;
            for (int i = 0; i < fpsButtons.Count; i++)
            {
                bool active = i == activeIdx;
                if (fpsButtons[i] != null)
                {
                    var img = fpsButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = active ? new Color(0f, 0.5f, 0.7f, 1f) : new Color(0.08f, 0.16f, 0.24f, 0.95f);
                    }
                }
                if (i < fpsTexts.Count && fpsTexts[i] != null)
                {
                    fpsTexts[i].color = active ? Color.white : new Color(0.6f, 0.75f, 0.85f, 0.8f);
                }
            }
        }
    }
}
