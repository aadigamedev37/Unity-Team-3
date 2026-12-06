using UnityEngine;

namespace StealMan.Encounters
{
    /// <summary>
    /// Volume trigger that detects physical player entry to advance encounter stages.
    /// Strictly ignores the detached shadow entity.
    /// </summary>
    public class EncounterTriggerZone : MonoBehaviour
    {
        [SerializeField] private bool triggerOnce = true;

        public bool HasBeenTriggered { get; private set; } = false;

        private void OnTriggerEnter(Collider other)
        {
            if (HasBeenTriggered && triggerOnce) return;

            // Reject shadow
            if (other.name.ToLower().Contains("shadow") || other.GetComponentInParent<IShadowController>() != null)
                return;

            // Require player
            if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null || other.name.ToLower().Contains("player"))
            {
                HasBeenTriggered = true;
                Debug.Log($"[EncounterTriggerZone] Player entered encounter zone '{gameObject.name}'.");
            }
        }

        public void ResetZone()
        {
            HasBeenTriggered = false;
        }
    }
}
