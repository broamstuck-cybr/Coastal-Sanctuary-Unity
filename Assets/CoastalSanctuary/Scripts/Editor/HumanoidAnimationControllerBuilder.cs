using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CoastalSanctuary.Editor
{
    /// <summary>
    /// Imports the real CC0 Quaternius Humanoid Animation Library (FBX) as a native Unity Humanoid Avatar
    /// and builds CoastalHumanoidController.controller with real motion-captured locomotion, jumps, sitting & combat.
    /// Zero procedural Sin/Cos math baking!
    /// </summary>
    public static class HumanoidAnimationControllerBuilder
    {
        public const string FbxPath = "Assets/CoastalSanctuary/Art/Animations/HumanoidCC0/QuaterniusHumanoidAnims.fbx";
        public const string ControllerPath = "Assets/CoastalSanctuary/Art/Animations/CoastalHumanoidController.controller";
        private const float Fade = 0.14f;

        private static readonly HashSet<string> LoopClips = new(StringComparer.OrdinalIgnoreCase)
        {
            "Idle_Loop", "Walk_Loop", "Walk_Formal_Loop", "Jog_Fwd_Loop", "Sprint_Loop",
            "Jump_Loop", "Sitting_Idle_Loop", "Sword_Idle", "Spell_Simple_Idle_Loop"
        };

        public static RuntimeAnimatorController BuildOrLoad()
        {
            if (!File.Exists(FbxPath))
                throw new FileNotFoundException("Missing Humanoid animation FBX: " + FbxPath);

            ConfigureImporter();

            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToList();

            Debug.Log($"[HumanoidAnim] Loaded {clips.Count} clips from {FbxPath}: " +
                      string.Join(", ", clips.Select(c => c.name)));

            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning("[HumanoidAnim] FBX Avatar mapping check: " +
                                 (avatar == null ? "NULL" : $"valid={avatar.isValid}, human={avatar.isHuman}"));
            }
            else
            {
                Debug.Log("[HumanoidAnim] Native Unity Humanoid Avatar VALID: " + avatar.name);
            }

            AnimationClip Find(params string[] names)
            {
                foreach (var n in names)
                {
                    var exact = clips.FirstOrDefault(c => c.name.Equals(n, StringComparison.OrdinalIgnoreCase));
                    if (exact) return exact;
                    var partial = clips.FirstOrDefault(c => c.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (partial) return partial;
                }
                return clips.FirstOrDefault();
            }

            var idle = Find("Idle_Loop", "Idle");
            var walk = Find("Walk_Loop", "Walk_Formal_Loop", "Walk");
            var jog = Find("Jog_Fwd_Loop", "Sprint_Loop", "Walk");
            var sprint = Find("Sprint_Loop", "Jog_Fwd_Loop");
            var jump = Find("Jump_Loop", "Jump_Start");
            var sit = Find("Sitting_Idle_Loop", "Idle_Loop");
            var dash = Find("Roll", "Sprint_Loop");
            var atk1 = Find("Sword_Attack", "Punch_Cross");
            var atk2 = Find("Punch_Cross", "Sword_Attack");
            var atk3 = Find("Punch_Jab", "Sword_Attack");
            var skillQ = Find("Spell_Simple_Shoot", "Sword_Attack");
            var skillE = Find("Spell_Simple_Enter", "Spell_Simple_Idle_Loop");
            var skillR = Find("Spell_Simple_Shoot", "Sword_Attack");

            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var controller = existing ? existing : AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            controller.layers = Array.Empty<AnimatorControllerLayer>();
            controller.AddLayer("Base Layer");

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Grounded",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });
            controller.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Pose", AnimatorControllerParameterType.Int);

            var sm = controller.layers[0].stateMachine;
            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            if (idle) tree.AddChild(idle, 0.0f);
            if (walk) tree.AddChild(walk, 0.45f);
            if (jog) tree.AddChild(jog, 0.85f);
            if (sprint) tree.AddChild(sprint, 1.25f);

            var locomotion = sm.AddState("Locomotion", new Vector3(300f, 40f));
            locomotion.motion = tree;
            locomotion.iKOnFeet = true;
            locomotion.writeDefaultValues = false;
            sm.defaultState = locomotion;

            void AddTriggerState(string name, AnimationClip clip, Vector3 pos, bool waitGrounded = false, string alias = null)
            {
                if (!clip) return;
                var state = sm.AddState(name, pos);
                state.motion = clip;
                state.iKOnFeet = true;
                state.writeDefaultValues = false;

                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
                var enter = sm.AddAnyStateTransition(state);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = Fade;
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0f, name);

                if (!string.IsNullOrEmpty(alias))
                {
                    controller.AddParameter(alias, AnimatorControllerParameterType.Trigger);
                    var enterAlias = sm.AddAnyStateTransition(state);
                    enterAlias.hasExitTime = false;
                    enterAlias.hasFixedDuration = true;
                    enterAlias.duration = Fade;
                    enterAlias.canTransitionToSelf = false;
                    enterAlias.AddCondition(AnimatorConditionMode.If, 0f, alias);
                }

                var back = state.AddTransition(locomotion);
                back.hasFixedDuration = true;
                back.duration = Fade;
                if (waitGrounded)
                {
                    back.hasExitTime = false;
                    back.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
                }
                else
                {
                    back.hasExitTime = true;
                    float len = Mathf.Max(0.25f, clip.length);
                    back.exitTime = Mathf.Clamp01((len - Fade) / len);
                }
            }

            // Sit toggle state
            if (sit)
            {
                var sitState = sm.AddState("Sit", new Vector3(40f, 180f));
                sitState.motion = sit;
                sitState.iKOnFeet = true;
                sitState.writeDefaultValues = false;
                var sEnter = locomotion.AddTransition(sitState);
                sEnter.hasExitTime = false; sEnter.hasFixedDuration = true; sEnter.duration = Fade;
                sEnter.AddCondition(AnimatorConditionMode.If, 0f, "Sit");
                var sBack = sitState.AddTransition(locomotion);
                sBack.hasExitTime = false; sBack.hasFixedDuration = true; sBack.duration = Fade;
                sBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sit");
            }

            AddTriggerState("Jump", jump, new Vector3(260f, 180f), waitGrounded: true);
            AddTriggerState("Dash", dash, new Vector3(480f, 180f));
            AddTriggerState("Attack1", atk1, new Vector3(40f, 280f));
            AddTriggerState("Attack2", atk2, new Vector3(260f, 280f));
            AddTriggerState("Attack3", atk3, new Vector3(480f, 280f));
            AddTriggerState("SkillQ", skillQ, new Vector3(40f, 380f));
            AddTriggerState("SkillX", atk1, new Vector3(260f, 380f), alias: "SkillW");
            AddTriggerState("SkillE", skillE, new Vector3(480f, 380f));
            AddTriggerState("SkillR", skillR, new Vector3(260f, 480f));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void ConfigureImporter()
        {
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (!importer) return;

            bool needsReimport = importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || !importer.importAnimation;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.autoGenerateAvatarMappingIfUnspecified = true;

            if (needsReimport)
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            }

            var defaults = importer.defaultClipAnimations;
            if (defaults != null && defaults.Length > 0)
            {
                var updated = new ModelImporterClipAnimation[defaults.Length];
                for (int i = 0; i < defaults.Length; i++)
                {
                    var src = defaults[i];
                    // Strip armature prefix like "Rig|" if Blender added one
                    string cleanName = src.name.Contains("|") ? src.name.Split('|').Last() : src.name;
                    bool loop = LoopClips.Any(k => cleanName.Equals(k, StringComparison.OrdinalIgnoreCase));
                    src.name = cleanName;
                    src.loopTime = loop;
                    src.lockRootRotation = true;
                    src.lockRootHeightY = true;
                    src.lockRootPositionXZ = true;
                    src.keepOriginalOrientation = true;
                    src.keepOriginalPositionY = true;
                    src.keepOriginalPositionXZ = true;
                    updated[i] = src;
                }
                importer.clipAnimations = updated;
                importer.SaveAndReimport();
            }
        }
    }
}
