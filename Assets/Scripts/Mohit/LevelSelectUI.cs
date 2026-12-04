using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using StealMan.Core;

namespace Mohit.MetaSystems
{
    public class LevelSelectUI : MonoBehaviour
    {
        [Header("Setup")]
        [SerializeField] private Transform[] phaseContainers = new Transform[3];   // the three Cards objects
        [SerializeField] private GameObject levelButtonPrefab;                    // the LevelCard prefab
        [Header("Colors")]
        [SerializeField] private Color unlockedColor = Color.white;
        [SerializeField] private Color lockedColor = new Color(0.4f, 0.4f, 0.4f, 1f);
        [SerializeField] private Color completedColor = new Color(0.4f, 1f, 0.4f, 1f);

        private void Start()
        {
            if (SaveManager.Instance == null)
            {
                Debug.LogWarning("LevelSelectUI: SaveManager instance not found.");
            }

            PopulateLevelButtons();
            BuildOperativeRecordBanner();
        }

        private void BuildOperativeRecordBanner()
        {
            if (SaveManager.Instance == null) return;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                var allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < allCanvases.Length; i++)
                {
                    if (allCanvases[i] != null && allCanvases[i].gameObject.scene == gameObject.scene)
                    {
                        canvas = allCanvases[i];
                        break;
                    }
                }
            }
            if (canvas == null) return;
            if (canvas.transform.Find("OperativeRecordBanner") != null) return;

            int intel = SaveManager.Instance.GetTotalIntelCollected();
            int challenges = SaveManager.Instance.GetTotalChallengesCompleted();
            int unlockedTechs = 0;
            if (SaveManager.Instance.HasTechnique(OperativeTechnique.TriggerFinger)) unlockedTechs++;
            if (SaveManager.Instance.HasTechnique(OperativeTechnique.SpectralEndurance)) unlockedTechs++;
            if (SaveManager.Instance.HasTechnique(OperativeTechnique.SilentSpecialist)) unlockedTechs++;
            if (SaveManager.Instance.HasTechnique(OperativeTechnique.BlackSiteArsenal)) unlockedTechs++;

            var bannerObj = new GameObject("OperativeRecordBanner", typeof(RectTransform));
            bannerObj.transform.SetParent(canvas.transform, false);
            bannerObj.transform.SetAsLastSibling();
            var bRt = (RectTransform)bannerObj.transform;
            bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(1f, 1f);
            bRt.anchoredPosition = new Vector2(-42f, -38f);
            bRt.sizeDelta = new Vector2(680f, 44f);

            var bg = bannerObj.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.08f, 0.12f, 0.18f, 0.92f);
            bg.raycastTarget = false;

            var txtObj = new GameObject("Text", typeof(RectTransform));
            txtObj.transform.SetParent(bannerObj.transform, false);
            var tRt = (RectTransform)txtObj.transform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(14f, 0f);
            tRt.offsetMax = new Vector2(-14f, 0f);

            var txt = txtObj.AddComponent<TMPro.TextMeshProUGUI>();
            var sampleTxt = canvas.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (sampleTxt != null && sampleTxt.font != null) txt.font = sampleTxt.font;
            txt.alignment = TMPro.TextAlignmentOptions.Right;
            txt.fontSize = 18f;
            txt.fontStyle = TMPro.FontStyles.Bold;
            txt.color = new Color(0.92f, 0.96f, 1f, 1f);
            txt.raycastTarget = false;
            txt.text = $"INTEL <color=#FFD24A>{intel}/10</color>  |  CHALLENGES <color=#00FFA3>{challenges}/40</color>  |  TECHNIQUES <color=#00F0FF>{unlockedTechs}/4</color>";
        }

        private void OnEnable()
        {
            PopulateLevelButtons();
        }

        public void PopulateLevelButtons()
        {
            if (phaseContainers == null || levelButtonPrefab == null)
                return;

            foreach (Transform container in phaseContainers)
            {
                if (container == null) continue;
                foreach (Transform child in container)
                    Destroy(child.gameObject);
            }

            int total = SaveManager.TotalLevels;
            for (int level = 1; level <= total; level++)
            {
                int phase = Mathf.Clamp((level - 1) / 5, 0, phaseContainers.Length - 1);
                if (phaseContainers[phase] == null) continue;

                GameObject buttonObj = Instantiate(levelButtonPrefab, phaseContainers[phase]);
                SetupButton(buttonObj, level);
            }
        }

        private void SetupButton(GameObject buttonObj, int levelNumber)
        {
            Button button = buttonObj.GetComponent<Button>();
            LevelCardView view = buttonObj.GetComponent<LevelCardView>();

            bool isUnlocked = SaveManager.Instance != null && SaveManager.Instance.IsLevelUnlocked(levelNumber);
            bool isCompleted = SaveManager.Instance != null && SaveManager.Instance.IsLevelCompleted(levelNumber);
            LevelRecord rec = SaveManager.Instance != null ? SaveManager.Instance.GetLevelRecord(levelNumber) : null;
            int stars = rec != null ? rec.stars : 0;
            float bestTime = rec != null ? rec.bestTimeSec : 0f;

            if (view != null)
                view.Bind(levelNumber, isUnlocked, isCompleted, stars, bestTime);

            button.interactable = isUnlocked;

            if (isUnlocked)
            {
                int capturedLevel = levelNumber;   // avoid the closure bug in loops
                button.onClick.AddListener(() => OnLevelButtonPressed(capturedLevel));
            }
        }

        // MOH-012: Connect LevelSelectUI to GameManager and LevelManager.LoadLevel API
        private void OnLevelButtonPressed(int levelNumber)
        {
            StealMan.Audio.EspionageAudio.PlayUIClick();
            if (SaveManager.Instance != null && !SaveManager.Instance.IsLevelUnlocked(levelNumber))
            {
                Debug.LogWarning($"LevelSelectUI: Level {levelNumber} is locked.");
                return;
            }

            Debug.Log($"LevelSelectUI: Launching level {levelNumber}...");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadLevel(levelNumber);
            }
            else
            {
                LevelManager levelManager = LevelManager.Instance ?? FindAnyObjectByType<LevelManager>();
                if (levelManager != null)
                {
                    levelManager.LoadLevel(levelNumber);
                }
                else
                {
                    string sceneName = GameManager.GetSceneNameForLevel(levelNumber);
                    if (SceneFader.Instance != null)
                        SceneFader.Instance.LoadScene(sceneName);
                    else
                        SceneManager.LoadScene(sceneName);
                }
            }
        }

        // Hook this to a "Back" button
        public void OnBackPressed()
        {
            if (SceneFader.Instance != null)
                SceneFader.Instance.LoadScene("MainMenu");
            else
                SceneManager.LoadScene("MainMenu");
        }
    }
}