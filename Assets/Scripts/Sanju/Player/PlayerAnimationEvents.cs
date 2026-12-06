using UnityEngine;
using StealMan.Audio;

namespace Sanju.Player
{
    /// <summary>
    /// Receives animation events (OnFootstep, OnLand, etc.) from imported humanoid animations
    /// and dispatches them to EspionageAudio to eliminate 'has no receiver' errors.
    /// </summary>
    public class PlayerAnimationEvents : MonoBehaviour
    {
        public void OnFootstep()
        {
            EspionageAudio.PlayFootstep();
        }

        public void OnLand()
        {
            EspionageAudio.PlayFootstep();
        }
    }
}
