using System.Collections;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Environment
{
    /// <summary>
    /// Lightweight per-scene atmospheric visibility profile for limited-vision stealth sectors.
    /// Uses native Unity exponential fog (single instruction hardware pass, 60 FPS mobile-safe)
    /// to limit sight distance in misty/dark sectors while allowing Focus / Hitman Instinct
    /// to clear haze and highlight tactical threats.
    /// </summary>
    public class VisibilityProfile : MonoBehaviour
    {
        [Header("Atmospheric Fog Configuration")]
        [SerializeField] private bool enableAtmosphericFog = true;
        [SerializeField] private FogMode fogMode = FogMode.ExponentialSquared;
        [SerializeField] private Color fogColor = new Color(0.045f, 0.075f, 0.11f, 1.0f); // Cinematic dark steel teal
        [SerializeField] private float normalFogDensity = 0.030f; // Limits visibility to ~22-26m
        [SerializeField] private float focusFogDensity = 0.009f;  // Clears up when Hitman Instinct is engaged

        [Header("Ambient Lighting Adjustment")]
        [SerializeField] private bool adjustAmbientLight = true;
        [SerializeField] private Color stealthAmbientColor = new Color(0.08f, 0.11f, 0.15f, 1.0f);

        private bool originalFogEnabled;
        private FogMode originalFogMode;
        private Color originalFogColor;
        private float originalFogDensity;
        private Color originalAmbientColor;
        private Coroutine fogTransitionRoutine;

        public static bool IsDarkEnvironmentActive { get; private set; }

        private void OnEnable()
        {
            IsDarkEnvironmentActive = enableAtmosphericFog || adjustAmbientLight;
            // Cache original scene settings
            originalFogEnabled = RenderSettings.fog;
            originalFogMode = RenderSettings.fogMode;
            originalFogColor = RenderSettings.fogColor;
            originalFogDensity = RenderSettings.fogDensity;
            originalAmbientColor = RenderSettings.ambientLight;

            ApplyProfile(normalFogDensity);

            FocusAbilityController.OnFocusStateChanged += HandleFocusStateChanged;
        }

        private void OnDisable()
        {
            IsDarkEnvironmentActive = false;
            FocusAbilityController.OnFocusStateChanged -= HandleFocusStateChanged;

            // Restore original settings
            RenderSettings.fog = originalFogEnabled;
            RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogColor = originalFogColor;
            RenderSettings.fogDensity = originalFogDensity;
            if (adjustAmbientLight)
            {
                RenderSettings.ambientLight = originalAmbientColor;
            }
        }

        private void ApplyProfile(float density)
        {
            if (enableAtmosphericFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = density;
            }

            if (adjustAmbientLight)
            {
                RenderSettings.ambientLight = stealthAmbientColor;
            }
        }

        private void HandleFocusStateChanged(bool isFocusActive)
        {
            float targetDensity = isFocusActive ? focusFogDensity : normalFogDensity;
            if (fogTransitionRoutine != null) StopCoroutine(fogTransitionRoutine);
            fogTransitionRoutine = StartCoroutine(TransitionFogDensity(targetDensity));
        }

        private IEnumerator TransitionFogDensity(float targetDensity)
        {
            float startDensity = RenderSettings.fogDensity;
            float duration = 0.20f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                RenderSettings.fogDensity = Mathf.Lerp(startDensity, targetDensity, elapsed / duration);
                yield return null;
            }

            RenderSettings.fogDensity = targetDensity;
        }
    }
}
