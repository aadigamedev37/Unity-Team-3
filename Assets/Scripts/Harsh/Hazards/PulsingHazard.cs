using UnityEngine;

/// <summary>
/// Controls deterministic on/off pulsing cycles for light hazards.
/// Cycles between Active (hazard on, spotlight & indicator visible, collider active)
/// and Inactive (dark interval / safe window for shadow traversal).
/// Supports deterministic initial phase offset at T=0 so safe corridors can be timed.
/// </summary>
public class PulsingHazard : MonoBehaviour
{
    [Header("Pulse Timing (Seconds)")]
    [SerializeField] private float onDuration = 3.0f;
    [SerializeField] private float offDuration = 2.5f;
    [SerializeField] private float initialPhaseOffset = 0.0f;

    [Header("References (Auto-found if unassigned)")]
    [SerializeField] private LightHazardBase hazard;
    [SerializeField] private Collider hazardCollider;
    [SerializeField] private Light spotLight;
    [SerializeField] private Renderer floorIndicator;

    private float timer = 0f;
    private bool isCurrentlyOn = true;

    public bool IsCurrentlyOn => isCurrentlyOn;
    public float OnDuration { get => onDuration; set => onDuration = value; }
    public float OffDuration { get => offDuration; set => offDuration = value; }
    public float InitialPhaseOffset { get => initialPhaseOffset; set => initialPhaseOffset = value; }

    private void Awake()
    {
        if (hazard == null) hazard = GetComponent<LightHazardBase>() ?? GetComponentInChildren<LightHazardBase>();
        if (hazardCollider == null) hazardCollider = GetComponent<Collider>() ?? GetComponentInChildren<Collider>();
        if (spotLight == null) spotLight = GetComponentInChildren<Light>();
        if (floorIndicator == null)
        {
            var ind = transform.Find("FloorIndicator");
            if (ind != null) floorIndicator = ind.GetComponent<Renderer>();
        }

        ResetPulse();
    }

    private void OnEnable()
    {
        ResetPulse();
    }

    public void ResetPulse()
    {
        // Deterministic reset to T=0 + phase offset
        timer = initialPhaseOffset % (onDuration + offDuration);
        ApplyPulseState(timer < onDuration);
    }

    private void Update()
    {
        float totalCycle = onDuration + offDuration;
        if (totalCycle <= 0.01f) return;

        timer += Time.deltaTime;
        float cycleTime = timer % totalCycle;
        bool shouldBeOn = cycleTime < onDuration;

        if (shouldBeOn != isCurrentlyOn)
        {
            ApplyPulseState(shouldBeOn);
        }
    }

    private void ApplyPulseState(bool on)
    {
        isCurrentlyOn = on;

        if (hazard != null)
        {
            if (on) hazard.Activate();
            else hazard.Deactivate();
        }

        if (hazardCollider != null)
        {
            hazardCollider.enabled = on;
        }

        if (spotLight != null)
        {
            spotLight.enabled = on;
        }

        if (floorIndicator != null)
        {
            floorIndicator.enabled = on;
        }
    }
}
