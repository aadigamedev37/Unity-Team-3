using UnityEngine;
using StealMan.Combat;

namespace StealMan.Environment
{
    /// <summary>
    /// Sweeping Red Security Laser Beam:
    /// - High-visibility glowing red LineRenderer beam cast between emitter and receiver nodes (or walls)
    /// - Sweeps smoothly back and forth across corridors with moving trigger colliders
    /// - Deals damage and triggers alert if the operative intersects the beam
    /// - Shut down cleanly when linked StealablePowerJunction is sabotaged
    /// </summary>
    public class SweepingLaserBeam : MonoBehaviour
    {
        [Header("Beam Geometry")]
        [SerializeField] private Vector3 startLocalOffset = new Vector3(0f, 0.4f, -3.2f);
        [SerializeField] private Vector3 endLocalOffset = new Vector3(0f, 0.4f, 3.2f);
        [SerializeField] private float beamWidth = 0.08f;

        [Header("Motion & Sweep")]
        [SerializeField] private Vector3 sweepOffset = new Vector3(3.5f, 0f, 0f);
        [SerializeField] private float sweepSpeed = 1.2f;
        [SerializeField] private float sweepPhase = 0f;

        [Header("Damage & Feedback")]
        [SerializeField] private float damagePerSecond = 35f;
        [SerializeField] private Color laserColor = new Color(1.0f, 0.08f, 0.08f, 1.0f);

        private LineRenderer lineRenderer;
        private BoxCollider triggerCollider;
        private Light beamGlowLight;
        private Vector3 initialBasePos;
        private float lastDamageTime;
        private static float lastBurnVoiceTime = -30f;
        private bool isActive = true;

        private void Awake()
        {
            initialBasePos = transform.position;
            SetupLineRenderer();
            SetupTriggerCollider();
            SetupGlowLight();
        }

        private void SetupLineRenderer()
        {
            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null) lineRenderer = gameObject.AddComponent<LineRenderer>();

            lineRenderer.useWorldSpace = true;
            lineRenderer.positionCount = 2;
            lineRenderer.startWidth = beamWidth;
            lineRenderer.endWidth = beamWidth;

            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            mat.color = laserColor;
            lineRenderer.material = mat;
            lineRenderer.startColor = laserColor;
            lineRenderer.endColor = laserColor;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
        }

        private void SetupTriggerCollider()
        {
            triggerCollider = GetComponent<BoxCollider>();
            if (triggerCollider == null) triggerCollider = gameObject.AddComponent<BoxCollider>();

            triggerCollider.isTrigger = true;
            UpdateColliderShape(startLocalOffset, endLocalOffset);
        }

        private void SetupGlowLight()
        {
            var lightObj = new GameObject("LaserGlowLight");
            lightObj.transform.SetParent(transform, false);
            beamGlowLight = lightObj.AddComponent<Light>();
            beamGlowLight.type = LightType.Point;
            beamGlowLight.range = 3.5f;
            beamGlowLight.intensity = 2.2f;
            beamGlowLight.color = laserColor;
            beamGlowLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (!isActive)
            {
                if (lineRenderer.enabled) lineRenderer.enabled = false;
                if (triggerCollider.enabled) triggerCollider.enabled = false;
                if (beamGlowLight != null && beamGlowLight.enabled) beamGlowLight.enabled = false;
                return;
            }

            if (!lineRenderer.enabled) lineRenderer.enabled = true;
            if (!triggerCollider.enabled) triggerCollider.enabled = true;
            if (beamGlowLight != null && !beamGlowLight.enabled) beamGlowLight.enabled = true;

            // Oscillate position along sweepOffset
            float progress = (Mathf.Sin(Time.time * sweepSpeed + sweepPhase) + 1f) * 0.5f;
            Vector3 currentPos = initialBasePos + sweepOffset * (progress - 0.5f);
            transform.position = currentPos;

            Vector3 worldStart = transform.TransformPoint(startLocalOffset);
            Vector3 worldEnd = transform.TransformPoint(endLocalOffset);

            lineRenderer.SetPosition(0, worldStart);
            lineRenderer.SetPosition(1, worldEnd);

            if (beamGlowLight != null)
            {
                beamGlowLight.transform.position = (worldStart + worldEnd) * 0.5f;
                beamGlowLight.intensity = 2.2f + Mathf.Sin(Time.time * 24f) * 0.4f; // subtle laser buzz flicker
            }
        }

        private void UpdateColliderShape(Vector3 localStart, Vector3 localEnd)
        {
            if (triggerCollider == null) triggerCollider = GetComponent<BoxCollider>() ?? gameObject.AddComponent<BoxCollider>();
            Vector3 center = (localStart + localEnd) * 0.5f;
            Vector3 diff = localEnd - localStart;
            triggerCollider.center = center;
            triggerCollider.size = new Vector3(
                Mathf.Max(0.25f, Mathf.Abs(diff.x)),
                0.35f,
                Mathf.Max(0.25f, Mathf.Abs(diff.z))
            );
        }

        public void SetLaserActive(bool active)
        {
            isActive = active;
            if (lineRenderer != null) lineRenderer.enabled = active;
            if (triggerCollider != null) triggerCollider.enabled = active;
            if (beamGlowLight != null) beamGlowLight.enabled = active;
        }

        private void OnTriggerStay(Collider other)
        {
            if (!isActive) return;

            // Check if player touched the laser
            var playerHealth = other.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null && Time.time - lastDamageTime >= 0.25f)
            {
                lastDamageTime = Time.time;
                Vector3 hitPoint = other.ClosestPoint(transform.position);
                Vector3 hitDir = (playerHealth.transform.position - transform.position).normalized;
                DamageInfo dmg = new DamageInfo(damagePerSecond * 0.25f, CombatTeam.Environmental, gameObject, hitPoint, hitDir);
                playerHealth.TakeDamage(dmg);

                // Spawn spark burst & hazard voice warning
                CombatFeedbackJuice.SpawnImpactSpark(hitPoint, Vector3.up, false);
                if (Time.unscaledTime - lastBurnVoiceTime >= 15f)
                {
                    lastBurnVoiceTime = Time.unscaledTime;
                    var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
                    if (comms != null) comms.PlayEventComms("event_red_burn");
                }
            }
        }

        public void Configure(Vector3 startOffset, Vector3 endOffset, Vector3 sweep, float speed, float phase)
        {
            if (lineRenderer == null) SetupLineRenderer();
            if (triggerCollider == null) SetupTriggerCollider();
            startLocalOffset = startOffset;
            endLocalOffset = endOffset;
            sweepOffset = sweep;
            sweepSpeed = speed;
            sweepPhase = phase;
            initialBasePos = transform.position;
            UpdateColliderShape(startLocalOffset, endLocalOffset);
        }
    }
}
