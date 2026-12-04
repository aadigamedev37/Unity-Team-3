using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using StealMan.Combat;
using StealMan.Enemies;
using StealMan.UI;
using Mohit.MetaSystems;

namespace StealMan.Core
{
    /// <summary>
    /// Hitman: Absolution Live Score Ticker & Playstyle Rating Evaluator:
    /// - Accumulates tactical stealth bonuses (+Subdue, +Ambush, +PointShoot, +Disarm, +SignalIntercept, +Intel)
    /// - Applies recoverable alert/spot penalties (+150 Body-Veil restores spot loss cleanly!)
    /// - Evaluates Mission Challenges bitmask & final rating multiplier (SILENT ASSASSIN -> ENFORCER)
    /// </summary>
    public class StealthScoreTracker : MonoBehaviour
    {
        public static StealthScoreTracker Instance { get; private set; }

        private int rawScore = 0;
        private int recoverablePenalty = 0;
        private int shotsFired = 0;
        private int alertsTriggered = 0;
        private int stealsExecuted = 0;
        private int cqcTakedowns = 0;
        private int headshotsLanded = 0;
        private int radioIntercepts = 0;
        private bool intelCollectedThisRun = false;
        private int currentLevelId = 1;

        // Ticker UI
        private Canvas tickerCanvas;
        private CanvasGroup tickerGroup;
        private TMP_Text scoreHeaderText;
        private TMP_Text toastLine1;
        private TMP_Text toastLine2;
        private float toastExpireTime = 0f;

        public int RawScore => Mathf.Max(0, rawScore);
        public int CqcTakedowns => cqcTakedowns;
        public bool IntelCollectedThisRun => intelCollectedThisRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance != null) return;
            var go = new GameObject("StealthScoreTracker");
            Instance = go.AddComponent<StealthScoreTracker>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildTickerUI();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            PlayerWeapon.OnWeaponFired += HandleWeaponFired;
            PlayerWeapon.OnSuppressedHeadshot += HandleSuppressedHeadshot;
            PlayerMeleeCombat.OnCqcMoveCompleted += HandleCqcCompleted;
            PointShootingController.OnPointShootChainCompleted += HandlePointShootChain;
            StealableBase.OnAnyObjectStolen += HandleObjectStolen;
            StealInteractor.OnBodyVeiled += HandleBodyVeiled;
            GuardPerception.OnRadioCallIntercepted += HandleRadioIntercepted;
            SecurityGuard.OnAnyGuardAlerted += HandleGuardAlerted;
            GameManager.OnMissionDebriefReady += HandleDebriefOpened;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            PlayerWeapon.OnWeaponFired -= HandleWeaponFired;
            PlayerWeapon.OnSuppressedHeadshot -= HandleSuppressedHeadshot;
            PlayerMeleeCombat.OnCqcMoveCompleted -= HandleCqcCompleted;
            PointShootingController.OnPointShootChainCompleted -= HandlePointShootChain;
            StealableBase.OnAnyObjectStolen -= HandleObjectStolen;
            StealInteractor.OnBodyVeiled -= HandleBodyVeiled;
            GuardPerception.OnRadioCallIntercepted -= HandleRadioIntercepted;
            SecurityGuard.OnAnyGuardAlerted -= HandleGuardAlerted;
            GameManager.OnMissionDebriefReady -= HandleDebriefOpened;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode mode)
        {
            var match = Regex.Match(s.name, @"^L(\d+)");
            bool isGameplay = match.Success;
            currentLevelId = isGameplay ? int.Parse(match.Groups[1].Value) : 0;

            rawScore = 0;
            recoverablePenalty = 0;
            shotsFired = 0;
            alertsTriggered = 0;
            stealsExecuted = 0;
            cqcTakedowns = 0;
            headshotsLanded = 0;
            radioIntercepts = 0;
            intelCollectedThisRun = false;

            if (tickerCanvas != null) tickerCanvas.enabled = isGameplay;
            if (toastLine1 != null) toastLine1.text = "";
            if (toastLine2 != null) toastLine2.text = "";
            RefreshTickerHeader();
        }

        private void HandleDebriefOpened(GameManager.LevelStats stats)
        {
            if (tickerCanvas != null) tickerCanvas.enabled = false;
        }

        private void HandleWeaponFired() => shotsFired++;

        private void HandleSuppressedHeadshot()
        {
            headshotsLanded++;
            AddEvent(+200, "SUPPRESSED HEADSHOT", new Color(0.25f, 0.95f, 1f));
        }

        private void HandleCqcCompleted(CqcMoveType move, SecurityGuard victim, bool fatal)
        {
            if (fatal || move == CqcMoveType.StealthSubdue || move == CqcMoveType.CoverAmbush) cqcTakedowns++;

            switch (move)
            {
                case CqcMoveType.CoverAmbush:
                    AddEvent(+400, "CORNER AMBUSH", new Color(0.15f, 1f, 0.72f));
                    break;
                case CqcMoveType.StealthSubdue:
                    AddEvent(+350, "SILENT SUBDUE", new Color(0.15f, 1f, 0.72f));
                    break;
                case CqcMoveType.CounterParry:
                    AddEvent(+300, "COUNTER PARRY", new Color(1f, 0.80f, 0.18f));
                    break;
                default:
                    if (fatal) AddEvent(+150, "CQC FINISHER", new Color(1f, 0.78f, 0.25f));
                    break;
            }
        }

        private void HandlePointShootChain(int killCount)
        {
            if (killCount <= 0) return;
            AddEvent(350 * killCount, killCount > 1 ? $"POINT SHOOT x{killCount}" : "POINT SHOOT KILL", new Color(1f, 0.85f, 0.2f));
        }

        private void HandleObjectStolen(StealableBase target)
        {
            stealsExecuted++;
            bool isDisarm = target != null && (target is StealableWeapon || target.GetComponent<StealableWeapon>() != null);
            AddEvent(isDisarm ? +250 : +150, isDisarm ? "SHADOW DISARM" : "SHADOW SABOTAGE", new Color(0f, 0.95f, 1f));
        }

        private void HandleBodyVeiled(SecurityGuard guard)
        {
            int refund = Mathf.Min(recoverablePenalty, 250);
            recoverablePenalty -= refund;
            AddEvent(150 + refund, refund > 0 ? "BODY VEILED + PENALTY CLEARED" : "BODY VEILED", new Color(0.35f, 0.96f, 1f));
        }

        private void HandleRadioIntercepted(GuardPerception perception)
        {
            radioIntercepts++;
            AddEvent(+300, "SIGNAL INTERCEPTED", new Color(0.15f, 1f, 0.72f));
        }

        private void HandleGuardAlerted()
        {
            alertsTriggered++;
            recoverablePenalty += 250;
            AddEvent(-250, "SPOTTED // ALERT", new Color(1f, 0.28f, 0.30f));
        }

        public void NotifyIntelCollected(string intelId)
        {
            intelCollectedThisRun = true;
            SaveManager.Instance?.RecordIntelCollected(intelId);
            AddEvent(+500, "INTEL RECOVERED", new Color(1f, 0.85f, 0.22f));
        }

        public void AwardTacticalBonus(int points, string label)
        {
            AddEvent(points, label, new Color(0.2f, 0.95f, 1f));
        }

        private void AddEvent(int delta, string label, Color color)
        {
            rawScore = Mathf.Max(0, rawScore + delta);
            string sign = delta >= 0 ? "+" : "";
            string hex = ColorUtility.ToHtmlStringRGB(color);
            string formatted = $"<color=#{hex}>{sign}{delta} {label}</color>";

            if (toastLine2 != null && toastLine1 != null)
            {
                toastLine2.text = toastLine1.text;
                toastLine1.text = formatted;
                toastExpireTime = Time.unscaledTime + 3.2f;
            }
            RefreshTickerHeader();
        }

        public void EvaluateMissionResults(int levelId, out string rating, out int finalScore, out int stars, out int challengeMask)
        {
            rating = ComputeProjectedRating(out float mult, out stars);
            finalScore = Mathf.RoundToInt(Mathf.Max(100, rawScore + 300) * mult);

            // 4 Absolution Challenges bitmask
            challengeMask = 0;
            if (alertsTriggered == 0) challengeMask |= (1 << 0); // Silent Assassin
            if (shotsFired == 0 && (levelId <= 2 || stealsExecuted > 0 || cqcTakedowns > 0)) challengeMask |= (1 << 1); // Ghost Operative
            int reqSteals = levelId <= 2 ? 0 : (levelId <= 5 ? 1 : 2);
            if (stealsExecuted >= reqSteals) challengeMask |= (1 << 2); // Shadow Collector
            if (intelCollectedThisRun || radioIntercepts > 0) challengeMask |= (1 << 3); // Intel / Intercept
        }

        private string ComputeProjectedRating(out float multiplier, out int stars)
        {
            if (alertsTriggered == 0)
            {
                if (shotsFired == 0 || cqcTakedowns >= 1 || headshotsLanded >= 1)
                {
                    multiplier = 2.0f; stars = 3; return "SILENT ASSASSIN";
                }
                multiplier = 1.6f; stars = 3; return "SHADOW PHANTOM";
            }
            if (alertsTriggered <= 1 && (stealsExecuted >= 2 || headshotsLanded >= 2 || radioIntercepts >= 1))
            {
                multiplier = 1.25f; stars = 2; return "PROFESSIONAL";
            }
            multiplier = 1.0f; stars = 1; return "ENFORCER";
        }

        private void RefreshTickerHeader()
        {
            if (scoreHeaderText == null) return;
            string rating = ComputeProjectedRating(out _, out _);
            string ratingCol = rating == "SILENT ASSASSIN" ? "#FFD24A" : (rating == "SHADOW PHANTOM" ? "#00F0FF" : (rating == "PROFESSIONAL" ? "#00FFA3" : "#FF7043"));
            scoreHeaderText.text = $"SCORE <color=#FFFFFF>{rawScore:N0}</color>  |  <color={ratingCol}>{rating}</color>";
        }

        private void Update()
        {
            if (toastLine1 != null && !string.IsNullOrEmpty(toastLine1.text) && Time.unscaledTime > toastExpireTime)
            {
                toastLine1.text = "";
                if (toastLine2 != null) toastLine2.text = "";
            }
        }

        private void BuildTickerUI()
        {
            var cObj = new GameObject("StealthScoreTickerCanvas");
            cObj.transform.SetParent(transform, false);
            tickerCanvas = cObj.AddComponent<Canvas>();
            tickerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            tickerCanvas.sortingOrder = 490;
            tickerCanvas.enabled = false;

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var saObj = new GameObject("SafeAreaRoot", typeof(RectTransform));
            saObj.transform.SetParent(cObj.transform, false);
            var saRt = (RectTransform)saObj.transform;
            saRt.anchorMin = Vector2.zero; saRt.anchorMax = Vector2.one;
            saRt.offsetMin = Vector2.zero; saRt.offsetMax = Vector2.zero;
            saObj.AddComponent<StealMan.UI.SafeAreaFitter>();

            var panel = new GameObject("ScoreTickerRoot", typeof(RectTransform));
            panel.transform.SetParent(saObj.transform, false);
            var pRt = (RectTransform)panel.transform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0f, 1f);
            pRt.pivot = new Vector2(0f, 1f);
            pRt.anchoredPosition = new Vector2(24f, -158f);
            pRt.sizeDelta = new Vector2(360f, 70f);

            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.05f, 0.09f, 0.62f);
            bg.raycastTarget = false;

            scoreHeaderText = CreateLine(panel.transform, "Header", -4f, 13f, TextAlignmentOptions.Left);
            scoreHeaderText.fontStyle = FontStyles.Bold;
            toastLine1 = CreateLine(panel.transform, "Toast1", -25f, 12f, TextAlignmentOptions.Left);
            toastLine2 = CreateLine(panel.transform, "Toast2", -43f, 11f, TextAlignmentOptions.Left);
        }

        private TMP_Text CreateLine(Transform parent, string name, float yOffset, float fontSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(8f, yOffset);
            rt.sizeDelta = new Vector2(-16f, 22f);

            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = new Color(0.75f, 0.88f, 0.95f, 0.92f);
            txt.raycastTarget = false;
            return txt;
        }
    }
}
