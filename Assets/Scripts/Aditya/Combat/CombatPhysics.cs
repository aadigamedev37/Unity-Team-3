using UnityEngine;
namespace StealMan.Combat
{
    public static class CombatPhysics
    {
        public static bool TerminalState { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { TerminalState = false; }
        public static bool Raycast(Vector3 origin, Vector3 direction, float distance, Transform owner, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (owner != null && (hit.transform == owner || hit.transform.IsChildOf(owner))) continue;
                if (hit.collider.GetComponentInParent<IShadowController>() != null) continue;
                if (hit.distance < best) { best = hit.distance; nearest = hit; }
            }
            return best < float.PositiveInfinity;
        }
        public static bool CanAct()
        {
            return Application.isPlaying && !TerminalState && Time.timeScale > 0f &&
                (LevelManager.Instance == null || !LevelManager.Instance.IsLoading);
        }
    }
}