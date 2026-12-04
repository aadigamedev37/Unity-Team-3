using UnityEngine;
using TMPro;
using StealMan.Audio;
using StealMan.UI;

namespace StealMan.Combat
{
    /// <summary>
    /// Tactical field supply pickup placed in breather alcoves across L06-L10.
    /// Restores player health, reserve ammunition, and Focus energy.
    /// </summary>
    public class TacticalSupplyPickup : MonoBehaviour
    {
        [Header("Recovery Amounts")]
        [SerializeField] private float healthRestore = 35f;
        [SerializeField] private float focusRestore = 20f;
        [SerializeField] private int ammoRestore = 18;

        private bool collected = false;
        private Vector3 basePos;
        private Transform visualRoot;
        private TextMeshPro labelText;

        private void Awake()
        {
            basePos = transform.position;
            BuildVisualIfMissing();
        }

        private void BuildVisualIfMissing()
        {
            if (transform.Find("SupplyVisual") != null)
            {
                visualRoot = transform.Find("SupplyVisual");
                labelText = GetComponentInChildren<TextMeshPro>(true);
                return;
            }

            var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vis.name = "SupplyVisual";
            vis.transform.SetParent(transform, false);
            vis.transform.localScale = new Vector3(0.45f, 0.28f, 0.32f);
            var col = vis.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mr = vis.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(shader);
                mat.color = new Color(0.05f, 0.78f, 0.52f, 1f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0f, 0.9f, 0.55f) * 1.1f);
                }
                mr.sharedMaterial = mat;
            }
            visualRoot = vis.transform;

            var ltObj = new GameObject("SupplyGlow");
            ltObj.transform.SetParent(transform, false);
            ltObj.transform.localPosition = Vector3.up * 0.35f;
            var lt = ltObj.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 3.2f;
            lt.intensity = 1.6f;
            lt.color = new Color(0.1f, 0.95f, 0.6f);
            lt.shadows = LightShadows.None;

            var lblObj = new GameObject("SupplyLabel");
            lblObj.transform.SetParent(transform, false);
            lblObj.transform.localPosition = Vector3.up * 0.58f;
            labelText = lblObj.AddComponent<TextMeshPro>();
            labelText.text = "<color=#00FFA3>FIELD SUPPLIES</color>";
            labelText.fontSize = 1.6f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.rectTransform.sizeDelta = new Vector2(2.6f, 0.6f);

            var trig = GetComponent<SphereCollider>();
            if (trig == null) trig = gameObject.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 1.35f;
        }

        private void Update()
        {
            if (collected) return;

            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * 0.08f);
            if (visualRoot != null)
            {
                visualRoot.Rotate(Vector3.up, 48f * Time.deltaTime, Space.World);
            }
            if (labelText != null && Camera.main != null)
            {
                labelText.transform.rotation = Camera.main.transform.rotation;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (collected || other == null) return;
            if (other.name.ToLower().Contains("shadow") || other.GetComponentInParent<IShadowController>() != null) return;

            var health = other.GetComponentInParent<PlayerHealth>();
            if (health == null) health = other.GetComponentInChildren<PlayerHealth>();
            if (health == null && !(other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)) return;

            collected = true;
            if (health != null && !health.IsDead)
            {
                health.Heal(healthRestore);
            }

            var weapon = other.GetComponentInParent<PlayerWeapon>();
            if (weapon == null) weapon = FindAnyObjectByType<PlayerWeapon>();
            if (weapon != null && weapon.enabled)
            {
                weapon.AddReserveAmmo(ammoRestore);
            }

            FocusAbilityController.Instance?.AddFocus(focusRestore);
            EspionageAudio.PlayRecoveryChime();
            StealMan.Core.MobileHaptics.TriggerHaptic();
            EspionageHandlerHUD.PostUpdate("KAI // SUPPLY CACHE SECURED — Vitals, Focus, and reserve magazines topped up.");
            gameObject.SetActive(false);
        }
    }
}
