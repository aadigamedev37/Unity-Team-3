using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Enemies;

namespace StealMan.Audio
{
    public enum TensionState
    {
        Clear,
        Suspicious,
        Lockdown
    }

    /// <summary>
    /// Adaptive Espionage Audio Director & Procedural Synthesizer:
    /// - Dynamically shifts audio tension based on Guard AI alert states (Clear -> Suspicious -> Lockdown)
    /// - Low-health biometric heartbeat loop that dynamically fades in below 30% HP
    /// - Procedurally synthesizes high-fidelity sound effects in memory
    /// - Exposes Inspector-ready serialized AudioClip slots for drop-in real audio assets
    /// </summary>
    public class EspionageAudio : MonoBehaviour
    {
        private static EspionageAudio instance;

        [Header("Audio Clip Override Slots (Inspector Drop-In)")]
        [Tooltip("Optional real footstep audio clip. Falls back to procedural if unassigned.")]
        [SerializeField] private AudioClip footstepOverride;
        [Tooltip("Optional real suppressed gunshot clip. Falls back to procedural click if unassigned.")]
        [SerializeField] private AudioClip suppressedShotOverride;
        [Tooltip("Optional real loud carbine gunshot clip. Falls back to procedural blast if unassigned.")]
        [SerializeField] private AudioClip loudShotOverride;
        [Tooltip("Optional ambient stealth music stem. Falls back to procedural drone if unassigned.")]
        [SerializeField] private AudioClip ambientMusicOverride;
        [Tooltip("Optional alert / combat lockdown music stem. Falls back to procedural pulse if unassigned.")]
        [SerializeField] private AudioClip alertMusicOverride;
        [Tooltip("Optional PA alert / handler voice line clip.")]
        [SerializeField] private AudioClip voiceLineOverride;
        [Tooltip("Optional real cardiac thump clip. Falls back to procedural heartbeat if unassigned.")]
        [SerializeField] private AudioClip heartbeatOverride;

        private AudioSource sfxSource;
        private AudioSource musicSource;
        private AudioSource heartbeatSource;

        private AudioClip[] footstepClips;
        private AudioClip proceduralFootstepClip;
        private AudioClip uiClickClip;

        private AudioClip radioChirpClip;
        private AudioClip alertStingerClip;
        private AudioClip suspicionBlipClip;
        private AudioClip heartbeatClip;
        private AudioClip hitTickClip;
        private AudioClip hitKillClip;
        private AudioClip extractionClip;
        private AudioClip proceduralAmbientClip;
        private AudioClip proceduralAlertClip;
        private AudioClip proceduralShotClip;
        private AudioClip circuitBreakerClip;
        private AudioClip flashlightClickClip;
        private AudioClip meleeWhooshClip;
        private AudioClip meleeHitClip;
        private AudioClip meleeTakedownClip;
        private AudioClip counterParryClip;
        private AudioClip recoveryChimeClip;

        private TensionState currentTension = TensionState.Clear;
        private float tensionScanTimer = 0f;
        private float targetMusicVolume = 0.18f;
        private float voiceDuckFactor = 1.0f;
        private PlayerHealth playerHealth;

        public TensionState CurrentTension => currentTension;

        public static EspionageAudio Instance
        {
            get
            {
                if (instance == null)
                {
                    AutoInit();
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInit()
        {
            if (instance != null) return;
            var existing = FindAnyObjectByType<EspionageAudio>();
            if (existing != null)
            {
                instance = existing;
                if (Application.isPlaying) DontDestroyOnLoad(existing.gameObject);
                return;
            }

            var go = new GameObject("EspionageAudioDirector");
            instance = go.AddComponent<EspionageAudio>();
            if (Application.isPlaying) DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            LoadResourceClips();
            SetupAudioSources();
            SynthesizeAudioClips();
            StartAmbientMusic();
        }

        private void LoadResourceClips()
        {
            try
            {
                footstepClips = Resources.LoadAll<AudioClip>("Audio/Footsteps");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[EspionageAudio] Footstep clips load warning: {ex.Message}");
            }
        }

        private void SetupAudioSources()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f; // 2D crisp UI/radio audio

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.volume = 0.18f;

            heartbeatSource = gameObject.AddComponent<AudioSource>();
            heartbeatSource.playOnAwake = false;
            heartbeatSource.loop = true;
            heartbeatSource.spatialBlend = 0f;
            heartbeatSource.volume = 0f;
        }

        private void StartAmbientMusic()
        {
            AudioClip clipToPlay = ambientMusicOverride != null ? ambientMusicOverride : proceduralAmbientClip;
            if (clipToPlay != null && musicSource != null)
            {
                musicSource.clip = clipToPlay;
                musicSource.Play();
            }

            AudioClip hbClip = heartbeatOverride != null ? heartbeatOverride : heartbeatClip;
            if (hbClip != null && heartbeatSource != null)
            {
                heartbeatSource.clip = hbClip;
                heartbeatSource.Play();
            }
        }

        private void Update()
        {
            // 1. Periodic Guard AI tension scan (every 0.2s, zero GC allocations)
            tensionScanTimer += Time.unscaledDeltaTime;
            if (tensionScanTimer >= 0.2f)
            {
                tensionScanTimer = 0f;
                UpdateTensionState();
            }

            // 2. Smoothly lerp music volume and pitch based on tension + voice comms ducking
            float targetDuck = StealMan.UI.EspionageHandlerHUD.IsVoiceAudioPlaying ? 0.36f : 1.0f;
            voiceDuckFactor = Mathf.MoveTowards(voiceDuckFactor, targetDuck, Time.unscaledDeltaTime * 3.0f);

            if (musicSource != null)
            {
                float musicPref = Mohit.MetaSystems.SettingsManager.Instance != null 
                    ? Mohit.MetaSystems.SettingsManager.Instance.MusicVolume 
                    : 1f;
                float effectiveTarget = targetMusicVolume * musicPref * voiceDuckFactor;
                musicSource.volume = Mathf.MoveTowards(musicSource.volume, effectiveTarget, Time.unscaledDeltaTime * 0.35f);
            }

            // 3. Biometric Low-Health Heartbeat Fade
            UpdateHeartbeatVolume();
        }

        private void UpdateTensionState()
        {
            var guards = SecurityGuard.ActiveGuards;
            TensionState highestTension = TensionState.Clear;

            for (int i = 0; i < guards.Count; i++)
            {
                var guard = guards[i];
                if (guard == null || !guard.IsActive || guard.Health == null || guard.Health.IsDead) continue;
                if (guard.Perception == null) continue;

                var state = guard.Perception.CurrentState;
                if (state == GuardState.Alert || state == GuardState.Engaged)
                {
                    highestTension = TensionState.Lockdown;
                    break;
                }
                else if (state == GuardState.Suspicious || state == GuardState.Investigating)
                {
                    highestTension = TensionState.Suspicious;
                }
            }

            if (highestTension != currentTension)
            {
                SetTensionState(highestTension);
            }
        }

        private void SetTensionState(TensionState newState)
        {
            currentTension = newState;
            switch (newState)
            {
                case TensionState.Clear:
                    targetMusicVolume = 0.18f;
                    if (musicSource != null)
                    {
                        musicSource.pitch = 1.0f;
                        AudioClip normalClip = ambientMusicOverride != null ? ambientMusicOverride : proceduralAmbientClip;
                        if (musicSource.clip != normalClip)
                        {
                            musicSource.clip = normalClip;
                            musicSource.Play();
                        }
                    }
                    break;

                case TensionState.Suspicious:
                    targetMusicVolume = 0.30f;
                    if (musicSource != null)
                    {
                        musicSource.pitch = 1.06f;
                    }
                    break;

                case TensionState.Lockdown:
                    targetMusicVolume = 0.45f;
                    if (musicSource != null)
                    {
                        musicSource.pitch = 1.12f;
                        AudioClip alertClip = alertMusicOverride != null ? alertMusicOverride : proceduralAlertClip;
                        if (musicSource.clip != alertClip && alertClip != null)
                        {
                            musicSource.clip = alertClip;
                            musicSource.Play();
                        }
                    }
                    break;
            }
        }

        private void UpdateHeartbeatVolume()
        {
            if (playerHealth == null)
            {
                playerHealth = FindAnyObjectByType<PlayerHealth>();
            }

            if (playerHealth != null && !playerHealth.IsDead && playerHealth.MaxHealth > 0f)
            {
                float healthPct = playerHealth.CurrentHealth / playerHealth.MaxHealth;
                if (healthPct < 0.30f)
                {
                    // Below 30% HP: fade heartbeat in proportionally up to 0.65f
                    float dangerFactor = 1f - (healthPct / 0.30f);
                    float targetHbVol = Mathf.Lerp(0.15f, 0.65f, dangerFactor);
                    if (heartbeatSource != null)
                    {
                        heartbeatSource.volume = Mathf.MoveTowards(heartbeatSource.volume, targetHbVol, Time.unscaledDeltaTime * 0.5f);
                        heartbeatSource.pitch = Mathf.Lerp(1.0f, 1.35f, dangerFactor);
                    }
                    // Duck music volume slightly while heartbeat thumps
                    targetMusicVolume = Mathf.Min(targetMusicVolume, 0.22f);
                }
                else
                {
                    if (heartbeatSource != null)
                    {
                        heartbeatSource.volume = Mathf.MoveTowards(heartbeatSource.volume, 0f, Time.unscaledDeltaTime * 0.6f);
                    }
                }
            }
            else if (heartbeatSource != null)
            {
                heartbeatSource.volume = 0f;
            }
        }

        private void SynthesizeAudioClips()
        {
            radioChirpClip = SynthesizeRadioChirp();
            alertStingerClip = SynthesizeAlertStinger();
            suspicionBlipClip = SynthesizeSuspicionBlip();
            heartbeatClip = SynthesizeHeartbeat();
            hitTickClip = SynthesizeHitTick(false);
            hitKillClip = SynthesizeHitTick(true);
            extractionClip = SynthesizeExtractionFanfare();
            proceduralAmbientClip = SynthesizeAmbientDrone();
            proceduralAlertClip = SynthesizeAlertPulse();
            proceduralShotClip = SynthesizeShotBlast();
            circuitBreakerClip = SynthesizeCircuitBreaker();
            flashlightClickClip = SynthesizeFlashlightClick();
            proceduralFootstepClip = SynthesizeProceduralFootstep();
            uiClickClip = SynthesizeUIClick();
            meleeWhooshClip = SynthesizeMeleeWhoosh();
            meleeHitClip = SynthesizeMeleeHit(false);
            meleeTakedownClip = SynthesizeMeleeHit(true);
            counterParryClip = SynthesizeCounterParry();
            recoveryChimeClip = SynthesizeRecoveryChime();
        }

        private AudioClip SynthesizeRadioChirp()
        {
            int rate = 44100;
            float duration = 0.18f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float freq1 = Mathf.Lerp(1900f, 2600f, progress);
                float freq2 = Mathf.Lerp(2400f, 3200f, progress);
                float env = Mathf.Sin(progress * Mathf.PI);
                float sig = (Mathf.Sin(2f * Mathf.PI * freq1 * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq2 * t) * 0.4f);
                data[i] = sig * env * 0.45f;
            }

            var clip = AudioClip.Create("RadioChirp", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeAlertStinger()
        {
            int rate = 44100;
            float duration = 0.45f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float freq = Mathf.Lerp(880f, 220f, Mathf.Pow(progress, 0.4f));
                float env = Mathf.Exp(-progress * 4.5f);
                float sig = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.4f * Mathf.Sin(4f * Mathf.PI * freq * t);
                data[i] = Mathf.Clamp(sig * env * 0.55f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("AlertStinger", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeSuspicionBlip()
        {
            int rate = 44100;
            float duration = 0.12f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float freq = 1200f;
                float env = Mathf.Exp(-progress * 12f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.35f;
            }

            var clip = AudioClip.Create("SuspicionBlip", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeHeartbeat()
        {
            int rate = 44100;
            float duration = 0.55f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                // Add audible 110Hz and 220Hz harmonics alongside 55Hz so mobile phone speakers reproduce the thumps clearly
                float thump1 = (t < 0.2f) ? (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.3f) * Mathf.Sin(t / 0.2f * Mathf.PI) : 0f;
                float t2 = t - 0.22f;
                float thump2 = (t2 > 0f && t2 < 0.2f) ? (Mathf.Sin(2f * Mathf.PI * 100f * t2) * 0.6f + Mathf.Sin(2f * Mathf.PI * 50f * t2) * 0.4f + Mathf.Sin(2f * Mathf.PI * 200f * t2) * 0.25f) * Mathf.Sin(t2 / 0.2f * Mathf.PI) * 0.7f : 0f;
                data[i] = (thump1 + thump2) * 0.65f;
            }

            var clip = AudioClip.Create("Heartbeat", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeHitTick(bool isFatal)
        {
            int rate = 44100;
            float duration = isFatal ? 0.28f : 0.08f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float freq = isFatal ? 420f : 2400f;
                float env = Mathf.Exp(-progress * (isFatal ? 6f : 25f));
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.55f;
            }

            var clip = AudioClip.Create(isFatal ? "HitKill" : "HitTick", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeExtractionFanfare()
        {
            int rate = 44100;
            float duration = 0.65f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            float[] notes = new float[] { 293.66f, 349.23f, 440.00f };
            float seg = duration / notes.Length;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                int noteIndex = Mathf.Clamp((int)(t / seg), 0, notes.Length - 1);
                float noteT = t - noteIndex * seg;
                float env = Mathf.Sin(noteT / seg * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * notes[noteIndex] * t) * env * 0.4f;
            }

            var clip = AudioClip.Create("ExtractionFanfare", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeAmbientDrone()
        {
            int rate = 44100;
            float duration = 4.0f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            // Rich espionage synth pad with audible phone speaker presence (220Hz A3, 330Hz E4, 440Hz A4) and subtle slow breathing LFO
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float lfo = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                float h1 = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.45f;
                float h2 = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.35f;
                float h3 = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.25f;
                float sub = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.30f;
                data[i] = (h1 + h2 + h3 + sub) * lfo * 0.32f;
            }

            var clip = AudioClip.Create("ProceduralAmbientDrone", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeAlertPulse()
        {
            int rate = 44100;
            float duration = 1.0f; // 1-second repeating combat pulse
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                // 2 rhythmic pulses per second with harmonic bite audible on mobile
                float p = (t % 0.5f) / 0.5f;
                float env = Mathf.Exp(-p * 8f);
                float wave = Mathf.Sin(2f * Mathf.PI * 220f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 440f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 660f * t);
                data[i] = wave * env * 0.40f;
            }

            var clip = AudioClip.Create("ProceduralAlertPulse", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeShotBlast()
        {
            int rate = 44100;
            float duration = 0.25f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(1337);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float env = Mathf.Exp(-progress * 16f);
                float noise = (float)(rnd.NextDouble() * 2 - 1);
                float thump = Mathf.Sin(2f * Mathf.PI * 320f * t) * 0.6f;
                float crack = Mathf.Sin(2f * Mathf.PI * 1600f * t) * Mathf.Exp(-progress * 40f) * 0.4f;
                data[i] = Mathf.Clamp((noise * 0.45f + thump + crack) * env * 0.85f, -1f, 1f);
            }

            var clip = AudioClip.Create("ProceduralShotBlast", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeProceduralFootstep()
        {
            int rate = 44100;
            float duration = 0.09f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(5432);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float progress = t / duration;
                float env = Mathf.Exp(-progress * 35f);
                float tap = Mathf.Sin(2f * Mathf.PI * 650f * t) * 0.4f;
                float noise = (float)(rnd.NextDouble() * 2 - 1) * 0.4f;
                data[i] = (tap + noise) * env * 0.5f;
            }

            var clip = AudioClip.Create("ProceduralFootstep", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeUIClick()
        {
            int rate = 44100;
            float duration = 0.05f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t * 120f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1500f * t) * env * 0.45f;
            }

            var clip = AudioClip.Create("UIClick", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeCircuitBreaker()
        {
            int rate = 44100;
            float duration = 0.55f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(2048);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                // Heavy mechanical clunk in first 60ms
                float clickEnv = Mathf.Exp(-t * 50f);
                float clunk = Mathf.Sin(2f * Mathf.PI * 180f * t) * clickEnv * 0.9f;

                // Secondary metallic latch snap at 45ms
                float latchT = t - 0.045f;
                float latchEnv = latchT > 0f ? Mathf.Exp(-latchT * 70f) : 0f;
                float latch = Mathf.Sin(2f * Mathf.PI * 850f * latchT) * latchEnv * 0.7f;

                // 120Hz electrical transformer hum building up
                float humEnv = (t > 0.05f) ? Mathf.Clamp01((t - 0.05f) / 0.1f) * Mathf.Exp(-(t - 0.15f) * 4.5f) : 0f;
                float hum = (Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 240f * t)) * humEnv * 0.65f;

                // Subtle electrical spark hiss
                float spark = (float)(rnd.NextDouble() * 2 - 1) * humEnv * 0.25f;

                data[i] = Mathf.Clamp(clunk + latch + hum + spark, -1f, 1f);
            }

            var clip = AudioClip.Create("CircuitBreaker", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeFlashlightClick()
        {
            int rate = 44100;
            float duration = 0.08f;
            int count = (int)(rate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float clickEnv = Mathf.Exp(-t * 90f);
                float click = Mathf.Sin(2f * Mathf.PI * 2200f * t) * clickEnv * 0.4f;
                data[i] = click;
            }

            var clip = AudioClip.Create("FlashlightClick", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeMeleeWhoosh()
        {
            int rate = 44100;
            float duration = 0.14f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(771);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float p = t / duration;
                float env = Mathf.Sin(p * Mathf.PI);
                float freq = Mathf.Lerp(520f, 190f, p);
                float air = ((float)rnd.NextDouble() * 2f - 1f) * 0.45f;
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f;
                data[i] = Mathf.Clamp((air + tone) * env * 0.65f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("MeleeWhoosh", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeMeleeHit(bool isTakedown)
        {
            int rate = 44100;
            float duration = isTakedown ? 0.24f : 0.18f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(isTakedown ? 992 : 881);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float p = t / duration;
                float impactEnv = Mathf.Exp(-p * (isTakedown ? 11f : 15f));
                float freq = Mathf.Lerp(isTakedown ? 160f : 210f, 65f, p);
                float thump = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.85f + Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-p * 28f) * 0.35f;
                float snap = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-p * 26f) * 0.45f;
                data[i] = Mathf.Clamp((thump + snap) * impactEnv * (isTakedown ? 0.95f : 0.8f), -0.98f, 0.98f);
            }
            var clip = AudioClip.Create(isTakedown ? "MeleeTakedown" : "MeleeHit", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeRecoveryChime()
        {
            int rate = 44100;
            float duration = 0.52f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            float[] notes = new float[] { 440f, 554.37f, 659.25f };
            float seg = duration / notes.Length;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                int idx = Mathf.Clamp((int)(t / seg), 0, notes.Length - 1);
                float local = (t - idx * seg) / seg;
                float env = Mathf.Sin(local * Mathf.PI) * Mathf.Exp(-local * 1.2f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * notes[idx] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[idx] * t)) * env * 0.38f;
            }
            var clip = AudioClip.Create("RecoveryChime", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthesizeCounterParry()
        {
            int rate = 44100;
            float duration = 0.22f;
            int count = (int)(rate * duration);
            float[] data = new float[count];
            var rnd = new System.Random(1337);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float p = t / duration;
                float metalEnv = Mathf.Exp(-p * 18f);
                float clang = (Mathf.Sin(2f * Mathf.PI * 1450f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2280f * t)) * metalEnv * 0.45f;
                float bass = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 70f, p) * t) * Mathf.Exp(-p * 10f) * 0.65f;
                float crisp = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-p * 30f) * 0.3f;
                data[i] = Mathf.Clamp(clang + bass + crisp, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("CounterParry", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Static Public Triggers
        public static void PlayUIClick() => Instance.PlayOneShot(Instance.uiClickClip != null ? Instance.uiClickClip : Instance.radioChirpClip, 0.45f);
        public static void PlayRadioChirp() => Instance.PlayOneShot(Instance.radioChirpClip, 0.50f);
        public static void PlayAlertStinger() => Instance.PlayOneShot(Instance.alertStingerClip, 0.65f);
        public static void PlaySuspicionBlip() => Instance.PlayOneShot(Instance.suspicionBlipClip, 0.40f);
        public static void PlayHeartbeat() => Instance.PlayOneShot(Instance.heartbeatOverride != null ? Instance.heartbeatOverride : Instance.heartbeatClip, 0.7f);
        public static void PlayHitConfirm(bool isFatal) => Instance.PlayOneShot(isFatal ? Instance.hitKillClip : Instance.hitTickClip, 0.55f);
        public static void PlayExtractionFanfare() => Instance.PlayOneShot(Instance.extractionClip, 0.6f);
        public static void PlayCircuitBreaker() => Instance.PlayOneShot(Instance.circuitBreakerClip, 0.85f);
        public static void PlayFlashlightClick() => Instance.PlayOneShot(Instance.flashlightClickClip, 0.45f);
        public static void PlayMeleeWhoosh() => Instance.PlayOneShot(Instance.meleeWhooshClip, 0.65f);
        public static void PlayMeleeHit(bool isTakedown) => Instance.PlayOneShot(isTakedown ? Instance.meleeTakedownClip : Instance.meleeHitClip, isTakedown ? 0.85f : 0.75f);
        public static void PlayCounterParry() => Instance.PlayOneShot(Instance.counterParryClip, 0.85f);
        public static void PlayRecoveryChime() => Instance.PlayOneShot(Instance.recoveryChimeClip, 0.55f);

        public static void PlayFootstep()
        {
            if (Instance.footstepOverride != null)
            {
                Instance.PlayOneShot(Instance.footstepOverride, 0.40f);
                return;
            }

            if (Instance.footstepClips != null && Instance.footstepClips.Length > 0)
            {
                int r = UnityEngine.Random.Range(0, Instance.footstepClips.Length);
                Instance.PlayOneShot(Instance.footstepClips[r], 0.38f);
                return;
            }

            if (Instance.proceduralFootstepClip != null)
            {
                Instance.PlayOneShot(Instance.proceduralFootstepClip, 0.35f);
            }
        }

        public static void PlaySuppressedShot()
        {
            AudioClip clip = Instance.suppressedShotOverride != null ? Instance.suppressedShotOverride : Instance.radioChirpClip;
            Instance.PlayOneShot(clip, 0.60f);
        }

        public static void PlayLoudShot()
        {
            AudioClip clip = Instance.loudShotOverride != null ? Instance.loudShotOverride : Instance.proceduralShotClip;
            Instance.PlayOneShot(clip, 0.85f);
        }

        public static void PlayVoiceLine(AudioClip clip = null)
        {
            AudioClip voice = clip != null ? clip : Instance.voiceLineOverride;
            if (voice != null)
            {
                Instance.PlayOneShot(voice, 0.95f);
            }
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null)
            {
                float sfxPref = Mohit.MetaSystems.SettingsManager.Instance != null 
                    ? Mohit.MetaSystems.SettingsManager.Instance.SfxVolume 
                    : 1f;
                sfxSource.PlayOneShot(clip, volume * sfxPref);
            }
        }
    }
}
