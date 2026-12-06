using UnityEngine;
using StealMan.Combat;

namespace StealMan.Enemies
{
    /// <summary>
    /// Drives humanoid guard locomotion parameters, dynamic weapon IK hold release,
    /// and close-quarters Animator/procedural reactions (Bash windup, Hit Stagger, Subdue Drop).
    /// </summary>
    public class GuardAnimation : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform weaponTransform;

        private Transform rootTransform;
        private GuardWeapon guardWeapon;
        private EnemyHealth enemyHealth;
        private Vector3 lastPosition;

        private float weaponIKWeight = 1.0f;
        private int cqcLayerIndex = -1;

        private enum ReactionMode { None, HitStagger, SubdueDrop, MeleeBash }
        private ReactionMode activeReaction = ReactionMode.None;
        private float reactionTimer = 0f;
        private float reactionDuration = 0.4f;
        private int reactionHitDirection = 1;
        private bool reactionUsesAnimatorClip = false;

        private Transform hipsBone;
        private Transform spineBone;
        private Transform headBone;
        private Transform rightUpperArm;
        private Transform leftUpperArm;
        private bool bonesCached = false;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            rootTransform = transform.parent != null ? transform.parent : transform;
            guardWeapon = rootTransform != null ? rootTransform.GetComponent<GuardWeapon>() : GetComponent<GuardWeapon>();
            enemyHealth = rootTransform != null ? rootTransform.GetComponent<EnemyHealth>() : GetComponent<EnemyHealth>();
            lastPosition = rootTransform != null ? rootTransform.position : transform.position;
            ResolveRig();
        }

        private void ResolveRig()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null) return;

            cqcLayerIndex = -1;
            for (int i = 0; i < animator.layerCount; i++)
            {
                if (animator.GetLayerName(i) == "CQC")
                {
                    cqcLayerIndex = i;
                    break;
                }
            }

            if (!bonesCached && animator.isHuman)
            {
                hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
                spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                bonesCached = spineBone != null;
            }
        }

        private void Update()
        {
            if (animator == null || Time.deltaTime <= 0f) return;

            Vector3 currentPos = rootTransform != null ? rootTransform.position : transform.position;
            float speed = (currentPos - lastPosition).magnitude / Time.deltaTime;
            lastPosition = currentPos;

            animator.SetFloat("Speed", speed);
            animator.SetFloat("MotionSpeed", 1.0f);
            animator.SetBool("Grounded", true);

            if (activeReaction != ReactionMode.None)
            {
                reactionTimer += Time.deltaTime;
                if (reactionTimer >= reactionDuration)
                {
                    activeReaction = ReactionMode.None;
                    reactionUsesAnimatorClip = false;
                }
            }

            if (cqcLayerIndex >= 0 && cqcLayerIndex < animator.layerCount)
            {
                float targetW = (activeReaction != ReactionMode.None && reactionUsesAnimatorClip) ? 1.0f : 0.0f;
                float curW = animator.GetLayerWeight(cqcLayerIndex);
                animator.SetLayerWeight(cqcLayerIndex, Mathf.MoveTowards(curW, targetW, Time.deltaTime * 14f));
            }
        }

        public void TriggerHitStagger(Vector3 impactDir, float duration = 0.42f, int comboStep = 1)
        {
            if (enemyHealth != null && enemyHealth.IsDead) return;
            activeReaction = ReactionMode.HitStagger;
            reactionTimer = 0f;
            reactionDuration = Mathf.Max(0.25f, duration);
            reactionHitDirection = (comboStep % 2 == 0) ? -1 : 1;
            TryPlayCqcClip("Guard_HitStagger");
        }

        public void TriggerSubdueDrop(float duration = 0.78f)
        {
            activeReaction = ReactionMode.SubdueDrop;
            reactionTimer = 0f;
            reactionDuration = Mathf.Max(0.35f, duration);
            TryPlayCqcClip("Guard_SubdueDrop");
        }

        public void PlayMeleeBash(float duration = 0.62f)
        {
            if (enemyHealth != null && enemyHealth.IsDead) return;
            activeReaction = ReactionMode.MeleeBash;
            reactionTimer = 0f;
            reactionDuration = Mathf.Max(0.3f, duration);
            TryPlayCqcClip("Guard_MeleeBash");
        }

        public void ClearReaction()
        {
            activeReaction = ReactionMode.None;
            reactionUsesAnimatorClip = false;
        }

        private void TryPlayCqcClip(string stateName)
        {
            reactionUsesAnimatorClip = false;
            if (animator == null || cqcLayerIndex < 0) return;
            int hash = Animator.StringToHash(stateName);
            if (animator.HasState(cqcLayerIndex, hash))
            {
                animator.SetLayerWeight(cqcLayerIndex, 1.0f);
                animator.CrossFadeInFixedTime(hash, 0.05f, cqcLayerIndex, 0f);
                reactionUsesAnimatorClip = true;
            }
        }

        private void LateUpdate()
        {
            if (activeReaction == ReactionMode.None || reactionUsesAnimatorClip) return;
            if (!bonesCached) ResolveRig();
            if (!bonesCached) return;

            float t = Mathf.Clamp01(reactionTimer / Mathf.Max(0.05f, reactionDuration));
            if (activeReaction == ReactionMode.HitStagger)
            {
                float snap = Mathf.Sin(t * Mathf.PI);
                if (spineBone != null) spineBone.localRotation *= Quaternion.Euler(-24f * snap, 28f * reactionHitDirection * snap, -12f * reactionHitDirection * snap);
                if (headBone != null) headBone.localRotation *= Quaternion.Euler(-18f * snap, 22f * reactionHitDirection * snap, 0f);
                if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-30f * snap, 0f, -35f * snap);
                if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-30f * snap, 0f, 35f * snap);
            }
            else if (activeReaction == ReactionMode.SubdueDrop)
            {
                float slump = Mathf.SmoothStep(0f, 1f, t);
                if (spineBone != null) spineBone.localRotation *= Quaternion.Euler(-22f * slump, 12f * slump, 0f);
                if (headBone != null) headBone.localRotation *= Quaternion.Euler(-28f * slump, 0f, 18f * slump);
                if (leftUpperArm != null) leftUpperArm.localRotation *= Quaternion.Euler(-38f * slump, 18f * slump, 22f * slump);
                if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-38f * slump, -18f * slump, -22f * slump);
            }
            else if (activeReaction == ReactionMode.MeleeBash)
            {
                float wind = t < 0.55f ? Mathf.Sin((t / 0.55f) * Mathf.PI * 0.5f) : 0f;
                float swing = t >= 0.55f ? Mathf.Sin(((t - 0.55f) / 0.45f) * Mathf.PI) : 0f;
                if (spineBone != null) spineBone.localRotation *= Quaternion.Euler(-10f * wind + 26f * swing, -25f * wind + 38f * swing, 0f);
                if (rightUpperArm != null) rightUpperArm.localRotation *= Quaternion.Euler(-32f * wind + 48f * swing, 25f * wind - 45f * swing, 0f);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || !animator.isHuman || rootTransform == null) return;

            bool suppressIK = (guardWeapon != null && guardWeapon.IsDisarmed)
                           || (enemyHealth != null && enemyHealth.IsDead)
                           || activeReaction != ReactionMode.None;

            float targetIK = suppressIK ? 0.0f : 1.0f;
            weaponIKWeight = Mathf.MoveTowards(weaponIKWeight, targetIK, Time.deltaTime * (suppressIK ? 18f : 7f));

            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weaponIKWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, weaponIKWeight);

            if (weaponIKWeight > 0.005f)
            {
                Vector3 rightHandTarget = rootTransform.TransformPoint(new Vector3(0.24f, 1.12f, 0.25f));
                Vector3 leftHandTarget = rootTransform.TransformPoint(new Vector3(0.24f, 1.12f, 0.57f));
                animator.SetIKPosition(AvatarIKGoal.RightHand, rightHandTarget);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandTarget);

                animator.SetLookAtWeight(0.5f * weaponIKWeight);
                animator.SetLookAtPosition(rootTransform.position + rootTransform.forward * 8.0f + Vector3.up * 1.5f);
            }
            else
            {
                animator.SetLookAtWeight(0f);
            }
        }

        public void OnFootstep(AnimationEvent evt) { }
        public void OnLand(AnimationEvent evt) { }
    }
}
