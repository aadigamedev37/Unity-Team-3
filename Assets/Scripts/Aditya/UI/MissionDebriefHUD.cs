using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealMan.Core;

namespace StealMan.UI
{
    /// <summary>
    /// AAA Mobile Safe-Area Mission Mastery Debrief & L10 Breakout Finale Screen.
    /// Replaces abrupt cuts with an authoritative espionage post-mission debrief,
    /// presenting clear completion time, stealth alerts, shadow steals, precision headshots,
    /// and a calculated Mastery Evaluation badge (GHOST, SHADOW THIEF, or TACTICAL).
    /// </summary>
    public class MissionDebriefHUD : MonoBehaviour
    {
        private static MissionDebriefHUD instance;
        public static MissionDebriefHUD Instance => instance;

        private Canvas debriefCanvas;
        private CanvasGroup canvasGroup;
        private GameObject debriefPanel;
        private bool isShowing = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureDebriefSystem()
        {
            if (instance == null)
            {
                var go = new GameObject("MissionDebriefHUD");
                instance = go.AddComponent<MissionDebriefHUD>();
                DontDestroyOnLoad(go);
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            GameManager.OnMissionDebriefReady += HandleDebriefReady;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            GameManager.OnMissionDebriefReady -= HandleDebriefReady;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            Close();
        }

        private void HandleDebriefReady(GameManager.LevelStats stats)
        {
            ShowDebrief(stats);
        }

        public void ShowDebrief(GameManager.LevelStats stats)
        {
            if (isShowing) return;
            isShowing = true;

            CombatHUD.Instance?.SetVisible(false);

            EnsureCanvasAndPanel();
            PopulateStats(stats);

            if (canvasGroup != null)
            {
                StartCoroutine(FadeInRoutine());
            }
        }

        private IEnumerator FadeInRoutine()
        {
            debriefCanvas.gameObject.SetActive(true);
            debriefPanel.SetActive(true);
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            float elapsed = 0f;
            while (elapsed < 0.4f)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / 0.4f);
                yield return null;
            }
            canvasGroup.alpha = 1f;
        }

        private void EnsureCanvasAndPanel()
        {
            if (debriefCanvas != null)
            {
                if (Application.isPlaying) Destroy(debriefCanvas.gameObject);
                else DestroyImmediate(debriefCanvas.gameObject);
                debriefCanvas = null;
                debriefPanel = null;
            }

            var canvasObj = new GameObject("MissionDebriefCanvas");
            canvasObj.transform.SetParent(transform, false);

            debriefCanvas = canvasObj.AddComponent<Canvas>();
            debriefCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            debriefCanvas.sortingOrder = 1200; // Above HUD (500) and Handler Comms (450)

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            var saObj = new GameObject("SafeAreaRoot", typeof(RectTransform));
            saObj.transform.SetParent(debriefCanvas.transform, false);
            var saRt = (RectTransform)saObj.transform;
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.offsetMin = Vector2.zero;
            saRt.offsetMax = Vector2.zero;
            saObj.AddComponent<SafeAreaFitter>();

            debriefPanel = new GameObject("DebriefPanel", typeof(RectTransform));
            debriefPanel.transform.SetParent(saObj.transform, false);
            var pRt = (RectTransform)debriefPanel.transform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(860f, 580f);

            canvasGroup = debriefPanel.AddComponent<CanvasGroup>();

            // Outer cyan border frame
            var frameImg = debriefPanel.AddComponent<Image>();
            frameImg.color = new Color(0f, 0.85f, 1f, 0.75f);

            // Inner high-tech obsidian plate (inset 3px on all sides)
            var innerObj = new GameObject("InnerCard", typeof(RectTransform));
            innerObj.transform.SetParent(debriefPanel.transform, false);
            var iRt = (RectTransform)innerObj.transform;
            iRt.anchorMin = Vector2.zero;
            iRt.anchorMax = Vector2.one;
            iRt.offsetMin = new Vector2(3f, 3f);
            iRt.offsetMax = new Vector2(-3f, -3f);

            var innerImg = innerObj.AddComponent<Image>();
            innerImg.color = new Color(0.04f, 0.07f, 0.11f, 0.98f);
        }

        private void PopulateStats(GameManager.LevelStats stats)
        {
            var contentRoot = debriefPanel.transform.Find("InnerCard") ?? debriefPanel.transform;

            // Clear any prior children inside contentRoot
            for (int i = contentRoot.childCount - 1; i >= 0; i--)
            {
                var child = contentRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }

            bool isFinale = stats.LevelId >= 10;

            // 1. Header Title & Subtitle
            var headerObj = new GameObject("HeaderTitle", typeof(RectTransform));
            headerObj.transform.SetParent(contentRoot, false);
            var hRt = (RectTransform)headerObj.transform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -28f);
            hRt.sizeDelta = new Vector2(820f, 74f);

            var hText = headerObj.AddComponent<TextMeshProUGUI>();
            hText.alignment = TextAlignmentOptions.Center;
            hText.fontSize = isFinale ? 26f : 24f;
            hText.fontStyle = FontStyles.Bold;
            hText.color = Color.white;
            hText.text = isFinale 
                ? "<color=#00FFA3>BLACK-SITE ESCAPE COMPLETE</color>\n<size=13><color=#88AACC>FACILITY PROTOCOL OVERRIDDEN // SURVIVOR EXTRACTED</color></size>"
                : $"<color=#00F0FF>MISSION DEBRIEF // LEVEL {stats.LevelId:D2}</color>\n<size=13><color=#88AACC>OBJECTIVES SECURED // EXTRACTION CONFIRMED</color></size>";

            // 2. Mastery Rank Badge
            var badgeObj = new GameObject("MasteryBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(contentRoot, false);
            var bRt = (RectTransform)badgeObj.transform;
            bRt.anchorMin = new Vector2(0.08f, 0.65f);
            bRt.anchorMax = new Vector2(0.92f, 0.81f);
            bRt.offsetMin = bRt.offsetMax = Vector2.zero;

            var badgeBg = badgeObj.AddComponent<Image>();
            badgeBg.color = new Color(0.04f, 0.08f, 0.12f, 0.85f);

            var badgeTextObj = new GameObject("RankText", typeof(RectTransform));
            badgeTextObj.transform.SetParent(badgeObj.transform, false);
            var btRt = (RectTransform)badgeTextObj.transform;
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.sizeDelta = Vector2.zero;

            var bt = badgeTextObj.AddComponent<TextMeshProUGUI>();
            bt.alignment = TextAlignmentOptions.Center;
            bt.fontSize = 20f;
            bt.fontStyle = FontStyles.Bold;

            string rankColor = stats.MasteryRank switch
            {
                "SILENT ASSASSIN" => "#FFD24A",
                "SHADOW PHANTOM" or "GHOST" => "#00F0FF",
                "PROFESSIONAL" or "SHADOW THIEF" => "#00FFA3",
                _ => "#FF7043"
            };
            string rankDesc = stats.MasteryRank switch
            {
                "SILENT ASSASSIN" => $"Zero Alerts & Surgical Neutralization // {stats.Stars}/3 Stars",
                "SHADOW PHANTOM" or "GHOST" => $"Unseen Infiltration // {stats.Stars}/3 Stars",
                "PROFESSIONAL" or "SHADOW THIEF" => $"Controlled Shadow Tactics // {stats.Stars}/3 Stars",
                _ => $"Combat Escalation // {stats.Stars}/3 Stars"
            };
            bt.text = $"<color={rankColor}>[ MASTERY EVALUATION: {stats.MasteryRank} ]</color>\n<size=12><color=#A0C0D0>{rankDesc}</color></size>";

            // 3. Stats Grid (Score, Challenges, Time, Alerts, Steals, Headshots)
            var gridObj = new GameObject("StatsGrid", typeof(RectTransform));
            gridObj.transform.SetParent(contentRoot, false);
            var gRt = (RectTransform)gridObj.transform;
            gRt.anchorMin = new Vector2(0.12f, 0.25f);
            gRt.anchorMax = new Vector2(0.88f, 0.62f);
            gRt.offsetMin = gRt.offsetMax = Vector2.zero;

            int minutes = Mathf.FloorToInt(stats.CompletionTime / 60f);
            int seconds = Mathf.FloorToInt(stats.CompletionTime % 60f);
            string timeStr = $"{minutes:D2}:{seconds:D2}";

            CreateStatRow(gridObj.transform, "FINAL MISSION SCORE", stats.FinalScore > 0 ? stats.FinalScore.ToString("N0") : "--", "#FFD24A", 0);
            CreateStatRow(gridObj.transform, "CHALLENGES CLEARED", $"{stats.ChallengeCount} / 4", stats.ChallengeCount >= 3 ? "#00FFA3" : "#00F0FF", 1);
            CreateStatRow(gridObj.transform, "INFILTRATION TIME", timeStr, "#00F0FF", 2);
            CreateStatRow(gridObj.transform, "ALERTS TRIGGERED", stats.AlertsTriggered.ToString(), stats.AlertsTriggered == 0 ? "#00FFA3" : "#FF4444", 3);
            CreateStatRow(gridObj.transform, "SHADOW STEALS", stats.ShadowSteals.ToString(), "#00F0FF", 4);
            CreateStatRow(gridObj.transform, "PRECISION HEADSHOTS", stats.HeadshotsCount.ToString(), "#FFAA00", 5);

            // 4. Action Buttons
            var btnBar = new GameObject("ActionBar", typeof(RectTransform));
            btnBar.transform.SetParent(contentRoot, false);
            var bbRt = (RectTransform)btnBar.transform;
            bbRt.anchorMin = new Vector2(0.08f, 0.05f);
            bbRt.anchorMax = new Vector2(0.92f, 0.22f);
            bbRt.offsetMin = bbRt.offsetMax = Vector2.zero;

            if (isFinale)
            {
                CreateTactileButton(btnBar.transform, "REPLAY ESCAPE", new Vector2(-220f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.RestartCurrentLevel();
                });

                CreateTactileButton(btnBar.transform, "LEVEL SELECT", new Vector2(0f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.LoadLevelSelect();
                });

                CreateTactileButton(btnBar.transform, "MAIN MENU", new Vector2(220f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.LoadMainMenu();
                });
            }
            else
            {
                CreateTactileButton(btnBar.transform, "NEXT LEVEL", new Vector2(-220f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.LoadNextLevel();
                }, true);

                CreateTactileButton(btnBar.transform, "REPLAY", new Vector2(0f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.RestartCurrentLevel();
                });

                CreateTactileButton(btnBar.transform, "LEVEL SELECT", new Vector2(220f, 0f), () =>
                {
                    Close();
                    GameManager.Instance.LoadLevelSelect();
                });
            }
        }

        private void CreateStatRow(Transform parent, string label, string value, string valueColor, int row)
        {
            var rowObj = new GameObject($"StatRow_{row}", typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            var rRt = (RectTransform)rowObj.transform;
            float yPos = 82f - (row * 33f);
            rRt.anchorMin = new Vector2(0f, 0.5f);
            rRt.anchorMax = new Vector2(1f, 0.5f);
            rRt.anchoredPosition = new Vector2(0f, yPos);
            rRt.sizeDelta = new Vector2(0f, 28f);

            var labelObj = new GameObject("Label", typeof(RectTransform));
            labelObj.transform.SetParent(rowObj.transform, false);
            var lRt = (RectTransform)labelObj.transform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.6f, 1f);
            lRt.offsetMin = lRt.offsetMax = Vector2.zero;

            var lText = labelObj.AddComponent<TextMeshProUGUI>();
            lText.alignment = TextAlignmentOptions.Left;
            lText.fontSize = 15f;
            lText.color = new Color(0.7f, 0.85f, 0.95f);
            lText.text = label;

            var valObj = new GameObject("Value", typeof(RectTransform));
            valObj.transform.SetParent(rowObj.transform, false);
            var vRt = (RectTransform)valObj.transform;
            vRt.anchorMin = new Vector2(0.6f, 0f);
            vRt.anchorMax = new Vector2(1f, 1f);
            vRt.offsetMin = vRt.offsetMax = Vector2.zero;

            var vText = valObj.AddComponent<TextMeshProUGUI>();
            vText.alignment = TextAlignmentOptions.Right;
            vText.fontSize = 16f;
            vText.fontStyle = FontStyles.Bold;
            vText.text = $"<color={valueColor}>{value}</color>";
        }

        private void CreateTactileButton(Transform parent, string label, Vector2 pos, System.Action onClick, bool isPrimary = false)
        {
            var btnObj = new GameObject($"Btn_{label}", typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            var bRt = (RectTransform)btnObj.transform;
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = pos;
            bRt.sizeDelta = new Vector2(190f, 54f);

            var img = btnObj.AddComponent<Image>();
            img.color = isPrimary 
                ? new Color(0f, 0.55f, 0.65f, 0.92f) 
                : new Color(0.08f, 0.14f, 0.20f, 0.85f);

            btnObj.AddComponent<TactileButtonFeedback>();

            var btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var textObj = new GameObject("Label", typeof(RectTransform));
            textObj.transform.SetParent(btnObj.transform, false);
            var tRt = (RectTransform)textObj.transform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.sizeDelta = Vector2.zero;

            var txt = textObj.AddComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.Center;
            txt.fontSize = 14f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = Color.white;
            txt.text = label;
        }

        public void Close()
        {
            isShowing = false;
            if (debriefPanel != null) debriefPanel.SetActive(false);
            if (debriefCanvas != null) debriefCanvas.gameObject.SetActive(false);
        }
    }
}
