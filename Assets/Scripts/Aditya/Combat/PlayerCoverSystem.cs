using UnityEngine;
using StealMan.Enemies;

namespace StealMan.Combat
{
    /// <summary>
    /// Hitman: Absolution Cover-Hug & Corner Ambush detector:
    /// - Engaging Crouch beside waist-high barriers (CoverBarrier) or wall/doorway corners activates stealth Cover-Hug.
    /// - Drops enemy sight detection multiplier to 0.35x while hugging cover (restores to crouch/aim visibility when peeking).
    /// - Surfaces nearby unaware/investigating guards within 2.85m as Silent Cover Corner Ambush targets on MobileStrikeButton.
    /// Zero per-frame heap allocations.
    /// </summary>
    public class PlayerCoverSystem : MonoBehaviour
    {
        public static PlayerCoverSystem Instance { get; private set; }

        [Header("Cover Detection")]
        [SerializeField] private float coverDetectRadius = 1.05f;
        [SerializeField] private float ambushRange = 2.85f;

        private PlayerController playerController;
        private PlayerWeapon playerWeapon;
        private PlayerMeleeCombat meleeCombat;
        private InputSystem inputSystem;
        private CharacterController cc;

        private bool isInCover = false;
        private Vector3 coverNormal = Vector3.forward;
        private SecurityGuard ambushTarget;

        public bool IsInCover => isInCover;
        public bool IsPeeking => isInCover && playerWeapon != null && playerWeapon.IsAiming;
        public Vector3 CoverNormal => coverNormal;
        public SecurityGuard AmbushTarget => ambushTarget;

        private static readonly Vector3[] ScanDirs =
        {
            new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1),
            new Vector3(0.707f, 0, 0.707f), new Vector3(-0.707f, 0, 0.707f),
            new Vector3(0.707f, 0, -0.707f), new Vector3(-0.707f, 0, -0.707f)
        };

        private void Awake()
        {
            Instance = this;
            ResolveDependencies();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ResolveDependencies()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerWeapon == null) playerWeapon = GetComponent<PlayerWeapon>();
            if (meleeCombat == null) meleeCombat = GetComponent<PlayerMeleeCombat>();
            if (inputSystem == null) inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);
            if (cc == null) cc = GetComponent<CharacterController>();
        }

        private void Update()
        {
            ResolveDependencies();

            bool canCover = playerController != null
                         && playerController.IsCrouching
                         && !playerController.IsFrozen
                         && (inputSystem == null || inputSystem.ActiveTarget == InputTarget.Player);

            if (!canCover)
            {
                ClearCoverState();
                return;
            }

            float feetY = cc != null ? (transform.position.y + cc.center.y - cc.height * 0.5f) : (transform.position.y - 1f);
            Vector3 probeOrigin = new Vector3(transform.position.x, feetY + 0.55f, transform.position.z);

            float closestDist = coverDetectRadius;
            Vector3 bestNormal = Vector3.zero;
            bool foundCover = false;

            for (int i = 0; i < ScanDirs.Length; i++)
            {
                if (Physics.Raycast(probeOrigin, ScanDirs[i], out RaycastHit hit, coverDetectRadius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == null || hit.transform.IsChildOf(transform) || hit.transform == transform) continue;
                    if (hit.collider.GetComponentInParent<SecurityGuard>() != null) continue;

                    float obstacleHeight = hit.collider.bounds.max.y - feetY;
                    bool isLowBarrier = obstacleHeight >= 0.55f && obstacleHeight <= 1.85f;
                    bool isCornerEdge = false;

                    if (!isLowBarrier && obstacleHeight > 1.85f)
                    {
                        Vector3 tangent = Vector3.Cross(Vector3.up, hit.normal).normalized;
                        bool openLeft = !Physics.Raycast(probeOrigin + tangent * 0.72f, ScanDirs[i], coverDetectRadius + 0.35f, ~0, QueryTriggerInteraction.Ignore);
                        bool openRight = !Physics.Raycast(probeOrigin - tangent * 0.72f, ScanDirs[i], coverDetectRadius + 0.35f, ~0, QueryTriggerInteraction.Ignore);
                        isCornerEdge = openLeft || openRight;
                    }

                    if ((isLowBarrier || isCornerEdge) && hit.distance < closestDist)
                    {
                        closestDist = hit.distance;
                        bestNormal = hit.normal;
                        bestNormal.y = 0f;
                        if (bestNormal.sqrMagnitude > 0.01f) bestNormal.Normalize();
                        foundCover = true;
                    }
                }
            }

            isInCover = foundCover;
            if (isInCover)
            {
                coverNormal = bestNormal;
                if (playerController != null) playerController.IsInCover = true;

                // Subtle snap-face parallel/into cover when stationary & not aim-peeking
                if (!IsPeeking && playerController.CurrentSpeed < 0.25f && (meleeCombat == null || !meleeCombat.IsExecutingStrike))
                {
                    Vector3 hugFwd = -coverNormal;
                    if (hugFwd.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(hugFwd);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 360f * Time.deltaTime);
                    }
                }

                UpdateAmbushCandidate();
            }
            else
            {
                ClearCoverState();
            }
        }

        private void UpdateAmbushCandidate()
        {
            ambushTarget = null;
            float bestDist = ambushRange;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 myPos = transform.position;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null || !g.IsActive || g.Health == null || g.Health.IsDead || g.Perception == null) continue;
                var st = g.Perception.CurrentState;
                if (st == GuardState.Engaged && Vector3.Distance(myPos, g.transform.position) > 1.8f) continue;

                float d = Vector3.Distance(myPos, g.transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    ambushTarget = g;
                }
            }

            if (meleeCombat != null)
            {
                meleeCombat.SetInCoverOverride(isInCover, ambushTarget);
            }
        }

        private void ClearCoverState()
        {
            isInCover = false;
            ambushTarget = null;
            if (playerController != null) playerController.IsInCover = false;
            if (meleeCombat != null) meleeCombat.SetInCoverOverride(false, null);
        }
    }
}
