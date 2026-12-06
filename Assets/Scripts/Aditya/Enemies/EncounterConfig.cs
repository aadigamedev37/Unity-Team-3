using System;
using UnityEngine;

namespace StealMan.Enemies
{
    public enum GuardMode
    {
        Spectator,
        Combat
    }

    public enum GuardState
    {
        Patrol,
        Suspicious,
        Alert,
        Investigating,
        Engaged,
        Searching,
        Returning,
        Reloading,
        Disarmed,
        Dead
    }

    [System.Serializable]
    public class EncounterConfig
    {
        [Header("Encounter Mode")]
        [SerializeField] private GuardMode mode = GuardMode.Combat;

        [Header("Movement (m/s)")]
        [SerializeField] private float patrolSpeed = 1.1f;
        [SerializeField] private float investigateSpeed = 1.5f;
        [SerializeField] private float endpointDwell = 2.0f;

        [Header("Perception")]
        [SerializeField] private float fieldOfView = 70f;
        [SerializeField] private float sightRange = 8.0f;
        [SerializeField] private float detectionDwell = 2.0f;
        [SerializeField] private float hearingRadius = 14.0f;

        [Header("Combat & Weapons")]
        [SerializeField] private float enemyBulletDamage = 10f;
        [SerializeField] private float burstShotInterval = 0.25f;
        [SerializeField] private int burstCount = 3;
        [SerializeField] private float burstCooldown = 1.2f;
        [SerializeField] private float reloadDuration = 1.8f;
        [SerializeField] private float disarmedDuration = 6.0f;

        public GuardMode Mode { get => mode; set => mode = value; }
        public float PatrolSpeed { get => patrolSpeed; set => patrolSpeed = value; }
        public float InvestigateSpeed { get => investigateSpeed; set => investigateSpeed = value; }
        public float EndpointDwell { get => endpointDwell; set => endpointDwell = value; }
        public float FieldOfView { get => fieldOfView; set => fieldOfView = value; }
        public float SightRange { get => sightRange; set => sightRange = value; }
        public float DetectionDwell { get => detectionDwell; set => detectionDwell = value; }
        public float HearingRadius { get => hearingRadius; set => hearingRadius = value; }
        public float EnemyBulletDamage { get => enemyBulletDamage; set => enemyBulletDamage = value; }
        public float BurstShotInterval { get => burstShotInterval; set => burstShotInterval = value; }
        public int BurstCount { get => burstCount; set => burstCount = value; }
        public float BurstCooldown { get => burstCooldown; set => burstCooldown = value; }
        public float ReloadDuration { get => reloadDuration; set => reloadDuration = value; }
        public float DisarmedDuration { get => disarmedDuration; set => disarmedDuration = value; }
    }
}
