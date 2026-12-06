using UnityEngine;
using StealMan.Audio;
using StealMan.Core;
using StealMan.UI;

namespace StealMan.Environment
{
    /// <summary>
    /// L01 Story Beat & Collectible:
    /// Placed mid-corridor on the vault wing floor ("PROJECT UMBRA // DATA DRIVE").
    /// Walking over the glowing drive recovers the mission payload (+400 score, audio chime, HUD banner)
    /// and arms the ExitZone containment pit sensor flash matching Kai's L01_intro dialogue.
    /// </summary>
    public class VaultDataDrive : MonoBehaviour
    {
        [Header("Drive Configuration")]
        [SerializeField] private float triggerRadius = 1.65f;
        [SerializeField] private float exitTrapRadius = 4.2f;

        private Transform visualSpinRoot;
        private Light glowLight;
        private Transform exitTransform;
        private Light trapFlashLight;
        private Renderer[] trapStripRenderers;
        private bool driveCollected = false;
        private bool trapTripped = false;
        private float trapFlashTimer = 0f;

        private void Start()
        {
            if (GetComponent<Collider>() == null)
            {
                var sc = gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = triggerRadius;
                sc.center = new Vector3(0f, 0.5f, 0f);
            }

            BuildDriveVisual();
            BuildExitTrapSensors();
        }

        private void BuildDriveVisual()
        {
            if (transform.Find("DriveVisualRoot") != null) return;

            // Floor socket plate
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "SocketPad";
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            pad.transform.localScale = new Vector3(0.75f, 0.04f, 0.75f);
            Destroy(pad.GetComponent<Collider>());
            var padMr = pad.GetComponent<MeshRenderer>();
            if (padMr != null)
            {
                padMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var padMat = new Material(shader);
                padMat.color = new Color(0.08f, 0.12f, 0.16f, 1f);
                padMr.sharedMaterial = padMat;
            }

            // Floating spinning drive core
            var spinObj = new GameObject("DriveVisualRoot");
            spinObj.transform.SetParent(transform, false);
            spinObj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            visualSpinRoot = spinObj.transform;

            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "DataDriveModule";
            core.transform.SetParent(spinObj.transform, false);
            core.transform.localScale = new Vector3(0.28f, 0.42f, 0.10f);
            core.transform.localRotation = Quaternion.Euler(14f, 0f, 12f);
            Destroy(core.GetComponent<Collider>());

            var coreMr = core.GetComponent<MeshRenderer>();
            if (coreMr != null)
            {
                coreMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(shader);
                Color c = new Color(0.0f, 0.92f, 1.0f, 1f);
                mat.color = c;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", c * 2.4f);
                }
                coreMr.sharedMaterial = mat;
            }

            // Soft glow light (no shadows -> zero shadow atlas cost)
            var lObj = new GameObject("DriveGlowLight");
            lObj.transform.SetParent(spinObj.transform, false);
            glowLight = lObj.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.range = 3.2f;
            glowLight.intensity = 2.0f;
            glowLight.color = new Color(0.1f, 0.9f, 1f);
            glowLight.shadows = LightShadows.None;
        }

        private void BuildExitTrapSensors()
        {
            var exitGo = GameObject.Find("ExitZone");
            if (exitGo == null) return;
            exitTransform = exitGo.transform;

            if (exitTransform.Find("ContainmentSensorRing") != null) return;

            var ringRoot = new GameObject("ContainmentSensorRing");
            ringRoot.transform.SetParent(exitTransform, false);
            ringRoot.transform.localPosition = Vector3.zero;

            var strips = new System.Collections.Generic.List<Renderer>();
            Vector3[] offsets =
            {
                new Vector3(0f, 0.08f, -1.6f),
                new Vector3(0f, 0.08f, 1.6f),
                new Vector3(-1.6f, 0.08f, 0f),
                new Vector3(1.6f, 0.08f, 0f)
            };
            Vector3[] scales =
            {
                new Vector3(3.1f, 0.05f, 0.08f),
                new Vector3(3.1f, 0.05f, 0.08f),
                new Vector3(0.08f, 0.05f, 3.1f),
                new Vector3(0.08f, 0.05f, 3.1f)
            };

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            for (int i = 0; i < offsets.Length; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"SensorStrip_{i}";
                bar.transform.SetParent(ringRoot.transform, false);
                bar.transform.localPosition = offsets[i];
                bar.transform.localScale = scales[i];
                Destroy(bar.GetComponent<Collider>());
                var mr = bar.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var mat = new Material(shader);
                    mat.color = new Color(0.12f, 0.75f, 1.0f, 0.85f);
                    mr.sharedMaterial = mat;
                    strips.Add(mr);
                }
            }
            trapStripRenderers = strips.ToArray();

            var flObj = new GameObject("PitTrapFlashLight");
            flObj.transform.SetParent(ringRoot.transform, false);
            flObj.transform.localPosition = Vector3.up * 0.6f;
            trapFlashLight = flObj.AddComponent<Light>();
            trapFlashLight.type = LightType.Point;
            trapFlashLight.range = 4.5f;
            trapFlashLight.intensity = 0f;
            trapFlashLight.color = new Color(1.0f, 0.16f, 0.12f);
            trapFlashLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (visualSpinRoot != null && !driveCollected)
            {
                visualSpinRoot.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                var lp = visualSpinRoot.localPosition;
                lp.y = 0.62f + Mathf.Sin(Time.time * 2.8f) * 0.09f;
                visualSpinRoot.localPosition = lp;
            }

            if (!trapTripped && exitTransform != null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null && Vector3.Distance(p.transform.position, exitTransform.position) <= exitTrapRadius)
                {
                    TriggerTrapSensorFlash();
                }
            }

            if (trapTripped && trapFlashLight != null && trapFlashTimer > 0f)
            {
                trapFlashTimer -= Time.unscaledDeltaTime;
                trapFlashLight.intensity = Mathf.PingPong(Time.unscaledTime * 18f, 4.5f);
            }
            else if (trapFlashLight != null)
            {
                trapFlashLight.intensity = 0f;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (driveCollected) return;
            if (!other.CompareTag("Player") && other.name != "Player") return;

            driveCollected = true;
            if (visualSpinRoot != null) visualSpinRoot.gameObject.SetActive(false);

            EspionageAudio.PlayRadioChirp();
            StealthScoreTracker.Instance?.AwardTacticalBonus(400, "UMBRA DATA DRIVE SECURED");
            EspionageHandlerHUD.PostUpdate("PROJECT UMBRA DATA DRIVE RECOVERED // PROCEED TO EXTRACTION PLATE!");
        }

        private void TriggerTrapSensorFlash()
        {
            trapTripped = true;
            trapFlashTimer = 2.5f;

            EspionageAudio.PlayAlertStinger();
            if (ActiveEntityCameraFocus.Instance != null)
            {
                ActiveEntityCameraFocus.Instance.AddCameraImpulse(Vector3.down * 0.22f);
            }

            if (trapStripRenderers != null)
            {
                for (int i = 0; i < trapStripRenderers.Length; i++)
                {
                    var r = trapStripRenderers[i];
                    if (r != null && r.material != null)
                    {
                        r.material.color = new Color(1.0f, 0.14f, 0.12f, 1.0f);
                    }
                }
            }

            EspionageHandlerHUD.PostUpdate("FLOOR SENSORS TRIPPED // CONTAINMENT DROP IMMINENT!");
        }
    }
}
