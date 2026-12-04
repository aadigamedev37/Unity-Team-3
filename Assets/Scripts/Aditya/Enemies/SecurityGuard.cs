using System;
using UnityEngine;
using StealMan.Combat;

namespace StealMan.Enemies
{
    /// <summary>
    /// Master coordinator for the SecurityGuard enemy entity.
    /// Wires together Brain, Perception, Weapon, Health, Animation, and Awareness UI.
    /// </summary>
    public class SecurityGuard : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private EncounterConfig config = new EncounterConfig();

        [Header("Patrol Route")]
        [SerializeField] private Transform[] waypoints;

        [Header("Subcomponents")]
        [SerializeField] private GuardBrain brain;
        [SerializeField] private GuardPerception perception;
        [SerializeField] private GuardWeapon weapon;
        [SerializeField] private EnemyHealth health;
        [SerializeField] private GuardAnimation guardAnimation;
        [SerializeField] private GuardAwarenessUI awarenessUI;

        [Header("Activation")]
        [SerializeField] private bool activateOnStart = true;

        public EncounterConfig Config => config;
        public GuardBrain Brain => brain;
        public GuardPerception Perception => perception;
        public GuardWeapon Weapon => weapon;
        public EnemyHealth Health => health;

        public static readonly System.Collections.Generic.List<SecurityGuard> ActiveGuards = new System.Collections.Generic.List<SecurityGuard>();
        public static event Action OnAnyGuardAlerted;

        public static void RaiseAnyGuardAlerted()
        {
            OnAnyGuardAlerted?.Invoke();
        }

        private bool activationAssigned;
        public bool IsActive => isActive && isActiveAndEnabled && (health == null || !health.IsDead);
        public bool IsBodyVeiled { get; private set; } = false;
        private bool isActive = false;
        private Collider guardCollider;

        public void SetBodyVeiled(bool veiled)
        {
            IsBodyVeiled = veiled;
        }

        private void OnEnable()
        {
            if (!ActiveGuards.Contains(this))
                ActiveGuards.Add(this);
        }

        private void OnDisable()
        {
            ActiveGuards.Remove(this);
        }

        private void Awake()
        {
            ResolveSubcomponents();
        }

        private void Start()
        {
            InitializeComponents();
            if (activateOnStart && !activationAssigned)
            {
                ActivateGuard();
            }
        }

        private void ResolveSubcomponents()
        {
            if (brain == null) brain = GetComponent<GuardBrain>() ?? gameObject.AddComponent<GuardBrain>();
            if (perception == null) perception = GetComponent<GuardPerception>() ?? gameObject.AddComponent<GuardPerception>();
            if (weapon == null) weapon = GetComponent<GuardWeapon>() ?? gameObject.AddComponent<GuardWeapon>();
            if (GetComponent<StealableWeapon>() == null && GetComponentInChildren<StealableWeapon>(true) == null)
            {
                gameObject.AddComponent<StealableWeapon>();
            }
            if (health == null) health = GetComponent<EnemyHealth>() ?? gameObject.AddComponent<EnemyHealth>();
            if (guardAnimation == null) guardAnimation = GetComponent<GuardAnimation>() ?? GetComponentInChildren<GuardAnimation>();
            if (awarenessUI == null) awarenessUI = GetComponent<GuardAwarenessUI>() ?? gameObject.AddComponent<GuardAwarenessUI>();

            guardCollider = GetComponent<Collider>();

            if (health != null)
            {
                health.OnDamaged -= HandleDamaged;
                health.OnDamaged += HandleDamaged;
                health.OnDeath -= HandleDeath;
                health.OnDeath += HandleDeath;
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.OnDamaged -= HandleDamaged;
                health.OnDeath -= HandleDeath;
            }
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (perception != null)
            {
                perception.InterruptRadioCall(info.ImpactPoint);
            }

            // Hit feedback: Emissive red flash + physical stagger knockback + pause firing (respects Warden frontal armor)
            CombatFeedbackJuice.FlashGuardEmissive(gameObject, 0.12f);
            var warden = GetComponent<VaultWardenController>();
            if (warden == null || warden.AllowsStagger(info))
            {
                CombatFeedbackJuice.ApplyGuardStagger(this, info.ImpactDirection, 0.35f);
            }
        }

        public static void BroadcastRadioAlert(Vector3 alertPosition, float radius = 15f)
        {
            for (int i = 0; i < ActiveGuards.Count; i++)
            {
                var guard = ActiveGuards[i];
                if (guard != null && guard.IsActive && guard.Health != null && !guard.Health.IsDead)
                {
                    float dist = Vector3.Distance(guard.transform.position, alertPosition);
                    if (dist <= radius)
                    {
                        guard.ReceiveRadioAlert(alertPosition);
                    }
                }
            }
        }

        public void ReceiveRadioAlert(Vector3 alertPosition)
        {
            if (perception != null && perception.CurrentState != GuardState.Dead && perception.CurrentState != GuardState.Disarmed)
            {
                perception.ReceiveRadioAlert(alertPosition);
            }
        }

        public void InitializeComponents()
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player") ?? GameObject.Find("Player");
            Transform playerT = playerObj != null ? playerObj.transform : null;

            if (perception != null) perception.Initialize(config, playerT);
            if (weapon != null) weapon.Initialize(config, perception);
            if (brain != null) brain.Initialize(config, perception, weapon, waypoints);
            if (awarenessUI != null) awarenessUI.Initialize(perception, weapon);
        }

        public void SetWaypoints(Transform[] routeWaypoints)
        {
            waypoints = routeWaypoints;
            if (brain != null)
            {
                brain.Initialize(config, perception, weapon, waypoints);
            }
        }

        
            public void ActivateGuard() { activationAssigned = true;
            isActive = true;
            gameObject.SetActive(true);
        }

        
            public void DeactivateGuard() { activationAssigned = true; if (weapon != null) weapon.ResetWeapon();
            isActive = false;
        }

        private void Update()
        {
            if (!isActive || Time.timeScale <= 0f) return;
            if (health != null && health.IsDead) return;

            float dt = Time.deltaTime;

            if (perception != null) perception.UpdatePerception(dt);
            if (weapon != null) weapon.UpdateWeapon(dt);
            if (brain != null) brain.UpdateBrain(dt);
        }

        private void HandleDeath(DamageInfo killerInfo)
        {
            if (perception != null) perception.SetDead();
            if (guardCollider != null) guardCollider.enabled = false;

            // Disable awareness UI
            if (awarenessUI != null) awarenessUI.enabled = false;

            // Clean physical death collapse (never abruptly pop out of existence)
            bool isHeadshot = (killerInfo.ImpactPoint.y - transform.position.y) >= 1.35f;
            CombatFeedbackJuice.ApplyGuardDeath(this, killerInfo.ImpactDirection, isHeadshot);

            Debug.Log($"[SecurityGuard] {gameObject.name} neutralized with physical collapse.");
        }

        
            public void ResetGuard() { IsBodyVeiled = false; GetComponent<DirectionalGuardCollapse>()?.ResetPose(); foreach (var stealable in GetComponentsInChildren<StealableWeapon>(true)) stealable.ResetWeaponSteal();
            if (health != null) health.ResetHealth();
            if (guardCollider != null) guardCollider.enabled = true;
            if (awarenessUI != null) awarenessUI.enabled = true;
            if (perception != null) perception.ResetPerception();
            if (weapon != null) weapon.ResetWeapon();
            if (brain != null) brain.ResetBrain();

            var anim = GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.Rebind();
                anim.Update(0f);
            }
        }
    }
}
