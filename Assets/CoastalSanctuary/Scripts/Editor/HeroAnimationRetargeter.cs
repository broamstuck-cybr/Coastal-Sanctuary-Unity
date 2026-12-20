using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CoastalSanctuary.Editor
{
    public static class HeroAnimationRetargeter
    {
        const string Art = "Assets/CoastalSanctuary/Art/";
        const string Dir = Art + "Animations/";
        const string Output = Dir + "Retargeted/";
        const string Path = Dir + "CoastalHeroController.controller";
        const float Fade = 0.12f;

        static readonly string[] Heroes =
        {
            "Roxie.glb", "Lyra.glb", "Traveler.vrm",
            "Yuna.vrm", "Mira.vrm", "Orla.vrm"
        };

        static readonly string[] Moves =
        {
            "Idle", "Walk", "Run", "Jump", "Sit",
            "Attack1", "Attack2", "Attack3",
            "SkillQ", "SkillW", "SkillE", "SkillR"
        };

        static readonly float[] Seconds =
        {
            4f, 1f, 0.64f, 0.74f, 4f,
            0.52f, 0.56f, 0.68f,
            0.92f, 1.08f, 1.2f, 1.68f
        };

        static readonly string[] Bones =
        {
            "C_Hips", "C_Spine", "C_Chest",
            "C_UpperChest", "C_Neck", "C_Head",
            "L_Shoulder", "L_UpperArm", "L_LowerArm",
            "L_Hand", "L_UpperLeg", "L_LowerLeg", "L_Foot",
            "R_Shoulder", "R_UpperArm", "R_LowerArm",
            "R_Hand", "R_UpperLeg", "R_LowerLeg", "R_Foot"
        };

        sealed class Rig
        {
            public readonly Transform[] joints;
            public readonly string[] paths;
            public readonly Quaternion[] basis;

            public Rig(GameObject model)
            {
                var all = model.GetComponentsInChildren<Transform>(true);

                joints = Bones.Select(b =>
                    all.Single(t => t.name == "J_Bip_" + b)).ToArray();

                paths = joints.Select(t =>
                    AnimationUtility.CalculateTransformPath(
                        t, model.transform)).ToArray();

                var frame = Quaternion.LookRotation(
                    Vector3.Cross(
                        joints[17].position - joints[10].position,
                        joints[5].position - joints[0].position),
                    joints[5].position - joints[0].position);

                basis = joints.Select(t =>
                    Quaternion.Inverse(t.rotation) * frame).ToArray();
            }
        }

        [MenuItem("Tools/Coastal Sanctuary/Build Hero Controller")]
        static void Build()
        {
            Selection.activeObject = BuildOrLoadController();
        }

        [MenuItem("Tools/Coastal Sanctuary/Animate Selected Heroes")]
        static void Bind()
        {
            var controller = BuildOrLoadController();

            foreach (var model in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(model))
                    continue;

                var rig = new Rig(model);

                if (!controller.animationClips.Any(c =>
                    AnimationUtility.GetCurveBindings(c)
                        .Any(b => b.path == rig.paths[0])))
                {
                    throw new InvalidOperationException(
                        "Select the imported hero root: " + model.name);
                }

                var a = model.GetComponent<Animator>()
                    ?? Undo.AddComponent<Animator>(model);

                Undo.RecordObject(a, "Bind hero animations");

                // WHY: Humanoid avatars can discard direct transform curves.
                if (a.avatar && a.avatar.isHuman)
                    a.avatar = null;

                a.applyRootMotion = false;
                a.runtimeAnimatorController = controller;

                PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            }
        }

        public static RuntimeAnimatorController BuildOrLoadController()
        {
            var sources = new[]
            {
                "Idle", "Walk", "Run", "Jump", "Sit",
                "Skill1", "Skill2", "Skill3", "Skill4",
                "WeaponInspect"
            };

            var imported = sources.ToDictionary(
                n => n,
                n => AssetDatabase.LoadAllAssetsAtPath(Dir + n + ".glb")
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith(
                        "__preview__", StringComparison.Ordinal))
                    .OrderByDescending(c => c.length)
                    .ToArray());

            var rigs = Heroes.Select(h => new Rig(
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    Art + "Characters/" + h)
                ?? throw new InvalidOperationException(
                    "Missing hero: " + h))).ToArray();

            var existing = AssetDatabase
                .LoadAssetAtPath<AnimatorController>(Path);

            if (existing && Moves.All(n =>
                existing.animationClips.Any(c =>
                    c && AssetDatabase.GetAssetPath(c)
                        == Output + n + ".anim")))
            {
                return existing;
            }

            if (!AssetDatabase.IsValidFolder(Dir + "Retargeted"))
                AssetDatabase.CreateFolder(Dir.TrimEnd('/'), "Retargeted");

            var clips = new AnimationClip[Moves.Length];

            for (int i = 0; i < clips.Length; i++)
            {
                var path = Output + Moves[i] + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);

                if (!clip)
                    clip = new AnimationClip { name = Moves[i] };

                clip.ClearCurves();
                clip.legacy = false;
                clip.frameRate = 60f;

                float duration = Seconds[i];
                string source = i >= 8 ? "Skill" + (i - 7) : Moves[i];

                if (imported.TryGetValue(source, out var takes)
                    && takes.Length > 0
                    && takes[0].length > 0f)
                {
                    duration = Clamp(
                        takes[0].length,
                        duration * 0.9f,
                        duration * 1.1f);
                }

                Bake(clip, rigs, i, duration);

                var settings = AnimationUtility.GetAnimationClipSettings(clip);

                settings.startTime = 0f;
                settings.stopTime = duration;
                settings.loopTime = i < 3 || i == 4;

                AnimationUtility.SetAnimationClipSettings(clip, settings);

                if (!AssetDatabase.Contains(clip))
                    AssetDatabase.CreateAsset(clip, path);

                EditorUtility.SetDirty(clip);
                clips[i] = clip;
            }

            var controller = existing
                ? existing
                : AnimatorController.CreateAnimatorControllerAtPath(Path);

            if (existing)
            {
                controller.parameters = Array.Empty<AnimatorControllerParameter>();
                controller.layers = Array.Empty<AnimatorControllerLayer>();
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter(
                "Speed", AnimatorControllerParameterType.Float);

            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Grounded",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });

            controller.AddParameter(
                "Sit", AnimatorControllerParameterType.Bool);

            controller.AddParameter(
                "Pose", AnimatorControllerParameterType.Int);

            var sm = controller.layers[0].stateMachine;

            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };

            AssetDatabase.AddObjectToAsset(tree, controller);

            for (int i = 0; i < 3; i++)
                tree.AddChild(clips[i], i * 0.5f);

            var locomotion = sm.AddState(
                "Locomotion", new Vector3(310f, 40f));

            locomotion.motion = tree;
            sm.defaultState = locomotion;

            void Trigger(string name, AnimatorState state)
            {
                controller.AddParameter(
                    name, AnimatorControllerParameterType.Trigger);

                var t = sm.AddAnyStateTransition(state);

                Configure(t);
                t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.If, 0f, name);
            }

            for (int i = 3; i <= clips.Length; i++)
            {
                bool dash = i == clips.Length;

                string name = dash
                    ? "Dash"
                    : i == 9 ? "SkillX" : Moves[i];

                var state = sm.AddState(
                    name,
                    new Vector3(
                        40f + (i % 3) * 270f,
                        170f + (i - 3) / 3 * 95f));

                state.motion = clips[dash ? 2 : i];

                var back = state.AddTransition(locomotion);
                Configure(back);

                if (i == 4)
                {
                    var enter = locomotion.AddTransition(state);

                    Configure(enter);

                    enter.AddCondition(
                        AnimatorConditionMode.If, 0f, "Sit");

                    back.AddCondition(
                        AnimatorConditionMode.IfNot, 0f, "Sit");

                    continue;
                }

                Trigger(name, state);

                if (i == 9)
                    Trigger("SkillW", state);

                if (i == 3)
                {
                    back.AddCondition(
                        AnimatorConditionMode.If, 0f, "Grounded");

                    continue;
                }

                back.hasExitTime = true;
                back.exitTime = (
                    dash ? 0.18f : state.motion.averageDuration - Fade
                ) / state.motion.averageDuration;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            return controller;
        }

        static void Configure(AnimatorStateTransition t)
        {
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = Fade;
        }

        static void Bake(
            AnimationClip clip,
            Rig[] rigs,
            int move,
            float duration)
        {
            int count = CeilToInt(duration * 30f);
            var poses = new Vector3[count + 1][];

            for (int k = 0; k <= count; k++)
                poses[k] = Pose(move, (float)k / count);

            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            var seen = new HashSet<string>();

            void Write(
                string path,
                string property,
                int dimensions,
                Func<int, Vector4> sample)
            {
                if (!seen.Add(path + ":" + property))
                    return;

                var values = new Vector4[count + 1];

                for (int k = 0; k <= count; k++)
                {
                    values[k] = sample(k);

                    if (dimensions == 4
                        && k > 0
                        && Vector4.Dot(values[k - 1], values[k]) < 0f)
                    {
                        values[k] = -values[k];
                    }
                }

                for (int d = 0; d < dimensions; d++)
                {
                    var keys = new Keyframe[count + 1];

                    for (int k = 0; k <= count; k++)
                    {
                        int a = Max(0, k - 1);
                        int b = Min(count, k + 1);

                        float slope =
                            (values[b][d] - values[a][d])
                            * count / ((b - a) * duration);

                        keys[k] = new Keyframe(
                            duration * k / count,
                            values[k][d],
                            slope,
                            slope);
                    }

                    bindings.Add(EditorCurveBinding.FloatCurve(
                        path,
                        typeof(Transform),
                        property + "." + "xyzw"[d]));

                    curves.Add(new AnimationCurve(keys));
                }
            }

            foreach (var rig in rigs)
            {
                for (int j = 0; j < Bones.Length; j++)
                {
                    Quaternion rest = rig.joints[j].localRotation;
                    Quaternion basis = rig.basis[j];

                    Write(rig.paths[j], "m_LocalRotation", 4, k =>
                    {
                        var delta =
                            basis
                            * Quaternion.Euler(poses[k][j])
                            * Quaternion.Inverse(basis);

                        var q = rest * delta;

                        return new Vector4(q.x, q.y, q.z, q.w);
                    });
                }

                // WHY: Shared VRM paths have different pelvis heights but a common zero-offset Root.
                var root = rig.joints[0].parent;

                var axes =
                    Quaternion.Inverse(root.parent.rotation)
                    * rig.joints[0].rotation
                    * rig.basis[0];

                string path = rig.paths[0].Substring(
                    0, rig.paths[0].LastIndexOf('/'));

                Write(
                    path,
                    "m_LocalPosition",
                    3,
                    k => root.localPosition + axes * poses[k][20]);
            }

            AnimationUtility.SetEditorCurves(
                clip, bindings.ToArray(), curves.ToArray());

            clip.EnsureQuaternionContinuity();
        }

        static Vector3[] Pose(int m, float t)
        {
            var p = new Vector3[21];

            float phase = 2f * PI * t;
            float wave = Sin(phase);
            float breath = Cos(phase);

            bool run = m == 2;
            bool gait = run || m == 1;
            bool sit = m == 4;

            float air = m == 3 ? Sin(PI * t) : 0f;

            float Ease(float a, float b) =>
                SmoothStep(0f, 1f, InverseLerp(a, b, t));

            float wind = m >= 5
                ? Ease(0f, 0.26f) * (1f - Ease(0.26f, 0.48f))
                : 0f;

            float hit = m >= 5
                ? Ease(0.26f, 0.49f) * (1f - Ease(0.57f, 1f))
                : 0f;

            float power = wind + hit;

            float turn = 0f;
            float reach = 0f;
            float raise = 0f;
            float spread = 0f;
            float lift = 0f;

            float lean = run ? 17f : gait ? 6f : sit ? 4f : 1f;

            switch (m)
            {
                case 5:
                    turn = 48f * wind - 64f * hit;
                    raise = 124f * wind + 44f * hit;
                    reach = 62f * hit;
                    break;

                case 6:
                    turn = -54f * wind + 70f * hit;
                    raise = 52f * wind + 102f * hit;
                    reach = 58f * wind;
                    spread = 46f * hit;
                    break;

                case 7:
                    turn = 35f * wind - 36f * hit;
                    raise = 12f * wind + 80f * hit;
                    lean += 24f * hit;
                    break;

                case 8:
                    turn = 46f * wind - 30f * hit;
                    spread = 68f * power;
                    raise = 20f * hit;
                    p[0].y = -360f * Ease(0.17f, 0.79f);
                    break;

                case 9:
                    lean += 24f * wind - 14f * hit;
                    raise = 153f * hit;
                    lift = 0.23f * hit;
                    break;

                case 10:
                    lift = 0.38f * wind;
                    raise = 156f * wind + 34f * hit;
                    lean += 46f * hit;
                    break;

                case 11:
                    lift = 0.15f * power;
                    raise = 138f * wind + 92f * hit;
                    spread = 34f * wind;
                    lean += -16f * wind + 9f * hit;
                    break;
            }

            float sway = sit ? 0.2f * wave : gait ? breath : wave;

            float twist = gait
                ? (run ? 12f : 8f) * wave
                : 2f * wave;

            p[20] = new Vector3(
                0.016f * sway,
                sit
                    ? -0.38f
                    : gait
                        ? (run ? 0.041f : 0.018f)
                            * Cos(2f * phase) - 0.025f
                        : lift - 0.043f * wind
                            - (m == 10 ? 0.16f : 0.032f) * hit,
                m == 7 ? 0.16f * hit : 0f);

            p[0] += new Vector3(
                0f,
                twist + 0.36f * turn,
                2f * sway);

            p[1] = new Vector3(
                0.44f * lean + 8f * air,
                -0.6f * twist + 0.24f * turn,
                -sway);

            p[2] = new Vector3(
                0.36f * lean - 1.5f * breath,
                -0.8f * twist + 0.28f * turn,
                -1.4f * sway);

            p[3] = new Vector3(
                0.2f * lean - breath,
                -0.4f * twist + 0.12f * turn,
                0.5f * sway);

            p[4] = new Vector3(
                -0.25f * lean,
                -0.2f * turn,
                0f);

            p[5] = new Vector3(
                -0.36f * lean + 1.6f * breath,
                3f * sway - 0.25f * turn,
                -1.4f * sway);

            for (int s = -1; s <= 1; s += 2)
            {
                int j = s < 0 ? 6 : 13;

                float stride = s * wave;
                float swing = gait ? Max(0f, s * breath) : 0f;

                float knee = sit
                    ? 92f
                    : gait
                        ? 9f + (run ? 82f : 44f) * swing * swing
                        : 5f + 2f * s * sway
                            + (s > 0 ? 104f : 65f) * air
                            + 32f * wind + 20f * hit;

                if (m == 10)
                    knee += 45f * hit;

                float thigh = sit
                    ? -91f
                    : -0.52f * knee
                        - stride * (run ? 48f : gait ? 27f : 1f)
                        - (s > 0 ? 28f : 2f) * air
                        - s * (m == 7 ? 38f : 13f) * hit;

                p[j + 4] = new Vector3(
                    thigh,
                    s * (sit ? 1f : 4f),
                    s * (sit ? -3f : 2f + 9f * power));

                p[j + 5].x = knee;

                p[j + 6].x =
                    -thigh - knee
                    + (run ? 39f : 22f) * swing
                    + 23f * air;

                float weight = s > 0 || m >= 10 ? 1f : 0.42f;

                float forward = sit
                    ? 10f
                    : -6f
                        - (run ? 54f : gait ? 24f : 2f) * stride
                        + 62f * air
                        + raise * weight;

                float down = sit
                    ? 85f
                    : 64f + 2f * breath
                        - 48f * air
                        - spread * weight;

                float elbow = sit
                    ? 69f
                    : run
                        ? 83f + 12f * stride
                        : 19f + 5f * stride
                            + 17f * air
                            + (m == 7 ? 81f : 33f) * wind
                            - 14f * hit;

                p[j].z = -s * (
                    6f - breath - 9f * air - 8f * power);

                p[j + 1] = new Vector3(
                    -forward,
                    -s * (reach * weight + (sit ? 34f : 0f)),
                    -s * down);

                p[j + 2] = new Vector3(
                    0f,
                    -s * elbow,
                    -s * (sit ? 22f : 10f));

                p[j + 3] = new Vector3(
                    5f * sway,
                    -s * (6f + 12f * wind),
                    s * (4f + 16f * hit));
            }

            return p;
        }
    }
}
