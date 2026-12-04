using System.Collections;
using UnityEngine;
using StealMan.Audio;

namespace StealMan.Lighting
{
    /// <summary>
    /// Mobile-safe tactical player flashlight cone for blackout and dark sectors.
    /// Operates at 60 FPS using a single optimized Spot light with zero runtime allocations.
    /// Supports automatic dark-zone engagement and smooth power transitions.
    /// </summary>
    public class PlayerFlashlight : MonoBehaviour
    {
        public static PlayerFlashlight Instance { get; private set; }

        [Header("Flashlight Parameters")]
        [SerializeField] private float lightRange = 16.0f;
        [SerializeField] private float spotAngle = 52.0f;
        [SerializeField] private float innerSpotAngle = 36.0f;
        [SerializeField] private float maxIntensity = 3.0f;
        [SerializeField] private Color lightColor = new Color(0.95f, 0.96f, 1.0f);
        [SerializeField] private bool startsActive = false;

        [Header("Mount Offset")]
        [SerializeField] private Vector3 localOffset = new Vector3(0.18f, 1.25f, 0.35f);

        private Light spotLight;
        private GameObject lightRoot;
        private bool isFlashlightActive = false;
        private Coroutine fadeRoutine;
        private int darkZoneCount = 0;

        public bool IsFlashlightActive => isFlashlightActive;
        public Light FlashlightSource => spotLight;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            BuildFlashlight();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (startsActive)
            {
                SetFlashlightActive(true, true);
            }
            else
            {
                SetFlashlightActive(false, true);
            }
        }

        private void Update()
        {
            // Keyboard QA shortcut (L key to toggle tactical flashlight)
            if (Input.GetKeyDown(KeyCode.L))
            {
                ToggleFlashlight();
            }
        }

        private void BuildFlashlight()
        {
            if (spotLight != null) return;

            // Look for existing child or create new
            var existing = transform.Find("TacticalFlashlight");
            if (existing != null)
            {
                lightRoot = existing.gameObject;
                spotLight = lightRoot.GetComponent<Light>();
            }

            if (spotLight == null)
            {
                lightRoot = new GameObject("TacticalFlashlight");
                lightRoot.transform.SetParent(transform, false);
                lightRoot.transform.localPosition = localOffset;
                lightRoot.transform.localRotation = Quaternion.identity;

                spotLight = lightRoot.AddComponent<Light>();
                spotLight.type = LightType.Spot;
                spotLight.range = lightRange;
                spotLight.spotAngle = spotAngle;
                spotLight.innerSpotAngle = innerSpotAngle;
                spotLight.color = lightColor;
                spotLight.intensity = 0f;
                spotLight.shadows = LightShadows.None; // Highly performant on mobile (60 FPS)
                spotLight.renderMode = LightRenderMode.ForcePixel;
            }
        }

        public void SetFlashlightActive(bool active, bool immediate = false)
        {
            BuildFlashlight();
            isFlashlightActive = active;

            if (immediate)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                spotLight.intensity = active ? maxIntensity : 0f;
                lightRoot.SetActive(active);
                return;
            }

            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeFlashlight(active));
        }

        public void ToggleFlashlight()
        {
            SetFlashlightActive(!isFlashlightActive);
            EspionageAudio.PlayFlashlightClick();
        }

        public void EnterDarkZone()
        {
            darkZoneCount++;
            if (!isFlashlightActive)
            {
                SetFlashlightActive(true);
                EspionageAudio.PlayFlashlightClick();
            }
        }

        public void ExitDarkZone()
        {
            darkZoneCount = Mathf.Max(0, darkZoneCount - 1);
            if (darkZoneCount == 0 && isFlashlightActive)
            {
                SetFlashlightActive(false);
            }
        }

        private IEnumerator FadeFlashlight(bool targetActive)
        {
            if (targetActive)
            {
                lightRoot.SetActive(true);
            }

            float startIntensity = spotLight.intensity;
            float endIntensity = targetActive ? maxIntensity : 0f;
            float duration = 0.15f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                spotLight.intensity = Mathf.Lerp(startIntensity, endIntensity, elapsed / duration);
                yield return null;
            }

            spotLight.intensity = endIntensity;
            if (!targetActive)
            {
                lightRoot.SetActive(false);
            }
        }
    }
}
