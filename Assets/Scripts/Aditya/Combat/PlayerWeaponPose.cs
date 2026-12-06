using System;
using UnityEngine;
using StealMan.Combat;
using StealMan.Core;

namespace StealMan.Combat
{
    /// <summary>
    /// Drives authoritative two-handed firearm holding IK on the PlayerVisual Animator:
    /// - Locks the right hand to the rifle grip & trigger
    /// - Locks the left hand to the barrel foregrip / handguard with natural elbow outward hints
    /// - Procedural firing recoil kick + aim look-at
    /// - Smooth blend-in on weapon acquisition and clean release to unarmed locomotion in L01–L03
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerWeaponPose : MonoBehaviour
    {
        [Header("Weapon References")]
        [SerializeField] private Transform weaponRoot;
        [SerializeField] private Transform rightHandGrip;
        [SerializeField] private Transform leftHandGrip;

        private Animator animator;
        private PlayerWeapon weapon;
        private PlayerHealth health;
        private PlayerMeleeCombat meleeCombat;
        private InputSystem inputSystem;

        private Vector3 defaultWeaponLocalPos = new Vector3(0.20f, 1.10f, 0.35f);
        private Vector3 aimWeaponLocalPos = new Vector3(0.15f, 1.20f, 0.38f);
        private float currentRecoil = 0f;
        private float ikWeight = 0f;
        private Vector3 smoothedLookTarget = Vector3.zero;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            weapon = GetComponentInParent<PlayerWeapon>();
            health = GetComponentInParent<PlayerHealth>();
            meleeCombat = GetComponentInParent<PlayerMeleeCombat>();
            inputSystem = FindAnyObjectByType<InputSystem>(FindObjectsInactive.Include);

            FindWeaponSockets();
        }

        private void OnEnable()
        {
            PlayerWeapon.OnWeaponFired += OnWeaponFired;
        }

        private void OnDisable()
        {
            PlayerWeapon.OnWeaponFired -= OnWeaponFired;
        }

        public void FindWeaponSockets()
        {
            if (weaponRoot == null)
            {
                weaponRoot = transform.Find("PlayerCarbine");
                if (weaponRoot == null && transform.parent != null)
                {
                    weaponRoot = transform.parent.Find("PlayerCarbine");
                }
            }

            if (weaponRoot != null)
            {
                if (rightHandGrip == null)
                {
                    var found = weaponRoot.Find("RightHandGrip");
                    if (found != null) rightHandGrip = found;
                    else
                    {
                        var go = new GameObject("RightHandGrip");
                        go.transform.SetParent(weaponRoot, false);
                        go.transform.localPosition = new Vector3(0.01f, -0.07f, -0.06f);
                        rightHandGrip = go.transform;
                    }
                }

                if (leftHandGrip == null)
                {
                    var found = weaponRoot.Find("LeftHandGrip");
                    if (found != null) leftHandGrip = found;
                    else
                    {
                        var go = new GameObject("LeftHandGrip");
                        go.transform.SetParent(weaponRoot, false);
                        go.transform.localPosition = new Vector3(-0.04f, -0.04f, 0.22f);
                        leftHandGrip = go.transform;
                    }
                }
            }
        }

        private void OnWeaponFired()
        {
            currentRecoil = 0.08f;
        }

        private void Update()
        {
            if (currentRecoil > 0f)
            {
                currentRecoil = Mathf.MoveTowards(currentRecoil, 0f, Time.deltaTime * 0.55f);
            }

            if (weaponRoot != null)
            {
                bool isPlayerDead = health != null && health.IsDead;
                bool isPhysicalPlayerActive = inputSystem == null || inputSystem.ActiveTarget == InputTarget.Player;
                bool isWeaponActive = weapon != null && weapon.gameObject.activeInHierarchy && weapon.enabled;
                bool shouldShow = !isPlayerDead && isPhysicalPlayerActive && isWeaponActive;

                if (weaponRoot.gameObject.activeSelf != shouldShow)
                {
                    weaponRoot.gameObject.SetActive(shouldShow);
                }
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || !animator.isHuman) return;

            if (weaponRoot == null || rightHandGrip == null || leftHandGrip == null)
            {
                FindWeaponSockets();
                if (weaponRoot == null || rightHandGrip == null || leftHandGrip == null) return;
            }

            bool isPlayerDead = health != null && health.IsDead;
            bool isMeleeSwinging = meleeCombat != null && meleeCombat.IsExecutingStrike;
            bool isPhysicalPlayerActive = inputSystem == null || inputSystem.ActiveTarget == InputTarget.Player;
            bool isWeaponActive = weapon != null && weapon.gameObject.activeInHierarchy && weapon.enabled;
            bool shouldHold = !isPlayerDead && !isMeleeSwinging && isPhysicalPlayerActive && isWeaponActive;

            float targetWeight = shouldHold ? 1.0f : 0.0f;
            ikWeight = Mathf.MoveTowards(ikWeight, targetWeight, Time.deltaTime * (isMeleeSwinging ? 20f : 7.5f));

            if (ikWeight <= 0.001f) return;

            // 1. Determine aim target point downrange from center crosshair
            Camera cam = Camera.main;
            Vector3 eyeOrigin = transform.position + Vector3.up * 1.38f;
            Vector3 rawTarget = (cam != null)
                ? PlayerWeapon.GetCrosshairWorldPoint(cam, 50f, transform.root)
                : (eyeOrigin + transform.forward * 20f);

            bool isAiming = weapon != null && weapon.IsAiming;

            // 2. Position weapon relative to right shoulder/chest anchor
            Transform rShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 anchor = (rShoulder != null)
                ? rShoulder.position
                : (transform.position + Vector3.up * 1.32f + transform.right * 0.18f);

            Vector3 downrangeDir = (rawTarget - anchor).normalized;
            if (downrangeDir.sqrMagnitude < 0.01f || float.IsNaN(downrangeDir.x))
            {
                downrangeDir = transform.forward;
            }

            // Stance offsets: Idle-ready sits slightly lower; ADS/aim raises firmly to eye/shoulder line
            Vector3 readyPos = anchor + transform.right * 0.04f - Vector3.up * 0.12f + downrangeDir * 0.18f;
            Vector3 aimPos = anchor + transform.right * 0.01f - Vector3.up * 0.05f + downrangeDir * 0.25f;
            Vector3 targetWeaponPos = isAiming ? aimPos : readyPos;
            targetWeaponPos -= downrangeDir * currentRecoil;

            // Aim from the final rifle anchor, not the shoulder: eliminates near-target parallax.
            downrangeDir = (rawTarget - targetWeaponPos).normalized;
            Quaternion targetWeaponRot = Quaternion.LookRotation(downrangeDir, Vector3.up);

            // Apply authoritative alignment to weaponRoot
            weaponRoot.position = targetWeaponPos;
            weaponRoot.rotation = targetWeaponRot;

            // 3. Right Hand: Firm lock to rifle grip & trigger
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, ikWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, rightHandGrip.position);

            Quaternion rightRot = targetWeaponRot * Quaternion.Euler(15f, 5f, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0.95f * ikWeight);
            animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

            // Right Elbow Hint: Natural outward/downward triangle brace
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.75f * ikWeight);
            Vector3 rElbowPos = rightHandGrip.position + transform.right * 0.24f - Vector3.up * 0.20f - downrangeDir * 0.14f;
            animator.SetIKHintPosition(AvatarIKHint.RightElbow, rElbowPos);

            // 4. Left Hand: Firm support resting cleanly under handguard
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandGrip.position);

            Quaternion leftRot = targetWeaponRot * Quaternion.Euler(0f, 0f, 40f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0.90f * ikWeight);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            // Left Elbow Hint: Forward triangle brace
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.75f * ikWeight);
            Vector3 lElbowPos = leftHandGrip.position - transform.right * 0.26f - Vector3.up * 0.24f - downrangeDir * 0.10f;
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, lElbowPos);

            // 5. Head and Spine Look-At
            float lookWeight = (isAiming ? 0.95f : 0.65f) * ikWeight;
            animator.SetLookAtWeight(lookWeight, 0.40f, 0.85f, 0.95f, 0.70f);

            if (smoothedLookTarget == Vector3.zero) smoothedLookTarget = rawTarget;
            smoothedLookTarget = Vector3.Lerp(smoothedLookTarget, rawTarget, Time.deltaTime * 16f);
            animator.SetLookAtPosition(smoothedLookTarget);
        }

        public void OnFootstep(AnimationEvent evt) { }
        public void OnLand(AnimationEvent evt) { }
    }
}
