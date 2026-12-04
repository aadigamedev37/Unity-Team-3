using System;
using UnityEngine;

namespace StealMan.Enemies
{
    /// <summary>
    /// Coordinates guard states and movement in the 5-state stealth machine:
    /// Patrol (Unaware) -> Suspicious (Amber Pause) -> Investigating (Sweep) -> Alert (Radio Call) -> Engaged (Combat) / Disarmed (Retreat).
    /// Allocation-free grounded navigation with NavMeshAgent, endpoint dwell, and retreat during disarm.
    /// </summary>
    public class GuardBrain : MonoBehaviour
    {
        [Header("Waypoints")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float reachThreshold = 0.25f;
        [SerializeField] private float turnSpeed = 180f;

        private EncounterConfig config;
        private GuardPerception perception;
        private GuardWeapon weapon;

        private int currentWaypointIndex = 0;
        private int patrolDirection = 1; // 1 for forward, -1 for reverse
        private float dwellTimer = 0f;
        private bool isDwelling = false;
        private float investigateSweepTimer = 0f;
        private UnityEngine.AI.NavMeshAgent agent;
        private float nextPathTime;
        private Vector3 initialPosition;
        private Quaternion initialRotation;

        public void Initialize(EncounterConfig encounterConfig, GuardPerception guardPerception, GuardWeapon guardWeapon, Transform[] routeWaypoints)
        {
            config = encounterConfig;
            perception = guardPerception;
            weapon = guardWeapon;
            waypoints = routeWaypoints;
            initialPosition = transform.position;
            initialRotation = transform.rotation;
        }

        public void UpdateBrain(float deltaTime)
        {
            if (config == null || perception == null)
                return;

            GuardState state = perception.CurrentState;
            if (state == GuardState.Dead)
                return; // Cease all actions when dead

            // 1. Target facing during Alert / Engaged
            if (state == GuardState.Alert || state == GuardState.Engaged)
            {
                FaceTarget(perception.TargetBodyCenter, deltaTime, 2.5f);
                return; // Hold ground while calling in / aiming / firing
            }

            // 2. Suspicious (Amber Pause): Pause and face stimulus
            if (state == GuardState.Suspicious)
            {
                if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
                FaceTarget(perception.LastKnownPosition, deltaTime, 2.5f);
                return;
            }

            // 3. Disarmed retreat
            if (state == GuardState.Disarmed)
            {
                ExecuteDisarmedRetreat(deltaTime);
                return;
            }

            // 4. Investigating / Searching last known position with 4.5s sweep
            if (state == GuardState.Investigating || state == GuardState.Searching)
            {
                ExecuteInvestigation(deltaTime);
                return;
            }

            // 5. Returning to patrol route
            if (state == GuardState.Returning)
            {
                investigateSweepTimer = 0f;
                ExecuteReturnToPatrol(deltaTime);
                return;
            }

            // 6. Waypoint patrol (Unaware)
            investigateSweepTimer = 0f;
            ExecutePatrol(deltaTime);
        }

        private void FaceTarget(Vector3 targetPos, float deltaTime, float speedMultiplier = 1.0f)
        {
            Vector3 delta = targetPos - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(delta);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * speedMultiplier * deltaTime);
            }
        }

        private void ExecutePatrol(float deltaTime)
        {
            if (waypoints == null || waypoints.Length == 0)
                return;

            if (isDwelling)
            {
                dwellTimer -= deltaTime;
                if (dwellTimer <= 0f)
                {
                    isDwelling = false;
                    AdvanceWaypoint();
                }
                return;
            }

            Transform targetWP = waypoints[currentWaypointIndex];
            if (targetWP == null) return;

            Vector3 targetPos = targetWP.position;
            targetPos.y = transform.position.y;

            Vector3 toTarget = targetPos - transform.position;
            float dist = toTarget.magnitude;

            if (dist <= reachThreshold)
            {
                bool isEndpoint = (currentWaypointIndex == 0 && patrolDirection == -1) || 
                                  (currentWaypointIndex == waypoints.Length - 1 && patrolDirection == 1);

                if (isEndpoint)
                {
                    isDwelling = true;
                    dwellTimer = config != null ? config.EndpointDwell : 2.0f;
                    patrolDirection = -patrolDirection;
                }
                else
                {
                    AdvanceWaypoint();
                }
                return;
            }

            MoveTowardsPosition(targetPos, config != null ? config.PatrolSpeed : 1.1f, deltaTime);
        }

        private void ExecuteInvestigation(float deltaTime)
        {
            Vector3 targetPos = perception.LastKnownPosition;
            targetPos.y = transform.position.y;

            float dist = Vector3.Distance(transform.position, targetPos);
            if (dist > reachThreshold * 2f && investigateSweepTimer <= 0f)
            {
                MoveTowardsPosition(targetPos, config != null ? config.InvestigateSpeed : 1.5f, deltaTime);
            }
            else
            {
                // Reached investigation point: hold position and sweep look around for 4.5 seconds
                if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
                investigateSweepTimer += deltaTime;
                transform.Rotate(Vector3.up, 55f * deltaTime);

                if (investigateSweepTimer >= 4.5f)
                {
                    investigateSweepTimer = 0f;
                    Debug.Log($"[GuardBrain] {gameObject.name} finished 4.5s investigation sweep. Returning to patrol.");
                    perception.SetState(GuardState.Returning);
                }
            }
        }

        private void ExecuteReturnToPatrol(float deltaTime)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                perception.SetState(GuardState.Patrol);
                return;
            }

            Transform targetWP = waypoints[currentWaypointIndex];
            if (targetWP == null) return;

            Vector3 targetPos = targetWP.position;
            targetPos.y = transform.position.y;

            float dist = Vector3.Distance(transform.position, targetPos);
            if (dist <= reachThreshold)
            {
                perception.SetState(GuardState.Patrol);
            }
            else
            {
                MoveTowardsPosition(targetPos, config != null ? config.PatrolSpeed : 1.1f, deltaTime);
            }
        }

        private void ExecuteDisarmedRetreat(float deltaTime)
        {
            // Back away from player position
            Vector3 away = (transform.position - perception.TargetBodyCenter);
            away.y = 0f;
            if (away.sqrMagnitude < 0.1f) away = -transform.forward;

            Vector3 retreatTarget = transform.position + away.normalized * 3.0f;
            MoveTowardsPosition(retreatTarget, config != null ? config.InvestigateSpeed : 1.5f, deltaTime);
        }

        private void MoveTowardsPosition(Vector3 targetPos, float speed, float deltaTime)
        {
            if (agent == null)
            {
                if (UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var start, 0.8f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (agent == null) agent = gameObject.AddComponent<UnityEngine.AI.NavMeshAgent>();
                    agent.radius = 0.3f; agent.height = 1.8f; agent.baseOffset = 0f;
                    agent.angularSpeed = turnSpeed; agent.acceleration = 8f; agent.stoppingDistance = reachThreshold;
                    agent.Warp(start.position);
                }
            }

            if (agent != null && agent.isOnNavMesh)
            {
                agent.speed = speed; agent.isStopped = false;
                if (Time.time >= nextPathTime)
                {
                    nextPathTime = Time.time + 0.35f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(targetPos, out var destination, 1.0f, UnityEngine.AI.NavMesh.AllAreas))
                    {
                        var path = new UnityEngine.AI.NavMeshPath();
                        if (agent.CalculatePath(destination.position, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                        {
                            agent.SetPath(path);
                            return;
                        }
                    }
                }
                else
                {
                    return;
                }
            }

            // An unavailable route is not permission to cross collision geometry.
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
        }

        public void AdvanceWaypoint()
        {
            if (waypoints == null || waypoints.Length == 0) return;
            currentWaypointIndex = Mathf.Clamp(currentWaypointIndex + patrolDirection, 0, waypoints.Length - 1);
        }

        /// <summary>
        /// Writes up to buffer.Length upcoming NavMesh path corners (or patrol waypoints) for Focus Instinct ribbons.
        /// Allocation-free when reusing a caller-owned buffer.
        /// </summary>
        public bool TryGetPredictiveRoute(Vector3[] buffer, out int count)
        {
            count = 0;
            if (buffer == null || buffer.Length < 2) return false;
            if (perception == null || perception.CurrentState == GuardState.Dead) return false;

            if (agent != null && agent.isOnNavMesh && agent.hasPath)
            {
                var corners = agent.path.corners;
                if (corners != null && corners.Length >= 2)
                {
                    int limit = Mathf.Min(buffer.Length, corners.Length);
                    for (int i = 0; i < limit; i++)
                    {
                        buffer[i] = corners[i] + Vector3.up * 0.14f;
                    }
                    count = limit;
                    return true;
                }
            }

            if (waypoints != null && waypoints.Length > 0 && currentWaypointIndex >= 0 && currentWaypointIndex < waypoints.Length && waypoints[currentWaypointIndex] != null)
            {
                buffer[0] = transform.position + Vector3.up * 0.14f;
                buffer[1] = waypoints[currentWaypointIndex].position + Vector3.up * 0.14f;
                count = 2;
                int altIdx = Mathf.Clamp(currentWaypointIndex + patrolDirection, 0, waypoints.Length - 1);
                if (buffer.Length > 2 && altIdx != currentWaypointIndex && waypoints[altIdx] != null)
                {
                    buffer[2] = waypoints[altIdx].position + Vector3.up * 0.14f;
                    count = 3;
                }
                return true;
            }

            return false;
        }

        public void ResetBrain()
        {
            if (config == null) return;
            if (agent != null && agent.isOnNavMesh) { agent.ResetPath(); agent.Warp(initialPosition); }
            else transform.position = initialPosition;
            transform.rotation = initialRotation;
            currentWaypointIndex = 0; patrolDirection = 1; dwellTimer = 0f; isDwelling = false; nextPathTime = 0f;
            investigateSweepTimer = 0f;
        }

        private void LateUpdate()
        {
            var guard = GetComponent<SecurityGuard>();
            if (agent == null || !agent.isOnNavMesh) return;
            bool hold = guard == null || !guard.IsActive || perception == null ||
                perception.CurrentState == GuardState.Dead || perception.CurrentState == GuardState.Alert ||
                perception.CurrentState == GuardState.Engaged || perception.CurrentState == GuardState.Suspicious || isDwelling;
            agent.isStopped = hold;
        }
    }
}
