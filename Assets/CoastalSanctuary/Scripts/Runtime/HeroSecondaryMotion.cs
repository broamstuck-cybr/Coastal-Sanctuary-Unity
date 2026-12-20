using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    // Genshin-style secondary spring motion for hair, skirts, ribbons, sleeves,
    // natural eye blinking, and subtle idle breeze so characters feel alive.
    [DisallowMultipleComponent]
    public sealed class HeroSecondaryMotion : MonoBehaviour
    {
        private sealed class SpringBone
        {
            public Transform bone;
            public Quaternion restLocal;
            public Vector3 currentRot;
            public Vector3 velocity;
            public float stiffness;
            public float damping;
            public float swayScale;
            public float phase;
            public bool isHair;
        }

        private readonly List<SpringBone> springs = new();
        private readonly List<(SkinnedMeshRenderer smr, int idx)> blinkShapes = new();
        private Vector3 lastPos;
        private float lastYaw;
        private float nextBlinkAt;
        private float blinkTimer = -1f;
        private bool initialized;

        private static readonly string[] HairTokens = { "hair", "bang", "ponytail", "twin", "braid", "strand" };
        private static readonly string[] ClothTokens = { "skirt", "chiffon", "ribbon", "cape", "sleeve", "cloth", "sash", "tail", "coat" };
        private static readonly string[] BlinkTokens = { "fcl_eye_close", "blink", "eye_close" };

        private void Start()
        {
            lastPos = transform.position;
            lastYaw = transform.eulerAngles.y;
            nextBlinkAt = Time.time + UnityEngine.Random.Range(2.4f, 4.8f);
            CacheBones();
            initialized = true;
        }

        private void CacheBones()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            int seed = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                string n = t.name.ToLowerInvariant();
                if (n.Contains("root") || n.Contains("hips") || n.Contains("spine") || n.Contains("leg") || n.Contains("foot"))
                    continue;

                bool isHair = HasAny(n, HairTokens);
                bool isCloth = !isHair && HasAny(n, ClothTokens);
                if (!isHair && !isCloth) continue;

                // Keep chain manageable on dense rigs
                if (springs.Count >= 48) break;

                springs.Add(new SpringBone
                {
                    bone = t,
                    restLocal = t.localRotation,
                    stiffness = isHair ? 42f : 32f,
                    damping = isHair ? 7.5f : 6.2f,
                    swayScale = isHair ? 1.0f : 1.25f,
                    phase = (seed++) * 0.63f,
                    isHair = isHair
                });
            }

            SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                Mesh m = smrs[i].sharedMesh;
                if (!m) continue;
                for (int b = 0; b < m.blendShapeCount; b++)
                {
                    string bn = m.GetBlendShapeName(b).ToLowerInvariant();
                    if (HasAny(bn, BlinkTokens) && !bn.Contains("_l") && !bn.Contains("_r"))
                    {
                        blinkShapes.Add((smrs[i], b));
                        break;
                    }
                }
            }
        }

        private static bool HasAny(string text, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
                if (text.Contains(tokens[i])) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            float t = Time.time;

            Vector3 worldVel = (transform.position - lastPos) / dt;
            lastPos = transform.position;
            Vector3 localVel = transform.InverseTransformDirection(worldVel);

            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -360f, 360f);
            lastYaw = yaw;

            // Gentle coastal twilight breeze + movement drag + turn lag (clamped so no leg clipping)
            Vector3 breezeBase = new Vector3(
                Mathf.Sin(t * 1.45f) * 2.4f + Mathf.Clamp(localVel.z * 2.2f, -12f, 16f),
                0f,
                Mathf.Cos(t * 1.15f) * 2.0f + Mathf.Clamp(-localVel.x * 1.8f + yawRate * 0.04f, -14f, 14f));

            for (int i = 0; i < springs.Count; i++)
            {
                SpringBone s = springs[i];
                if (!s.bone) continue;
                float gust = Mathf.Sin(t * (s.isHair ? 2.1f : 1.7f) + s.phase) * (s.isHair ? 2.1f : 3.2f);
                Vector3 target = new Vector3(
                    Mathf.Clamp((breezeBase.x + gust * 0.65f) * s.swayScale, -18f, 18f),
                    0f,
                    Mathf.Clamp((breezeBase.z + gust) * s.swayScale, -18f, 18f));

                Vector3 force = (target - s.currentRot) * s.stiffness - s.velocity * s.damping;
                s.velocity += force * dt;
                s.currentRot += s.velocity * dt;
                s.bone.localRotation = s.restLocal * Quaternion.Euler(s.currentRot);
            }

            // Natural eye blink
            if (blinkShapes.Count > 0)
            {
                float weight = 0f;
                if (t >= nextBlinkAt && blinkTimer < 0f)
                {
                    blinkTimer = 0f;
                    nextBlinkAt = t + UnityEngine.Random.Range(3.2f, 5.8f);
                }
                if (blinkTimer >= 0f)
                {
                    blinkTimer += dt;
                    const float dur = 0.14f;
                    if (blinkTimer >= dur) { blinkTimer = -1f; weight = 0f; }
                    else weight = Mathf.Sin((blinkTimer / dur) * Mathf.PI) * 100f;
                }
                for (int i = 0; i < blinkShapes.Count; i++)
                {
                    var (smr, idx) = blinkShapes[i];
                    if (smr) smr.SetBlendShapeWeight(idx, weight);
                }
            }
        }
    }
}
