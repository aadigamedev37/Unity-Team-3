```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mohit.MetaSystems
{
    public enum OperativeTechnique
    {
        TriggerFinger = 0,
        SpectralEndurance = 1,
        SilentSpecialist = 2,
        BlackSiteArsenal = 3
    }

    [Serializable]
    public class LevelRecord
    {
        public int levelId;
        public int bestScore;
        public float bestTimeSec;
        public string bestRating;
        public int stars;
        public int challengeMask;
        public bool intelFound;
    }

    [Serializable]
    public class SaveData
    {
        public List<int> unlockedLevels = new List<int> { 1 };
        public List<int> completedLevels = new List<int>();

        // Aditya Integration: Operative progression
        public List<LevelRecord> levelRecords = new List<LevelRecord>();
        public List<string> collectedIntelIds = new List<string>();

        public int totalShadowSteals = 0;
        public int totalHeadshots = 0;
        public int totalCqcTakedowns = 0;

        // Develop: Existing score progression
        public ScoreDataCollection scoreData = new ScoreDataCollection();
    }

    public class SaveManager : MonoBehaviour
    {
        private static SaveManager _instance;

        public static SaveManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<SaveManager>();
                }

                return _instance;
            }
            set => _instance = value;
        }

        public const int TotalLevels = 10;

        public event Action OnGameCompleted;

        private SaveData _data;

        private string SavePath =>
            Path.Combine(Application.persistentDataPath, "savedata.json");


        public bool IsGameCompleted
        {
            get
            {
                EnsureDataLoaded();

                return _data != null &&
                       _data.completedLevels != null &&
                       _data.completedLevels.Contains(TotalLevels);
            }
        }


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                GameObject smObj = new GameObject("SaveManager");
                smObj.AddComponent<SaveManager>();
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

            LoadData();
        }


        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }


        public void EnsureDataLoaded()
        {
            if (_data == null)
            {
                LoadData();
            }
        }


        public void LoadData()
        {
            Debug.Log("SaveManager: loading from " + SavePath);

            if (File.Exists(SavePath))
            {
                try
                {
                    string json = File.ReadAllText(SavePath);

                    _data = JsonUtility.FromJson<SaveData>(json);

                    if (_data == null)
                        _data = new SaveData();
                }
                catch (Exception e)
                {
                    Debug.LogError(
                        $"SaveManager: Failed to load save data, creating new. {e.Message}"
                    );

                    _data = new SaveData();
                }
            }
            else
            {
                _data = new SaveData();
            }

            ValidateData();
            SaveToDisk();
        }


        private void ValidateData()
        {
            if (_data == null)
                _data = new SaveData();

            if (_data.unlockedLevels == null)
                _data.unlockedLevels = new List<int>();

            if (_data.completedLevels == null)
                _data.completedLevels = new List<int>();

            _data.unlockedLevels = CleanList(_data.unlockedLevels);
            _data.completedLevels = CleanList(_data.completedLevels);

            // Preserve both progression systems.
            if (_data.scoreData == null)
                _data.scoreData = new ScoreDataCollection();

            if (_data.levelRecords == null)
                _data.levelRecords = new List<LevelRecord>();

            if (_data.collectedIntelIds == null)
                _data.collectedIntelIds = new List<string>();


            // Find the highest level the player should have access to.
            int highest = 1;

            foreach (int lvl in _data.unlockedLevels)
            {
                if (lvl > highest)
                    highest = lvl;
            }

            foreach (int lvl in _data.completedLevels)
            {
                highest = Mathf.Max(
                    highest,
                    Mathf.Min(lvl + 1, TotalLevels)
                );
            }


            // Levels unlock in order.
            _data.unlockedLevels.Clear();

            for (int i = 1; i <= highest; i++)
            {
                _data.unlockedLevels.Add(i);
            }

            Debug.Log(
                $"SaveManager: validated. Unlocked = [{string.Join(",", _data.unlockedLevels)}], Completed = [{string.Join(",", _data.completedLevels)}]"
            );
        }


        private List<int> CleanList(List<int> source)
        {
            List<int> result = new List<int>();

            if (source == null)
                return result;

            foreach (int lvl in source)
            {
                if (lvl >= 1 &&
                    lvl <= TotalLevels &&
                    !result.Contains(lvl))
                {
                    result.Add(lvl);
                }
            }

            result.Sort();

            return result;
        }


        private void SaveToDisk()
        {
            try
            {
                string json = JsonUtility.ToJson(_data, true);

                File.WriteAllText(SavePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"SaveManager: Failed to save data. {e.Message}"
                );
            }
        }


        // ==========================================
        // LEVEL PROGRESSION
        // ==========================================

        public bool IsLevelUnlocked(int levelNumber)
        {
            EnsureDataLoaded();

            return _data.unlockedLevels.Contains(levelNumber);
        }


        public bool IsLevelCompleted(int levelNumber)
        {
            EnsureDataLoaded();

            return _data.completedLevels.Contains(levelNumber);
        }


        public int GetHighestUnlockedLevel()
        {
            EnsureDataLoaded();

            int highest = 1;

            if (_data != null && _data.unlockedLevels != null)
            {
                foreach (int lvl in _data.unlockedLevels)
                {
                    if (lvl > highest && lvl <= TotalLevels)
                        highest = lvl;
                }
            }

            return Mathf.Clamp(highest, 1, TotalLevels);
        }


        public void CompleteLevel(int levelNumber)
        {
            EnsureDataLoaded();

            if (levelNumber < 1 || levelNumber > TotalLevels)
            {
                Debug.LogWarning(
                    $"SaveManager: Ignoring CompleteLevel({levelNumber}), out of range."
                );

                return;
            }

            if (!IsLevelUnlocked(levelNumber))
            {
                Debug.LogWarning(
                    $"SaveManager: Level {levelNumber} completed but was never unlocked. Ignoring."
                );

                return;
            }

            bool firstTimeCompleting =
                !_data.completedLevels.Contains(levelNumber);

            if (firstTimeCompleting)
            {
                _data.completedLevels.Add(levelNumber);
            }

            int nextLevel = levelNumber + 1;

            if (nextLevel <= TotalLevels &&
                !_data.unlockedLevels.Contains(nextLevel))
            {
                _data.unlockedLevels.Add(nextLevel);
            }

            SaveToDisk();

            if (levelNumber == TotalLevels && firstTimeCompleting)
            {
                Debug.Log("SaveManager: Final level completed.");

                OnGameCompleted?.Invoke();
            }
        }


        // ==========================================
        // SCORE DATA SYSTEM - DEVELOP
        // ==========================================

        public LevelScoreData GetScoreData(int levelId)
        {
            EnsureDataLoaded();

            return _data.scoreData.Find(levelId);
        }


        public bool SaveScore(
            int levelId,
            int score,
            int stars,
            float time,
            int deaths)
        {
            EnsureDataLoaded();

            bool improved = _data.scoreData
                .GetOrCreate(levelId)
                .Record(score, stars, time, deaths);

            SaveToDisk();

            return improved;
        }


        public int GetTotalStars()
        {
            EnsureDataLoaded();

            return _data.scoreData.GetTotalStars();
        }


        public int GetMaxPossibleStars()
        {
            return TotalLevels * 3;
        }


        // ==========================================
        // OPERATIVE LEVEL RECORDS - ADITYA
        // ==========================================

        public LevelRecord GetLevelRecord(int levelId)
        {
            EnsureDataLoaded();

            if (_data.levelRecords == null)
                return null;

            for (int i = 0; i < _data.levelRecords.Count; i++)
            {
                if (_data.levelRecords[i] != null &&
                    _data.levelRecords[i].levelId == levelId)
                {
                    return _data.levelRecords[i];
                }
            }

            return null;
        }


        public void RecordLevelResult(
            int levelId,
            int finalScore,
            float timeSec,
            string rating,
            int stars,
            int challengeMask,
            int steals,
            int headshots,
            int cqcTakedowns,
            bool intelFound)
        {
            EnsureDataLoaded();

            if (levelId < 1 || levelId > TotalLevels)
                return;

            if (_data.levelRecords == null)
                _data.levelRecords = new List<LevelRecord>();


            var rec = GetLevelRecord(levelId);

            if (rec == null)
            {
                rec = new LevelRecord
                {
                    levelId = levelId,
                    bestScore = finalScore,
                    bestTimeSec = timeSec,
                    bestRating = rating,
                    stars = Mathf.Clamp(stars, 0, 3),
                    challengeMask = challengeMask,
                    intelFound = intelFound
                };

                _data.levelRecords.Add(rec);
            }
            else
            {
                if (finalScore > rec.bestScore)
                    rec.bestScore = finalScore;

                if (rec.bestTimeSec <= 0f ||
                    (timeSec > 0f && timeSec < rec.bestTimeSec))
                {
                    rec.bestTimeSec = timeSec;
                }

                if (stars >= rec.stars)
                {
                    rec.stars = Mathf.Clamp(stars, 0, 3);

                    if (!string.IsNullOrEmpty(rating))
                        rec.bestRating = rating;
                }

                rec.challengeMask |= challengeMask;

                if (intelFound)
                    rec.intelFound = true;
            }


            _data.totalShadowSteals += Mathf.Max(0, steals);
            _data.totalHeadshots += Mathf.Max(0, headshots);
            _data.totalCqcTakedowns += Mathf.Max(0, cqcTakedowns);

            SaveToDisk();
        }


        // ==========================================
        // INTEL COLLECTION
        // ==========================================

        public void RecordIntelCollected(string intelId)
        {
            if (string.IsNullOrEmpty(intelId))
                return;

            EnsureDataLoaded();

            if (_data.collectedIntelIds == null)
                _data.collectedIntelIds = new List<string>();

            if (!_data.collectedIntelIds.Contains(intelId))
            {
                _data.collectedIntelIds.Add(intelId);

                SaveToDisk();
            }
        }


        public bool IsIntelCollected(string intelId)
        {
            if (string.IsNullOrEmpty(intelId))
                return false;

            EnsureDataLoaded();

            return _data.collectedIntelIds != null &&
                   _data.collectedIntelIds.Contains(intelId);
        }


        public int GetTotalIntelCollected()
        {
            EnsureDataLoaded();

            return _data.collectedIntelIds != null
                ? _data.collectedIntelIds.Count
                : 0;
        }


        // ==========================================
        // CHALLENGE TRACKING
        // ==========================================

        public int GetTotalChallengesCompleted()
        {
            EnsureDataLoaded();

            int total = 0;

            if (_data.levelRecords == null)
                return 0;

            for (int i = 0; i < _data.levelRecords.Count; i++)
            {
                int mask = _data.levelRecords[i] != null
                    ? (_data.levelRecords[i].challengeMask & 0xF)
                    : 0;

                for (int b = 0; b < 4; b++)
                {
                    if ((mask & (1 << b)) != 0)
                        total++;
                }
            }

            return total;
        }


        // ==========================================
        // OPERATIVE TECHNIQUES
        // ==========================================

        public bool HasTechnique(OperativeTechnique tech)
        {
            int challenges = GetTotalChallengesCompleted();

            switch (tech)
            {
                case OperativeTechnique.TriggerFinger:
                    return challenges >= 3;

                case OperativeTechnique.SpectralEndurance:
                    return challenges >= 6;

                case OperativeTechnique.SilentSpecialist:
                    return challenges >= 10;

                case OperativeTechnique.BlackSiteArsenal:
                    return challenges >= 15;

                default:
                    return false;
            }
        }


        // ==========================================
        // RESET / DEBUG
        // ==========================================

        public void ResetProgress()
        {
            _data = new SaveData();

            SaveToDisk();
        }
    }
}
```