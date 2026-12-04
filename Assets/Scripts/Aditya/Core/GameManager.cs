using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mohit.MetaSystems;

namespace StealMan.Core
{
    /// <summary>
    /// Central game manager orchestrating application flow, pause state, level completion,
    /// and cross-scene coordination between gameplay and UI/Meta systems.
    /// Provides the authoritative events: OnPaused (MOH-009) and OnLevelComplete (MOH-010).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        private static GameManager _instance;
        public static GameManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<GameManager>();
                }
                return _instance;
            }
            set => _instance = value;
        }

        [Header("Runtime State")]
        [SerializeField] private int currentLevelId = 1;
        [SerializeField] private bool isPaused = false;

        [System.Serializable]
        public struct LevelStats
        {
            public int LevelId;
            public float CompletionTime;
            public int AlertsTriggered;
            public int ShadowSteals;
            public int HeadshotsCount;
            public string MasteryRank; // "SILENT ASSASSIN", "SHADOW PHANTOM", "PROFESSIONAL", "ENFORCER"
            public int FinalScore;
            public int Stars;
            public int ChallengeMask;
            public int ChallengeCount;

            public LevelStats(int levelId, float time, int alerts, int steals, int headshots, string rank, int finalScore = 0, int stars = 1, int challengeMask = 0)
            {
                LevelId = levelId;
                CompletionTime = time;
                AlertsTriggered = alerts;
                ShadowSteals = steals;
                HeadshotsCount = headshots;
                MasteryRank = rank;
                FinalScore = finalScore;
                Stars = Mathf.Clamp(stars, 1, 3);
                ChallengeMask = challengeMask & 0xF;

                int count = 0;
                for (int b = 0; b < 4; b++)
                    if ((ChallengeMask & (1 << b)) != 0) count++;
                ChallengeCount = count;
            }
        }

        private float levelStartTime = 0f;
        private int currentAlerts = 0;
        private int currentSteals = 0;
        private int currentHeadshots = 0;
        public LevelStats LastLevelStats { get; private set; }

        public static event Action<LevelStats> OnMissionDebriefReady;

        // Events required by UI and Meta systems
        public event Action<bool> OnPaused;              // MOH-009: true when paused, false when resumed
        public event Action<int> OnLevelComplete;        // MOH-010: fires with completed level ID
        public event Action<string> OnLevelFailed;       // Fires when shadow destroyed or recovery fails

        public bool IsPaused => isPaused;
        public int CurrentLevelId => currentLevelId;

        private bool isLevelCompleting = false;
        private bool isLevelFailing = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                GameObject gmObj = new GameObject("GameManager");
                gmObj.AddComponent<GameManager>();
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            StealMan.Enemies.SecurityGuard.OnAnyGuardAlerted -= HandleGuardAlerted;
            StealMan.Enemies.SecurityGuard.OnAnyGuardAlerted += HandleGuardAlerted;
            StealableBase.OnAnyObjectStolen -= HandleObjectStolen;
            StealableBase.OnAnyObjectStolen += HandleObjectStolen;
            StealMan.Combat.PlayerWeapon.OnSuppressedHeadshot -= HandleHeadshot;
            StealMan.Combat.PlayerWeapon.OnSuppressedHeadshot += HandleHeadshot;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                StealMan.Enemies.SecurityGuard.OnAnyGuardAlerted -= HandleGuardAlerted;
                StealableBase.OnAnyObjectStolen -= HandleObjectStolen;
                StealMan.Combat.PlayerWeapon.OnSuppressedHeadshot -= HandleHeadshot;
                _instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Safety: always ensure timeScale is reset to 1 on scene transitions
            Time.timeScale = 1f;
            isPaused = false;
            isLevelCompleting = false;
            isLevelFailing = false;

            // Reset session stats for new level
            levelStartTime = Time.time;
            currentAlerts = 0;
            currentSteals = 0;
            currentHeadshots = 0;

            // Sync current level ID from scene name directly (authoritative for integration campaign)
            var match = System.Text.RegularExpressions.Regex.Match(scene.name, @"L(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, out int parsedId))
            {
                currentLevelId = parsedId;
            }
            else if (LevelManager.Instance != null && LevelManager.Instance.CurrentLevel != null)
            {
                currentLevelId = LevelManager.Instance.CurrentLevel.LevelId;
            }
        }

        public void RecordAlert() => currentAlerts++;
        public void RecordShadowSteal() => currentSteals++;
        public void RecordHeadshot() => currentHeadshots++;

        private void HandleGuardAlerted() => RecordAlert();
        private void HandleObjectStolen(StealableBase obj) => RecordShadowSteal();
        private void HandleHeadshot() => RecordHeadshot();

        public void SetCurrentLevelId(int levelId)
        {
            currentLevelId = Mathf.Max(1, levelId);
        }

        #region Pause / Resume Flow (MOH-009)

        public void TogglePause()
        {
            if (isPaused)
                Resume();
            else
                Pause();
        }

        public void Pause()
        {
            if (isPaused) return;

            isPaused = true;
            Time.timeScale = 0f;
            Debug.Log("[GameManager] Game Paused.");
            OnPaused?.Invoke(true);
        }

        public void Resume()
        {
            if (!isPaused) return;

            isPaused = false;
            Time.timeScale = 1f;
            Debug.Log("[GameManager] Game Resumed.");
            OnPaused?.Invoke(false);
        }

        /// <summary>
        /// Resets session completion and failure state flags (useful for test fixtures and level resets).
        /// </summary>
        public void ResetSessionState()
        {
            isPaused = false;
            isLevelCompleting = false;
            isLevelFailing = false;
        }

        #endregion

        #region Level Completion & Progression Flow (MOH-010)

        /// <summary>
        /// Validated level completion entry point.
        /// Guards against duplicate callbacks, persists progression, and notifies UI.
        /// </summary>
        public void CompleteLevel(int levelId)
        {
            if (isLevelCompleting)
            {
                Debug.LogWarning($"[GameManager] Ignoring duplicate CompleteLevel({levelId}) call.");
                return;
            }

            isLevelCompleting = true;
            currentLevelId = levelId;
            Debug.Log($"[GameManager] Level {levelId} Completed successfully!");

            // 1. Update persistent progression via SaveManager
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.CompleteLevel(levelId);
            }
            else
            {
                Debug.LogWarning("[GameManager] SaveManager.Instance is null during level completion!");
            }

            // 1.5 Calculate Level Stats, Mastery Rank, Challenges & Persist Record
            float duration = Mathf.Max(1f, Time.time - levelStartTime);
            string rank = "TACTICAL";
            int finalScore = 0;
            int stars = 1;
            int challengeMask = 0;
            int cqcCount = 0;
            bool intelFound = false;

            if (StealthScoreTracker.Instance != null)
            {
                StealthScoreTracker.Instance.EvaluateMissionResults(levelId, out rank, out finalScore, out stars, out challengeMask);
                cqcCount = StealthScoreTracker.Instance.CqcTakedowns;
                intelFound = StealthScoreTracker.Instance.IntelCollectedThisRun;
            }
            else
            {
                if (currentAlerts == 0)
                {
                    rank = "SILENT ASSASSIN";
                    stars = 3;
                    challengeMask |= 1;
                }
                else if (currentSteals >= 2 && currentAlerts <= 2)
                {
                    rank = "PROFESSIONAL";
                    stars = 2;
                }
                else
                {
                    rank = "ENFORCER";
                    stars = 1;
                }
                finalScore = Mathf.Max(100, (currentSteals * 150 + currentHeadshots * 100 + 300) * stars);
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.RecordLevelResult(levelId, finalScore, duration, rank, stars, challengeMask, currentSteals, currentHeadshots, cqcCount, intelFound);
            }

            LastLevelStats = new LevelStats(levelId, duration, currentAlerts, currentSteals, currentHeadshots, rank, finalScore, stars, challengeMask);
            Debug.Log($"[GameManager] Level {levelId} Complete! Score: {finalScore}, Rank: {rank}, Challenges: {LastLevelStats.ChallengeCount}/4, Time: {duration:F1}s, Alerts: {currentAlerts}, Steals: {currentSteals}, Headshots: {currentHeadshots}");

            // Broadcast stats to MissionDebriefHUD
            OnMissionDebriefReady?.Invoke(LastLevelStats);

            // 2. Fire the authoritative level completion event
            GameEvents.RaiseLevelComplete(levelId);
            OnLevelComplete?.Invoke(levelId);

            // 3. Smooth transition to next level or level select
            StartCoroutine(AdvanceToNextLevelRoutine(levelId));
        }

        private System.Collections.IEnumerator AdvanceToNextLevelRoutine(int completedLevelId)
        {
            if (completedLevelId >= SaveManager.TotalLevels)
            {
                Debug.Log("[GameManager] Campaign Complete (L10)! Holding for player decision (Replay / LevelSelect / MainMenu).");
                yield break;
            }

            // Allow brief debrief preview before auto-loading next level if unpaused
            yield return new WaitForSeconds(2.0f);
            isLevelCompleting = false;

            int nextLevelId = completedLevelId + 1;
            Debug.Log($"[GameManager] Advancing to Level {nextLevelId}...");
            LoadLevel(nextLevelId);
        }

        /// <summary>
        /// Handles level failure (e.g. shadow destroyed or recovery failed).
        /// </summary>
        public void FailLevel(string reason)
        {
            if (isLevelFailing || isLevelCompleting)
                return;

            isLevelFailing = true;
            Debug.LogWarning($"[GameManager] Level failed: {reason}");
            OnLevelFailed?.Invoke(reason);
        }

        #endregion

        #region Level Navigation (MOH-012)

        public void RestartCurrentLevel()
        {
            Time.timeScale = 1f;
            isPaused = false;
            isLevelCompleting = false;
            isLevelFailing = false;

            RestartSystem restartSystem = FindAnyObjectByType<RestartSystem>();
            if (restartSystem != null)
            {
                restartSystem.RestartCurrentLevel();
                return;
            }

            if (LevelManager.Instance != null && LevelManager.Instance.CurrentLevel != null)
            {
                LevelManager.Instance.LoadLevel(LevelManager.Instance.CurrentLevel.LevelId);
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(activeScene.name);
        }

        public void LoadNextLevel()
        {
            Time.timeScale = 1f;
            isPaused = false;
            isLevelCompleting = false;
            isLevelFailing = false;

            if (LevelManager.Instance != null && LevelManager.Instance.CurrentLevel != null)
            {
                bool started = LevelManager.Instance.LoadNextLevel();
                if (started) return;
            }

            int nextLevelId = currentLevelId + 1;
            if (nextLevelId <= SaveManager.TotalLevels)
            {
                LoadLevel(nextLevelId);
            }
            else
            {
                LoadLevelSelect();
            }
        }

        public void LoadLevel(int levelId)
        {
            Time.timeScale = 1f;
            isPaused = false;
            isLevelCompleting = false;
            isLevelFailing = false;
            currentLevelId = levelId;

            if (LevelManager.Instance != null)
            {
                bool loaded = LevelManager.Instance.LoadLevel(levelId);
                if (loaded) return;
            }

            // Fallback: If LevelManager isn't configured, map level ID to known scenes
            string sceneName = GetSceneNameForLevel(levelId);
            Debug.Log($"[GameManager] Loading scene '{sceneName}' for level {levelId} via SceneManager fallback.");
            if (SceneFader.Instance != null)
                SceneFader.Instance.LoadScene(sceneName);
            else
                SceneManager.LoadScene(sceneName);
        }

        public void LoadLevelSelect()
        {
            Time.timeScale = 1f;
            isPaused = false;
            if (SceneFader.Instance != null)
                SceneFader.Instance.LoadScene("LevelSelect");
            else
                SceneManager.LoadScene("LevelSelect");
        }

        public void LoadMainMenu()
        {
            Time.timeScale = 1f;
            isPaused = false;
            if (SceneFader.Instance != null)
                SceneFader.Instance.LoadScene("MainMenu");
            else
                SceneManager.LoadScene("MainMenu");
        }

        public static string GetSceneNameForLevel(int levelId)
        {
            int clampedId = Mathf.Clamp(levelId, 1, SaveManager.TotalLevels);
            return $"L{clampedId:D2}_Integration";
        }

        #endregion
    }
}
