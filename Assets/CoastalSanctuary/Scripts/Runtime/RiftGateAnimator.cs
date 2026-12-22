using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    [DisallowMultipleComponent]
    public sealed class RiftGateAnimator : MonoBehaviour
    {
        public Transform OuterRing;
        public Transform InnerRing;
        public Transform SunCrest;
        [Range(0f, 30f)] public float OuterSpeed = 7.5f;
        [Range(0f, 40f)] public float InnerSpeed = -12.0f;

        private Quaternion outerBase;
        private Quaternion innerBase;
        private Vector3 crestBasePos;
        private bool cached;

        private void Awake()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (cached) return;

            if (!OuterRing) OuterRing = FindDeepChild(transform, "AstrolabeRing_Outer");
            if (!InnerRing) InnerRing = FindDeepChild(transform, "AstrolabeRing_Inner");
            if (!SunCrest) SunCrest = FindDeepChild(transform, "Celestial_SunCrest");

            if (OuterRing) outerBase = OuterRing.localRotation;
            if (InnerRing) innerBase = InnerRing.localRotation;
            if (SunCrest) crestBasePos = SunCrest.localPosition;
            cached = true;
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name.Contains(targetName)) return child;
                Transform found = FindDeepChild(child, targetName);
                if (found) return found;
            }
            return null;
        }

        private void Update()
        {
            if (!cached) CacheReferences();
            float t = Time.time;

            if (OuterRing)
            {
                float wobble = Mathf.Sin(t * 0.42f) * 3.5f;
                OuterRing.localRotation = outerBase * Quaternion.Euler(wobble, 0f, t * OuterSpeed);
            }

            if (InnerRing)
            {
                float wobble = Mathf.Cos(t * 0.58f) * 4.5f;
                InnerRing.localRotation = innerBase * Quaternion.Euler(0f, wobble, t * InnerSpeed);
            }

            if (SunCrest)
            {
                SunCrest.localPosition = crestBasePos + Vector3.up * (Mathf.Sin(t * 1.15f) * 0.08f);
            }
        }
    }
}
