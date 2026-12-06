using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace StealMan.EditorTools
{
    /// <summary>
    /// Generates native Humanoid Muscle-Curve AnimationClips under Assets/Animations/CQC/
    /// and binds a non-destructive "CQC" override layer into PlayerCombat, StarterAssetsThirdPerson, and L04Guard controllers.
    /// Zero external FBX required; clips automatically retarget across SKM_Manny_Simple avatars.
    /// </summary>
    public static class CqcAnimationBuilder
    {
        private const string AnimFolder = "Assets/Animations/CQC";

        [MenuItem("StealMan/Build & Wire Humanoid CQC Animations")]
        public static void BuildAll()
        {
            if (!Directory.Exists(AnimFolder))
                Directory.CreateDirectory(AnimFolder);

            var jab = BuildJabClip();
            var cross = BuildCrossHookClip();
            var knee = BuildFinisherKneeKickClip();
            var subdue = BuildStealthSubdueClip();
            var counter = BuildCounterParryClip();
            var bash = BuildGuardMeleeBashClip();
            var stagger = BuildGuardHitStaggerClip();
            var drop = BuildGuardSubdueDropClip();

            WirePlayerController("Assets/Resources/PlayerCombat.controller", jab, cross, knee, subdue, counter);
            WirePlayerController("Assets/Prefabs/Hung/StarterAssets/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller", jab, cross, knee, subdue, counter);
            WireGuardController("Assets/Prefabs/Integration/L04Guard.controller", bash, stagger, drop);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CqcAnimationBuilder] Built 8 Humanoid CQC AnimationClips and wired CQC Animator layers across Player & Guard controllers.");
        }

        private static AnimationClip SaveMuscleClip(string fileName, float duration, System.Action<AnimationClip> populate)
        {
            string path = $"{AnimFolder}/{fileName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                clip.name = fileName;
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = 60f;
            populate(clip);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void SetCurve(AnimationClip clip, string muscleName, params (float t, float v)[] keys)
        {
            var kf = new Keyframe[keys.Length];
            for (int i = 0; i < keys.Length; i++) kf[i] = new Keyframe(keys[i].t, keys[i].v);
            var curve = new AnimationCurve(kf);
            for (int i = 0; i < kf.Length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
            clip.SetCurve("", typeof(Animator), muscleName, curve);
        }

        private static AnimationClip BuildJabClip() => SaveMuscleClip("CQC_Jab", 0.28f, c =>
        {
            SetCurve(c, "Spine Twist Left-Right", (0f, 0f), (0.06f, 0.35f), (0.12f, -0.58f), (0.28f, 0f));
            SetCurve(c, "Chest Front-Back", (0f, 0f), (0.12f, 0.28f), (0.28f, 0f));
            SetCurve(c, "Left Arm Front-Back", (0f, 0f), (0.06f, -0.25f), (0.12f, 0.92f), (0.28f, 0f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.45f), (0.12f, 0.25f), (0.28f, -0.45f));
            SetCurve(c, "Left Forearm Stretch", (0f, 0.3f), (0.06f, -0.3f), (0.12f, 0.95f), (0.28f, 0.3f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.45f), (0.12f, 0.1f), (0.28f, -0.45f));
            SetCurve(c, "Right Forearm Stretch", (0f, 0.3f), (0.12f, -0.5f), (0.28f, 0.3f));
        });

        private static AnimationClip BuildCrossHookClip() => SaveMuscleClip("CQC_CrossHook", 0.34f, c =>
        {
            SetCurve(c, "Spine Twist Left-Right", (0f, 0f), (0.08f, -0.45f), (0.15f, 0.68f), (0.34f, 0f));
            SetCurve(c, "Chest Twist Left-Right", (0f, 0f), (0.15f, 0.52f), (0.34f, 0f));
            SetCurve(c, "Right Arm Front-Back", (0f, 0f), (0.08f, -0.35f), (0.15f, 0.92f), (0.34f, 0f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.4f), (0.15f, 0.32f), (0.34f, -0.4f));
            SetCurve(c, "Right Forearm Stretch", (0f, 0.25f), (0.08f, -0.4f), (0.15f, 0.35f), (0.34f, 0.25f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.4f), (0.15f, 0.12f), (0.34f, -0.4f));
        });

        private static AnimationClip BuildFinisherKneeKickClip() => SaveMuscleClip("CQC_FinisherKneeKick", 0.44f, c =>
        {
            SetCurve(c, "Spine Front-Back", (0f, 0f), (0.10f, 0.25f), (0.20f, -0.25f), (0.44f, 0f));
            SetCurve(c, "Right Upper Leg Front-Back", (0f, 0f), (0.08f, -0.2f), (0.18f, 0.88f), (0.44f, 0f));
            SetCurve(c, "Right Lower Leg Stretch", (0f, 0.7f), (0.18f, -0.65f), (0.44f, 0.7f));
            SetCurve(c, "Left Arm Front-Back", (0f, 0f), (0.18f, 0.55f), (0.44f, 0f));
            SetCurve(c, "Right Arm Front-Back", (0f, 0f), (0.18f, -0.45f), (0.44f, 0f));
        });

        private static AnimationClip BuildStealthSubdueClip() => SaveMuscleClip("CQC_StealthSubdue", 0.72f, c =>
        {
            SetCurve(c, "Spine Front-Back", (0f, 0f), (0.20f, 0.22f), (0.48f, -0.18f), (0.72f, 0f));
            SetCurve(c, "Left Arm Front-Back", (0f, 0f), (0.18f, 0.82f), (0.52f, 0.65f), (0.72f, 0f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.4f), (0.18f, 0.32f), (0.52f, 0.28f), (0.72f, -0.4f));
            SetCurve(c, "Left Forearm Stretch", (0f, 0.3f), (0.20f, -0.68f), (0.52f, -0.72f), (0.72f, 0.3f));
            SetCurve(c, "Right Arm Front-Back", (0f, 0f), (0.18f, 0.78f), (0.52f, 0.60f), (0.72f, 0f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.4f), (0.18f, 0.25f), (0.52f, 0.18f), (0.72f, -0.4f));
            SetCurve(c, "Right Forearm Stretch", (0f, 0.3f), (0.20f, -0.62f), (0.52f, -0.68f), (0.72f, 0.3f));
        });

        private static AnimationClip BuildCounterParryClip() => SaveMuscleClip("CQC_CounterParry", 0.40f, c =>
        {
            SetCurve(c, "Left Arm Front-Back", (0f, 0f), (0.10f, 0.75f), (0.40f, 0f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.4f), (0.10f, 0.45f), (0.40f, -0.4f));
            SetCurve(c, "Left Forearm Stretch", (0f, 0.3f), (0.10f, -0.55f), (0.40f, 0.3f));
            SetCurve(c, "Spine Twist Left-Right", (0f, 0f), (0.10f, -0.35f), (0.22f, 0.58f), (0.40f, 0f));
            SetCurve(c, "Right Arm Front-Back", (0f, 0f), (0.22f, 0.92f), (0.40f, 0f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.4f), (0.22f, 0.28f), (0.40f, -0.4f));
        });

        private static AnimationClip BuildGuardMeleeBashClip() => SaveMuscleClip("Guard_MeleeBash", 0.62f, c =>
        {
            SetCurve(c, "Spine Twist Left-Right", (0f, 0f), (0.30f, -0.45f), (0.50f, 0.55f), (0.62f, 0f));
            SetCurve(c, "Right Arm Front-Back", (0f, 0.35f), (0.30f, -0.25f), (0.50f, 0.85f), (0.62f, 0.35f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.1f), (0.50f, 0.22f), (0.62f, -0.1f));
        });

        private static AnimationClip BuildGuardHitStaggerClip() => SaveMuscleClip("Guard_HitStagger", 0.42f, c =>
        {
            SetCurve(c, "Spine Front-Back", (0f, 0f), (0.12f, -0.48f), (0.42f, 0f));
            SetCurve(c, "Head Nod Down-Up", (0f, 0f), (0.12f, 0.60f), (0.42f, 0f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.3f), (0.14f, 0.45f), (0.42f, -0.3f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.3f), (0.14f, 0.45f), (0.42f, -0.3f));
        });

        private static AnimationClip BuildGuardSubdueDropClip() => SaveMuscleClip("Guard_SubdueDrop", 0.72f, c =>
        {
            SetCurve(c, "Spine Front-Back", (0f, 0f), (0.35f, -0.35f), (0.72f, 0.40f));
            SetCurve(c, "Head Nod Down-Up", (0f, 0f), (0.35f, 0.55f), (0.72f, -0.30f));
            SetCurve(c, "Left Upper Leg Front-Back", (0f, 0f), (0.72f, 0.65f));
            SetCurve(c, "Left Lower Leg Stretch", (0f, 0.7f), (0.72f, -0.65f));
            SetCurve(c, "Left Arm Down-Up", (0f, -0.3f), (0.35f, 0.38f), (0.72f, -0.2f));
            SetCurve(c, "Right Arm Down-Up", (0f, -0.3f), (0.35f, 0.38f), (0.72f, -0.2f));
        });

        private static AnimatorControllerLayer EnsureCqcLayer(AnimatorController ac)
        {
            var layers = ac.layers;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].name == "CQC")
                    return layers[i];
            }

            var newLayer = new AnimatorControllerLayer
            {
                name = "CQC",
                defaultWeight = 0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = new AnimatorStateMachine { name = "CQC", hideFlags = HideFlags.HideInHierarchy }
            };
            AssetDatabase.AddObjectToAsset(newLayer.stateMachine, ac);
            ac.AddLayer(newLayer);
            return ac.layers[ac.layers.Length - 1];
        }

        private static void EnsureState(AnimatorStateMachine sm, string stateName, AnimationClip clip, bool isDefault = false)
        {
            foreach (var cs in sm.states)
            {
                if (cs.state.name == stateName)
                {
                    cs.state.motion = clip;
                    return;
                }
            }
            var st = sm.AddState(stateName);
            st.motion = clip;
            if (isDefault) sm.defaultState = st;
        }

        private static void WirePlayerController(string path, AnimationClip jab, AnimationClip cross, AnimationClip knee, AnimationClip subdue, AnimationClip counter)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ac == null) return;
            var layer = EnsureCqcLayer(ac);
            var sm = layer.stateMachine;
            EnsureState(sm, "CQC_None", null, true);
            EnsureState(sm, "CQC_Jab", jab);
            EnsureState(sm, "CQC_CrossHook", cross);
            EnsureState(sm, "CQC_FinisherKneeKick", knee);
            EnsureState(sm, "CQC_StealthSubdue", subdue);
            EnsureState(sm, "CQC_CounterParry", counter);
            EditorUtility.SetDirty(ac);
        }

        private static void WireGuardController(string path, AnimationClip bash, AnimationClip stagger, AnimationClip drop)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ac == null) return;
            var layer = EnsureCqcLayer(ac);
            var sm = layer.stateMachine;
            EnsureState(sm, "CQC_None", null, true);
            EnsureState(sm, "Guard_MeleeBash", bash);
            EnsureState(sm, "Guard_HitStagger", stagger);
            EnsureState(sm, "Guard_SubdueDrop", drop);
            EditorUtility.SetDirty(ac);
        }
    }
}
