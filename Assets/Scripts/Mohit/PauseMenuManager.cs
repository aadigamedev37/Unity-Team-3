using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using StealMan.Core;
using StealMan.UI;

namespace Mohit.MetaSystems
{
    /// <summary>
    /// Upgraded Pause Menu Manager matching StealMan_HUD dark-glass + cyan aesthetic.
    /// Provides 4 clean buttons: RESUME, SETTINGS, RESTART, MAIN MENU.
    /// Manages seamless transition to MobileSettingsPanel and bulletproof TimeScale restoration.
    /// </summary>
    public class PauseMenuManager : MonoBehaviour
    {
        public static PauseMenuManager Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject pausePanel;

        private bool isPaused = false;
        public bool IsPaused => isPaused;
        private GameObject pauseCard;
        private MobileSettingsPanel mobileSettingsPanel;

        private Sprite panelSprite;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f; // safety: never start a scene paused

            LoadSprites();

            if (pausePanel == null)
            {
                pausePanel = gameObject;
            }

            EnsureRestyledPauseMenu();
            EnsureMobileSettingsPanel();

            pausePanel.SetActive(false);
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

        private void Start()
        {
            EnsureRestyledPauseMenu();
            EnsureMobileSettingsPanel();
        }

        private void OnEnable()
        {
            SubscribeToGameManager();
        }

        private void OnDisable()
        {
            UnsubscribeFromGameManager();
        }

        public void SubscribeToGameManager(GameManager gm = null)
        {
            var mgr = gm ?? GameManager.Instance;
            if (mgr != null)
            {
                mgr.OnPaused -= HandleGameManagerPaused;
                mgr.OnPaused += HandleGameManagerPaused;
            }
        }

        public void UnsubscribeFromGameManager(GameManager gm = null)
        {
            var mgr = gm ?? GameManager.Instance;
            if (mgr != null)
            {
                mgr.OnPaused -= HandleGameManagerPaused;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFromGameManager();

            if (Instance == this)
                Instance = null;
        }

        private void HandleGameManagerPaused(bool paused)
        {
            isPaused = paused;
            if (pausePanel != null)
            {
                pausePanel.SetActive(paused);
                if (paused)
                {
                    if (mobileSettingsPanel != null && mobileSettingsPanel.IsOpen)
                    {
                        mobileSettingsPanel.Close();
                    }
                    if (pauseCard != null)
                    {
                        pauseCard.SetActive(true);
                    }
                    EnsureRestyledPauseMenu();
                }
            }
        }

        private void EnsureMobileSettingsPanel()
        {
            if (mobileSettingsPanel == null)
            {
                mobileSettingsPanel = GetComponentInChildren<MobileSettingsPanel>(true);
                if (mobileSettingsPanel == null && pausePanel != null)
                {
                    mobileSettingsPanel = pausePanel.AddComponent<MobileSettingsPanel>();
                }
            }
        }

        private void EnsureRestyledPauseMenu()
        {
            if (pausePanel == null) return;

            // 1. Ensure PausePanel covers full screen with dark-glass vignette
            var pRt = pausePanel.GetComponent<RectTransform>();
            if (pRt != null)
            {
                pRt.anchorMin = Vector2.zero;
                pRt.anchorMax = Vector2.one;
                pRt.sizeDelta = Vector2.zero;
                pRt.anchoredPosition = Vector2.zero;
            }

            var pImg = pausePanel.GetComponent<Image>() ?? pausePanel.AddComponent<Image>();
            pImg.color = new Color(0.02f, 0.04f, 0.08f, 0.85f);
            pImg.raycastTarget = true;

            // 2. Find or create Card
            var cardTrans = pausePanel.transform.Find("Card");
            if (cardTrans != null)
            {
                pauseCard = cardTrans.gameObject;
            }
            else
            {
                pauseCard = new GameObject("Card", typeof(RectTransform));
                pauseCard.transform.SetParent(pausePanel.transform, false);
            }

            var cRt = (RectTransform)pauseCard.transform;
            cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(480f, 430f);
            cRt.anchoredPosition = Vector2.zero;

            var cImg = pauseCard.GetComponent<Image>() ?? pauseCard.AddComponent<Image>();
            if (panelSprite != null)
            {
                cImg.sprite = panelSprite;
                cImg.type = Image.Type.Sliced;
                cImg.color = Color.white;
            }
            else
            {
                cImg.color = new Color(0.04f, 0.08f, 0.15f, 0.96f);
            }

            // Remove old children to rebuild cleanly with 4 styled buttons
            for (int i = pauseCard.transform.childCount - 1; i >= 0; i--)
            {
                var child = pauseCard.transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }

            // Status Dot
            var dotObj = new GameObject("StatusDot", typeof(RectTransform));
            dotObj.transform.SetParent(pauseCard.transform, false);
            var dRt = (RectTransform)dotObj.transform;
            dRt.anchorMin = dRt.anchorMax = dRt.pivot = new Vector2(0f, 1f);
            dRt.anchoredPosition = new Vector2(26f, -22f);
            dRt.sizeDelta = new Vector2(10f, 10f);
            var dotImg = dotObj.AddComponent<Image>();
            dotImg.color = new Color(0f, 1f, 0.6f, 1f);

            // Title
            var titleObj = new GameObject("Title", typeof(RectTransform));
            titleObj.transform.SetParent(pauseCard.transform, false);
            var tRt = (RectTransform)titleObj.transform;
            tRt.anchorMin = tRt.anchorMax = tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(46f, -18f);
            tRt.sizeDelta = new Vector2(380f, 26f);
            var tTmp = titleObj.AddComponent<TextMeshProUGUI>();
            tTmp.fontSize = 15f;
            tTmp.fontStyle = FontStyles.Bold;
            tTmp.color = new Color(0f, 0.95f, 1f, 1f);
            tTmp.text = "OPERATIVE PAUSED // SYSTEM ACTIVE";

            // Subtitle
            var subObj = new GameObject("Subtitle", typeof(RectTransform));
            subObj.transform.SetParent(pauseCard.transform, false);
            var sRt = (RectTransform)subObj.transform;
            sRt.anchorMin = sRt.anchorMax = sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = new Vector2(0f, -54f);
            sRt.sizeDelta = new Vector2(420f, 20f);
            var sTmp = subObj.AddComponent<TextMeshProUGUI>();
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.fontSize = 11f;
            sTmp.color = new Color(0.55f, 0.72f, 0.88f, 0.85f);
            sTmp.text = "STANDBY // SECTOR RECON IN PROGRESS";

            // 4 Clean Tactical Buttons (Stacked vertically)
            // 1. RESUME
            CreatePauseButton(pauseCard.transform, 0, "ResumeButton", "RESUME MISSION", new Color(0f, 0.65f, 0.9f, 0.95f), OnResumePressed);

            // 2. SETTINGS
            CreatePauseButton(pauseCard.transform, 1, "SettingsButton", "SETTINGS & CONTROLS", new Color(0.08f, 0.16f, 0.26f, 0.95f), OnSettingsPressed);

            // 3. RESTART
            CreatePauseButton(pauseCard.transform, 2, "RestartButton", "RESTART CHECKPOINT", new Color(0.08f, 0.16f, 0.26f, 0.95f), OnRestartPressed);

            // 4. MAIN MENU
            CreatePauseButton(pauseCard.transform, 3, "MainMenuButton", "RETURN TO MAIN MENU", new Color(0.08f, 0.16f, 0.26f, 0.95f), OnMainMenuPressed);
        }

        private Button CreatePauseButton(Transform parent, int index, string name, string label, Color bgColor, Action action)
        {
            float startY = -95f;
            float spacing = 68f;

            var btnObj = new GameObject(name, typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            var bRt = (RectTransform)btnObj.transform;
            bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, startY - (index * spacing));
            bRt.sizeDelta = new Vector2(410f, 54f);

            var bImg = btnObj.AddComponent<Image>();
            bImg.color = bgColor;

            var btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                StealMan.Audio.EspionageAudio.PlayRadioChirp();
                action?.Invoke();
            });

            // Button Text
            var txtObj = new GameObject("Text", typeof(RectTransform));
            txtObj.transform.SetParent(btnObj.transform, false);
            var txRt = (RectTransform)txtObj.transform;
            txRt.anchorMin = Vector2.zero;
            txRt.anchorMax = Vector2.one;
            txRt.sizeDelta = Vector2.zero;
            var txTmp = txtObj.AddComponent<TextMeshProUGUI>();
            txTmp.alignment = TextAlignmentOptions.Center;
            txTmp.fontSize = 13.5f;
            txTmp.fontStyle = FontStyles.Bold;
            txTmp.color = Color.white;
            txTmp.text = label;

            return btn;
        }

        public void TogglePause()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.TogglePause();
            else
            {
                if (isPaused) Resume();
                else Pause();
            }
        }

        public void Pause()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Pause();
            }
            else
            {
                isPaused = true;
                Time.timeScale = 0f;
                if (pausePanel != null)
                    pausePanel.SetActive(true);
            }
        }

        public void Resume()
        {
            if (mobileSettingsPanel != null && mobileSettingsPanel.IsOpen)
            {
                mobileSettingsPanel.Close();
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.Resume();
            }
            else
            {
                isPaused = false;
                Time.timeScale = 1f;
                if (pausePanel != null)
                    pausePanel.SetActive(false);
            }
        }

        public void OnSettingsPressed()
        {
            EnsureMobileSettingsPanel();
            if (pauseCard != null)
            {
                pauseCard.SetActive(false);
            }
            if (mobileSettingsPanel != null)
            {
                mobileSettingsPanel.Open(() =>
                {
                    if (pauseCard != null)
                    {
                        pauseCard.SetActive(true);
                    }
                });
            }
        }

        public void OnRestartPressed()
        {
            Time.timeScale = 1f; // always reset before reloading
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestartCurrentLevel();
            }
            else
            {
                Scene currentScene = SceneManager.GetActiveScene();
                SceneManager.LoadScene(currentScene.name);
            }
        }

        public void OnMainMenuPressed()
        {
            Time.timeScale = 1f; // always reset before leaving
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadMainMenu();
            }
            else
            {
                if (SceneFader.Instance != null)
                    SceneFader.Instance.LoadScene("MainMenu");
                else
                    SceneManager.LoadScene("MainMenu");
            }
        }

        public void OnResumePressed()
        {
            Resume();
        }
    }
}
