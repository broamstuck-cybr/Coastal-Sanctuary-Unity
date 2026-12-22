using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        public static RuntimeAnimatorController BuildOrLoad()
        {
            var clips = new Dictionary<string, AnimationClip>();
            if (File.Exists(FbxPath))
            {
                ConfigureImporter();
                clips = LoadClips(FbxPath);
            }

            Dictionary<string, AnimationClip> fallback = null;
            AnimationClip Resolve(string name, string backup)
            {
                if (clips.TryGetValue(name, out var clip)) return clip;
                fallback ??= LoadClips(FallbackPath);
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

            AnimatorState AddState(string name, Motion motion, Vector3 pos)
            {
                var state = sm.AddState(name, pos);
                state.motion = motion;
                state.iKOnFeet = true;
                state.writeDefaultValues = false;
                return state;
            }

            var locomotion = AddState("Locomotion", tree, new Vector3(300f, 40f));
            sm.defaultState = locomotion;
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
                if (asset is AnimatorStateMachine or AnimatorState or AnimatorStateTransition or BlendTree)
                    UnityEngine.Object.DestroyImmediate(asset, true);
            controller.AddLayer("Base Layer");
            return controller;
        }

        static Dictionary<string, AnimationClip> LoadClips(string path)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            var avatar = assets.OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException($"No valid Humanoid avatar at {path}.");

            var clips = assets.OfType<AnimationClip>()
                .Where(c => c.humanMotion && c.length > 0f && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToDictionary(c => ClipName(c.name));
            Debug.Log($"[HumanoidAnim] Valid Humanoid avatar {avatar.name}, {clips.Count} clips: {string.Join(", ", clips.Keys)}");
            return clips;
        }

        static string ClipName(string name) => name.Substring(name.LastIndexOf('|') + 1);

        static void ConfigureImporter()
        {
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (!importer) throw new InvalidOperationException($"Cannot import {FbxPath}.");

            if (importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || !importer.importAnimation || !importer.autoGenerateAvatarMappingIfUnspecified
                || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.animationCompression != ModelImporterAnimationCompression.Off)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.SaveAndReimport();
                importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            }

            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = ClipName(clip.name);
                clip.loopTime = clip.name.EndsWith("_Loop", StringComparison.Ordinal);
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }
}
