using System;
using System.Collections.Generic;
using UnityEngine;
using StealMan.UI;

namespace StealMan.Audio
{
    [Serializable]
    public class CommsEntry
    {
        public string eventKey;
        public string callerId = "KAI // OUTSIDE LINE";
        [TextArea(2, 4)] public string subtitle;
        public AudioClip voiceClip;
        public string fileName;
    }

    /// <summary>
    /// Central voice comms database mapping levels (L01–L10) and key campaign events
    /// (Shadow Awakening, First Gun, Blackout Switch, Lockdown Alert, Escape)
    /// to voice clips and subtitles. Ready for ElevenLabs WAV/MP3 drop-ins under Assets/Audio/Voice/Comms/.
    /// Falls back cleanly to procedural radio chirp and timed subtitles if no clip is on disk.
    /// </summary>
    public class CommsVoiceDatabase : MonoBehaviour
    {
        public static CommsVoiceDatabase Instance { get; private set; }

        [Header("Comms Catalog")]
        [SerializeField] private List<CommsEntry> entries = new List<CommsEntry>();

        private readonly Dictionary<string, CommsEntry> entryLookup = new Dictionary<string, CommsEntry>(StringComparer.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                var go = new GameObject("CommsVoiceDatabase");
                Instance = go.AddComponent<CommsVoiceDatabase>();
                DontDestroyOnLoad(go);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            PopulateDefaultCatalog();
            BuildLookup();
        }

        private void PopulateDefaultCatalog()
        {
            if (entries.Count > 0) return;

            // Level Intros
            AddEntry("l01_intro", "KAI // OUTSIDE LINE", "Alright, you're inside the vault wing. Keep it quiet, grab the drive, and watch your footing—Wait, the floor sensors just tripped! Hey—watch the—", "L01_intro");
            AddEntry("l02_intro", "KAI // OUTSIDE LINE", "Yo! You're alive?! Man, you dropped straight into their containment pit! Whatever they hit you with down there... wait—is your shadow moving on its own?! Shift into it and scout ahead!", "L02_intro");
            AddEntry("l03_intro", "KAI // OUTSIDE LINE", "Okay, crazy theory—your physical hands can't touch those locks, right? Send your shadow out. I think it can literally rip the shadow right off those doors and clear a path!", "L03_intro");
            AddEntry("l04_intro", "KAI // OUTSIDE LINE", "Heads up, we've got live security ahead—two armed patrols on the bridge. You're unarmed, so use your shadow to strip a guard's rifle or hit that armory lockbox before you push through.", "L04_intro");
            AddEntry("l05_intro", "KAI // OUTSIDE LINE", "Careful in this wing! Those yellow beams are motion scanners—touch 'em and the whole squad wakes up. Red beams? Straight containment burn. Time the sweep and steal the door.", "L05_intro");
            AddEntry("l06_intro", "KAI // OUTSIDE LINE", "I'm looking at their blueprints—you've got two doors out of this alarm room. You don't need both. Pick a lane, keep your body hidden in cover, and slip past the patrols.", "L06_intro");
            AddEntry("l07_intro", "KAI // OUTSIDE LINE", "Whoa, power's completely dead in Sector 7. Emergency lights only. Find the breaker switch—send your shadow if you have to—and flip the grid back on so we can pop the exit!", "L07_intro");
            AddEntry("l08_intro", "KAI // OUTSIDE LINE", "Coolant leak's killing visibility in here—I can barely see you on camera. Pop your Focus Instinct to spot the guards and electric traps through the fog, and kill that power junction!", "L08_intro");
            AddEntry("l09_intro", "KAI // OUTSIDE LINE", "You're almost at the upper vault, bro. Four guards converging on the main hall—go high on the wall route or slip low through the shadows. Watch your back.", "L09_intro");
            AddEntry("l10_intro", "KAI // OUTSIDE LINE", "This is it—top floor! Six heavies between you and the surface airlock. Clear Stage One, ride out the lockdown, and let's get the hell out of this place!", "L10_intro");

            // Level Exits / Transitions
            AddEntry("l01_exit", "KAI // OUTSIDE LINE", "Test pit cleared. Extraction portal cycling... advancing to next sub-level.", "l01_exit");
            AddEntry("l02_exit", "KAI // OUTSIDE LINE", "Grate bypassed. Neural sync holding steady. Moving deeper into the black-site.", "l02_exit");
            AddEntry("l03_exit", "KAI // OUTSIDE LINE", "Observation lab breached. Security is scrambling response units. Keep moving.", "l03_exit");
            AddEntry("l04_exit", "KAI // OUTSIDE LINE", "Airlock cycling... incoming sentries in Sector 05. Arm carbine and maintain low profile.", "l04_exit");
            AddEntry("l05_exit", "KAI // OUTSIDE LINE", "Sector 05 secured. Heavy bulkheads ahead. Prepare for containment bypass.", "l05_exit");
            AddEntry("l06_exit", "KAI // OUTSIDE LINE", "Elevator shaft cleared. Approaching dark power grid sector.", "l06_exit");
            AddEntry("l07_exit", "KAI // OUTSIDE LINE", "Sector power online. Grid locks released. Proceed to high-energy transit corridor.", "l07_exit");
            AddEntry("l08_exit", "KAI // OUTSIDE LINE", "Capacitor zone traversed. Surface perimeter within reach.", "l08_exit");
            AddEntry("l09_exit", "KAI // OUTSIDE LINE", "Perimeter gates breached. Final extraction zone ahead at Central Vault.", "l09_exit");
            AddEntry("l10_exit", "KAI // OUTSIDE LINE", "Facility perimeter breached! Agent is off the grid. Mission mastery confirmed.", "l10_exit");

            // Special Gameplay Events / Reactive Barks
            AddEntry("shadow_awakening", "KAI // OUTSIDE LINE", "Yo! You're alive?! Man, you dropped straight into their containment pit! Whatever they hit you with down there... wait—is your shadow moving on its own?! Shift into it and scout ahead!", "L02_intro");
            AddEntry("first_gun", "KAI // OUTSIDE LINE", "Nice! Carbine secured. Toggle the silencer for clean headshots—and if things go loud, hit your Focus slow-mo and drop 'em before they touch their radios!", "event_gun_pickup");
            AddEntry("event_gun_pickup", "KAI // OUTSIDE LINE", "Nice! Carbine secured. Toggle the silencer for clean headshots—and if things go loud, hit your Focus slow-mo and drop 'em before they touch their radios!", "event_gun_pickup");
            AddEntry("event_shadow_disarm", "KAI // OUTSIDE LINE", "Haha, NO WAY! You just snatched the rifle right out of his hands with your shadow! Guy's running for his life!", "event_shadow_disarm");
            AddEntry("blackout_switch", "KAI // OUTSIDE LINE", "Boom—grid's back online! Security lock just disengaged. Move to the exit before patrols check the lights!", "event_blackout_switch");
            AddEntry("event_blackout_switch", "KAI // OUTSIDE LINE", "Boom—grid's back online! Security lock just disengaged. Move to the exit before patrols check the lights!", "event_blackout_switch");
            AddEntry("event_yellow_warning", "KAI // OUTSIDE LINE", "Whoa, yellow scanner tagged you—move out of the beam before it pings the guards!", "event_yellow_warning");
            AddEntry("event_red_burn", "KAI // OUTSIDE LINE", "Careful! That red containment light shredded your shadow tether—wait for it to cycle or cut its power!", "event_red_burn");
            AddEntry("lockdown_alert", "KAI // OUTSIDE LINE", "Damn, he got the radio call off! Facility lockdown—guards are converging on your last spot, go tactical!", "event_lockdown_alert");
            AddEntry("event_lockdown_alert", "KAI // OUTSIDE LINE", "Damn, he got the radio call off! Facility lockdown—guards are converging on your last spot, go tactical!", "event_lockdown_alert");
            AddEntry("event_low_health", "KAI // OUTSIDE LINE", "Your vitals are tanking—get into cover right now and catch your breath!", "event_low_health");
            AddEntry("event_transition_01", "KAI // OUTSIDE LINE", "Airlock sealed. Hold tight while I spoof the next sector's keycard... alright, doors opening in three, two...", "event_transition_01");
            AddEntry("event_transition_02", "KAI // OUTSIDE LINE", "Clean getaway. Patching into the next floor's cameras right now—stay sharp when this door pops.", "event_transition_02");
            AddEntry("escape", "KAI // OUTSIDE LINE", "WE MADE IT! Surface breach confirmed—I've got the van running two blocks south. Man, nobody's gonna believe what you just pulled off.", "event_l10_escape");
            AddEntry("event_l10_escape", "KAI // OUTSIDE LINE", "WE MADE IT! Surface breach confirmed—I've got the van running two blocks south. Man, nobody's gonna believe what you just pulled off.", "event_l10_escape");
        }

        private void AddEntry(string key, string caller, string subtitle, string fileName)
        {
            var entry = new CommsEntry
            {
                eventKey = key,
                callerId = caller,
                subtitle = subtitle,
                fileName = fileName,
                voiceClip = LoadAudioClip(fileName)
            };
            entries.Add(entry);
        }

        private AudioClip LoadAudioClip(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string cleanName = System.IO.Path.GetFileNameWithoutExtension(fileName);

            // First check Resources (works in both Editor and Player APK)
            AudioClip resClip = Resources.Load<AudioClip>($"Voice/Comms/{cleanName}");
            if (resClip != null) return resClip;

#if UNITY_EDITOR
            string[] searchPaths = new string[]
            {
                $"Assets/Audio/Voice/Comms/{fileName}",
                $"Assets/Audio/Voice/Comms/{cleanName}.mp3",
                $"Assets/Audio/Voice/Comms/{cleanName}.wav",
                $"Assets/Audio/Voice/Comms/{cleanName}.ogg",
                $"Assets/Audio/Voice/Comms/{cleanName.ToLower()}.mp3",
                $"Assets/Audio/Voice/Comms/{cleanName.ToLower()}.wav"
            };
            foreach (var p in searchPaths)
            {
                var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip != null) return clip;
            }
#endif
            return null;
        }

        private void BuildLookup()
        {
            entryLookup.Clear();
            foreach (var e in entries)
            {
                if (!string.IsNullOrEmpty(e.eventKey))
                {
                    entryLookup[e.eventKey] = e;
                }
            }
        }

        public CommsEntry GetEntry(string eventKey)
        {
            if (entryLookup.TryGetValue(eventKey, out var entry))
            {
                // Refresh clip in editor if user recently dropped a file
                if (entry.voiceClip == null && !string.IsNullOrEmpty(entry.fileName))
                {
                    entry.voiceClip = LoadAudioClip(entry.fileName);
                }
                return entry;
            }
            return null;
        }

        public void PlayLevelComms(int levelNum, bool isIntro)
        {
            string key = $"l{(levelNum < 10 ? "0" : "")}{levelNum}_{(isIntro ? "intro" : "exit")}";
            PlayEventComms(key);
        }

        public void PlayEventComms(string eventKey, string fallbackSubtitle = null)
        {
            var entry = GetEntry(eventKey);
            if (entry != null)
            {
                EspionageHandlerHUD.TriggerVoiceComms(entry.callerId, entry.subtitle, entry.voiceClip);
            }
            else if (!string.IsNullOrEmpty(fallbackSubtitle))
            {
                EspionageHandlerHUD.TriggerVoiceComms("KAI // OUTSIDE LINE", fallbackSubtitle, null);
            }
        }
    }
}
