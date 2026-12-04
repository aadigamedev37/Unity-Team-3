using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StealMan.Audio;
using StealMan.Lighting;
using StealMan.UI;
using TMPro;

namespace StealMan.Environment
{
    /// <summary>
    /// Reusable Blackout Sector & Power Switch System:
    /// - Operates dark facility rooms with low ambient light & subtle emergency red/amber accents
    /// - Enables player tactical flashlight cone in dark zones
    /// - Provides an interactive mechanical breaker switch usable by both Human and Detached Shadow
    /// - Powers on sector overhead lights with grid flicker sequence, plays heavy breaker sound,
    ///   and unlocks the linked security door / ExitTrigger progression.
    /// </summary>
    public class SectorPowerSwitch : MonoBehaviour
    {
        [Header("Power State")]
        [SerializeField] private bool startsPoweredOn = false;
        [SerializeField] private bool isPowered = false;

        [Header("Sector Overhead Lights (Turned ON when powered)")]
        [SerializeField] private Light[] overheadLights;
        [SerializeField] private float[] overheadOriginalIntensities;

        [Header("Emergency Accent Lights (Active during blackout)")]
        [SerializeField] private Light[] emergencyLights;
        [SerializeField] private Color emergencyColor = new Color(1.0f, 0.35f, 0.08f); // Amber / Emergency Red
        [SerializeField] private float emergencyIntensity = 6.0f;

        [Header("Directional Ambient Light")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private float blackoutDirectionalIntensity = 0.06f;
        [SerializeField] private float restoredDirectionalIntensity = 0.85f;

        [Header("Linked Progression")]
        [SerializeField] private ExitTrigger linkedExitTrigger;
        [SerializeField] private StealableDoor linkedSecurityDoor;

        [Header("Interaction Settings")]
        [SerializeField] private float interactionRadius = 3.2f;
        [SerializeField] private KeyCode interactKey = KeyCode.E;

        [Header("Switch Visual Feedback")]
        [SerializeField] private Transform switchMeshRoot;
        [SerializeField] private Light statusLedLight;
        [SerializeField] private MeshRenderer statusLedRenderer;

        private float[] emergencyOriginalIntensities;
        private Color[] emergencyOriginalColors;
        private Coroutine powerRoutine;
        private GameObject promptRoot;
        private TextMeshPro promptTextMesh;
        private Transform cachedPlayerTransform;
        private Transform cachedShadowTransform;
        private PlayerShadowStateMachine stateMachine;

        public static bool IsSectorBlackoutActive { get; private set; }
        public bool IsPowered => isPowered;
        public event Action OnPowerRestored;

        private void OnDestroy()
        {
            IsSectorBlackoutActive = false;
        }

        private void Awake()
        {
            CacheLighting();
            BuildVisualSwitchBox();
            BuildPromptBillboard();
            if(GetComponent<StealableSectorBreaker>()==null) gameObject.AddComponent<StealableSectorBreaker>();
            if(GetComponent<Collider>()==null){var trigger=gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(.65f,.9f,.35f);}
        }

        private void Start()
        {
            ResolveDependencies();

            if (!startsPoweredOn)
            {
                SetBlackoutState(true);
            }
            else
            {
                isPowered = true;
                UpdateSwitchVisuals(true);
            }
        }

        private void CacheLighting()
        {
            if (directionalLight == null)
            {
                var lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        directionalLight = l;
                        break;
                    }
                }
            }

            if (overheadLights != null && overheadLights.Length > 0)
            {
                overheadOriginalIntensities = new float[overheadLights.Length];
                for (int i = 0; i < overheadLights.Length; i++)
                {
                    if (overheadLights[i] != null)
                        overheadOriginalIntensities[i] = overheadLights[i].intensity;
                }
            }

            if (emergencyLights != null && emergencyLights.Length > 0)
            {
                emergencyOriginalIntensities = new float[emergencyLights.Length];
                emergencyOriginalColors = new Color[emergencyLights.Length];
                for (int i = 0; i < emergencyLights.Length; i++)
                {
                    if (emergencyLights[i] != null)
                    {
                        emergencyOriginalIntensities[i] = emergencyLights[i].intensity;
                        emergencyOriginalColors[i] = emergencyLights[i].color;
                    }
                }
            }
        }

        public void ConfigureSectorLights(Light[] overhead, Light[] emergency, Light dirLight, ExitTrigger exit, StealableDoor door)
        {
            overheadLights = overhead;
            emergencyLights = emergency;
            directionalLight = dirLight;
            linkedExitTrigger = exit;
            linkedSecurityDoor = door;
            CacheLighting();
            SetBlackoutState(!isPowered);
        }

        private void ResolveDependencies()
        {
            if (stateMachine == null)
                stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>(FindObjectsInactive.Include);

            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null) cachedPlayerTransform = p.transform;

            var allT = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allT)
            {
                if ((t.name == "Shadow" || t.name == "AuthoritativeShadow") && t.GetComponent<CharacterController>() != null)
                {
                    cachedShadowTransform = t;
                    break;
                }
            }
        }

        private void SetBlackoutState(bool blackout)
        {
            isPowered = !blackout;
            IsSectorBlackoutActive = blackout;

            if (blackout)
            {
                // 1. Shut off overhead lights
                if (overheadLights != null)
                {
                    for (int i = 0; i < overheadLights.Length; i++)
                    {
                        if (overheadLights[i] != null) overheadLights[i].intensity = 0f;
                    }
                }

                // 2. Set directional light to deep blackout ambient
                if (directionalLight != null)
                {
                    directionalLight.intensity = blackoutDirectionalIntensity;
                }

                // 3. Set emergency lights to amber/red accent
                if (emergencyLights != null)
                {
                    for (int i = 0; i < emergencyLights.Length; i++)
                    {
                        if (emergencyLights[i] != null)
                        {
                            emergencyLights[i].color = emergencyColor;
                            emergencyLights[i].intensity = emergencyIntensity;
                        }
                    }
                }

                // 4. Lock linked ExitTrigger
                if (linkedExitTrigger != null)
                {
                    linkedExitTrigger.IsLocked = true;
                }

                // 5. Activate player tactical flashlight
                if (PlayerFlashlight.Instance != null)
                {
                    PlayerFlashlight.Instance.SetFlashlightActive(true);
                }

                UpdateSwitchVisuals(false);
            }
        }

        private void Update()
        {
            if (isPowered)
            {
                if (promptRoot != null && promptRoot.activeSelf)
                    promptRoot.SetActive(false);
                return;
            }

            CheckInteraction();
        }

        private void CheckInteraction()
        {
            if (cachedPlayerTransform == null || (cachedShadowTransform == null && stateMachine != null))
            {
                ResolveDependencies();
            }

            Vector3 switchPos = transform.position;
            bool humanInRange = cachedPlayerTransform != null && Vector3.Distance(switchPos, cachedPlayerTransform.position) <= interactionRadius;
            bool shadowInRange = false;

            if (stateMachine != null && stateMachine.CurrentState == PlayerShadowState.Detached)
            {
                if (cachedShadowTransform != null && cachedShadowTransform.gameObject.activeInHierarchy)
                {
                    shadowInRange = Vector3.Distance(switchPos, cachedShadowTransform.position) <= interactionRadius;
                }
            }

            bool inRange = humanInRange || shadowInRange;

            if (promptRoot != null)
            {
                promptRoot.SetActive(inRange);
                if (inRange)
                {
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        promptRoot.transform.rotation = cam.transform.rotation;
                    }
                    float pulse = 0.85f + Mathf.Sin(Time.unscaledTime * 5f) * 0.15f;
                    promptRoot.transform.localScale = Vector3.one * pulse;
                }
            }

            // Status light pulse while unpowered
            if (statusLedLight != null)
            {
                statusLedLight.intensity = 1.8f + Mathf.Sin(Time.unscaledTime * 6f) * 1.2f;
            }

            // Trigger activation via keyboard (E) or touch / action
            if (shadowInRange && Time.timeScale > 0f && Input.GetKeyDown(interactKey))
            {
                FlipPowerSwitch();
            }
        }

        public void FlipPowerSwitch()
        {
            if (isPowered) return;
            isPowered = true;
            IsSectorBlackoutActive = false;

            if (powerRoutine != null) StopCoroutine(powerRoutine);
            powerRoutine = StartCoroutine(PowerRestorationSequence());
        }

        private IEnumerator PowerRestorationSequence()
        {
            // Play heavy mechanical breaker snap & transformer buzz
            EspionageAudio.PlayCircuitBreaker();

            if (promptRoot != null) promptRoot.SetActive(false);
            UpdateSwitchVisuals(true);

            // Grid power restoration flicker effect
            yield return new WaitForSecondsRealtime(0.06f);

            // Step 1: initial surge spark (30% intensity)
            SetOverheadFactor(0.35f);
            if (directionalLight != null) directionalLight.intensity = 0.25f;
            yield return new WaitForSecondsRealtime(0.08f);

            // Step 2: brief micro-dip
            SetOverheadFactor(0.10f);
            if (directionalLight != null) directionalLight.intensity = 0.12f;
            yield return new WaitForSecondsRealtime(0.05f);

            // Step 3: second surge (75% intensity)
            SetOverheadFactor(0.75f);
            if (directionalLight != null) directionalLight.intensity = 0.55f;
            yield return new WaitForSecondsRealtime(0.09f);

            // Step 4: full steady illumination
            SetOverheadFactor(1.0f);
            if (directionalLight != null) directionalLight.intensity = restoredDirectionalIntensity;

            // Restore emergency lights to original white/blue or dim
            if (emergencyLights != null)
            {
                for (int i = 0; i < emergencyLights.Length; i++)
                {
                    if (emergencyLights[i] != null)
                    {
                        if (emergencyOriginalColors != null && i < emergencyOriginalColors.Length)
                            emergencyLights[i].color = emergencyOriginalColors[i];
                        if (emergencyOriginalIntensities != null && i < emergencyOriginalIntensities.Length)
                            emergencyLights[i].intensity = emergencyOriginalIntensities[i];
                    }
                }
            }

            // Unlock progression: ExitTrigger & Door
            if (linkedExitTrigger != null)
            {
                linkedExitTrigger.IsLocked = false;
                Debug.Log("[SectorPowerSwitch] Linked ExitTrigger UNLOCKED.");
            }

            if (linkedSecurityDoor != null)
            {
                linkedSecurityDoor.Restore();
                Debug.Log("[SectorPowerSwitch] Linked SecurityDoor UNLOCKED.");
            }

            // Push directive notification + voice line to HUD
            if (CommsVoiceDatabase.Instance != null)
            {
                CommsVoiceDatabase.Instance.PlayEventComms("blackout_switch");
            }
            else
            {
                EspionageHandlerHUD.PostUpdate("SECTOR POWER RESTORED // EXTRACTION GRID ONLINE");
            }

            OnPowerRestored?.Invoke();
        }

        private void SetOverheadFactor(float factor)
        {
            if (overheadLights == null) return;
            for (int i = 0; i < overheadLights.Length; i++)
            {
                if (overheadLights[i] != null)
                {
                    float maxInt = (overheadOriginalIntensities != null && i < overheadOriginalIntensities.Length && overheadOriginalIntensities[i] > 0f)
                        ? overheadOriginalIntensities[i]
                        : 20f;
                    overheadLights[i].intensity = maxInt * factor;
                }
            }
        }

        private void UpdateSwitchVisuals(bool powered)
        {
            Color ledColor = powered ? new Color(0.1f, 1.0f, 0.65f) : emergencyColor;
            if (statusLedLight != null)
            {
                statusLedLight.color = ledColor;
                statusLedLight.intensity = powered ? 3.0f : 2.0f;
            }

            if (statusLedRenderer != null && statusLedRenderer.material != null)
            {
                statusLedRenderer.material.color = ledColor;
                if (statusLedRenderer.material.HasProperty("_EmissionColor"))
                {
                    statusLedRenderer.material.EnableKeyword("_EMISSION");
                    statusLedRenderer.material.SetColor("_EmissionColor", ledColor * 2.5f);
                }
            }
        }

        private void BuildVisualSwitchBox()
        {
            // If already created, skip
            if (switchMeshRoot != null) return;

            var existing = transform.Find("BreakerVisual");
            if (existing != null)
            {
                switchMeshRoot = existing;
                return;
            }

            var rootObj = new GameObject("BreakerVisual");
            rootObj.transform.SetParent(transform, false);
            switchMeshRoot = rootObj.transform;

            // Box Housing
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Housing";
            box.transform.SetParent(rootObj.transform, false);
            box.transform.localScale = new Vector3(0.55f, 0.75f, 0.22f);
            var boxCol = box.GetComponent<Collider>();
            if (boxCol != null) Destroy(boxCol);

            var boxRend = box.GetComponent<MeshRenderer>();
            if (boxRend != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mat.color = new Color(0.12f, 0.14f, 0.16f);
                boxRend.material = mat;
            }

            // Indicator LED
            var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            led.name = "StatusLED";
            led.transform.SetParent(rootObj.transform, false);
            led.transform.localPosition = new Vector3(0f, 0.22f, 0.12f);
            led.transform.localScale = new Vector3(0.12f, 0.12f, 0.08f);
            var ledCol = led.GetComponent<Collider>();
            if (ledCol != null) Destroy(ledCol);

            statusLedRenderer = led.GetComponent<MeshRenderer>();
            var ledMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            ledMat.color = emergencyColor;
            if (ledMat.HasProperty("_EmissionColor"))
            {
                ledMat.EnableKeyword("_EMISSION");
                ledMat.SetColor("_EmissionColor", emergencyColor * 2.5f);
            }
            statusLedRenderer.material = ledMat;

            // Status Point Light
            var lightObj = new GameObject("StatusPointLight");
            lightObj.transform.SetParent(rootObj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.22f, 0.25f);
            statusLedLight = lightObj.AddComponent<Light>();
            statusLedLight.type = LightType.Point;
            statusLedLight.range = 3.5f;
            statusLedLight.intensity = 2.0f;
            statusLedLight.color = emergencyColor;
            statusLedLight.shadows = LightShadows.None;
        }

        private void BuildPromptBillboard()
        {
            if (promptRoot != null) return;

            promptRoot = new GameObject("InteractPromptBillboard");
            promptRoot.transform.SetParent(transform, false);
            promptRoot.transform.localPosition = new Vector3(0f, 1.15f, 0f);

            promptTextMesh = promptRoot.AddComponent<TextMeshPro>();
            promptTextMesh.text = "RESTORE POWER";
            promptTextMesh.fontSize = 1.4f;
            promptTextMesh.fontStyle = FontStyles.Bold;
            promptTextMesh.alignment = TextAlignmentOptions.Center;
            promptTextMesh.color = Color.white;
            promptTextMesh.raycastTarget = false;

            promptRoot.SetActive(false);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = isPowered ? Color.green : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, interactionRadius);
        }
    }
}
