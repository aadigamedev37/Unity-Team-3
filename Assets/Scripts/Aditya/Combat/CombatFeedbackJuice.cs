using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StealMan.Audio;
using StealMan.Combat;
using StealMan.Enemies;

namespace StealMan.Combat
{
    /// <summary>
    /// AAA Combat Juice & Hit-Reaction Coordinator:
    /// - Fast procedural bullet impact spark VFX bursts (at hit.point facing normal)
    /// - Emissive red hit flash on damaged guards (0.12s)
    /// - Physical stagger/knockback recoil and weapon fire interruption on body hit
    /// - Clean physical collapse & ragdoll fall on neutralization (never abruptly vanishing)
    /// - 0.05s micro hit-stop on headshots safely cooperating with FocusAbilityController
    /// - Spatial bullet impact audio
    /// </summary>
    public class CombatFeedbackJuice : MonoBehaviour
    {
        private static CombatFeedbackJuice instance;
        public static CombatFeedbackJuice Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[CombatFeedbackJuice]");
                    instance = go.AddComponent<CombatFeedbackJuice>();
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                }
                return instance;
            }
        }

        private static AudioClip impactBodyClip;
        private static AudioClip impactHeadClip;
        private static Material sparkMaterial;

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
                if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                Destroy(gameObject);
                return;
            }

            EnsureResources();
        }

        private static void EnsureResources()
        {
            if (sparkMaterial == null)
            {
                var s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                sparkMaterial = new Material(s);
                sparkMaterial.color = Color.white;
            }

            if (impactBodyClip == null)
            {
                impactBodyClip = SynthesizeImpactClip(false);
            }
            if (impactHeadClip == null)
            {
                impactHeadClip = SynthesizeImpactClip(true);
            }
        }

        private static AudioClip SynthesizeImpactClip(bool isHeadshot)
        {
            int rate = 44100;
            float duration = isHeadshot ? 0.09f : 0.07f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(isHeadshot ? 1337 : 42);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = Mathf.Exp(-t * (isHeadshot ? 22f : 18f));
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float tone = Mathf.Sin(i * (isHeadshot ? 0.35f : 0.22f));
                data[i] = (noise * 0.6f + tone * 0.4f) * env * (isHeadshot ? 0.85f : 0.70f);
            }

            var clip = AudioClip.Create(isHeadshot ? "ImpactHead" : "ImpactBody", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Spawns a punchy impact spark VFX burst at hit.point along surface normal with a micro light flash.
        /// </summary>
        public static void SpawnImpactSpark(Vector3 hitPoint, Vector3 hitNormal, bool isHeadshot)
        {
            EnsureResources();

            var sparkObj = new GameObject("ImpactSparkVFX");
            sparkObj.transform.position = hitPoint + hitNormal * 0.04f;
            if (hitNormal.sqrMagnitude > 0.01f)
            {
                sparkObj.transform.rotation = Quaternion.LookRotation(hitNormal);
            }

            var ps = sparkObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pMain = ps.main;
            pMain.playOnAwake = true;
            pMain.loop = false;
            pMain.duration = 0.20f;
            pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            pMain.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            pMain.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
            pMain.startColor = isHeadshot
                ? new Color(1.0f, 0.25f, 0.15f, 1.0f) // Crimson spark burst for headshots
                : new Color(1.0f, 0.88f, 0.35f, 1.0f); // Bright electric golden sparks for body hits
            pMain.gravityModifier = 1.5f;

            var pEmission = ps.emission;
            pEmission.rateOverTime = 0;
            pEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, isHeadshot ? 22 : 14) });

            var pShape = ps.shape;
            pShape.shapeType = ParticleSystemShapeType.Cone;
            pShape.angle = 45f;
            pShape.radius = 0.03f;

            var pRend = sparkObj.GetComponent<ParticleSystemRenderer>();
            pRend.renderMode = ParticleSystemRenderMode.Billboard;
            pRend.material = sparkMaterial;

            // Micro point light flash
            var lightObj = new GameObject("SparkLight");
            lightObj.transform.SetParent(sparkObj.transform, false);
            var l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 2.4f;
            l.intensity = isHeadshot ? 3.5f : 2.5f;
            l.color = isHeadshot ? new Color(1f, 0.2f, 0.1f) : new Color(1f, 0.85f, 0.4f);
            l.shadows = LightShadows.None;

            ps.Play();
            // Auto-clean after 0.3s
            Destroy(sparkObj, 0.30f);
        }

        /// <summary>
        /// Plays distinct spatial bullet impact audio.
        /// </summary>
        public static void PlayDistinctImpactSound(Vector3 position, bool isHeadshot)
        {
            EnsureResources();
            AudioClip clip = isHeadshot ? impactHeadClip : impactBodyClip;
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, position, isHeadshot ? 0.90f : 0.70f);
            }
        }

        /// <summary>
        /// Briefly flashes the guard's materials emissive red (0.12s) to provide punchy hit feedback.
        /// </summary>
        public static void FlashGuardEmissive(GameObject guardObj, float duration = 0.12f)
        {
            if (guardObj == null) return;
            Instance.StartCoroutine(Instance.FlashGuardRoutine(guardObj, duration));
        }

        private IEnumerator FlashGuardRoutine(GameObject guardObj, float duration)
        {
            if (guardObj == null) yield break;

            var renderers = guardObj.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) yield break;

            var mats = new List<Material>();
            var originalEmission = new List<Color>();
            var originalColors = new List<Color>();

            Color flashColor = new Color(1.0f, 0.12f, 0.12f, 1.0f) * 2.5f;

            foreach (var r in renderers)
            {
                if (r == null) continue;
                foreach (var m in r.materials)
                {
                    if (m == null) continue;
                    mats.Add(m);

                    if (m.HasProperty("_EmissionColor"))
                    {
                        originalEmission.Add(m.GetColor("_EmissionColor"));
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", flashColor);
                    }
                    else
                    {
                        originalEmission.Add(Color.black);
                    }

                    if (m.HasProperty("_BaseColor"))
                    {
                        originalColors.Add(m.GetColor("_BaseColor"));
                        m.SetColor("_BaseColor", Color.Lerp(originalColors[originalColors.Count - 1], Color.red, 0.45f));
                    }
                    else if (m.HasProperty("_Color"))
                    {
                        originalColors.Add(m.GetColor("_Color"));
                        m.SetColor("_Color", Color.Lerp(originalColors[originalColors.Count - 1], Color.red, 0.45f));
                    }
                    else
                    {
                        originalColors.Add(Color.white);
                    }
                }
            }

            yield return new WaitForSeconds(duration);

            for (int i = 0; i < mats.Count; i++)
            {
                var m = mats[i];
                if (m == null) continue;

                if (m.HasProperty("_EmissionColor") && i < originalEmission.Count)
                {
                    m.SetColor("_EmissionColor", originalEmission[i]);
                }

                if (m.HasProperty("_BaseColor") && i < originalColors.Count)
                {
                    m.SetColor("_BaseColor", originalColors[i]);
                }
                else if (m.HasProperty("_Color") && i < originalColors.Count)
                {
                    m.SetColor("_Color", originalColors[i]);
                }
            }
        }

        /// <summary>
        /// Applies physical stagger knockback and pauses guard firing on body hit.
        /// </summary>
        public static void ApplyGuardStagger(SecurityGuard guard, Vector3 knockbackDir, float duration = 0.35f)
        {
            if (guard == null || guard.Health == null || guard.Health.IsDead) return;
            Instance.StartCoroutine(Instance.GuardStaggerRoutine(guard, knockbackDir, duration));
        }

        private IEnumerator GuardStaggerRoutine(SecurityGuard guard, Vector3 knockbackDir, float duration)
        {
            if (guard == null || guard.Health == null || guard.Health.IsDead) yield break;

            // Pause weapon firing during stagger
            if (guard.Weapon != null)
            {
                guard.Weapon.PauseFiring(duration + 0.15f);
            }

            Vector3 pushDir = knockbackDir;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.01f) pushDir = -guard.transform.forward;
            pushDir.Normalize();

            // Physical displacement
            var cc = guard.GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                cc.Move(pushDir * 0.28f);
            }
            else
            {
                var agent = guard.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if(agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(pushDir * 0.12f);
            }

            // Visual flinch / reaction
            var anim = guard.GetComponentInChildren<Animator>();
            float origSpeed = anim != null ? anim.speed : 1f;
            if (anim != null) anim.speed = 0.15f;

            yield return new WaitForSeconds(duration);

            if (anim != null) anim.speed = origSpeed;
        }

        /// <summary>
        /// Neutralizes a guard with a clean physical collapse / death fall.
        /// Never makes guards abruptly pop out of existence!
        /// Also coordinates 0.05s micro hit-stop on headshots.
        /// </summary>
        public static void ApplyGuardDeath(SecurityGuard guard, Vector3 killerDirection, bool isHeadshot)
        {
            if (guard == null) return;

            // 0.05s micro hit-stop on headshots / lethal takedowns
            if (isHeadshot)
            {
                FocusAbilityController.Instance?.TriggerHitStop(0.06f);
            }

            // Play kill confirm audio
            EspionageAudio.PlayHitConfirm(true);

            Instance.StartCoroutine(Instance.GuardDeathCollapseRoutine(guard, killerDirection, isHeadshot));
        }

private IEnumerator GuardDeathCollapseRoutine(SecurityGuard guard, Vector3 killerDirection, bool isHeadshot) { if(guard==null) yield break; if(guard.Perception!=null)guard.Perception.SetDead(); if(guard.Weapon!=null)guard.Weapon.ResetWeapon(); var collapse=guard.GetComponent<DirectionalGuardCollapse>();if(collapse==null)collapse=guard.gameObject.AddComponent<DirectionalGuardCollapse>();collapse.Fall(killerDirection);yield break; }
    }
}
