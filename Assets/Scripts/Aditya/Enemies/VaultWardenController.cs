using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealMan.Audio;
using StealMan.Combat;
using StealMan.Core;
using StealMan.UI;

namespace StealMan.Enemies
{
    /// <summary>
    /// L10 Vault Warden Climax Boss Controller:
    /// Upgrades Guard_L10_ExitDefender with 220 HP reinforced armor, distinct crimson-amber visor visuals,
    /// frontal low-caliber stagger immunity, and tactical armor-break vulnerability to:
    /// 1) Shadow Weapon Disarm, 2) Cover Corner Ambush / Stealth Subdue, and 3) Point-Shoot / Headshots.
    /// </summary>
    public class VaultWardenController : MonoBehaviour
    {
        [Header("Warden Tuning")]
        [SerializeField] private float wardenMaxHealth = 220f;
        [SerializeField] private float frontalArmorMultiplier = 0.48f;
        [SerializeField] private float headshotCritMultiplier = 1.25f;
        [SerializeField] private float armorBreakDuration = 5.5f;

        private SecurityGuard guard;
        private EnemyHealth enemyHealth;
        private float armorBreachedUntil = -10f;
        private Canvas bossHudCanvas;
        private Image hpFillImage;
        private bool deathAnnounced = false;

        private void Awake()
        {
            guard = GetComponent<SecurityGuard>();
            enemyHealth = GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.ConfigureMaxHealth(wardenMaxHealth);
            }
        }

        private void OnEnable()
        {
            if (enemyHealth == null) enemyHealth = GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.OnHealthChanged += HandleHealthChanged;
                enemyHealth.OnDeath += HandleWardenDeath;
            }
        }

        private void OnDisable()
        {
            if (enemyHealth != null)
            {
                enemyHealth.OnHealthChanged -= HandleHealthChanged;
                enemyHealth.OnDeath -= HandleWardenDeath;
            }
        }

        private void Start()
        {
            if (enemyHealth != null && enemyHealth.MaxHealth < wardenMaxHealth - 1f)
            {
                enemyHealth.ConfigureMaxHealth(wardenMaxHealth);
            }
            ApplyArmoredVisuals();
            BuildWardenOverheadBar();
        }

        private void LateUpdate()
        {
            if (bossHudCanvas != null && Camera.main != null)
            {
                bossHudCanvas.transform.rotation = Camera.main.transform.rotation;
                if (enemyHealth != null && enemyHealth.IsDead && bossHudCanvas.gameObject.activeSelf)
                {
                    bossHudCanvas.gameObject.SetActive(false);
                }
            }
        }

        public bool IsArmorBroken =>
            Time.unscaledTime <= armorBreachedUntil ||
            (guard != null && guard.Weapon != null && guard.Weapon.IsDisarmed);

        public DamageInfo FilterDamage(DamageInfo info)
        {
            bool fromFront = IsHitFromFront(info);
            bool isDisarmed = guard != null && guard.Weapon != null && guard.Weapon.IsDisarmed;

            // Shadow Disarm exposes full Warden vulnerability
            if (isDisarmed || Time.unscaledTime <= armorBreachedUntil)
            {
                info.Amount *= 1.25f;
                return info;
            }

            // Cover Ambush / Stealth Subdue shatters Warden armor cleanly instead of trivial 1-tap at full armor
            if (info.Amount >= 200f)
            {
                armorBreachedUntil = Time.unscaledTime + armorBreakDuration;
                float current = enemyHealth != null ? enemyHealth.CurrentHealth : wardenMaxHealth;
                info.Amount = current <= 135f ? current + 5f : 135f;
                EspionageHandlerHUD.PostUpdate("WARDEN ARMOR SHATTERED // FOLLOW UP WITH HEADSHOTS!");
                return info;
            }

            // Point-Shoot / Headshots & heavy finishers pierce visor plate cleanly
            if (info.Amount >= 40f)
            {
                info.Amount *= headshotCritMultiplier;
                return info;
            }

            // Frontal chestplate absorbs low-caliber gunfire unless flanked or disarmed
            if (fromFront)
            {
                info.Amount = Mathf.Max(5f, info.Amount * frontalArmorMultiplier);
                CombatFeedbackJuice.SpawnImpactSpark(info.ImpactPoint, -info.ImpactDirection, false);
            }
            return info;
        }

        public bool AllowsStagger(DamageInfo info)
        {
            if (IsArmorBroken) return true;
            if (info.Amount >= 40f) return true; // Headshots, CQC Counter/Finisher, Ambush always stagger
            return !IsHitFromFront(info);
        }

        private bool IsHitFromFront(DamageInfo info)
        {
            Vector3 toAttacker = info.Instigator != null
                ? (info.Instigator.transform.position - transform.position)
                : -info.ImpactDirection;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.001f) return true;
            return Vector3.Dot(transform.forward, toAttacker.normalized) > 0.15f;
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (hpFillImage != null && max > 0f)
            {
                hpFillImage.fillAmount = Mathf.Clamp01(current / max);
            }
        }

        private void HandleWardenDeath(DamageInfo info)
        {
            if (deathAnnounced) return;
            deathAnnounced = true;
            if (bossHudCanvas != null) bossHudCanvas.gameObject.SetActive(false);

            EspionageAudio.PlayExtractionFanfare();
            StealthScoreTracker.Instance?.AwardTacticalBonus(600, "VAULT WARDEN NEUTRALIZED");
            EspionageHandlerHUD.PostUpdate("WARDEN NEUTRALIZED — EXTRACT NOW!");
        }

        private void ApplyArmoredVisuals()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            Color crimsonAmber = new Color(0.95f, 0.22f, 0.12f, 1f);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r.material == null) continue;
                var m = r.material;
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", crimsonAmber * 0.45f);
                }
            }

            // Distinct glowing red-amber visor accent mounted to head or chest
            if (transform.Find("WardenVisorAccent") == null)
            {
                var anim = GetComponentInChildren<Animator>();
                Transform head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head == null) head = transform;

                var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "WardenVisorAccent";
                visor.transform.SetParent(head, false);
                visor.transform.localPosition = head == transform ? new Vector3(0f, 1.68f, 0.14f) : new Vector3(0f, 0.04f, 0.11f);
                visor.transform.localScale = new Vector3(0.22f, 0.06f, 0.08f);
                Destroy(visor.GetComponent<Collider>());

                var vMr = visor.GetComponent<MeshRenderer>();
                if (vMr != null)
                {
                    vMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    var vMat = new Material(shader);
                    vMat.color = new Color(1.0f, 0.28f, 0.10f, 1f);
                    vMr.sharedMaterial = vMat;
                }
            }
        }

        private void BuildWardenOverheadBar()
        {
            if (transform.Find("WardenHealthBarCanvas") != null) return;

            var cObj = new GameObject("WardenHealthBarCanvas");
            cObj.transform.SetParent(transform, false);
            cObj.transform.localPosition = new Vector3(0f, 2.38f, 0f);
            bossHudCanvas = cObj.AddComponent<Canvas>();
            bossHudCanvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)cObj.transform;
            rt.sizeDelta = new Vector2(160f, 34f);
            rt.localScale = Vector3.one * 0.0085f;

            var titleObj = new GameObject("Title", typeof(RectTransform));
            titleObj.transform.SetParent(cObj.transform, false);
            var tRt = (RectTransform)titleObj.transform;
            tRt.anchorMin = new Vector2(0f, 0.5f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = tRt.offsetMax = Vector2.zero;
            var txt = titleObj.AddComponent<TextMeshProUGUI>();
            txt.text = "VAULT WARDEN";
            txt.fontSize = 14f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = new Color(1.0f, 0.45f, 0.25f);
            txt.raycastTarget = false;

            var bgObj = new GameObject("HpBg", typeof(RectTransform));
            bgObj.transform.SetParent(cObj.transform, false);
            var bgRt = (RectTransform)bgObj.transform;
            bgRt.anchorMin = new Vector2(0.08f, 0.1f);
            bgRt.anchorMax = new Vector2(0.92f, 0.42f);
            bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.04f, 0.04f, 0.85f);
            bgImg.raycastTarget = false;

            var fillObj = new GameObject("HpFill", typeof(RectTransform));
            fillObj.transform.SetParent(bgObj.transform, false);
            var fRt = (RectTransform)fillObj.transform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            hpFillImage = fillObj.AddComponent<Image>();
            hpFillImage.type = Image.Type.Filled;
            hpFillImage.fillMethod = Image.FillMethod.Horizontal;
            hpFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFillImage.color = new Color(1.0f, 0.24f, 0.16f, 0.96f);
            hpFillImage.fillAmount = 1f;
            hpFillImage.raycastTarget = false;
        }
    }
}
