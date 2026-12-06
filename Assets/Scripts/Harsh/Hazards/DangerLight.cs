using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Enemies;

/// <summary>
/// Red Containment Hazard.
/// - Touching in Shadow form immediately burns/recalls Shadow to human body with cooldown.
/// - Touching in Human form deals 40 damage and triggers immediate facility alert pulse.
/// - Emissive Crimson Red tint and active containment warning strobe.
/// </summary>
public class DangerLight : LightHazardBase
{
    [Header("Danger Configuration")]
    [SerializeField] private float humanDamage = 40f;
    [SerializeField] private float alertRadius = 20f;
    [SerializeField] private float damageCooldown = 1.0f;

    [Header("Visual Feedback")]
    [SerializeField] private Color crimsonColor = new Color(1f, 0.08f, 0.12f);
    [SerializeField] private float pulseSpeed = 7f;

    public event Action OnShadowDestroyed;

    private Light[] childLights;
    private Renderer[] childRenderers;
    private float[] baseIntensities;
    private float lastDamageTime = -10f;
    private static float lastRecallTime = -10f;
    private static float lastRedBurnVoiceTime = -30f;

    private static void TryPlayRedBurnVoice()
    {
        if (Time.unscaledTime - lastRedBurnVoiceTime < 15f) return;
        lastRedBurnVoiceTime = Time.unscaledTime;
        var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
        if (comms != null) comms.PlayEventComms("event_red_burn");
    }

    private void Awake()
    {
        childLights = GetComponentsInChildren<Light>(true);
        if ((childLights == null || childLights.Length == 0) && transform.parent != null)
        {
            childLights = transform.parent.GetComponentsInChildren<Light>(true);
        }

        childRenderers = GetComponentsInChildren<Renderer>(true);
        if ((childRenderers == null || childRenderers.Length == 0) && transform.parent != null)
        {
            childRenderers = transform.parent.GetComponentsInChildren<Renderer>(true);
        }

        if (childLights != null && childLights.Length > 0)
        {
            baseIntensities = new float[childLights.Length];
            for (int i = 0; i < childLights.Length; i++)
            {
                if (childLights[i] != null)
                {
                    childLights[i].color = crimsonColor;
                    baseIntensities[i] = childLights[i].intensity > 0f ? childLights[i].intensity : 2.5f;
                }
            }
        }

        if (childRenderers != null)
        {
            foreach (var r in childRenderers)
            {
                if (r != null && r.material != null)
                {
                    if (r.material.HasProperty("_EmissionColor"))
                    {
                        r.material.EnableKeyword("_EMISSION");
                        r.material.SetColor("_EmissionColor", crimsonColor * 2.2f);
                    }
                    if (r.material.HasProperty("_Color"))
                    {
                        r.material.SetColor("_Color", crimsonColor);
                    }
                }
            }
        }
    }

    private void Update()
    {
        if (!IsActive) return;

        // Active diegetic strobe pulse
        if (childLights != null && baseIntensities != null)
        {
            float strobe = 1f + 0.35f * Mathf.Sin(Time.time * pulseSpeed);
            for (int i = 0; i < childLights.Length; i++)
            {
                if (childLights[i] != null)
                {
                    childLights[i].intensity = baseIntensities[i] * strobe;
                }
            }
        }
    }

    protected override void HandleHazardEnter(Collider other)
    {
        if (IsShadow(other))
        {
            ExecuteShadowBurn();
            return;
        }

        if (IsHumanPlayer(other, out PlayerHealth health))
        {
            ExecuteHumanDamage(other, health);
        }
    }

    protected override void HandleHazardStay(Collider other)
    {
        if (IsShadow(other))
        {
            ExecuteShadowBurn();
            return;
        }

        if (IsHumanPlayer(other, out PlayerHealth health))
        {
            ExecuteHumanDamage(other, health);
        }
    }

    private void ExecuteShadowBurn()
    {
        if (Time.time - lastRecallTime < 0.5f) return;
        lastRecallTime = Time.time;

        Debug.LogWarning("[DangerLight] Shadow touched RED containment beam! Burning shadow and recalling to host.");

        // Diegetic audio and event
        StealMan.Audio.EspionageAudio.PlayHitConfirm(false);
        OnShadowDestroyed?.Invoke();

        // Authoritative recall to human body
        var stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>();
        if (stateMachine != null)
        {
            stateMachine.ResetToAttached();
        }

        var sm = FindAnyObjectByType<ShadowManager>();
        if (sm != null)
        {
            sm.ExitShadow();
        }

        StealMan.UI.EspionageHandlerHUD.PostUpdate("DANGER: Shadow severed by high-voltage red containment light!");
        TryPlayRedBurnVoice();
    }

    private void ExecuteHumanDamage(Collider other, PlayerHealth health)
    {
        if (Time.time - lastDamageTime < damageCooldown) return;
        lastDamageTime = Time.time;

        if (health != null && !health.IsDead)
        {
            Vector3 hitCenter = other.bounds.center;
            DamageInfo dInfo = new DamageInfo(humanDamage, CombatTeam.Enemy, gameObject, hitCenter, Vector3.up);
            health.TakeDamage(dInfo);

            Debug.LogWarning($"[DangerLight] Human player touched RED hazard! Inflicted {humanDamage} damage.");

            // Diegetic alarm sound and facility alert pulse
            StealMan.Audio.EspionageAudio.PlayAlertStinger();
            SecurityGuard.BroadcastRadioAlert(transform.position, alertRadius);

            StealMan.UI.EspionageHandlerHUD.PostUpdate("FACILITY ALARM: Intruder triggered red containment grid! Sentinels alerted!");
            TryPlayRedBurnVoice();
        }
    }
}
