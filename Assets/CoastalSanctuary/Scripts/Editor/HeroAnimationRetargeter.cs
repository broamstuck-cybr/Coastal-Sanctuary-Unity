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
        const string VersionTag = "v13b_genshin_poise";
        const float Fade = 0.14f;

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
            4.2f, 1.05f, 0.66f, 0.78f, 4.0f,
            0.54f, 0.58f, 0.72f,
            0.96f, 1.08f, 1.24f, 1.72f
        };

        // Indices 0..19: core humanoid bones (always required)
        static readonly string[] Bones =
        {
            "C_Hips", "C_Spine", "C_Chest",
            "C_UpperChest", "C_Neck", "C_Head",
            "L_Shoulder", "L_UpperArm", "L_LowerArm",
            "L_Hand", "L_UpperLeg", "L_LowerLeg", "L_Foot",
            "R_Shoulder", "R_UpperArm", "R_LowerArm",
            "R_Hand", "R_UpperLeg", "R_LowerLeg", "R_Foot"
        };

        // Optional toes + fingers (curled per-rig when present; eliminates flat paddle hands)
        static readonly string[] FingerNames =
        {
            "Thumb1", "Thumb2",
            "Index1", "Index2", "Index3",
            "Middle1", "Middle2", "Middle3",
            "Ring1", "Ring2", "Ring3",
            "Little1", "Little2", "Little3"
        };

        sealed class Rig
        {
            public readonly Transform[] joints;
            public readonly string[] paths;
            public readonly Quaternion[] basis;
            public readonly Transform leftToe, rightToe;
            public readonly string leftToePath, rightToePath;
            public readonly Quaternion leftToeBasis, rightToeBasis;
            public readonly Transform[] leftFingers = new Transform[FingerNames.Length];
            public readonly Transform[] rightFingers = new Transform[FingerNames.Length];
            public readonly string[] leftFingerPaths = new string[FingerNames.Length];
            public readonly string[] rightFingerPaths = new string[FingerNames.Length];
            public readonly Quaternion[] leftFingerBasis = new Quaternion[FingerNames.Length];
            public readonly Quaternion[] rightFingerBasis = new Quaternion[FingerNames.Length];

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

                Transform Find(string n) => all.FirstOrDefault(t => t.name == "J_Bip_" + n);

                leftToe = Find("L_ToeBase");
                if (leftToe)
                {
                    leftToePath = AnimationUtility.CalculateTransformPath(leftToe, model.transform);
                    leftToeBasis = Quaternion.Inverse(leftToe.rotation) * frame;
                }

                rightToe = Find("R_ToeBase");
                if (rightToe)
                {
                    rightToePath = AnimationUtility.CalculateTransformPath(rightToe, model.transform);
                    rightToeBasis = Quaternion.Inverse(rightToe.rotation) * frame;
                }

                for (int f = 0; f < FingerNames.Length; f++)
                {
                    var lf = Find("L_" + FingerNames[f]);
                    if (lf)
                    {
                        leftFingers[f] = lf;
                        leftFingerPaths[f] = AnimationUtility.CalculateTransformPath(lf, model.transform);
                        leftFingerBasis[f] = Quaternion.Inverse(lf.rotation) * frame;
                    }
                    var rf = Find("R_" + FingerNames[f]);
                    if (rf)
                    {
                        rightFingers[f] = rf;
                        rightFingerPaths[f] = AnimationUtility.CalculateTransformPath(rf, model.transform);
                        rightFingerBasis[f] = Quaternion.Inverse(rf.rotation) * frame;
                    }
                }
            }
        }

        [MenuItem("Tools/Coastal Sanctuary/Build Hero Controller")]
        static void Build()
        {
            Selection.activeObject = BuildOrLoadController(true);
        }

        [MenuItem("Tools/Coastal Sanctuary/Animate Selected Heroes")]
        static void Bind()
        {
            RuntimeAnimatorController generic = null;
            var humanoid = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                HumanoidAnimationControllerBuilder.ControllerPath);

            foreach (var model in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(model))
                    continue;

                var a = model.GetComponent<Animator>();
                RuntimeAnimatorController controller;
                // WHY: Clearing a Humanoid avatar loses foot IK and the bone map used by HeroVisualUpgrader.
                if (a && a.avatar && a.avatar.isHuman)
                {
                    if (!a.avatar.isValid || !humanoid)
                    {
                        Debug.LogWarning("Missing valid avatar or Humanoid controller for " + model.name, model);
                        continue;
                    }
                    controller = humanoid;
                }
                else
                {
                    var rig = new Rig(model);
                    controller = generic ??= BuildOrLoadController(false);
                    if (!controller.animationClips.Any(c =>
                        AnimationUtility.GetCurveBindings(c)
                            .Any(b => b.path == rig.paths[0])))
                    {
                        throw new InvalidOperationException(
                            "Select the imported hero root: " + model.name);
                    }
                    if (!a) a = Undo.AddComponent<Animator>(model);
                }

                Undo.RecordObject(a, "Bind hero animations");
                a.applyRootMotion = false;
                a.runtimeAnimatorController = controller;

                PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            }
        }

        public static RuntimeAnimatorController BuildOrLoadController(bool forceRebuild = false)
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

            bool versionMatches = existing
                && existing.parameters.Any(p => p.name == VersionTag);

            if (!forceRebuild && existing && versionMatches && Moves.All(n =>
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

            // Version marker parameter so future builds know v13 fluid clips are baked
            controller.AddParameter(
                VersionTag, AnimatorControllerParameterType.Bool);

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
                if (string.IsNullOrEmpty(path) || !seen.Add(path + ":" + property))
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

                // Toes (natural push-off & planted contact)
                if (rig.leftToe)
                {
                    Quaternion rest = rig.leftToe.localRotation;
                    Quaternion basis = rig.leftToeBasis;
                    Write(rig.leftToePath, "m_LocalRotation", 4, k =>
                    {
                        var delta = basis * Quaternion.Euler(poses[k][21]) * Quaternion.Inverse(basis);
                        var q = rest * delta;
                        return new Vector4(q.x, q.y, q.z, q.w);
                    });
                }

                if (rig.rightToe)
                {
                    Quaternion rest = rig.rightToe.localRotation;
                    Quaternion basis = rig.rightToeBasis;
                    Write(rig.rightToePath, "m_LocalRotation", 4, k =>
                    {
                        var delta = basis * Quaternion.Euler(poses[k][22]) * Quaternion.Inverse(basis);
                        var q = rest * delta;
                        return new Vector4(q.x, q.y, q.z, q.w);
                    });
                }

                // Graceful Genshin-style finger curls (replaces stiff flat paddle hands!)
                bool gripRight = move >= 5;
                for (int f = 0; f < FingerNames.Length; f++)
                {
                    if (rig.leftFingers[f])
                    {
                        Quaternion rest = rig.leftFingers[f].localRotation;
                        Quaternion basis = rig.leftFingerBasis[f];
                        Vector3 euler = FingerEuler(-1f, f, move, false);
                        Write(rig.leftFingerPaths[f], "m_LocalRotation", 4, k =>
                        {
                            float breathe = Sin(2f * PI * k / count) * 3.5f;
                            var e = euler + new Vector3(0f, 0f, -breathe);
                            var q = rest * (basis * Quaternion.Euler(e) * Quaternion.Inverse(basis));
                            return new Vector4(q.x, q.y, q.z, q.w);
                        });
                    }
                    if (rig.rightFingers[f])
                    {
                        Quaternion rest = rig.rightFingers[f].localRotation;
                        Quaternion basis = rig.rightFingerBasis[f];
                        Vector3 euler = FingerEuler(1f, f, move, gripRight);
                        Write(rig.rightFingerPaths[f], "m_LocalRotation", 4, k =>
                        {
                            float breathe = Sin(2f * PI * k / count + 0.4f) * (gripRight ? 1.5f : 3.5f);
                            var e = euler + new Vector3(0f, 0f, breathe);
                            var q = rest * (basis * Quaternion.Euler(e) * Quaternion.Inverse(basis));
                            return new Vector4(q.x, q.y, q.z, q.w);
                        });
                    }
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

        // Soft asymmetrical Anime/Genshin hand poise (or weapon grip during attacks/skills)
        static Vector3 FingerEuler(float side, int index, int move, bool grip)
        {
            float curl = 0f;
            float splay = 0f;
            if (grip)
            {
                curl = index switch
                {
                    0 => 22f, 1 => 34f,
                    2 => 58f, 3 => 66f, 4 => 42f,
                    5 => 64f, 6 => 72f, 7 => 46f,
                    8 => 68f, 9 => 74f, 10 => 48f,
                    _ => 72f
                };
            }
            else if (move == 2)
            {
                curl = index switch
                {
                    0 => 14f, 1 => 18f,
                    2 => 26f, 3 => 34f, 4 => 22f,
                    5 => 32f, 6 => 40f, 7 => 26f,
                    8 => 38f, 9 => 44f, 10 => 28f,
                    _ => 42f
                };
            }
            else
            {
                // Elegant tapered Genshin resting hand: index relaxed, pinky softly curled
                curl = index switch
                {
                    0 => 12f, 1 => 16f,
                    2 => 14f, 3 => 20f, 4 => 14f,
                    5 => 24f, 6 => 28f, 7 => 18f,
                    8 => 32f, 9 => 34f, 10 => 22f,
                    _ => 38f
                };
                splay = index == 2 ? -4f : index == 11 ? 4f : 0f;
            }
            // In our canonical basis frame, curling fingers bends toward palm around Z (left: -, right: +)
            return new Vector3(0f, side * splay, side * curl);
        }

        // Indices: 0..19 = Bones, 20 = Hip offset, 21 = L_ToeBase, 22 = R_ToeBase
        static Vector3[] Pose(int m, float t)
        {
            var p = new Vector3[23];

            float phase = 2f * PI * t;
            float wave = Sin(phase);
            float breath = Cos(phase);
            float lagWave = Sin(phase - 0.45f);
            float wristWave = Sin(phase - 0.85f);

            bool idle = m == 0;
            bool walk = m == 1;
            bool run = m == 2;
            bool gait = run || walk;
            bool jump = m == 3;
            bool sit = m == 4;

            float air = jump ? Sin(PI * t) : 0f;

            float Ease(float a, float b) =>
                SmoothStep(0f, 1f, InverseLerp(a, b, t));

            // Snappier Genshin combat timing: deliberate anticipation -> explosive release -> wide hold -> soft recovery
            float wind = 0f;
            float hit = 0f;
            if (m >= 5)
            {
                float wIn = Ease(0f, 0.24f);
                float wOut = Ease(0.24f, 0.42f);
                wind = Pow(wIn, 1.35f) * (1f - wOut);

                float hIn = Ease(0.22f, 0.40f);
                float hOut = Ease(0.62f, 1f);
                hit = Pow(hIn, 0.65f) * (1f - hOut);
            }

            float power = wind + hit;
            float turn = 0f;
            float reach = 0f;
            float raise = 0f;
            float spread = 0f;
            float lift = 0f;
            float lean = run ? 18f : walk ? 5.5f : sit ? 4f : 2.5f;

            switch (m)
            {
                case 5: // Attack1: crisp diagonal slash + counter-balance off-arm
                    turn = 52f * wind - 68f * hit;
                    raise = 112f * wind + 46f * hit;
                    reach = 66f * hit;
                    spread = 24f * wind + 14f * hit;
                    break;

                case 6: // Attack2: fluid rising backhand arc
                    turn = -56f * wind + 74f * hit;
                    raise = 48f * wind + 108f * hit;
                    reach = 60f * wind;
                    spread = 48f * hit;
                    break;

                case 7: // Attack3: sweeping lunge finisher with airborne crescent
                    turn = 38f * wind - 42f * hit;
                    raise = 18f * wind + 92f * hit;
                    lift = 0.08f * hit;
                    lean += 22f * hit;
                    spread = 26f * hit;
                    break;

                case 8: // SkillQ: graceful spinning starlight cast
                    turn = 48f * wind - 34f * hit;
                    spread = 64f * power;
                    raise = 34f * wind + 82f * hit;
                    lift = 0.05f * wind;
                    p[0].y = -360f * Ease(0.16f, 0.78f);
                    break;

                case 9: // SkillX: poised piercing lance thrust
                    lean += 20f * wind - 12f * hit;
                    raise = 136f * hit;
                    lift = 0.18f * hit;
                    break;

                case 10: // SkillE: levitating sanctuary halo invocation
                    lift = 0.34f * wind;
                    raise = 138f * wind + 44f * hit;
                    spread = 40f * wind;
                    lean += 36f * hit;
                    break;

                case 11: // SkillR: celestial ultimate rise & heroic release
                    lift = 0.18f * power;
                    raise = 132f * wind + 88f * hit;
                    spread = 46f * wind;
                    lean += -18f * wind + 11f * hit;
                    break;
            }

            if (idle)
            {
                // Iconic Genshin female contrapposto S-curve idle (zero robotic symmetry!)
                float b = breath;
                p[20] = new Vector3(
                    0.024f + 0.006f * wave,
                    -0.018f + 0.007f * b,
                    0.0f);

                p[0] = new Vector3(2.2f, -6.5f + 1.6f * wave, -3.8f + 0.9f * wave);
                p[1] = new Vector3(1.4f - 0.8f * b, 2.8f - 0.8f * wave, 2.2f - 0.5f * wave);
                p[2] = new Vector3(-1.2f - 2.2f * b, 3.6f - 0.8f * wave, 2.0f - 0.5f * wave);
                p[3] = new Vector3(-0.6f - 1.4f * b, 2.0f, 1.0f);
                p[4] = new Vector3(-1.2f + 0.8f * b, -1.6f, -1.1f);
                p[5] = new Vector3(-2.4f + 1.5f * b, -1.2f + 2.1f * lagWave, -2.0f - 0.8f * wave);

                // Right leg bears weight (straighter, grounded)
                p[17] = new Vector3(-2.5f, 3.0f, 2.2f);
                p[18] = new Vector3(4.5f, 0f, 0f);
                p[19] = new Vector3(-2.0f, 0f, -2.0f);
                p[22] = new Vector3(0f, 0f, 0f);

                // Left leg relaxed slightly forward & outward (staggered silhouette)
                p[10] = new Vector3(-11.5f, -10.0f, -4.2f);
                p[11] = new Vector3(18.5f, 0f, 0f);
                p[12] = new Vector3(-7.0f, 4.0f, 3.2f);
                p[21] = new Vector3(-1.5f, 0f, 0f);

                // Arms relaxed softly down along sides, slightly forward & clear of waist skirt wings (serene Genshin poise!)
                // Note: In our canonical rig basis, +Z on L_UpperArm drops arm down toward hip; elbow Y curls forearm inward/forward.
                // Left arm: softly dropped beside hip, gentle inward elbow drape, palm facing inward toward thigh
                p[6] = new Vector3(0f, -1.5f, 10f - 1.0f * b);
                p[7] = new Vector3(-6f - 1.5f * lagWave, 8f, 60f + 1.5f * b);
                p[8] = new Vector3(0f, -18f - 2.5f * wristWave, -10f);
                p[9] = new Vector3(3f * wristWave, -12f, 8f - 2f * wristWave);

                // Right arm: poised slightly forward balancing Astrolabe clear of dress edge, palm inward
                p[13] = new Vector3(0f, 1.5f, -9f + 1.0f * b);
                p[14] = new Vector3(-11f + 1.4f * lagWave, -8f, -62f - 1.4f * b);
                p[15] = new Vector3(0f, 22f + 2.2f * wristWave, 10f);
                p[16] = new Vector3(-2f * wristWave, 12f, -8f + 2f * wristWave);
                return p;
            }

            float sway = sit ? 0.2f * wave : gait ? breath : wave;
            float twist = gait
                ? (run ? 14f : 9f) * wave
                : 2f * wave;

            p[20] = new Vector3(
                0.018f * sway,
                sit
                    ? -0.38f
                    : gait
                        ? (run ? 0.045f : 0.021f) * Cos(2f * phase) - 0.022f
                        : lift - 0.046f * wind
                            - (m == 10 ? 0.14f : 0.03f) * hit,
                m == 7 ? 0.18f * hit : 0f);

            p[0] += new Vector3(0f, twist + 0.36f * turn, (run ? 3.2f : 2.4f) * sway);
            p[1] = new Vector3(0.42f * lean + 8f * air, -0.58f * twist + 0.24f * turn, -1.2f * sway);
            p[2] = new Vector3(0.35f * lean - 1.5f * breath, -0.82f * twist + 0.28f * turn, -1.5f * sway);
            p[3] = new Vector3(0.20f * lean - breath, -0.45f * twist + 0.12f * turn, 0.5f * sway);
            p[4] = new Vector3(-0.24f * lean, -0.22f * turn, 0f);
            p[5] = new Vector3(-0.36f * lean + 1.6f * breath, 3f * lagWave - 0.25f * turn, -1.4f * sway);

            for (int s = -1; s <= 1; s += 2)
            {
                int j = s < 0 ? 6 : 13;

                float stride = s * wave;
                float swing = gait ? Max(0f, s * breath) : 0f;
                float pushOff = gait ? Max(0f, -s * wave) : 0f;

                float knee = sit
                    ? 92f
                    : gait
                        ? 8f + (run ? 86f : 48f) * swing * swing
                        : 6f + 2f * s * sway
                            + (s > 0 ? 102f : 64f) * air
                            + 30f * wind + 18f * hit;

                if (m == 10)
                    knee += 42f * hit;

                float thigh = sit
                    ? -91f
                    : -0.50f * knee
                        - stride * (run ? 50f : gait ? 29f : 1f)
                        - (s > 0 ? 28f : 2f) * air
                        - s * (m == 7 ? 38f : 14f) * hit;

                p[j + 4] = new Vector3(
                    thigh,
                    s * (sit ? 1f : 4f),
                    s * (sit ? -3f : 2.5f + 9f * power));

                p[j + 5].x = knee;

                p[j + 6].x =
                    -thigh - knee
                    + (run ? 42f : 24f) * swing
                    + 22f * air;

                // Toe push-off bend during walk/run/jump
                p[s < 0 ? 21 : 22].x = gait
                    ? -(run ? 34f : 22f) * pushOff
                    : -14f * air;

                float weight = s > 0 || m >= 10 ? 1f : 0.45f;

                float forward = sit
                    ? 10f
                    : -4f
                        - (run ? 56f : gait ? 26f : 2f) * stride
                        + 58f * air
                        + raise * weight;

                float down = sit
                    ? 84f
                    : 58f + 2f * breath
                        - 46f * air
                        - spread * weight;

                // ANATOMICAL CLAVICLE-ARM SHARING (eliminates shoulder/armpit/sleeve pinching!)
                // Total elevation lift splits ~32% to Shoulder (clavicle) and ~68% to UpperArm
                float elev = Max(0f, forward) + Max(0f, 58f - down) * 0.65f;
                float clavicleShare = Clamp(elev * 0.28f, 0f, 32f);
                float upperArmDown = Max(down - clavicleShare * 0.55f, 8f);
                float humeralTwist = Clamp((forward - 55f) * 0.35f, -18f, 28f);

                float elbow = sit
                    ? 68f
                    : run
                        ? 86f + 14f * lagWave * s
                        : walk
                            ? 28f + 9f * lagWave * s
                            : 22f + 5f * stride
                                + 18f * air
                                + (m == 7 ? 76f : 34f) * wind
                                - 12f * hit;

                p[j] = new Vector3(
                    -clavicleShare * 0.35f,
                    -s * (clavicleShare * 0.22f),
                    -s * (10f - breath * 0.8f - clavicleShare * 0.65f - 6f * air));

                p[j + 1] = new Vector3(
                    -forward * 0.84f,
                    -s * (reach * weight + humeralTwist + (sit ? 32f : 0f)),
                    -s * upperArmDown);

                p[j + 2] = new Vector3(
                    0f,
                    -s * elbow,
                    -s * (sit ? 20f : 10f));

                p[j + 3] = new Vector3(
                    5f * wristWave,
                    -s * (8f + 14f * wind),
                    s * (6f + 14f * hit));
            }

            return p;
        }
    }
}
