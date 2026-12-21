using System.Collections.Generic;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    [DisallowMultipleComponent]
    public sealed class HeroSecondaryMotion : MonoBehaviour
    {
        private sealed class SpringBone
        {
            public Transform bone;
            public Vector3 angles;
            public Vector3 velocity;
            public float response;
            public float amplitude;
            public float phase;
        }

        private sealed class Limb
        {
            public Transform shoulder, upperArm, forearm, thigh, knee, foot;
            public Vector3 ankle;
            public Quaternion sole;
            public float side;

            public bool Complete => shoulder && upperArm && forearm && thigh && knee && foot;
        }

        private static readonly string[] HairTokens = { "hair", "bang", "ponytail", "twin", "braid", "strand" };
        private static readonly string[] ClothTokens = { "skirt", "silk", "chiffon", "ribbon", "cape", "sleeve", "cloth", "sash", "tail", "coat" };
        private static readonly int Locomotion = Animator.StringToHash("Locomotion");
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");

        private readonly List<SpringBone> springs = new();
        private readonly List<(Transform bone, Quaternion rotation)> offsets = new();
        private Animator animator;
        private GenshinCombatController combat;
        private Transform hips;
        private Limb left, right;
        private Vector3 lastPos, hipRest;
        private float lastYaw, guard;
        private bool movedHips;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            combat = GetComponentInParent<GenshinCombatController>();

            var bones = new Dictionary<string, Transform>();
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Transform bone in renderer.bones)
                {
                    if (!bone || bones.ContainsKey(bone.name)) continue;
                    bones.Add(bone.name, bone);
                    CacheSpring(bone);
                }
            }

            Transform Find(string name) => bones.TryGetValue("J_Bip_" + name, out var bone) ? bone : null;
            Limb Bind(string prefix, float side)
            {
                var limb = new Limb
                {
                    shoulder = Find(prefix + "Shoulder"),
                    upperArm = Find(prefix + "UpperArm"),
                    forearm = Find(prefix + "LowerArm"),
                    thigh = Find(prefix + "UpperLeg"),
                    knee = Find(prefix + "LowerLeg"),
                    foot = Find(prefix + "Foot"),
                    side = side
                };
                if (limb.Complete)
                {
                    limb.ankle = transform.InverseTransformPoint(limb.foot.position);
                    limb.sole = Quaternion.Inverse(transform.rotation) * limb.foot.rotation;
                }
                return limb;
            }

            hips = Find("C_Hips");
            left = Bind("L_", -1f);
            right = Bind("R_", 1f);
        }

        private void OnEnable()
        {
            lastPos = transform.position;
            lastYaw = transform.eulerAngles.y;
            guard = 0f;
            foreach (SpringBone spring in springs)
                spring.angles = spring.velocity = Vector3.zero;
        }

        private void CacheSpring(Transform bone)
        {
            string name = bone.name.ToLowerInvariant();
            bool hair = HasAny(name, HairTokens);
            if ((!hair && !HasAny(name, ClothTokens)) || name.EndsWith("_end")
                || name.Contains("root") || bone.GetComponent<Rigidbody>()) return;

            int depth = 0;
            Transform root = bone;
            while (root.parent && root.parent != transform
                && HasAny(root.parent.name.ToLowerInvariant(), hair ? HairTokens : ClothTokens))
            {
                root = root.parent;
                depth++;
            }

            // WHY: Adjacent gown panels share a breeze. Tips lag the waistband without multiplying the full bend at every joint.
            float lateral = transform.InverseTransformPoint(root.position).x;
            float strength = hair ? 0.65f : name.Contains("skirt") ? 0.34f : 0.52f;
            springs.Add(new SpringBone
            {
                bone = bone,
                response = (hair ? 0.17f : 0.23f) + depth * 0.035f,
                amplitude = strength / (1f + depth * 0.65f),
                phase = lateral * 2.8f - depth * 0.45f
            });
        }

        private static bool HasAny(string text, string[] tokens)
        {
            foreach (string token in tokens)
                if (text.Contains(token)) return true;
            return false;
        }

        private void Update() => RestorePose();
        private void OnDisable() => RestorePose();

        private void RestorePose()
        {
            foreach (var (bone, rotation) in offsets)
                if (bone) bone.localRotation = rotation;
            offsets.Clear();
            if (movedHips && hips) hips.localPosition = hipRest;
            movedHips = false;
        }

        private void Rotate(Transform bone, Quaternion rotation)
        {
            offsets.Add((bone, bone.localRotation));
            bone.rotation = rotation * bone.rotation;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 displacement = transform.position - lastPos;
            float yaw = transform.eulerAngles.y;
            float turn = Mathf.DeltaAngle(lastYaw, yaw);
            lastPos = transform.position;
            lastYaw = yaw;
            Vector3 velocity = dt > 0f && displacement.sqrMagnitude < 1f
                ? transform.InverseTransformDirection(displacement) / dt : Vector3.zero;
            float lag = dt > 0f && Mathf.Abs(turn) < 75f ? Mathf.Clamp(turn / dt, -320f, 320f) : 0f;

            ApplyStance(dt);

            float t = Time.time;
            float drag = Mathf.Clamp(velocity.z * 1.65f, -7f, 13f);
            float lateral = Mathf.Clamp(-velocity.x * 1.35f + lag * 0.026f, -10f, 10f);
            Quaternion frame = transform.rotation;
            Quaternion inverse = Quaternion.Inverse(frame);
            foreach (SpringBone spring in springs)
            {
                if (!spring.bone) continue;
                float wave = Mathf.Sin(t * 1.62f + spring.phase);
                Vector3 target = new Vector3(
                    drag + 1.9f * wave,
                    lag * -0.009f,
                    lateral + 2.4f * Mathf.Cos(t * 1.28f + spring.phase) + 0.8f * wave) * spring.amplitude;
                if (dt > 0f)
                    spring.angles = Vector3.SmoothDamp(spring.angles, target, ref spring.velocity,
                        spring.response, 70f, dt);

                // WHY: Silk, HairWave and Skirt joints have different local axes.
                Rotate(spring.bone, frame * Quaternion.Euler(spring.angles) * inverse);
            }
        }

        private void ApplyStance(float dt)
        {
            if (!hips || !left.Complete || !right.Complete || !animator || !animator.isActiveAndEnabled
                || !animator.runtimeAnimatorController || !animator.isInitialized) return;

            bool armed = combat && combat.ActiveMode == GameScreenMode.Play
                && (combat.WeaponVisible || (combat.BossDirector && combat.BossDirector.IsActive));
            guard = Mathf.MoveTowards(guard, armed ? 1f : 0f, dt * 4f);

            float weight = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Locomotion ? 1f : 0f;
            if (animator.IsInTransition(0))
            {
                float next = animator.GetNextAnimatorStateInfo(0).shortNameHash == Locomotion ? 1f : 0f;
                weight = Mathf.Lerp(weight, next, animator.GetAnimatorTransitionInfo(0).normalizedTime);
            }
            if (weight <= 0f || !animator.GetBool(Grounded)) return;
            weight *= 1f - Mathf.SmoothStep(0f, 1f, animator.GetFloat(Speed) * 4f);
            if (weight <= 0f) return;

            Vector3 across = transform.TransformDirection((right.ankle - left.ankle).normalized);
            Vector3 forward = Vector3.Cross(across, transform.up).normalized;
            hipRest = hips.localPosition;
            movedHips = true;
            hips.position -= transform.up * ((0.007f + guard * 0.026f) * weight);
            PoseSide(left, across, forward, weight);
            PoseSide(right, across, forward, weight);
        }

        private void PoseSide(Limb limb, Vector3 across, Vector3 forward, float weight)
        {
            float side = limb.side;
            float drop = Mathf.Lerp(side < 0f ? 3f : 1.5f, -1f, guard);
            Rotate(limb.shoulder, Quaternion.AngleAxis(-side * drop * weight, forward));
            Rotate(limb.upperArm, Quaternion.AngleAxis(-guard * (side < 0f ? 18f : 7f) * weight, across));
            Rotate(limb.forearm, Quaternion.AngleAxis(-(3f + guard * (side < 0f ? 11f : 24f)) * weight, across));

            // WHY: The generic idle clip sways the pelvis. Pin each ankle in character space while leaving the controller and attack clips untouched.
            Vector3 goal = transform.TransformPoint(limb.ankle)
                + side * (across * (0.033f + guard * 0.035f) - forward * (0.022f + guard * 0.055f));
            Vector3 upper = limb.knee.position - limb.thigh.position;
            float lower = Vector3.Distance(limb.knee.position, limb.foot.position);
            Vector3 axis = goal - limb.thigh.position;
            float reach = Mathf.Clamp(axis.magnitude, Mathf.Abs(upper.magnitude - lower) + 0.0001f,
                upper.magnitude + lower - 0.0001f);
            axis.Normalize();
            float along = (reach * reach + upper.sqrMagnitude - lower * lower) / (2f * reach);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - along * along));
            Vector3 pole = Vector3.ProjectOnPlane(forward + across * (side * 0.16f), axis).normalized;
            Vector3 thighGoal = axis * along + pole * bend;
            Quaternion thighTurn = Quaternion.FromToRotation(upper, thighGoal);
            Quaternion kneeTurn = Quaternion.FromToRotation(thighTurn * (limb.foot.position - limb.knee.position),
                axis * reach - thighGoal);
            Quaternion sole = Quaternion.AngleAxis(side * (5f + guard * 4f), transform.up)
                * transform.rotation * limb.sole;
            Quaternion footGoal = Quaternion.Slerp(limb.foot.rotation, sole, weight);
            Rotate(limb.thigh, Quaternion.Slerp(Quaternion.identity, thighTurn, weight));
            Rotate(limb.knee, Quaternion.Slerp(Quaternion.identity, kneeTurn, weight));
            Rotate(limb.foot, footGoal * Quaternion.Inverse(limb.foot.rotation));
        }
    }
}
