using System;
using UnityEngine;

namespace Mohit.MetaSystems
{
    public class SettingsManager : MonoBehaviour
    {
        public static SettingsManager Instance { get; private set; }

        public event Action OnSettingsChanged;

        private const string MasterKey = "settings_master";
        private const string MusicKey = "settings_music";
        private const string SfxKey = "settings_sfx";
        private const string MuteKey = "settings_mute";

        private const string CameraSensKey = "settings_camera_sens";
        private const string AimSensKey = "settings_aim_sens";
        private const string InvertYKey = "settings_invert_y";
        private const string ButtonLabelsKey = "ShowButtonLabels";
        private const string HudOpacityKey = "settings_hud_opacity";
        private const string AutoSprintKey = "settings_auto_sprint";

        private const string QualityKey = "settings_quality";
        private const string FpsKey = "settings_fps60";
        private const string ShadowsKey = "settings_shadows";

        private const string AimAutoSlowMoKey = "settings_auto_slowmo";
        private const string HapticsKey = "settings_haptics";

        // Audio
        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 1f;
        public float SfxVolume { get; private set; } = 1f;
        public bool IsMuted { get; private set; } = false;

        // Controls
        public float CameraSensitivity { get; private set; } = 1f;
        public float AimSensitivity { get; private set; } = 0.8f;
        public bool InvertY { get; private set; } = false;
        public bool ShowButtonLabels { get; private set; } = true;
        public float HudOpacity { get; private set; } = 1.0f;
        public bool AutoSprint { get; private set; } = false;

        // Graphics
        public int QualityLevel { get; private set; }
        public bool Fps60 { get; private set; } = true;
        public bool ShadowsEnabled { get; private set; } = true;

        // Gameplay
        public bool AimAutoSlowMo { get; private set; } = false;
        public bool HapticsEnabled { get; private set; } = true;

        private int defaultQualityLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null) return;
            new GameObject("SettingsManager").AddComponent<SettingsManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            defaultQualityLevel = QualitySettings.GetQualityLevel();
            Load();
            ApplyAll();
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            ApplyAudio();
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            OnSettingsChanged?.Invoke();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            OnSettingsChanged?.Invoke();
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }

        public void SetCameraSensitivity(float value)
        {
            CameraSensitivity = Mathf.Clamp(value, 0.4f, 2.5f);
            OnSettingsChanged?.Invoke();
        }

        public void SetAimSensitivity(float value)
        {
            AimSensitivity = Mathf.Clamp(value, 0.3f, 2.0f);
            OnSettingsChanged?.Invoke();
        }

        public void SetInvertY(bool invert)
        {
            InvertY = invert;
            OnSettingsChanged?.Invoke();
        }

        public void SetShowButtonLabels(bool show)
        {
            ShowButtonLabels = show;
            ApplyControls();
            OnSettingsChanged?.Invoke();
        }

        public void SetHudOpacity(float opacity)
        {
            HudOpacity = Mathf.Clamp(opacity, 0.4f, 1.0f);
            ApplyControls();
            OnSettingsChanged?.Invoke();
        }

        public void SetAutoSprint(bool autoSprint)
        {
            AutoSprint = autoSprint;
            OnSettingsChanged?.Invoke();
        }

        public void SetQuality(int level)
        {
            QualityLevel = Mathf.Clamp(level, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            ApplyQuality();
            OnSettingsChanged?.Invoke();
        }

        public void SetFps60(bool on)
        {
            Fps60 = on;
            ApplyFrameRate();
            OnSettingsChanged?.Invoke();
        }

        public void SetShadowsEnabled(bool on)
        {
            ShadowsEnabled = on;
            ApplyQuality();
            OnSettingsChanged?.Invoke();
        }

        public void SetAimAutoSlowMo(bool on)
        {
            AimAutoSlowMo = on;
            ApplyGameplay();
            OnSettingsChanged?.Invoke();
        }

        public void SetHapticsEnabled(bool on)
        {
            HapticsEnabled = on;
            OnSettingsChanged?.Invoke();
        }

        public void ResetToDefaults()
        {
            MasterVolume = 1f;
            MusicVolume = 1f;
            SfxVolume = 1f;
            IsMuted = false;

            CameraSensitivity = 1.0f;
            AimSensitivity = 0.8f;
            InvertY = false;
            ShowButtonLabels = true;
            HudOpacity = 1.0f;
            AutoSprint = false;

            QualityLevel = defaultQualityLevel;
            Fps60 = true;
            ShadowsEnabled = true;

            AimAutoSlowMo = false;
            HapticsEnabled = true;

            ApplyAll();
            Save();
            OnSettingsChanged?.Invoke();
        }

        public void ApplyAll()
        {
            ApplyAudio();
            ApplyQuality();
            ApplyFrameRate();
            ApplyControls();
            ApplyGameplay();
        }

        public void Save()
        {
            PlayerPrefs.SetFloat(MasterKey, MasterVolume);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.SetInt(MuteKey, IsMuted ? 1 : 0);

            PlayerPrefs.SetFloat(CameraSensKey, CameraSensitivity);
            PlayerPrefs.SetFloat(AimSensKey, AimSensitivity);
            PlayerPrefs.SetInt(InvertYKey, InvertY ? 1 : 0);
            PlayerPrefs.SetInt(ButtonLabelsKey, ShowButtonLabels ? 1 : 0);
            PlayerPrefs.SetFloat(HudOpacityKey, HudOpacity);
            PlayerPrefs.SetInt(AutoSprintKey, AutoSprint ? 1 : 0);

            PlayerPrefs.SetInt(QualityKey, QualityLevel);
            PlayerPrefs.SetInt(FpsKey, Fps60 ? 1 : 0);
            PlayerPrefs.SetInt(ShadowsKey, ShadowsEnabled ? 1 : 0);

            PlayerPrefs.SetInt(AimAutoSlowMoKey, AimAutoSlowMo ? 1 : 0);
            PlayerPrefs.SetInt(HapticsKey, HapticsEnabled ? 1 : 0);

            PlayerPrefs.Save();
        }

        private void Load()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            IsMuted = PlayerPrefs.GetInt(MuteKey, 0) == 1;

            CameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(CameraSensKey, 1.0f), 0.4f, 2.5f);
            AimSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(AimSensKey, 0.8f), 0.3f, 2.0f);
            InvertY = PlayerPrefs.GetInt(InvertYKey, 0) == 1;
            ShowButtonLabels = PlayerPrefs.GetInt(ButtonLabelsKey, 1) == 1;
            HudOpacity = Mathf.Clamp(PlayerPrefs.GetFloat(HudOpacityKey, 1.0f), 0.4f, 1.0f);
            AutoSprint = PlayerPrefs.GetInt(AutoSprintKey, 0) == 1;

            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, defaultQualityLevel),
                                       0, Mathf.Max(0, QualitySettings.names.Length - 1));
            Fps60 = PlayerPrefs.GetInt(FpsKey, 1) == 1;
            ShadowsEnabled = PlayerPrefs.GetInt(ShadowsKey, 1) == 1;

            AimAutoSlowMo = PlayerPrefs.GetInt(AimAutoSlowMoKey, 0) == 1;
            HapticsEnabled = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        }

        private void ApplyAudio() => AudioListener.volume = IsMuted ? 0f : MasterVolume;
        
        private void ApplyQuality()
        {
            QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.shadows = ShadowsEnabled ? ShadowQuality.All : ShadowQuality.Disable;
        }

        private void ApplyFrameRate() => Application.targetFrameRate = Fps60 ? 60 : 30;

        private void ApplyControls()
        {
            StealMan.UI.CombatHUD.ShowButtonLabels = ShowButtonLabels;
            StealMan.UI.CombatHUD.SetHudOpacity(HudOpacity);
        }

        private void ApplyGameplay()
        {
            if (StealMan.Combat.FocusAbilityController.Instance != null)
            {
                StealMan.Combat.FocusAbilityController.Instance.AllowAimAutoSlowMo = AimAutoSlowMo;
            }
        }

        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();
    }
}
