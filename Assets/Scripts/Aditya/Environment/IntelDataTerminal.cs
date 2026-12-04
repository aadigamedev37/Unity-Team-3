using UnityEngine;
using StealMan.Audio;
using StealMan.Core;
using StealMan.UI;

namespace StealMan.Environment
{
    /// <summary>
    /// Collectible Dossier / Intel Terminal placed in L01-L10.
    /// Can be hacked in Human proximity (walking up or pressing E) OR sabotaged remotely by the Shadow via btn_steal.
    /// Awards +500 INTEL RECOVERED, logs persistent collection in SaveManager, displays dossier lore via Handler HUD,
    /// and can optionally disarm a linked SecurityAlarm (used in L10 south alarm room C_8).
    /// </summary>
    public class IntelDataTerminal : StealableBase
    {
        [Header("Intel Dossier Metadata")]
        [SerializeField] private string intelId = "intel_l01";
        [SerializeField] private string dossierTitle = "UMBRA SPEC // SUBJECT ZERO";
        [SerializeField] [TextArea(2, 4)] private string loreSnippet = "Director Vance authorized live tether separation trials despite a 94% neural fracture rate.";
        [SerializeField] private float humanHackRadius = 1.65f;

        [Header("Optional Linked Security")]
        [SerializeField] private SecurityAlarm linkedAlarmToDisable;

        private Light statusLight;
        private Renderer screenRenderer;
        private Transform holoPrism;
        private Transform playerTransform;
        private bool alreadyInSave = false;

        public string IntelId => intelId;

        public void Configure(string id, string title, string snippet, SecurityAlarm optionalAlarm = null)
        {
            intelId = id;
            dossierTitle = title;
            loreSnippet = snippet;
            if (optionalAlarm != null) linkedAlarmToDisable = optionalAlarm;
        }

        private void Awake()
        {
            var col = GetComponent<BoxCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<BoxCollider>();
            }
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.7f, 0f);
            col.size = new Vector3(1.5f, 1.5f, 1.5f);
        }

        private void Start()
        {
            alreadyInSave = Mohit.MetaSystems.SaveManager.Instance != null &&
                            Mohit.MetaSystems.SaveManager.Instance.IsIntelCollected(intelId);

            BuildTerminalVisual();

            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null) playerTransform = p.transform;
        }

        private void BuildTerminalVisual()
        {
            if (transform.Find("TerminalVisualRoot") != null) return;

            var root = new GameObject("TerminalVisualRoot");
            root.transform.SetParent(transform, false);

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            // Dark metallic plinth
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = "TerminalPlinth";
            plinth.transform.SetParent(root.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            plinth.transform.localScale = new Vector3(0.46f, 0.84f, 0.42f);
            Destroy(plinth.GetComponent<Collider>());
            var pMr = plinth.GetComponent<MeshRenderer>();
            if (pMr != null)
            {
                pMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var pMat = new Material(litShader);
                pMat.color = new Color(0.09f, 0.12f, 0.16f, 1f);
                pMr.sharedMaterial = pMat;
            }

            // Angled gold/cyan holo display screen
            var screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
            screen.name = "TerminalScreen";
            screen.transform.SetParent(root.transform, false);
            screen.transform.localPosition = new Vector3(0f, 0.94f, 0.04f);
            screen.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            screen.transform.localScale = new Vector3(0.56f, 0.34f, 0.04f);
            Destroy(screen.GetComponent<Collider>());
            screenRenderer = screen.GetComponent<MeshRenderer>();
            if (screenRenderer != null)
            {
                screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var sMat = new Material(litShader);
                Color c = alreadyInSave ? new Color(0.18f, 0.55f, 0.65f) : new Color(1.0f, 0.78f, 0.16f);
                sMat.color = c;
                if (sMat.HasProperty("_EmissionColor"))
                {
                    sMat.EnableKeyword("_EMISSION");
                    sMat.SetColor("_EmissionColor", c * (alreadyInSave ? 0.9f : 2.2f));
                }
                screenRenderer.sharedMaterial = sMat;
            }

            // Floating diamond prism beacon
            var prism = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prism.name = "IntelHoloPrism";
            prism.transform.SetParent(root.transform, false);
            prism.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            prism.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
            prism.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            Destroy(prism.GetComponent<Collider>());
            holoPrism = prism.transform;
            var hMr = prism.GetComponent<MeshRenderer>();
            if (hMr != null)
            {
                hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var hMat = new Material(unlitShader);
                hMat.color = alreadyInSave ? new Color(0.25f, 0.7f, 0.8f, 0.7f) : new Color(1.0f, 0.84f, 0.22f, 0.92f);
                hMr.sharedMaterial = hMat;
            }

            // Soft zero-shadow point beacon
            var lObj = new GameObject("TerminalBeaconLight");
            lObj.transform.SetParent(root.transform, false);
            lObj.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            statusLight = lObj.AddComponent<Light>();
            statusLight.type = LightType.Point;
            statusLight.range = 3.0f;
            statusLight.intensity = alreadyInSave ? 0.7f : 1.7f;
            statusLight.color = alreadyInSave ? new Color(0.1f, 0.7f, 0.9f) : new Color(1.0f, 0.78f, 0.18f);
            statusLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (holoPrism != null && CanSteal())
            {
                holoPrism.Rotate(Vector3.up, 70f * Time.deltaTime, Space.World);
                var lp = holoPrism.localPosition;
                lp.y = 1.38f + Mathf.Sin(Time.time * 2.5f) * 0.06f;
                holoPrism.localPosition = lp;
            }

            if (!CanSteal()) return;

            if (playerTransform == null)
            {
                var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
            }

            if (playerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, playerTransform.position);
                if (dist <= humanHackRadius || (dist <= 2.4f && Input.GetKeyDown(KeyCode.E)))
                {
                    Steal();
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!CanSteal()) return;
            if (other.CompareTag("Player") || other.name == "Player" ||
                other.name == "Shadow" || other.name == "AuthoritativeShadow")
            {
                Steal();
            }
        }

        protected override StealableState GetStateAfterSteal() => StealableState.Ghost;

        protected override void OnStateChanged(StealableState newState)
        {
            base.OnStateChanged(newState);
            if (newState != StealableState.Ghost) return;

            if (holoPrism != null) holoPrism.gameObject.SetActive(false);
            if (statusLight != null)
            {
                statusLight.color = new Color(0.1f, 0.8f, 1.0f);
                statusLight.intensity = 0.6f;
            }
            if (screenRenderer != null && screenRenderer.material != null)
            {
                Color c = new Color(0.08f, 0.45f, 0.55f);
                screenRenderer.material.color = c;
                if (screenRenderer.material.HasProperty("_EmissionColor"))
                {
                    screenRenderer.material.SetColor("_EmissionColor", c * 0.8f);
                }
            }

            if (linkedAlarmToDisable != null && !linkedAlarmToDisable.IsDead)
            {
                linkedAlarmToDisable.DisableAlarm();
                StealthScoreTracker.Instance?.AwardTacticalBonus(250, "ALARM TERMINAL SABOTAGED");
            }

            EspionageAudio.PlayRadioChirp();
            StealthScoreTracker.Instance?.NotifyIntelCollected(intelId);
            EspionageHandlerHUD.TriggerVoiceComms($"DOSSIER // {dossierTitle}", loreSnippet, null, 3.6f);
        }
    }
}
