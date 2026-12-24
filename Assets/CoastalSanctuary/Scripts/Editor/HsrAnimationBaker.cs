using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoastalSanctuary.Runtime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoastalSanctuary.Editor
{
    public static class HsrAnimationBaker
    {
        const float FrameRate = 30f;
        static readonly string[] RootProperties =
            { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };

        public static Dictionary<string, AnimationClip> LoadClips(string fbxPath)
        {
            if (!File.Exists(fbxPath)) return new Dictionary<string, AnimationClip>();
            HumanoidAnimationControllerBuilder.ConfigureImporter(fbxPath);
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            var avatar = assets.OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"[HumanoidAnim] No valid Humanoid avatar at {fbxPath}. Skipping these clips.");
                return new Dictionary<string, AnimationClip>();
            }

            var clips = assets.OfType<AnimationClip>()
                .Where(c => c.humanMotion && c.length > 0f && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToDictionary(c => HumanoidAnimationControllerBuilder.ClipName(c.name));
            Debug.Log($"[HumanoidAnim] Valid Humanoid avatar {avatar.name}, {clips.Count} clips: {string.Join(", ", clips.Keys)}");
            return clips;
        }

        internal static void AlignRig(Transform hips, Transform left, Transform right)
        {
            // WHY: Tingyun omits Main and places Root_M directly under the scaled model node.
            if (right.position.x < left.position.x)
                hips.parent.Rotate(Vector3.up, 180f, Space.World);
        }

        public static AnimationClip BakeNativeStandby(GameObject sourcePrefab, Avatar avatar, string heroId,
            string glbAssetPath, string outputFolder)
        {
            AnimationClip Skip(string reason)
            {
                Debug.LogWarning($"[HSRStandbyBaker] SKIP {heroId}: {reason}. Using shared idle.");
                return null;
            }

            var standby = AssetDatabase.LoadAllAssetsAtPath(glbAssetPath).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.Contains("Standby", StringComparison.OrdinalIgnoreCase)
                    && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase));
            if (!standby) return Skip("no embedded Standby");
            if (!sourcePrefab || !avatar || !avatar.isValid || !avatar.isHuman)
                return Skip("invalid prefab or Humanoid avatar");
            if (!float.IsFinite(standby.length) || standby.length <= 0f) return Skip("invalid clip length");

            var sampleObj = Object.Instantiate(sourcePrefab, Vector3.zero, Quaternion.identity);
            AnimationClip clip = null;
            HumanPoseHandler handler = null;
            try
            {
                sampleObj.name = heroId;
                sampleObj.name = heroId;
                sampleObj.hideFlags = HideFlags.HideAndDontSave;
                foreach (var legacy in sampleObj.GetComponentsInChildren<Animation>(true))
                    Object.DestroyImmediate(legacy);
                sampleObj.SetActive(true);
                var bones = sampleObj.GetComponentsInChildren<Transform>(true);
                var hips = Array.Find(bones, t => t.name == "Root_M");
                var left = Array.Find(bones, t => t.name == "Hip_L");
                var right = Array.Find(bones, t => t.name == "Hip_R");
                if (!hips || !hips.parent || !left || !right) return Skip("missing hips");
                AlignRig(hips, left, right);

                if (!sampleObj.TryGetComponent<Animator>(out var animator)) animator = sampleObj.AddComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.avatar = avatar;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                clip = new AnimationClip { name = heroId + "_Standby", frameRate = FrameRate };
                try
                {
                    handler = new HumanPoseHandler(avatar, sampleObj.transform);
                    string error = SampleStandby(standby, sampleObj, hips, left, right, handler, clip, heroId);
                    if (error != null) return Skip(error);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or UnityException)
                {
                    return Skip(ex.Message);
                }

                string path = $"{outputFolder}/{clip.name}.anim";
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (!saved)
                {
                    AssetDatabase.CreateAsset(clip, path);
                    return clip;
                }
                EditorUtility.CopySerialized(clip, saved);
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssetIfDirty(saved);
                return saved;
            }
            finally
            {
                handler?.Dispose();
                Object.DestroyImmediate(sampleObj);
                if (clip && !AssetDatabase.Contains(clip)) Object.DestroyImmediate(clip);
            }
        }

        static string SampleStandby(AnimationClip source, GameObject sampleObj, Transform hips, Transform left,
            Transform right, HumanPoseHandler handler, AnimationClip clip, string heroId)
        {
            int muscles = HumanTrait.MuscleCount;
            var names = HumanTrait.MuscleName;
            var bindings = new EditorCurveBinding[RootProperties.Length + muscles];
            var curves = new AnimationCurve[bindings.Length];
            for (int k = 0; k < bindings.Length; k++)
            {
                string property = k < RootProperties.Length ? RootProperties[k] : MuscleProperty(names[k - RootProperties.Length]);
                bindings[k] = EditorCurveBinding.FloatCurve("", typeof(Animator), property);
                curves[k] = new AnimationCurve();
            }

            var pose = new HumanPose { muscles = new float[muscles] };
            var low = new float[muscles];
            var high = new float[muscles];
            float minBodyY = float.PositiveInfinity, maxBodyY = float.NegativeInfinity, maxMuscleSpread = 0f;
            var prevRot = Quaternion.identity;
            var correction = Quaternion.identity;
            int frameCount = Mathf.Max(2, Mathf.CeilToInt(source.length * FrameRate));
            for (int i = 0; i <= frameCount; i++)
            {
                float time = source.length * i / frameCount;
                source.SampleAnimation(sampleObj, time);
                handler.GetHumanPose(ref pose);
                if (i == 0)
                {
                    // WHY: Root_M's local Z need not be the character's anatomical forward axis.
                    var forward = Vector3.Cross(right.position - left.position, Vector3.up).normalized;
                    float hipDot = Vector3.Dot(forward, Vector3.forward);
                    float rootDot = Vector3.Dot(pose.bodyRotation * Vector3.forward, Vector3.forward);
                    if (rootDot < 0f) correction = Quaternion.AngleAxis(180f, Vector3.up);
                    Debug.Log($"[HSRStandbyBaker] {heroId} frame 0 hipForwardDot={hipDot:F3} " +
                        $"Root_M.forward.z={hips.forward.z:F3} RootQ.forward.z={rootDot:F3} flip={rootDot < 0f}");
                }

                Vector3 p = correction * pose.bodyPosition;
                Quaternion q = correction * pose.bodyRotation;
                float norm = Quaternion.Dot(q, q);
                if (!float.IsFinite(p.sqrMagnitude) || !float.IsFinite(norm) || norm < 0.001f)
                    return $"invalid root at frame {i}";
                if (i > 0 && Quaternion.Dot(prevRot, q) < 0f)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prevRot = q;
                minBodyY = Mathf.Min(minBodyY, p.y);
                maxBodyY = Mathf.Max(maxBodyY, p.y);
                for (int d = 0; d < 3; d++) curves[d].AddKey(time, p[d]);
                for (int d = 0; d < 4; d++) curves[d + 3].AddKey(time, q[d]);
                for (int m = 0; m < muscles; m++)
                {
                    float value = pose.muscles[m];
                    if (!float.IsFinite(value)) return $"invalid {names[m]} at frame {i}";
                    low[m] = i == 0 ? value : Mathf.Min(low[m], value);
                    high[m] = i == 0 ? value : Mathf.Max(high[m], value);
                    maxMuscleSpread = Mathf.Max(maxMuscleSpread, high[m] - low[m]);
                    curves[m + RootProperties.Length].AddKey(time, value);
                }
            }

            string metrics = $"minBodyY={minBodyY:F4}, maxBodyY={maxBodyY:F4}, maxMuscleSpread={maxMuscleSpread:F4}";
            if (minBodyY < 0.25f || maxBodyY > 1.85f || maxMuscleSpread <= 0.01f) return metrics;
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = source.length;
            settings.loopTime = true;
            settings.loopBlend = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (!clip.humanMotion || clip.length < 0.4f)
                return $"{metrics}, humanMotion={clip.humanMotion}, length={clip.length:F3}";
            Debug.Log($"[HSRStandbyBaker] {heroId} {metrics}");
            return null;
        }

        static string MuscleProperty(string name)
        {
            // WHY: Animator finger curves use LeftHand.Thumb.1 instead of HumanTrait's Left Thumb 1.
            if (!name.EndsWith(" Stretched", StringComparison.Ordinal) && !name.EndsWith(" Spread", StringComparison.Ordinal))
                return name;
            var words = name.Split(' ');
            if (words.Length == 4) return $"{words[0]}Hand.{words[1]}.{words[2]} {words[3]}";
            return words.Length == 3 ? $"{words[0]}Hand.{words[1]} {words[2]}" : name;
        }

        public static AnimatorOverrideController BuildHeroOverrideController(string heroId, HeroArchetype archetype,
            RuntimeAnimatorController baseController, AnimationClip bakedStandby,
            Dictionary<string, AnimationClip> genshinClips, Dictionary<string, AnimationClip> quaterniusClips,
            string outputFolder)
        {
            string name = heroId + "_Override";
            string path = $"{outputFolder}/{name}.overrideController";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (!controller) controller = new AnimatorOverrideController(baseController) { name = name };
            else controller.runtimeAnimatorController = baseController;

            AnimationClip Replacement(string key)
            {
                if (key is "Genshin_Idle_Loop" or "Idle_Loop") return bakedStandby;
                string target = (archetype, key) switch
                {
                    (HeroArchetype.Swordmaster, "Genshin_Attack2") => "Sword_Attack",
                    (HeroArchetype.Assassin, "Genshin_Attack1") => "Genshin_Attack2",
                    (HeroArchetype.Assassin, "Genshin_Attack2") => "Genshin_Attack1",
                    (HeroArchetype.Assassin, "Genshin_Attack3") => "Sword_Attack",
                    (HeroArchetype.Assassin, "Genshin_SkillX") => "Genshin_Attack3",
                    (HeroArchetype.Brawler, "Genshin_Walk_Loop") => "Jog_Fwd_Loop",
                    (HeroArchetype.Brawler, "Genshin_Attack1") => "Punch_Jab",
                    (HeroArchetype.Brawler, "Genshin_Attack2" or "Genshin_SkillQ") => "Punch_Cross",
                    (HeroArchetype.Brawler, "Genshin_SkillX") => "Roll",
                    (HeroArchetype.Arcane, "Genshin_Walk_Loop") => "Walk_Formal_Loop",
                    (HeroArchetype.Arcane, "Genshin_Attack1" or "Genshin_SkillQ") => "Spell_Simple_Shoot",
                    (HeroArchetype.Arcane, "Genshin_Attack2") => "Spell_Simple_Enter",
                    (HeroArchetype.Arcane, "Genshin_Attack3") => "Genshin_SkillQ",
                    (HeroArchetype.Arcane, "Genshin_SkillX") => "Spell_Simple_Exit",
                    (HeroArchetype.Brawler or HeroArchetype.Arcane, "Genshin_SkillE") => "Spell_Simple_Enter",
                    _ => null
                };
                if (target == null) return null;
                if (!genshinClips.TryGetValue(target, out var clip)) quaterniusClips.TryGetValue(target, out clip);
                return clip;
            }

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(controller.overridesCount);
            controller.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                var original = pairs[i].Key;
                var replacement = Replacement(HumanoidAnimationControllerBuilder.ClipName(original.name));
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(original,
                    replacement && replacement.humanMotion && replacement.length > 0f ? replacement : null);
            }
            controller.ApplyOverrides(pairs);
            if (!AssetDatabase.Contains(controller)) AssetDatabase.CreateAsset(controller, path);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }
    }
}
