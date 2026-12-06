using System;
using System.Collections;
using UnityEngine;

namespace StealMan.Environment
{
    /// <summary>
    /// Shadow-stealable power junction for L05 and L08 sabotage routes.
    /// When the Detached Shadow steals its shadow, nearby lights dim and linked
    /// hazards/traps are temporarily disabled for 8 seconds before rebooting.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StealablePowerJunction : StealableBase
    {
        [Header("Sabotage Configuration")]
        [SerializeField] private float sabotageDuration = 8.0f;
        [SerializeField] private bool permanentSabotage = false;

        [Header("Linked Hazards & Traps")]
        [SerializeField] private GameObject[] linkedHazards;
        [SerializeField] private Behaviour[] linkedComponents;

        [Header("Linked Lighting")]
        [SerializeField] private Light[] linkedLights;
        [SerializeField] private float dimmedLightMultiplier = 0.15f;

        [Header("Junction Status Visuals")]
        [SerializeField] private Light junctionLight;
        [SerializeField] private MeshRenderer junctionRenderer;
        [SerializeField] private Color normalColor = new Color(0f, 0.85f, 1f, 1f); // Electric Cyan
        [SerializeField] private Color sabotagedColor = new Color(1f, 0.2f, 0.1f, 1f); // Emergency Red
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip sabotageClip;

        private float[] originalLightIntensities;
        private Coroutine sabotageRoutine;
        private Material junctionMaterial;

        public event Action OnJunctionSabotaged;
        public event Action OnJunctionRestored;

        private void Awake()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();

            if (junctionRenderer != null)
            {
                junctionMaterial = junctionRenderer.material;
            }

            CacheOriginalLighting();
            ApplyNormalVisuals();
        }

        private void CacheOriginalLighting()
        {
            if (linkedLights != null && linkedLights.Length > 0)
            {
                originalLightIntensities = new float[linkedLights.Length];
                for (int i = 0; i < linkedLights.Length; i++)
                {
                    if (linkedLights[i] != null)
                    {
                        originalLightIntensities[i] = linkedLights[i].intensity;
                    }
                }
            }
        }

        protected override StealableState GetStateAfterSteal()
        {
            return StealableState.Ghost;
        }

        protected override void OnStateChanged(StealableState newState)
        {
            base.OnStateChanged(newState);

            if (newState == StealableState.Ghost)
            {
                ExecuteSabotage();
            }
            else if (newState == StealableState.Solid)
            {
                ExecuteRestore();
            }
        }

        private void ExecuteSabotage()
        {
            if (sabotageRoutine != null) StopCoroutine(sabotageRoutine);
            sabotageRoutine = StartCoroutine(SabotageSequence());
        }

        private IEnumerator SabotageSequence()
        {
            Debug.Log($"[StealablePowerJunction] {gameObject.name} SABOTAGED by Shadow! Disabling {linkedHazards?.Length ?? 0} hazards for {sabotageDuration}s.");
            OnJunctionSabotaged?.Invoke();

            // Play sabotage feedback
            StealMan.Audio.EspionageAudio.PlayRadioChirp();
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("L08"))
            {
                StealMan.UI.EspionageHandlerHUD.TriggerVoiceComms(
                    "BLACK-SITE PA // DIRECTOR VANCE",
                    "Sector 08 laser capacitor array offline! Who sabotaged that junction?!",
                    null,
                    2.8f);
            }
            if (audioSource != null && sabotageClip != null)
            {
                audioSource.PlayOneShot(sabotageClip);
            }

            // 1. Disable linked hazards
            SetHazardsActive(false);

            // 2. Dim linked lights
            SetLightsDimmed(true);

            // 3. Update junction visuals
            ApplySabotagedVisuals();

            if (permanentSabotage) yield break;

            // Wait for sabotage duration (using unscaled delta time so slow-mo doesn't stretch sabotage unfairness)
            float elapsed = 0f;
            while (elapsed < sabotageDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // Restore
            Restore();
        }

        private void ExecuteRestore()
        {
            Debug.Log($"[StealablePowerJunction] {gameObject.name} power rebooted. Hazards re-enabled.");
            SetHazardsActive(true);
            SetLightsDimmed(false);
            ApplyNormalVisuals();
            OnJunctionRestored?.Invoke();
        }

        private void SetHazardsActive(bool active)
        {
            if (linkedHazards != null)
            {
                foreach (var hazard in linkedHazards)
                {
                    if (hazard != null) hazard.SetActive(active);
                }
            }

            if (linkedComponents != null)
            {
                foreach (var comp in linkedComponents)
                {
                    if (comp != null) comp.enabled = active;
                }
            }
        }

        private void SetLightsDimmed(bool dimmed)
        {
            if (linkedLights == null || originalLightIntensities == null) return;

            for (int i = 0; i < linkedLights.Length; i++)
            {
                if (linkedLights[i] != null && i < originalLightIntensities.Length)
                {
                    linkedLights[i].intensity = dimmed 
                        ? originalLightIntensities[i] * dimmedLightMultiplier 
                        : originalLightIntensities[i];
                }
            }
        }

        private void ApplyNormalVisuals()
        {
            if (junctionLight != null)
            {
                junctionLight.color = normalColor;
                junctionLight.intensity = 1.5f;
            }
            if (junctionMaterial != null)
            {
                junctionMaterial.color = normalColor;
                if (junctionMaterial.HasProperty("_EmissionColor"))
                {
                    junctionMaterial.EnableKeyword("_EMISSION");
                    junctionMaterial.SetColor("_EmissionColor", normalColor * 1.5f);
                }
            }
        }

        private void ApplySabotagedVisuals()
        {
            if (junctionLight != null)
            {
                junctionLight.color = sabotagedColor;
                junctionLight.intensity = 0.5f;
            }
            if (junctionMaterial != null)
            {
                junctionMaterial.color = sabotagedColor;
                if (junctionMaterial.HasProperty("_EmissionColor"))
                {
                    junctionMaterial.EnableKeyword("_EMISSION");
                    junctionMaterial.SetColor("_EmissionColor", sabotagedColor * 0.5f);
                }
            }
        }

        public void BindLinkedHazards(GameObject[] hazards, Behaviour[] components, Light[] lights)
        {
            linkedHazards = hazards;
            linkedComponents = components;
            linkedLights = lights;
            CacheOriginalLighting();
        }
    }
}
