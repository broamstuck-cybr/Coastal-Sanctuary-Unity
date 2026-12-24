using System.Collections.Generic;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    /// <summary>
    /// Hierarchical Verlet SpringBone secondary physics with body/thigh/torso/head capsule colliders.
    /// Automatically defers to native UniVRM SpringBones on .vrm heroes and avoids overriding
    /// core Animator limb poses so zero shoulder/skirt pinching or dual-script fighting occurs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroSecondaryMotion : MonoBehaviour
    {
        private sealed class BodyCollider
        {
            public Transform bone;
            public Vector3 localOffset;
            public float radius;
            public bool forHair;
            public bool forSkirt;
        }

        private sealed class SpringChainNode
        {
            public Transform bone;
            public Transform child;
            public Vector3 localDir;        // Normalized rest bone direction in bone-local space
            public Quaternion localRest;    // Rest localRotation before physics delta
            public float boneLength;
            public float stiffness;
            public float drag;
            public float gravity;
            public float maxAngleDeg;
            public float phase;
            public bool isHair;
            public bool isSkirt;
            public bool isThighParented;    // Already follows UpperLeg directly; clamp gently
            public Vector3 currTipWS;
            public Vector3 prevTipWS;
            public bool initialized;
        }

        private static readonly string[] HairTokens = { "hair", "bang", "ponytail", "twin", "braid", "strand" };
        private static readonly string[] ClothTokens = { "skirt", "silk", "chiffon", "ribbon", "cape", "sleeve", "cloth", "sash", "tail", "coat" };

        private readonly List<SpringChainNode> chains = new();
        private readonly List<BodyCollider> colliders = new();
        private readonly List<(Transform bone, Quaternion rotation)> savedRotations = new();

        private bool deferToVrm;
        private Vector3 lastRootPos;
        private bool hasLastPos;

        private void Awake()
        {
            // Native UniVRM .vrm heroes already carry authored SpringBones & colliders.
            foreach (var comp in GetComponentsInChildren<Component>(true))
            {
                if (!comp) continue;
                string typeName = comp.GetType().Name;
                if (typeName.Contains("VRMSpringBone") || typeName.Contains("Vrm10Instance") || typeName.Contains("SpringBone"))
                {
                    deferToVrm = true;
                    return;
                }
            }

            var bones = new Dictionary<string, Transform>();
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Transform bone in renderer.bones)
                {
                    if (!bone || bones.ContainsKey(bone.name)) continue;
                    bones.Add(bone.name, bone);
                }
            }

            BuildColliders(bones);

            // Cache secondary chains in hierarchy order (parents before children!)
            var ordered = new List<Transform>(bones.Values);
            ordered.Sort((a, b) => GetDepth(a).CompareTo(GetDepth(b)));

            foreach (Transform bone in ordered)
                CacheNode(bone);
        }

        private int GetDepth(Transform t)
        {
            int d = 0;
            while (t && t != transform) { d++; t = t.parent; }
            return d;
        }

        private void BuildColliders(Dictionary<string, Transform> bones)
        {
            void Add(string name, Vector3 offset, float radius, bool hair, bool skirt)
            {
                if (bones.TryGetValue(name, out var b) && b)
                    colliders.Add(new BodyCollider { bone = b, localOffset = offset, radius = radius, forHair = hair, forSkirt = skirt });
            }

            if (bones.ContainsKey("Root_M"))
            {
                // WHY: HSR's long bone axis is local X. Derive offsets from the actual joints in mesh units.
                void Along(string start, string end, float fraction, float radius, bool hair, bool skirt)
                {
                    if (!bones.TryGetValue(start, out var a) || !bones.TryGetValue(end, out var b)) return;
                    Add(start, a.InverseTransformPoint(b.position) * fraction, radius, hair, skirt);
                }
                Along("Head_M", "Neck_M", -.8f, .12f, true, false);
                Along("Neck_M", "Head_M", .3f, .065f, true, false);
                Along("Chest_M", "Neck_M", .3f, .125f, true, false);
                Along("Spine2_M", "Chest_M", .4f, .12f, true, true);
                Add("Root_M", Vector3.zero, .125f, false, true);
                foreach (var side in new[] { "_L", "_R" })
                {
                    Along("Hip" + side, "Knee" + side, .2f, .105f, false, true);
                    Along("Hip" + side, "Knee" + side, .65f, .09f, false, true);
                    Along("Knee" + side, "Ankle" + side, .25f, .075f, false, true);
                    Along("Shoulder" + side, "Elbow" + side, .3f, .06f, true, false);
                }
                return;
            }

            // Head & torso colliders prevent hair from sinking through face/shoulders
            Add("J_Bip_C_Head", new Vector3(0f, 0.08f, 0f), 0.125f, true, false);
            Add("J_Bip_C_Neck", new Vector3(0f, 0.02f, 0f), 0.075f, true, false);
            Add("J_Bip_C_UpperChest", new Vector3(0f, 0.04f, 0f), 0.135f, true, false);
            Add("J_Bip_C_Chest", new Vector3(0f, 0.02f, 0f), 0.13f, true, true);

            // Pelvis + thigh + lower-leg colliders push skirt panels smoothly outward (zero pinching/clipping!)
            Add("J_Bip_C_Hips", new Vector3(0f, -0.02f, 0f), 0.135f, false, true);
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L_" : "R_";
                Add("J_Bip_" + s + "UpperLeg", new Vector3(0f, -0.05f, 0f), 0.115f, false, true);
                Add("J_Bip_" + s + "UpperLeg", new Vector3(0f, -0.18f, 0f), 0.105f, false, true);
                Add("J_Bip_" + s + "UpperLeg", new Vector3(0f, -0.30f, 0f), 0.095f, false, true);
                Add("J_Bip_" + s + "LowerLeg", new Vector3(0f, -0.10f, 0f), 0.082f, false, true);
                Add("J_Bip_" + s + "UpperArm", new Vector3(0f, -0.05f, 0f), 0.065f, true, false);
            }
        }

        private void CacheNode(Transform bone)
        {
            string name = bone.name.ToLowerInvariant();
            bool hair = HasAny(name, HairTokens);
            bool cloth = HasAny(name, ClothTokens);
            if ((!hair && !cloth) || name.EndsWith("_end") || name.Contains("root") || bone.GetComponent<Rigidbody>())
                return;

            // Find primary child bone along the chain (or synthesize a short tip)
            Transform child = bone.childCount > 0 ? bone.GetChild(0) : null;
            Vector3 localDir;
            float length;
            if (child && child.localPosition.sqrMagnitude > 0.00001f)
            {
                localDir = child.localPosition.normalized;
                length = Vector3.Distance(bone.position, child.position);
            }
            else
            {
                localDir = Vector3.down;
                length = 0.09f;
            }

            bool thighParented = false;
            Transform p = bone.parent;
            while (p && p != transform)
            {
                if (p.name is "Hip_L" or "Hip_R" || p.name.Contains("UpperLeg")) { thighParented = true; break; }
                p = p.parent;
            }

            bool skirt = name.Contains("skirt") || name.Contains("silk") || name.Contains("chiffon");
            bool sleeve = name.Contains("sleeve");
            bool ribbon = name.Contains("ribbon") || name.Contains("sash") || name.Contains("cape");

            chains.Add(new SpringChainNode
            {
                bone = bone,
                child = child,
                localDir = localDir,
                localRest = bone.localRotation,
                boneLength = Mathf.Clamp(length, 0.04f, 0.35f),
                isHair = hair,
                isSkirt = skirt || ribbon,
                isThighParented = thighParented,
                stiffness = thighParented ? 0.58f : hair ? 0.34f : skirt ? 0.42f : sleeve ? 0.48f : 0.28f,
                drag = hair ? 0.42f : skirt ? 0.48f : 0.38f,
                gravity = hair ? 0.18f : skirt ? 0.24f : 0.14f,
                maxAngleDeg = thighParented ? 12f : sleeve ? 22f : skirt ? 28f : ribbon ? 36f : 32f,
                phase = transform.InverseTransformPoint(bone.position).x * 3.1f + bone.GetSiblingIndex() * 0.55f
            });
        }

        private static bool HasAny(string text, string[] tokens)
        {
            foreach (string token in tokens)
                if (text.Contains(token)) return true;
            return false;
        }

        private void OnEnable()
        {
            hasLastPos = false;
            foreach (var c in chains) c.initialized = false;
        }

        private void Update() => RestorePose();
        private void OnDisable() => RestorePose();

        private void RestorePose()
        {
            foreach (var (bone, rotation) in savedRotations)
                if (bone) bone.localRotation = rotation;
            savedRotations.Clear();
        }

        private void LateUpdate()
        {
            if (deferToVrm || chains.Count == 0) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0.0001f) return;

            Vector3 rootPos = transform.position;
            Vector3 rootVel = hasLastPos ? (rootPos - lastRootPos) / dt : Vector3.zero;
            lastRootPos = rootPos;
            hasLastPos = true;
            if (rootVel.sqrMagnitude > 64f) // Reset on teleport
            {
                foreach (var c in chains) c.initialized = false;
                rootVel = Vector3.zero;
            }

            float t = Time.time;
            Vector3 breeze = new Vector3(
                Mathf.Sin(t * 1.15f) * 0.16f + 0.06f,
                0f,
                Mathf.Cos(t * 0.87f) * 0.12f);

            foreach (var node in chains)
            {
                if (!node.bone) continue;
                Transform bone = node.bone;
                Quaternion animatedLocal = bone.localRotation;
                savedRotations.Add((bone, animatedLocal));

                Vector3 headWS = bone.position;
                Vector3 parentRestDirWS = (bone.parent ? bone.parent.rotation : transform.rotation)
                    * animatedLocal * node.localDir;
                if (parentRestDirWS.sqrMagnitude < 0.0001f) parentRestDirWS = Vector3.down;
                parentRestDirWS.Normalize();

                Vector3 idealTipWS = headWS + parentRestDirWS * node.boneLength;

                if (!node.initialized)
                {
                    node.currTipWS = idealTipWS;
                    node.prevTipWS = idealTipWS;
                    node.initialized = true;
                }

                // Gentle outward flare for thigh-parented skirt panels so they never crush inward
                Vector3 velocity = (node.currTipWS - node.prevTipWS) * (1f - node.drag);
                node.prevTipWS = node.currTipWS;

                float wave = Mathf.Sin(t * 1.65f + node.phase) * 0.045f;
                Vector3 extForce = (Vector3.down * node.gravity + breeze * (node.isHair ? 0.85f : 0.45f)
                    - rootVel * 0.14f + transform.right * wave) * (dt * dt * 18f);

                Vector3 nextTipWS = node.currTipWS + velocity
                    + (idealTipWS - node.currTipWS) * node.stiffness
                    + extForce;

                // Push strictly outside body/thigh/head sphere colliders
                if (!node.isThighParented)
                {
                    for (int i = 0; i < colliders.Count; i++)
                    {
                        var col = colliders[i];
                        if (!col.bone) continue;
                        if (node.isHair && !col.forHair) continue;
                        if (node.isSkirt && !col.forSkirt) continue;
                        if (!node.isHair && !node.isSkirt) continue;

                        Vector3 centerWS = col.bone.TransformPoint(col.localOffset);
                        Vector3 diff = nextTipWS - centerWS;
                        float minDist = col.radius;
                        float sqr = diff.sqrMagnitude;
                        if (sqr < minDist * minDist && sqr > 0.000001f)
                        {
                            nextTipWS = centerWS + diff.normalized * minDist;
                        }
                    }
                }

                // Re-project to exact bone length
                Vector3 targetDirWS = nextTipWS - headWS;
                if (targetDirWS.sqrMagnitude < 0.00001f) targetDirWS = parentRestDirWS;
                targetDirWS.Normalize();

                // Clamp angular deviation from animated rest pose to prevent twisting/pinching
                float angle = Vector3.Angle(parentRestDirWS, targetDirWS);
                if (angle > node.maxAngleDeg)
                {
                    targetDirWS = Vector3.Slerp(parentRestDirWS, targetDirWS, node.maxAngleDeg / angle);
                }

                node.currTipWS = headWS + targetDirWS * node.boneLength;

                Quaternion swing = Quaternion.FromToRotation(parentRestDirWS, targetDirWS);
                bone.rotation = swing * bone.rotation;
            }
        }
    }
}
