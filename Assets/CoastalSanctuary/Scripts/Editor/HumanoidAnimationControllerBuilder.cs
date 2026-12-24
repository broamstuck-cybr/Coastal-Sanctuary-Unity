using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CoastalSanctuary.Editor
{
    public static class HumanoidAnimationControllerBuilder
    {
        const string Folder = "Assets/CoastalSanctuary/Art/Animations/";
        public const string FbxPath = Folder + "HumanoidCC0/GenshinFeminineAnims.fbx";
        const string FallbackPath = Folder + "HumanoidCC0/QuaterniusHumanoidAnims.fbx";
        public const string ControllerPath = Folder + "CoastalHumanoidController.controller";
        const float ActionFade = 0.08f;
        const float ReturnFade = 0.15f;

        [MenuItem("Tools/Coastal Sanctuary/Rebuild Humanoid Controller")]
        public static void Rebuild() => BuildOrLoad();

        public static RuntimeAnimatorController BuildOrLoad() => BuildWithClips(out _, out _);

        internal static RuntimeAnimatorController BuildWithClips(out Dictionary<string, AnimationClip> genshin,
            out Dictionary<string, AnimationClip> quaternius)
        {
            var clips = HsrAnimationBaker.LoadClips(FbxPath);
            var fallback = HsrAnimationBaker.LoadClips(FallbackPath);
            genshin = clips;
            quaternius = fallback;

            AnimationClip Resolve(string name, string backup)
            {
                if (clips.TryGetValue(name, out var clip)) return clip;
                if (!fallback.TryGetValue(backup, out clip))
                    throw new InvalidOperationException($"Missing Humanoid clips {name} and {backup}.");
                Debug.LogWarning($"[HumanoidAnim] Missing {name}, using Quaternius {backup}.");
                return clip;
            }

            var idle = Resolve("Genshin_Idle_Loop", "Idle_Loop");
            var walk = Resolve("Genshin_Walk_Loop", "Walk_Loop");
            var sprint = Resolve("Genshin_Sprint_Loop", "Sprint_Loop");
            var jump = Resolve("Genshin_Jump_Loop", "Jump_Loop");
            var sit = Resolve("Genshin_Sit_Loop", "Sitting_Idle_Loop");
            var dash = Resolve("Genshin_Dash", "Roll");
            var atk1 = Resolve("Genshin_Attack1", "Sword_Attack");
            var atk2 = Resolve("Genshin_Attack2", "Punch_Cross");
            var atk3 = Resolve("Genshin_Attack3", "Punch_Jab");
            var skillQ = Resolve("Genshin_SkillQ", "Spell_Simple_Shoot");
            var skillX = Resolve("Genshin_SkillX", "Sword_Attack");
            var skillE = Resolve("Genshin_SkillE", "Spell_Simple_Enter");
            var skillR = Resolve("Genshin_SkillR", "Spell_Simple_Shoot");

            var controller = ResetController();
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Grounded",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });
            controller.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Pose", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(idle, 0.0f);
            tree.AddChild(walk, 0.5f);
            tree.AddChild(sprint, 1.0f);

            AnimatorState AddState(string name, Motion motion, Vector3 pos, bool ikOnFeet = true)
            {
                var state = sm.AddState(name, pos);
                state.motion = motion;
                // WHY: Baked HSR Standby clips contain muscle curves without Foot IK goal tracks; Foot IK folds knees up.
                state.iKOnFeet = ikOnFeet;
                state.writeDefaultValues = false;
                return state;
            }

            var locomotion = AddState("Locomotion", tree, new Vector3(300f, 40f), ikOnFeet: false);
            sm.defaultState = locomotion;
            // WHY: Overrides replace every occurrence of a clip, so the viewer needs an independent idle key.
            var neutral = UnityEngine.Object.Instantiate(idle);
            neutral.name = "NeutralIdle";
            AssetDatabase.AddObjectToAsset(neutral, controller);
            AddState(neutral.name, neutral, new Vector3(540f, 40f));
            var sitState = AddState("Sit", sit, new Vector3(40f, 180f));
            Connect(locomotion, sitState, "Sit", AnimatorConditionMode.If);
            Connect(sitState, locomotion, "Sit", AnimatorConditionMode.IfNot);

            void AddTrigger(AnimatorState state, string trigger)
            {
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
                var enter = sm.AddAnyStateTransition(state);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = ActionFade;
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            }

            void AddAction(string name, AnimationClip clip, Vector3 pos, string alias = null)
            {
                var state = AddState(name, clip, pos);
                AddTrigger(state, name);
                if (alias != null) AddTrigger(state, alias);
                var back = state.AddTransition(locomotion);
                back.hasFixedDuration = true;
                back.duration = ReturnFade;
                back.hasExitTime = true;
                back.exitTime = Mathf.Clamp01(1f - ReturnFade / clip.length);
            }

            var jumpState = AddState("Jump", jump, new Vector3(260f, 180f));
            AddTrigger(jumpState, "Jump");
            Connect(jumpState, locomotion, "Grounded", AnimatorConditionMode.If);

            AddAction("Dash", dash, new Vector3(480f, 180f));
            AddAction("Attack1", atk1, new Vector3(40f, 280f));
            AddAction("Attack2", atk2, new Vector3(260f, 280f));
            AddAction("Attack3", atk3, new Vector3(480f, 280f));
            AddAction("SkillQ", skillQ, new Vector3(40f, 380f));
            AddAction("SkillX", skillX, new Vector3(260f, 380f), alias: "SkillW");
            AddAction("SkillE", skillE, new Vector3(480f, 380f));
            AddAction("SkillR", skillR, new Vector3(260f, 480f));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        static void Connect(AnimatorState from, AnimatorState to, string parameter, AnimatorConditionMode mode)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = ReturnFade;
            transition.AddCondition(mode, 0f, parameter);
        }

        static AnimatorController ResetController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller) return AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // WHY: Clearing layers alone leaves every previous graph embedded in the controller.
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            controller.layers = Array.Empty<AnimatorControllerLayer>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
                if (asset is AnimatorStateMachine or AnimatorState or AnimatorStateTransition or BlendTree
                    || asset is AnimationClip { name: "NeutralIdle" })
                    UnityEngine.Object.DestroyImmediate(asset, true);
            controller.AddLayer("Base Layer");
            return controller;
        }

        internal static string ClipName(string name) => name.Substring(name.LastIndexOf('|') + 1);

        internal static void ConfigureImporter(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) throw new InvalidOperationException($"Cannot import {path}.");

            if (importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || !importer.importAnimation || !importer.autoGenerateAvatarMappingIfUnspecified
                || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || (path == FbxPath && importer.animationCompression != ModelImporterAnimationCompression.Off))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                if (path == FbxPath) importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.SaveAndReimport();
                importer = (ModelImporter)AssetImporter.GetAtPath(path);
            }

            var clips = importer.clipAnimations;
            bool changed = clips.Length == 0;
            if (changed) clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                string name = ClipName(clip.name);
                bool loop = name.EndsWith("_Loop", StringComparison.Ordinal) || name == "Sword_Idle";
                if (clip.name == name && clip.loopTime == loop && clip.lockRootRotation
                    && clip.lockRootHeightY && clip.lockRootPositionXZ && clip.keepOriginalOrientation
                    && clip.keepOriginalPositionY && clip.keepOriginalPositionXZ) continue;
                changed = true;
                clip.name = name;
                clip.loopTime = loop;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            if (!changed) return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }
}
