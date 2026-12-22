using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public class HeroVisualUpgrader : MonoBehaviour
    {
        public string HeroName = "Roxie";
        public bool IsGoddess = false;

        [Header("Character Rig")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform head;
        [SerializeField] private Transform neck;
        [SerializeField] private Transform leftHandBone;
        [SerializeField] private Transform rightHandBone;

        [Header("Visual Settings")]
        [SerializeField] private bool upgradeOnStart = true;
        [SerializeField] private bool enableBlinking = true;
        [SerializeField] private bool enableSecondarySway = true;
        [SerializeField, Range(0f, 2f)] private float swayStrength = 1f;
        [SerializeField, Range(1f, 20f)] private float gazeResponsiveness = 7f;

        private const string ShaderName = "CoastalSanctuary/GenshinCharacter";
        private const float BlinkCloseTime = 0.085f;
        private const float BlinkHoldTime = 0.035f;
        private const float BlinkOpenTime = 0.145f;
        private const float MaxYaw = 17f;
        private const float MaxPitch = 9f;

        private enum Surface
        {
            SkinFace = 0,
            HairAniso = 1,
            EyesStarlight = 2,
            SilkCloth = 3,
            GoldMetal = 4
        }

        private static readonly int HdrpBaseMapId = Shader.PropertyToID("_BaseColorMap");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int FaceForwardId = Shader.PropertyToID("_FaceForward");
        private static readonly int FaceUpId = Shader.PropertyToID("_FaceUp");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int ShadowColor2Id = Shader.PropertyToID("_ShadowColor2");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int GoddessId = Shader.PropertyToID("_IsGoddess");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        private static readonly int[] SurfaceIds =
        {
            Shader.PropertyToID("_SurfaceMode"),
            Shader.PropertyToID("_MaterialType"),
            Shader.PropertyToID("_SurfaceType"),
            Shader.PropertyToID("_CharacterType"),
            Shader.PropertyToID("_PartType")
        };

        private static readonly string[] EyeNames =
        {
            "eye", "iris", "pupil"
        };

        private static readonly string[] SkinNames =
        {
            "face", "skin", "head", "porcelain"
        };

        private static readonly string[] HairNames =
        {
            "hair", "bangs", "braid", "lock", "moonlight", "pearl", "silver"
        };

        private static readonly string[] MetalNames =
        {
            "metal", "gold", "brass", "armor", "armour",
            "crown", "ornament", "gem", "filigree", "sun",
            "tideheart", "helios", "polaris", "moonstone"
        };

        private static readonly string[] AlphaCutoutNames =
        {
            "eyeline", "eyelash", "lash", "brow", "iris",
            "highlight", "extra", "chiffon", "mastuge", "_trans", "_zwrite"
        };

        private static readonly string[] SwayNames =
        {
            "hair", "ribbon", "silk", "skirt", "cape"
        };

        private readonly struct Palette
        {
            public readonly Color Shadow;
            public readonly Color DeepShadow;
            public readonly Color Rim;
            public readonly Color Outline;
            public readonly float RimStrength;
            public readonly float OutlineWidth;

            public Palette(
                Color shadow,
                Color deepShadow,
                Color rim,
                Color outline,
                float rimStrength,
                float outlineWidth)
            {
                Shadow = shadow;
                DeepShadow = deepShadow;
                Rim = rim;
                Outline = outline;
                RimStrength = rimStrength;
                OutlineWidth = outlineWidth;
            }
        }

        private static readonly Palette[] Palettes =
        {
            new Palette(
                new Color(1.00f, 0.88f, 0.81f),
                new Color(0.73f, 0.43f, 0.37f),
                new Color(1.00f, 0.87f, 0.74f),
                new Color(0.35f, 0.19f, 0.16f),
                0.41f, 0.85f),

            new Palette(
                new Color(0.85f, 0.78f, 0.94f),
                new Color(0.34f, 0.29f, 0.48f),
                new Color(0.91f, 0.87f, 1.00f),
                new Color(0.16f, 0.13f, 0.23f),
                0.67f, 1.15f),

            new Palette(
                new Color(0.69f, 0.75f, 0.91f),
                new Color(0.36f, 0.43f, 0.68f),
                new Color(0.83f, 0.96f, 1.00f),
                new Color(0.13f, 0.14f, 0.24f),
                0.42f, 0.0f),

            new Palette(
                new Color(0.82f, 0.84f, 0.96f),
                new Color(0.28f, 0.35f, 0.52f),
                new Color(0.73f, 0.87f, 1.00f),
                new Color(0.10f, 0.15f, 0.24f),
                0.64f, 1.20f),

            new Palette(
                new Color(0.91f, 0.65f, 0.29f),
                new Color(0.65f, 0.38f, 0.13f),
                new Color(1.00f, 0.91f, 0.56f),
                new Color(0.34f, 0.21f, 0.08f),
                0.78f, 0.95f)
        };

        private readonly struct TextureBinding
        {
            public readonly Texture Texture;
            private readonly Vector2 scale;
            private readonly Vector2 offset;

            public TextureBinding(Material material, int property)
            {
                bool exists = material.HasProperty(property);
                Texture = exists ? material.GetTexture(property) : null;
                scale = exists ? material.GetTextureScale(property) : Vector2.one;
                offset = exists ? material.GetTextureOffset(property) : Vector2.zero;
            }

            public void Apply(Material material, int property)
            {
                if (!Texture || !material.HasProperty(property))
                    return;

                material.SetTexture(property, Texture);
                material.SetTextureScale(property, scale);
                material.SetTextureOffset(property, offset);
            }
        }

        private sealed class BlinkBinding
        {
            public SkinnedMeshRenderer Renderer;
            public Mesh Mesh;
            public int Index;
            public float ClosedWeight;
            public float OriginalWeight;
            public float AppliedWeight;
            public bool Applied;
        }

        private sealed class PoseBone
        {
            public Transform Bone;
            public Quaternion Original;
            public Quaternion Applied;
            public bool Modified;
            public float Phase;
            public float Amplitude;

            public void Apply(Quaternion rotation)
            {
                if (!Bone)
                    return;

                Original = Bone.localRotation;
                Applied = rotation;
                Bone.localRotation = Applied;
                Modified = true;
            }

            public void Restore()
            {
                if (!Modified)
                    return;

                if (Bone && Quaternion.Angle(Bone.localRotation, Applied) < 0.01f)
                    Bone.localRotation = Original;

                Modified = false;
            }
        }

        private readonly Dictionary<Material, Material> materialInstances = new();
        private readonly Dictionary<Material, Material> originalMaterials = new();
        private readonly List<Material> faceMaterials = new();
        private readonly List<BlinkBinding> blinkBindings = new();
        private readonly List<PoseBone> swayBones = new();

        private readonly PoseBone headPose = new();
        private readonly PoseBone neckPose = new();
        private readonly PoseBone leftUpperArmPose = new();
        private readonly PoseBone rightUpperArmPose = new();
        private readonly PoseBone leftLowerArmPose = new();
        private readonly PoseBone rightLowerArmPose = new();
        private readonly PoseBone spinePose = new();
        private readonly PoseBone waistPose = new();
        private readonly PoseBone leftShoulderPose = new();
        private readonly PoseBone rightShoulderPose = new();
        private Vector3 chestRest;
        private Vector3 chestRaised;
        private bool raisedChest;
        private Vector2 requestedMotion;
        private Vector2 motion;
        private int motionFrame = -1;
        private Camera gazeCamera;
        private Avatar runtimeAvatar;
        private Transform leftUpperArmBone;
        private Transform rightUpperArmBone;
        private Transform leftLowerArmBone;
        private Transform rightLowerArmBone;
        private Transform spineBone;
        private Transform boundWeapon;
        private readonly PoseBone weaponPose = new();
        private float drawWeight;

        private bool reverseFacing;
        private HeroSecondaryMotion secondaryMotion;
        private Transform[] rigTransforms;
        private Transform leftSocket;
        private Transform rightSocket;

        private Quaternion headAxisCorrection = Quaternion.identity;
        private Vector3 gazeTarget;
        private Vector2 gazeAngles;
        private float gazeWeight;
        private float blinkTimer;
        private float windTime;
        private bool blinking;
        private bool initialized;

        private void Awake()
        {
            InitializeRig();
        }

        private void Start()
        {
            if (upgradeOnStart)
                UpgradeMaterials();
        }

        private void InitializeRig()
        {
            if (initialized)
                return;

            initialized = true;
            rigTransforms = GetComponentsInChildren<Transform>(true);
            secondaryMotion = GetComponent<HeroSecondaryMotion>();

            if (!animator)
                animator = GetComponentInChildren<Animator>(true);

            if (Application.isPlaying && animator && !animator.avatar && HeroName == "Lyra"
                && animator.runtimeAnimatorController && animator.runtimeAnimatorController.name == "CoastalHumanoidController")
                BindLyraAvatar();

            if (!head)
                head = ResolveBone(HumanBodyBones.Head, "head");

            if (!neck)
                neck = ResolveBone(HumanBodyBones.Neck, "neck");

            if (!leftHandBone)
                leftHandBone = ResolveHand(true);

            if (!rightHandBone)
                rightHandBone = ResolveHand(false);

            leftUpperArmBone = HumanoidBone(HumanBodyBones.LeftUpperArm) ?? ResolveBoneByNames("J_Bip_L_UpperArm", "LeftUpperArm", "upperarm_l", "LeftArm");
            rightUpperArmBone = HumanoidBone(HumanBodyBones.RightUpperArm) ?? ResolveBoneByNames("J_Bip_R_UpperArm", "RightUpperArm", "upperarm_r", "RightArm");
            leftLowerArmBone = HumanoidBone(HumanBodyBones.LeftLowerArm) ?? ResolveBoneByNames("J_Bip_L_LowerArm", "LeftLowerArm", "lowerarm_l", "LeftForeArm");
            rightLowerArmBone = HumanoidBone(HumanBodyBones.RightLowerArm) ?? ResolveBoneByNames("J_Bip_R_LowerArm", "RightLowerArm", "lowerarm_r", "RightForeArm");
            spineBone = HumanoidBone(HumanBodyBones.UpperChest) ?? HumanoidBone(HumanBodyBones.Chest)
                ?? ResolveBoneByNames("J_Bip_C_UpperChest", "J_Bip_C_Chest", "J_Bip_C_Spine", "Spine1");
            waistPose.Bone = HumanoidBone(HumanBodyBones.Spine) ?? ResolveBoneByNames("J_Bip_C_Spine", "Spine");
            if (waistPose.Bone == spineBone) waistPose.Bone = null;
            leftShoulderPose.Bone = HumanoidBone(HumanBodyBones.LeftShoulder) ?? ResolveBoneByNames("J_Bip_L_Shoulder", "LeftShoulder");
            rightShoulderPose.Bone = HumanoidBone(HumanBodyBones.RightShoulder) ?? ResolveBoneByNames("J_Bip_R_Shoulder", "RightShoulder");

            leftUpperArmPose.Bone = leftUpperArmBone;
            rightUpperArmPose.Bone = rightUpperArmBone;
            leftLowerArmPose.Bone = leftLowerArmBone;
            rightLowerArmPose.Bone = rightLowerArmBone;
            spinePose.Bone = spineBone;

            if (head && neck && !head.IsChildOf(neck))
                neck = null;

            headPose.Bone = head;
            neckPose.Bone = neck;

            // WHY: Roxie's imported eyes face local -Z. Keep the controller's movement and attack axes intact.
            reverseFacing = HeroName == "Roxie" && ResolveBoneByNames("J_Bip_C_Head") && !(animator && animator.isHuman);
            if (reverseFacing && transform.parent && transform.parent.TryGetComponent<GenshinCombatController>(out _))
                transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            if (head)
            {
                Quaternion facing = reverseFacing ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                headAxisCorrection = Quaternion.Inverse(head.rotation) * transform.rotation * facing;
            }

            if (rightHandBone)
            {
                rightSocket = rightHandBone.Find("WeaponSocket_R");
                if (rightSocket)
                    BindAstrolabeGrip(rightSocket.Find("Astrolabe"));
            }

            CacheBlinkBindings();
            var vrm = GetComponentInChildren<UniVRM10.Vrm10Instance>(true);
            if (!(vrm && vrm.SpringBone.Springs.Count > 0) && !GetComponentInChildren<VRM.VRMSpringBone>(true))
                CacheSwayBones();

            blinkTimer = UnityEngine.Random.Range(3.5f, 5.2f);
            windTime = UnityEngine.Random.Range(0f, 6.283185f);
        }

        private void BindLyraAvatar()
        {
            // WHY: Lyra's GLB has a full J_Bip skeleton but no Avatar. Build from a detached rest pose without moving the active hero.
            var root = new GameObject(animator.name) { hideFlags = HideFlags.HideAndDontSave };
            var copies = new Dictionary<Transform, Transform> { [animator.transform] = root.transform };
            var bones = new List<(Transform, HumanBodyBones)>(22);
            foreach (var bone in rigTransforms)
            {
                if (!bone.name.StartsWith("J_Bip_", StringComparison.Ordinal)) continue;
                string key = bone.name.Substring(6).Replace("C_", "").Replace("L_", "Left")
                    .Replace("R_", "Right").Replace("ToeBase", "Toes");
                if (Enum.TryParse(key, out HumanBodyBones id) && bone.IsChildOf(animator.transform))
                    bones.Add((Copy(bone), id));
            }

            // WHY: Lyra's GLB can import with a 180-degree Armature yaw. Align the rest pose before Unity derives the muscle axes.
            Transform armature = animator.transform.Find("Armature");
            bool turn = armature && copies.ContainsKey(armature) && bones.Count == 22 &&
                bones.Find(b => b.Item2 == HumanBodyBones.RightUpperLeg).Item1.position.x <
                bones.Find(b => b.Item2 == HumanBodyBones.LeftUpperLeg).Item1.position.x;
            if (turn)
                copies[armature].localRotation = Quaternion.Euler(0f, 180f, 0f) * armature.localRotation;
            if (bones.Count == 22)
                runtimeAvatar = UniHumanoid.HumanoidLoader.BuildHumanAvatarFromMap(root.transform, bones);
            if (runtimeAvatar && runtimeAvatar.isValid && runtimeAvatar.isHuman)
            {
                if (turn) armature.localRotation = copies[armature].localRotation;
                animator.avatar = runtimeAvatar;
                animator.Rebind();
            }
            Destroy(root);

            Transform Copy(Transform source)
            {
                if (copies.TryGetValue(source, out var existing)) return existing;
                var copy = new GameObject(source.name).transform;
                copy.SetParent(Copy(source.parent), false);
                copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                copy.localScale = source.localScale;
                copies.Add(source, copy);
                return copy;
            }
        }

        public void UpgradeMaterials(string editorAssetFolder = null)
        {
            InitializeRig();

            Shader shader = Shader.Find(ShaderName);

            if (!shader || (!shader.isSupported && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null))
            {
                Debug.LogWarning(
                    $"[{HeroName}] Character shader is missing or unsupported: {ShaderName}",
                    this);
                return;
            }

            faceMaterials.Clear();

#if UNITY_EDITOR
            bool persistAssets = !Application.isPlaying && !string.IsNullOrEmpty(editorAssetFolder);
            if (persistAssets)
                EnsureEditorFolder(editorAssetFolder);
#endif

            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer)
                    continue;
                if (boundWeapon && renderer.transform.IsChildOf(boundWeapon))
                    continue;

                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];

                    if (!source)
                        continue;

                    if (originalMaterials.TryGetValue(source, out Material original))
                        source = original;

                    if (!source)
                        continue;

                    Surface surface = Classify(source.name);
                    Material target;

#if UNITY_EDITOR
                    if (persistAssets)
                    {
                        string assetPath = $"{editorAssetFolder}/{SanitizeAssetName(source.name)}.mat";
                        Material existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        Material generated = CreateMaterial(source, shader, false);
                        ConfigureMaterial(generated, surface, source.name, source);

                        if (existing != null)
                        {
                            UnityEditor.EditorUtility.CopySerialized(generated, existing);
                            UnityEditor.EditorUtility.SetDirty(existing);
                            DestroyImmediate(generated);
                            target = existing;
                        }
                        else
                        {
                            UnityEditor.AssetDatabase.CreateAsset(generated, assetPath);
                            target = generated;
                        }

                        if ((surface == Surface.SkinFace || surface == Surface.EyesStarlight || surface == Surface.HairAniso)
                            && !faceMaterials.Contains(target))
                            faceMaterials.Add(target);

                        if (materials[i] != target)
                        {
                            materials[i] = target;
                            changed = true;
                        }
                        continue;
                    }
#endif

                    if (!materialInstances.TryGetValue(source, out target) || !target)
                    {
                        // WHY: Per-hero face vectors and palette changes must not write back to shared scene materials.
                        target = source.shader == shader
                            ? new Material(source) { name = source.name, hideFlags = HideFlags.DontSave }
                            : CreateMaterial(source, shader, true);
                        materialInstances[source] = target;
                        originalMaterials[target] = source;
                    }

                    ConfigureMaterial(target, surface, source.name, source);

                    if ((surface == Surface.SkinFace || surface == Surface.EyesStarlight || surface == Surface.HairAniso)
                        && !faceMaterials.Contains(target))
                        faceMaterials.Add(target);

                    if (materials[i] == target)
                        continue;

                    materials[i] = target;
                    changed = true;
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
#if UNITY_EDITOR
                    if (persistAssets)
                        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
#endif
                }
            }

            UpdateFaceVectors();
        }

        private Material CreateMaterial(Material source, Shader shader, bool transient)
        {
            TextureBinding baseMap = new(source, BaseMapId);
            if (!baseMap.Texture) baseMap = new TextureBinding(source, HdrpBaseMapId);
            TextureBinding mainTex = new(source, MainTexId);
            TextureBinding emission = new(source, EmissionMapId);

            Color baseColor = source.HasProperty(BaseColorId)
                ? source.GetColor(BaseColorId)
                : source.HasProperty(ColorId)
                    ? source.GetColor(ColorId)
                    : Color.white;

            Color emissionColor = source.HasProperty(EmissionColorId)
                ? source.GetColor(EmissionColorId)
                : Color.black;

            // WHY: MToon and GLB importers can leave an incompatible queue or disabled passes on a cloned material.
            Material instance = new(shader)
            {
                name = $"{HeroName} - {source.name}",
                hideFlags = transient ? HideFlags.DontSave : HideFlags.None
            };

            TextureBinding albedo = baseMap.Texture ? baseMap : mainTex;
            albedo.Apply(instance, BaseMapId);
            (mainTex.Texture ? mainTex : albedo).Apply(instance, MainTexId);
            emission.Apply(instance, EmissionMapId);

            SetColor(instance, BaseColorId, baseColor);
            SetColor(instance, ColorId, baseColor);
            SetColor(instance, EmissionColorId, emissionColor);

            return instance;
        }

        private void ConfigureMaterial(Material material, Surface surface, string sourceName, Material source)
        {
            Palette palette = Palettes[(int)surface];

            foreach (int property in SurfaceIds)
                SetFloat(material, property, (float)surface);

            bool pale = IsGoddess && (surface == Surface.HairAniso || surface == Surface.SilkCloth);
            Color rim = IsGoddess && !pale
                ? Color.Lerp(palette.Rim, new Color(1f, 0.94f, 0.75f), 0.35f)
                : palette.Rim;

            float savedCutoff = source && source.shader == material.shader ? source.GetFloat(CutoffId) : 0f;
            bool isCutout = savedCutoff > 0.1f
                || ContainsAny(sourceName, AlphaCutoutNames)
                || (source != null && (source.renderQueue >= 2450
                    || source.IsKeywordEnabled("_ALPHATEST_ON")
                    || source.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")));

            bool isChiffon = sourceName.IndexOf("chiffon", StringComparison.OrdinalIgnoreCase) >= 0;

            float outlineWidth = isCutout ? 0.0f : palette.OutlineWidth;
            float cutoff = savedCutoff > 0.1f
                ? savedCutoff
                : isCutout ? (isChiffon ? 0.12f : 0.35f) : 0.01f;
            float cull = (isCutout || surface == Surface.HairAniso || surface == Surface.SilkCloth) ? 0.0f : 2.0f;

            SetColor(material, ShadowColorId, palette.Shadow);
            SetColor(material, ShadowColor2Id, palette.DeepShadow);
            SetColor(material, RimColorId, rim);
            SetColor(material, OutlineColorId, palette.Outline);
            SetFloat(material, RimStrengthId, palette.RimStrength * (pale ? 0.67f : 1f));
            SetFloat(material, OutlineWidthId, outlineWidth);
            SetFloat(material, CutoffId, cutoff);
            SetFloat(material, CullId, cull);
            SetFloat(material, GoddessId, IsGoddess ? 1f : 0f);
        }

#if UNITY_EDITOR
        private static void EnsureEditorFolder(string folderPath)
        {
            if (UnityEditor.AssetDatabase.IsValidFolder(folderPath))
                return;

            int separator = folderPath.LastIndexOf('/');
            if (separator <= 0)
                return;

            string parent = folderPath.Substring(0, separator);
            EnsureEditorFolder(parent);
            UnityEditor.AssetDatabase.CreateFolder(parent, folderPath.Substring(separator + 1));
        }

        private static string SanitizeAssetName(string rawName)
        {
            string cleaned = string.IsNullOrWhiteSpace(rawName) ? "Material" : rawName.Trim();
            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
                cleaned = cleaned.Replace(invalid, '_');
            return cleaned.Replace('/', '_').Replace('\\', '_').Replace(':', '_');
        }
#endif

        private static Surface Classify(string materialName)
        {
            if (materialName.IndexOf("hair_wear", StringComparison.OrdinalIgnoreCase) >= 0)
                return Surface.SilkCloth;

            if (materialName.IndexOf("mouth", StringComparison.OrdinalIgnoreCase) >= 0
                || materialName.IndexOf("eyeline", StringComparison.OrdinalIgnoreCase) >= 0
                || materialName.IndexOf("eyelash", StringComparison.OrdinalIgnoreCase) >= 0
                || materialName.IndexOf("brow", StringComparison.OrdinalIgnoreCase) >= 0)
                return Surface.SkinFace;

            if (ContainsAny(materialName, EyeNames))
                return Surface.EyesStarlight;

            if (ContainsAny(materialName, SkinNames))
                return Surface.SkinFace;

            if (ContainsAny(materialName, HairNames))
                return Surface.HairAniso;

            if (ContainsAny(materialName, MetalNames))
                return Surface.GoldMetal;

            return Surface.SilkCloth;
        }

        private static bool ContainsAny(string value, string[] names)
        {
            foreach (string name in names)
            {
                if (value.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static void SetColor(Material material, int property, Color value)
        {
            if (material.HasProperty(property))
                material.SetColor(property, value);
        }

        private static void SetFloat(Material material, int property, float value)
        {
            if (material.HasProperty(property))
                material.SetFloat(property, value);
        }

        private Transform HumanoidBone(HumanBodyBones bone)
        {
            return animator && animator.avatar && animator.avatar.isValid && animator.isHuman
                ? animator.GetBoneTransform(bone)
                : null;
        }

        private Transform ResolveBone(HumanBodyBones bone, string keyword)
        {
            Transform humanoid = HumanoidBone(bone);

            if (humanoid)
                return humanoid;

            Transform best = null;
            int bestScore = int.MinValue;

            foreach (Transform candidate in rigTransforms)
            {
                if (!candidate || candidate == transform)
                    continue;

                string name = candidate.name.ToLowerInvariant();

                if (!name.Contains(keyword) || name.Contains("end")
                    || name.Contains("mesh") || candidate.GetComponent<Renderer>())
                    continue;

                int score = name == keyword ? 100 : name.EndsWith(keyword) ? 70 : 30;
                score -= name.Length;

                if (score <= bestScore)
                    continue;

                bestScore = score;
                best = candidate;
            }

            return best;
        }

        private Transform ResolveHand(bool left)
        {
            Transform humanoid = HumanoidBone(
                left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);

            if (humanoid)
                return humanoid;

            Transform best = null;
            int bestScore = int.MinValue;
            string side = left ? "left" : "right";
            string letter = left ? "l" : "r";

            foreach (Transform candidate in rigTransforms)
            {
                if (!candidate || candidate == transform)
                    continue;

                string name = candidate.name.ToLowerInvariant();

                if ((!name.Contains("hand") && !name.Contains("wrist"))
                    || name.Contains("finger") || name.Contains("thumb")
                    || name.Contains("index") || name.Contains("middle")
                    || name.Contains("ring") || name.Contains("pinky")
                    || name.Contains("socket") || name.Contains("end")
                    || candidate.GetComponent<Renderer>())
                    continue;

                string compact = name.Replace("_", "").Replace(".", "")
                    .Replace("-", "").Replace(" ", "");

                bool matches = name.Contains(side)
                    || compact.EndsWith("hand" + letter)
                    || compact.EndsWith("wrist" + letter)
                    || compact.EndsWith(letter + "hand")
                    || compact.EndsWith(letter + "wrist")
                    || name.Contains("_" + letter + "_")
                    || name.Contains("." + letter + ".");

                if (!matches)
                    continue;

                int score = (name.Contains("hand") ? 100 : 80) - name.Length;

                if (name.Contains("ik") || name.Contains("twist"))
                    score -= 50;

                if (score <= bestScore)
                    continue;

                bestScore = score;
                best = candidate;
            }

            return best;
        }

        public Transform BindWeaponSocket(GameObject weapon, bool leftHand = false)
        {
            if (!weapon)
                return null;

            InitializeRig();

            Transform hand = leftHand ? leftHandBone : rightHandBone;

            if (!hand || hand.IsChildOf(weapon.transform))
                return null;

            Transform socket = leftHand ? leftSocket : rightSocket;

            if (!socket)
            {
                string socketName = leftHand ? "WeaponSocket_L" : "WeaponSocket_R";
                socket = hand.Find(socketName);

                if (!socket)
                {
                    socket = new GameObject(socketName).transform;
                    socket.SetParent(hand, false);
                }

                if (leftHand)
                    leftSocket = socket;
                else
                    rightSocket = socket;
            }

            if (socket.IsChildOf(weapon.transform))
                return null;

            weapon.transform.SetParent(socket, false);
            weapon.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!leftHand && weapon.name == "Astrolabe")
                BindAstrolabeGrip(weapon.transform);

            return socket;
        }

        private void BindAstrolabeGrip(Transform weapon)
        {
            if (!weapon) return;
            boundWeapon = weapon;
            weaponPose.Bone = weapon;
            // WHY: The child mesh retains the GLB's display offset (-0.34, 0.99, 0) after attaching the root.
            Transform shaft = weapon.Find("Astrolabe");
            if (shaft) shaft.localPosition = Vector3.zero;

            var index = HumanoidBone(HumanBodyBones.RightIndexProximal) ?? ResolveBoneByNames("J_Bip_R_Index1", "RightHandIndex1");
            var little = HumanoidBone(HumanBodyBones.RightLittleProximal) ?? ResolveBoneByNames("J_Bip_R_Little1", "RightHandPinky1");
            if (!index || !little)
            {
                weapon.localPosition = new Vector3(0.045f, 0.01f, -0.012f);
                return;
            }

            // WHY: The shaft's +Y runs from pinky to index. Calibrate once so the wrist drives the full swing.
            Transform socket = weapon.parent;
            Vector3 wrist = socket.InverseTransformPoint(rightHandBone.position);
            Vector3 indexBase = socket.InverseTransformPoint(index.position);
            Vector3 littleBase = socket.InverseTransformPoint(little.position);
            Vector3 axis = (indexBase - littleBase).normalized;
            Vector3 fingers = Vector3.ProjectOnPlane((indexBase + littleBase) * 0.5f - wrist, axis);
            if (axis.sqrMagnitude < 0.001f || fingers.sqrMagnitude < 0.000001f) return;
            Vector3 grip = wrist + fingers * 0.88f + Vector3.Cross(fingers, axis) * 0.35f;
            weapon.SetLocalPositionAndRotation(grip, Quaternion.LookRotation(fingers, axis));
        }

        private void HoldAstrolabe(float weight)
        {
            Vector3 side = reverseFacing ? -transform.right : transform.right;
            Vector3 forward = reverseFacing ? -transform.forward : transform.forward;
            Vector3 axis = (transform.up + side * 0.18f - forward * 0.16f).normalized;
            Quaternion tilt = Quaternion.FromToRotation(boundWeapon.up, axis);
            tilt = Quaternion.RotateTowards(Quaternion.identity, tilt, 16f);
            Quaternion correction = Quaternion.Slerp(Quaternion.identity, tilt, weight * Mathf.Lerp(0.7f, 0.2f, motion.x));
            weaponPose.Apply(Quaternion.Inverse(boundWeapon.parent.rotation) * correction * boundWeapon.rotation);
        }

        public void ApplyGaze(Vector3 worldTarget, float weight = 1f)
        {
            gazeTarget = worldTarget;
            gazeWeight = Mathf.Clamp01(weight);
        }

        public void SetMotion(float speedFraction, float turnDegreesPerSecond, bool grounded)
        {
            motionFrame = Time.frameCount;
            float stride = grounded ? Mathf.Clamp01(speedFraction) : 0f;
            requestedMotion = new Vector2(stride, Mathf.Clamp(turnDegreesPerSecond / 290f, -1f, 1f) * stride);
        }

        private void CacheBlinkBindings()
        {
            blinkBindings.Clear();
            var proxy = GetComponentInChildren<VRM.VRMBlendShapeProxy>(true);
            if (proxy && proxy.BlendShapeAvatar)
            {
                AddPreset(VRM.BlendShapePreset.Blink);
                if (blinkBindings.Count == 0)
                {
                    AddPreset(VRM.BlendShapePreset.Blink_L);
                    AddPreset(VRM.BlendShapePreset.Blink_R);
                }
                if (blinkBindings.Count > 0) return;
            }

            foreach (SkinnedMeshRenderer renderer
                     in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = renderer.sharedMesh;

                if (!mesh || mesh.blendShapeCount == 0)
                    continue;

                int both = -1, left = -1, right = -1;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string key = mesh.GetBlendShapeName(i).ToLowerInvariant().Replace("_", "").Replace(".", "");
                    switch (key)
                    {
                        case "blink": case "eyeblink": case "eyeclose": case "fcleyeclose": case "まばたき": both = i; break;
                        case "blinkl": case "eyeblinkleft": case "fcleyeclosel": left = i; break;
                        case "blinkr": case "eyeblinkright": case "fcleyecloser": right = i; break;
                    }
                }

                if (both >= 0) Add(renderer, both, 100f);
                else
                {
                    Add(renderer, left, 100f);
                    Add(renderer, right, 100f);
                }
            }

            void AddPreset(VRM.BlendShapePreset preset)
            {
                var clip = proxy.BlendShapeAvatar.GetClip(preset);
                if (!clip || clip.Values == null) return;
                foreach (var value in clip.Values)
                {
                    var node = string.IsNullOrEmpty(value.RelativePath) ? proxy.transform : proxy.transform.Find(value.RelativePath);
                    if (node) Add(node.GetComponent<SkinnedMeshRenderer>(), value.Index, value.Weight);
                }
            }

            void Add(SkinnedMeshRenderer renderer, int index, float weight)
            {
                if (!renderer || !renderer.sharedMesh || index < 0 || index >= renderer.sharedMesh.blendShapeCount
                    || weight <= 0f || blinkBindings.Exists(b => b.Renderer == renderer && b.Index == index)) return;
                blinkBindings.Add(new BlinkBinding { Renderer = renderer, Mesh = renderer.sharedMesh, Index = index, ClosedWeight = weight });
            }
        }

        private void CacheSwayBones()
        {
            swayBones.Clear();

            HashSet<Transform> skinnedBones = new();

            foreach (SkinnedMeshRenderer renderer
                     in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Transform bone in renderer.bones)
                {
                    if (bone)
                        skinnedBones.Add(bone);
                }
            }

            foreach (Transform bone in rigTransforms)
            {
                if (!bone || bone == transform || bone == head || bone == neck
                    || bone == leftHandBone || bone == rightHandBone
                    || !ContainsAny(bone.name, SwayNames)
                    || bone.GetComponent<Renderer>() || bone.GetComponent<Rigidbody>())
                    continue;

                if (skinnedBones.Count > 0 && !skinnedBones.Contains(bone))
                    continue;

                if ((head && head.IsChildOf(bone))
                    || (leftHandBone && leftHandBone.IsChildOf(bone))
                    || (rightHandBone && rightHandBone.IsChildOf(bone)))
                    continue;

                int depth = 0;
                Transform parent = bone.parent;

                while (parent && parent != transform && ContainsAny(parent.name, SwayNames))
                {
                    depth++;
                    parent = parent.parent;
                }

                string name = bone.name.ToLowerInvariant();
                float amplitude = name.Contains("ribbon") ? 1.8f
                    : name.Contains("hair") ? 1.25f
                    : name.Contains("skirt") ? 0.55f
                    : 1.0f;

                swayBones.Add(new PoseBone
                {
                    Bone = bone,
                    Phase = depth * 0.38f + swayBones.Count * 0.17f,
                    Amplitude = amplitude / (1f + depth * 0.45f)
                });
            }
        }

        private void Update()
        {
            RestoreProceduralPose();
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;

            // WHY: Only run T-pose fallback if no valid Animator controller is active.
            if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController)
                ApplyGracefulIdleFallback();
            else if (animator.isInitialized)
            {
                ApplyUpperBody(deltaTime);
            }
            UpdateGaze(deltaTime);

            if (enableSecondarySway && swayStrength > 0f && (!secondaryMotion || !secondaryMotion.isActiveAndEnabled))
                UpdateSway(deltaTime);

            if (enableBlinking && blinkBindings.Count > 0)
                UpdateBlink(deltaTime);

            UpdateFaceVectors();
        }

        private void ApplyUpperBody(float dt)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            float weight = state.IsName("Locomotion") ? 1f : 0f;
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                float t = animator.GetAnimatorTransitionInfo(0).normalizedTime;
                weight = Mathf.SmoothStep(weight, next.IsName("Locomotion") ? 1f : 0f, t);
                if (next.IsName("Locomotion")) state = next;
            }

            var target = motionFrame == Time.frameCount ? requestedMotion * weight : Vector2.zero;
            motion = Vector2.Lerp(motion, target, 1f - Mathf.Exp(-10f * dt));
            bool drawn = boundWeapon && boundWeapon.gameObject.activeInHierarchy;
            drawWeight = drawn ? Mathf.MoveTowards(drawWeight, 1f, dt / 0.12f) : 0f;
            if (weight <= 0f) return;

            float stride = Mathf.Sin(state.normalizedTime * Mathf.PI * 2f) * motion.x;
            ApplyPosture(stride, weight);
            if (drawn)
                HoldAstrolabe(weight * Mathf.SmoothStep(0f, 1f, drawWeight));
        }

        private void ApplyPosture(float stride, float weight)
        {
            float phase = Time.time * 1.76f;
            float ease = 1f - 0.55f * motion.x;
            float breath = Mathf.Sin(phase) * ease;
            float lift = Mathf.Sin(phase - 0.42f) * ease;
            float sway = Mathf.Sin(phase * 0.55f) * ease;

            // WHY: Counter-rotate above the hip joint so the Animator's planted feet and pelvis remain untouched.
            Offset(waistPose, new Vector3(0f, stride * 2.3f, 1.5f * stride - 3.4f * motion.y));
            Offset(spinePose, new Vector3(-0.95f * breath, -1.4f * stride + 0.62f * sway,
                -0.8f * stride - 2f * motion.y + 0.42f * sway));
            float turn = 0.76f * sway - 1.25f * stride;
            Offset(leftShoulderPose, new Vector3(0f, turn, 2.2f - 0.82f * lift));
            Offset(rightShoulderPose, new Vector3(0f, turn, -1.3f + 0.72f * lift));

            if (spineBone)
            {
                chestRest = spineBone.localPosition;
                spineBone.position += transform.up * (0.0032f * breath * weight);
                chestRaised = spineBone.localPosition;
                raisedChest = true;
            }

            void Offset(PoseBone pose, Vector3 angles)
            {
                if (!pose.Bone) return;
                var basis = transform.rotation * (reverseFacing ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
                var local = Quaternion.Inverse(pose.Bone.rotation) * basis;
                pose.Apply(pose.Bone.localRotation * local * Quaternion.Euler(angles * weight) * Quaternion.Inverse(local));
            }
        }

        private Transform ResolveBoneByNames(params string[] names)
        {
            if (rigTransforms == null) return null;
            foreach (string target in names)
            {
                foreach (Transform t in rigTransforms)
                {
                    if (t && string.Equals(t.name, target, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return null;
        }

        // Lowers arms from horizontal T-pose into a soft Genshin-style resting silhouette whenever no clip overrides them.
        public void ApplyGracefulIdleFallback()
        {
            InitializeRig();
            float t = Application.isPlaying ? Time.time : 0f;
            float breathe = Mathf.Sin(t * 1.85f) * 1.6f;

            if (leftUpperArmBone && leftLowerArmBone)
            {
                Vector3 armDir = (leftLowerArmBone.position - leftUpperArmBone.position).normalized;
                if (Mathf.Abs(armDir.y) < 0.35f)
                {
                    Quaternion drop = Quaternion.AngleAxis(74f + breathe * 0.6f, Vector3.Cross(armDir, Vector3.down).normalized);
                    Quaternion parentRot = leftUpperArmBone.parent ? leftUpperArmBone.parent.rotation : Quaternion.identity;
                    leftUpperArmPose.Apply(Quaternion.Inverse(parentRot) * drop * leftUpperArmBone.rotation);

                    Quaternion bend = Quaternion.AngleAxis(-18f, reverseFacing ? -transform.right : transform.right);
                    Quaternion lParent = leftLowerArmBone.parent ? leftLowerArmBone.parent.rotation : Quaternion.identity;
                    leftLowerArmPose.Apply(Quaternion.Inverse(lParent) * bend * leftLowerArmBone.rotation);
                }
            }

            if (rightUpperArmBone && rightLowerArmBone)
            {
                Vector3 armDir = (rightLowerArmBone.position - rightUpperArmBone.position).normalized;
                if (Mathf.Abs(armDir.y) < 0.35f)
                {
                    Quaternion drop = Quaternion.AngleAxis(70f - breathe * 0.6f, Vector3.Cross(armDir, Vector3.down).normalized);
                    Quaternion parentRot = rightUpperArmBone.parent ? rightUpperArmBone.parent.rotation : Quaternion.identity;
                    rightUpperArmPose.Apply(Quaternion.Inverse(parentRot) * drop * rightUpperArmBone.rotation);

                    Quaternion bend = Quaternion.AngleAxis(-22f, reverseFacing ? -transform.right : transform.right);
                    Quaternion rParent = rightLowerArmBone.parent ? rightLowerArmBone.parent.rotation : Quaternion.identity;
                    rightLowerArmPose.Apply(Quaternion.Inverse(rParent) * bend * rightLowerArmBone.rotation);
                }
            }

            if (Application.isPlaying)
                ApplyPosture(0f, 1f);
        }

        private void UpdateGaze(float deltaTime)
        {
            if (!head && !neck)
                return;

            Transform pivot = head ? head : neck;
            Vector2 desired = Vector2.zero;
            float weight = gazeWeight;
            Vector3 target = gazeTarget;
            if (weight <= 0f || motionFrame != Time.frameCount)
            {
                if (!gazeCamera || !gazeCamera.isActiveAndEnabled) gazeCamera = Camera.main;
                weight = gazeCamera ? 0.72f * (1f - motion.x) : 0f;
                if (gazeCamera) target = gazeCamera.transform.position;
            }
            Vector3 direction = target - pivot.position;

            if (weight > 0f && direction.sqrMagnitude > 0.0001f)
            {
                Vector3 local = transform.InverseTransformDirection(direction.normalized);
                if (reverseFacing)
                    local = new Vector3(-local.x, local.y, -local.z);
                // WHY: Track the remaining angle after the animated head turn, including during casts.
                Vector3 forward = head ? head.rotation * headAxisCorrection * Vector3.forward
                    : reverseFacing ? -transform.forward : transform.forward;
                Vector3 aim = direction.normalized;
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, transform.up),
                    Vector3.ProjectOnPlane(aim, transform.up), transform.up);
                float pitch = (Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f))
                    - Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, transform.up), -1f, 1f))) * Mathf.Rad2Deg;

                float facing = Mathf.Min(local.z, Vector3.Dot(forward, aim));
                weight *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.65f, facing));
                desired.x = Mathf.Clamp(yaw, -MaxYaw, MaxYaw) * weight;
                desired.y = Mathf.Clamp(pitch, -MaxPitch, MaxPitch) * weight;
            }

            float blend = 1f - Mathf.Exp(-gazeResponsiveness * deltaTime);
            gazeAngles = Vector2.Lerp(gazeAngles, desired, blend);

            if (gazeAngles.sqrMagnitude < 0.0001f)
                return;

            if (neck)
                RotateGazeBone(neckPose, head ? 0.35f : 1f);

            if (head)
                RotateGazeBone(headPose, neck ? 0.65f : 1f);
        }

        private void RotateGazeBone(PoseBone pose, float fraction)
        {
            Transform bone = pose.Bone;
            Quaternion parentRotation = bone.parent ? bone.parent.rotation : Quaternion.identity;

            Quaternion yaw = Quaternion.AngleAxis(gazeAngles.x * fraction, transform.up);
            Quaternion pitch = Quaternion.AngleAxis(-gazeAngles.y * fraction, reverseFacing ? -transform.right : transform.right);

            Quaternion localRotation = Quaternion.Inverse(parentRotation)
                * yaw * pitch * bone.rotation;

            pose.Apply(localRotation);
        }

        private void UpdateSway(float deltaTime)
        {
            windTime = Mathf.Repeat(windTime + deltaTime, 2000f * Mathf.PI);

            foreach (PoseBone pose in swayBones)
            {
                if (!pose.Bone)
                    continue;

                float phase = pose.Phase;
                float strength = Mathf.Min(2.5f, pose.Amplitude * swayStrength);

                float roll = Mathf.Sin(windTime * 1.35f + phase) * 0.68f
                    + Mathf.Sin(windTime * 2.17f + phase * 1.3f) * 0.32f;

                float pitch = Mathf.Sin(windTime * 1.13f + phase + 0.7f) * 0.55f;

                Quaternion offset = Quaternion.Euler(pitch * strength, 0f, roll * strength);
                pose.Apply(pose.Bone.localRotation * offset);
            }
        }

        private void UpdateBlink(float deltaTime)
        {
            if (!blinking)
            {
                blinkTimer -= deltaTime;

                if (blinkTimer > 0f)
                    return;

                blinking = true;
                blinkTimer = 0f;
            }

            blinkTimer += deltaTime;

            float closeEnd = BlinkCloseTime;
            float holdEnd = closeEnd + BlinkHoldTime;
            float openEnd = holdEnd + BlinkOpenTime;

            if (blinkTimer >= openEnd)
            {
                blinking = false;
                blinkTimer = UnityEngine.Random.Range(3.5f, 5.2f);
                return;
            }

            float amount = blinkTimer < closeEnd
                ? Mathf.SmoothStep(0f, 1f, blinkTimer / BlinkCloseTime)
                : blinkTimer < holdEnd
                    ? 1f
                    : Mathf.SmoothStep(1f, 0f, (blinkTimer - holdEnd) / BlinkOpenTime);

            foreach (BlinkBinding binding in blinkBindings)
            {
                if (!binding.Renderer || !binding.Mesh
                    || binding.Renderer.sharedMesh != binding.Mesh)
                    continue;

                binding.OriginalWeight = binding.Renderer.GetBlendShapeWeight(binding.Index);
                binding.AppliedWeight = Mathf.Lerp(binding.OriginalWeight, Mathf.Max(binding.OriginalWeight, binding.ClosedWeight), amount);
                binding.Renderer.SetBlendShapeWeight(binding.Index, binding.AppliedWeight);
                binding.Applied = true;
            }
        }

        private void UpdateFaceVectors()
        {
            Quaternion orientation = head
                ? head.rotation * headAxisCorrection
                : transform.rotation;

            Vector3 forward = orientation * Vector3.forward;
            Vector3 up = orientation * Vector3.up;

            Vector4 forwardVector = new(forward.x, forward.y, forward.z, 0f);
            Vector4 upVector = new(up.x, up.y, up.z, 0f);

            foreach (Material material in faceMaterials)
            {
                if (!material)
                    continue;

                material.SetVector(FaceForwardId, forwardVector);
                material.SetVector(FaceUpId, upVector);
            }
        }

        private void RestoreProceduralPose()
        {
            weaponPose.Restore();
            leftLowerArmPose.Restore();
            rightLowerArmPose.Restore();
            leftUpperArmPose.Restore();
            rightUpperArmPose.Restore();
            spinePose.Restore();
            waistPose.Restore();
            leftShoulderPose.Restore();
            rightShoulderPose.Restore();
            if (raisedChest && spineBone && spineBone.localPosition == chestRaised)
                spineBone.localPosition = chestRest;
            raisedChest = false;
            headPose.Restore();
            neckPose.Restore();

            foreach (PoseBone pose in swayBones)
                pose.Restore();

            foreach (BlinkBinding binding in blinkBindings)
            {
                if (!binding.Applied)
                    continue;

                if (binding.Renderer && binding.Mesh
                    && binding.Renderer.sharedMesh == binding.Mesh
                    && Mathf.Abs(binding.Renderer.GetBlendShapeWeight(binding.Index)
                        - binding.AppliedWeight) < 0.01f)
                {
                    binding.Renderer.SetBlendShapeWeight(
                        binding.Index, binding.OriginalWeight);
                }

                binding.Applied = false;
            }
        }

        private void OnDisable()
        {
            RestoreProceduralPose();

            gazeAngles = Vector2.zero;
            gazeWeight = 0f;
            motion = Vector2.zero;
            drawWeight = 0f;
            motionFrame = -1;
            blinking = false;
            blinkTimer = UnityEngine.Random.Range(3.5f, 5.2f);
        }

        private void OnDestroy()
        {
            RestoreProceduralPose();
            if (runtimeAvatar)
            {
                if (animator && animator.avatar == runtimeAvatar) animator.avatar = null;
                Destroy(runtimeAvatar);
            }

            if (materialInstances.Count == 0)
                return;

            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i]
                        || !originalMaterials.TryGetValue(materials[i], out Material original))
                        continue;

                    materials[i] = original;
                    changed = true;
                }

                if (changed)
                    renderer.sharedMaterials = materials;
            }

            foreach (Material instance in materialInstances.Values)
            {
                if (!instance)
                    continue;

                if (Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
            }

            materialInstances.Clear();
            originalMaterials.Clear();
            faceMaterials.Clear();
        }
    }
}
