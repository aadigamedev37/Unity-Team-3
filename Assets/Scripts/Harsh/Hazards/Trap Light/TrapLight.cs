using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Enemies;

/// <summary>
/// Yellow Trap / Scanner Hazard.
/// - Touching in Human form starts a 1.5s warning chime before alerting nearby guards.
///   Exiting before 1.5s cancels the alert cleanly.
/// - Touching in Shadow form rapidly drains shadow tether/stability, trapping the shadow if depleted.
/// - Emissive Amber Yellow tint and scanner sweep pulse.
/// </summary>
public class TrapLight : LightHazardBase
{
    [Header("Trap Configuration")]
    [SerializeField] private float humanWarningDuration = 1.5f;
    [SerializeField] private float alertRadius = 18f;
    [SerializeField] private float shadowDrainPerSecond = 35f;

    [Header("Visual Feedback")]
    [SerializeField] private Color amberColor = new Color(1f, 0.8f, 0.05f);
    [SerializeField] private float pulseSpeed = 3f;

    public event Action OnShadowTrapped;

    private Light[] childLights;
    private Renderer[] childRenderers;
    private float[] baseIntensities;

    private float humanInsideTimer = 0f;
    private float warningChimeTimer = 0f;
    private bool humanInside = false;
    private bool alertFired = false;
    private static float lastYellowVoiceTime = -30f;

    private static void TryPlayYellowWarningVoice()
    {
        if (Time.unscaledTime - lastYellowVoiceTime < 15f) return;
        lastYellowVoiceTime = Time.unscaledTime;
        var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
        if (comms != null) comms.PlayEventComms("event_yellow_warning");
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
                    childLights[i].color = amberColor;
                    baseIntensities[i] = childLights[i].intensity > 0f ? childLights[i].intensity : 2.0f;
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
                        r.material.SetColor("_EmissionColor", amberColor * 1.8f);
                    }
                    if (r.material.HasProperty("_Color"))
                    {
                        r.material.SetColor("_Color", amberColor);
                    }
                }
            }
        }
    }

    private void Update()
    {
        if (!IsActive) return;

        // Visual scanner pulse
        if (childLights != null && baseIntensities != null)
        {
            float pulse = 1f + 0.25f * Mathf.PingPong(Time.time * pulseSpeed, 1f);
            for (int i = 0; i < childLights.Length; i++)
            {
                if (childLights[i] != null)
                {
                    childLights[i].intensity = baseIntensities[i] * pulse;
                }
            }
        }

        // Human warning countdown logic
        if (humanInside && !alertFired)
        {
            humanInsideTimer += Time.deltaTime;
            warningChimeTimer += Time.deltaTime;

            if (warningChimeTimer >= 0.35f)
            {
                warningChimeTimer = 0f;
                StealMan.Audio.EspionageAudio.PlaySuspicionBlip();
            }

            if (humanInsideTimer >= humanWarningDuration)
            {
                alertFired = true;
                Debug.LogWarning("[TrapLight] Human player stayed in scanner for 1.5s! Alerting facility sentinels.");
                StealMan.Audio.EspionageAudio.PlayAlertStinger();
                SecurityGuard.BroadcastRadioAlert(transform.position, alertRadius);
                StealMan.UI.EspionageHandlerHUD.PostUpdate("TRAP ALERT: Security scanner tripped! Sentinels converging!");
            }
        }
    }

    protected override void HandleHazardEnter(Collider other)
    {
        if (IsShadow(other))
        {
            DrainShadowStability(other);
            return;
        }

        if (IsHumanPlayer(other, out _))
        {
            humanInside = true;
            humanInsideTimer = 0f;
            warningChimeTimer = 0.35f; // trigger immediate initial blip
            alertFired = false;
            TryPlayYellowWarningVoice();
            Debug.Log("[TrapLight] Human entered scanner. 1.5s warning chime started.");
        }
    }

    protected override void HandleHazardStay(Collider other)
    {
        if (IsShadow(other))
        {
            DrainShadowStability(other);
            return;
        }

        if (IsHumanPlayer(other, out _))
        {
            humanInside = true;
        }
    }

    protected override void HandleHazardExit(Collider other)
    {
        if (IsHumanPlayer(other, out _))
        {
            if (humanInside && !alertFired)
            {
                Debug.Log("[TrapLight] Human exited scanner in time. Alert evaded cleanly.");
            }
            humanInside = false;
            humanInsideTimer = 0f;
            alertFired = false;
        }
    }

    private void DrainShadowStability(Collider other)
    {
        TryPlayYellowWarningVoice();
        float drain = shadowDrainPerSecond * Time.deltaTime;

        var shadowWalk = ShadowWalkAbility.Instance ?? FindAnyObjectByType<ShadowWalkAbility>();
        if (shadowWalk != null && shadowWalk.CurrentState == ShadowWalkAbility.AbilityState.Active)
        {
            shadowWalk.DrainStability(drain);
            if (shadowWalk.RemainingTime <= 0.05f)
            {
                TriggerShadowTrap();
            }
        }
        else
        {
            // Fallback for direct trap trigger
            TriggerShadowTrap();
        }
    }

    private void TriggerShadowTrap()
    {
        Debug.LogWarning("[TrapLight] Shadow trapped inside scanner volume!");
        OnShadowTrapped?.Invoke();

        var stateMachine = FindAnyObjectByType<PlayerShadowStateMachine>();
        if (stateMachine != null)
        {
            stateMachine.Trap();
        }
    }
}
