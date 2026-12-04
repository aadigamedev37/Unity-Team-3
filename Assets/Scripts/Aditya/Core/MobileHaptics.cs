using UnityEngine;

namespace StealMan.Core
{
    /// <summary>
    /// Centralized mobile tactile haptic feedback system.
    /// Respects the user's Settings Haptics toggle.
    /// Provides subtle micro-vibrations on core tactical beats:
    /// - Gunshot
    /// - Shadow Detach
    /// - Shadow Steal
    /// - Sprint Lock Snap
    /// </summary>
    public static class MobileHaptics
    {
        public static void TriggerHaptic()
        {
            bool enabled = true;
            if (Mohit.MetaSystems.SettingsManager.Instance != null)
            {
                enabled = Mohit.MetaSystems.SettingsManager.Instance.HapticsEnabled;
            }

            if (enabled)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    Handheld.Vibrate();
                }
                catch { }
#endif
            }
        }
    }
}
