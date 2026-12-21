using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CoastalSanctuary.Runtime
{
    public enum GameScreenMode
    {
        Loading, Title, Play, Heroes, System, Shop, Inventory,
        Quests, Campaign, Map, TimeWeather, Settings, Sit
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public class GenshinCombatController : MonoBehaviour
    {
        [Header("Scene")]
        public GenshinCameraRig CameraRig;
        public Transform HeroContainer;
        public Transform ShowcasePedestal;
        public GameObject[] HeroModels = new GameObject[6];
        public GameObject[] WeaponModels = new GameObject[6];
        public Transform[] SitAnchors;
        public CampaignBossDirector BossDirector;
        public SanctuaryWeatherManager WeatherManager;

        [Header("Movement")]
        [Min(0.1f)] public float WalkSpeed = 4.8f;
        [Min(0.1f)] public float SprintSpeed = 8.2f;
        [Min(0.1f)] public float DashSpeed = 20f;
        [Min(0.1f)] public float JumpHeight = 1.65f;
        [Min(0.1f)] public float Gravity = 25f;
        [Min(0.01f)] public float TurnSmoothTime = 0.085f;
        [Min(1f)] public float MaxStamina = 100f;
        [Min(0.1f)] public float BenchInteractionRange = 2.4f;

        [Header("Combat")]
        public int MeleeHeroIndex;
        public int RangedHeroIndex = 1;
        [Min(0.1f)] public float MeleeRange = 3.4f;
        [Min(1f)] public float ProjectileSpeed = 24f;
        [Min(1f)] public float ProjectileRange = 38f;
        public Material CombatEffectMaterial;

        public GameScreenMode ActiveMode { get; private set; } = GameScreenMode.Loading;
        public float Stamina { get; private set; } = 100f;
        public float PlayerHp { get; private set; } = 100f;
        public float PlayerMaxHp { get; private set; } = 100f;
        public float[] SkillCooldowns { get; } = new float[5];
        public float[] SkillMaxCooldowns { get; } = new float[5];
        public bool WeaponVisible { get; private set; }
        public bool ShowcasePoseActive { get; private set; }
        public int ShowcaseTab { get; private set; }
        public float NearBenchDistance { get; private set; } = float.PositiveInfinity;

        const float DashDuration = 0.18f;
        const float DashCost = 18f;
        const float SprintDrain = 12f;
        const float RegenRate = 20f;
        const float RegenDelay = 0.6f;
        const float CoyoteDuration = 0.12f;
        const float WeaponStowDelay = 4.5f;
        const float ComboWindow = 0.95f;

        static readonly float[] Cooldowns = { 0.31f, 7f, 9f, 12f, 20f };
        static readonly float[] Damage = { 18f, 46f, 62f, 85f, 145f };
        static readonly float[] ComboDamage = { 1f, 1.2f, 1.65f };
        static readonly Color Sapphire = new Color(0.12f, 0.55f, 1f, 1f);
        static readonly Color[] SkillLight =
        {
            Sapphire, new Color(0.09f, 0.88f, 0.94f), new Color(0.45f, 0.57f, 1f),
            new Color(1f, 0.46f, 0.16f), new Color(1f, 0.78f, 0.28f)
        };

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int DashId = Animator.StringToHash("Dash");
        static readonly int SitId = Animator.StringToHash("Sit");
        static readonly int PoseId = Animator.StringToHash("Pose");
        static readonly int[] AttackIds =
        {
            Animator.StringToHash("Attack1"),
            Animator.StringToHash("Attack2"),
            Animator.StringToHash("Attack3")
        };
        static readonly int[] SkillIds =
        {
            0, Animator.StringToHash("SkillQ"), Animator.StringToHash("SkillX"),
            Animator.StringToHash("SkillE"), Animator.StringToHash("SkillR")
        };

        CharacterController controller;
        Transform view;
        Transform nearestBench;
        Animator animator;
        readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();

        int activeHero;
        int partySlot;
        int combo;
        float comboTimer;
        float verticalSpeed;
        float turnVelocity;
        float coyoteTimer;
        float dashTimer;
        float dashCooldown;
        float regenTimer;
        float weaponTimer;
        float hitstop;
        float attackLock;
        float landingOffset;
        float landingVelocity;
        float animatorSpeed = 1f;
        bool wasGrounded;
        bool exhausted;
        bool initialized;
        Vector3 planarVelocity;
        Vector3 dashDirection;
        Vector3 visualOrigin;
        Vector3 standingPosition;
        Quaternion standingRotation;

        Transform showcaseRoot;
        Transform originalParent;
        Vector3 originalPosition;
        Quaternion originalRotation;
        Vector3 originalScale;
        Material effectMaterial;
        Mesh sphereMesh;
        bool ownsMaterial;

        CampaignBossDirector boundDirector;
        MethodInfo hitMethod;
        ParameterInfo[] hitParameters;
        object[] hitArguments;
        MemberInfo campaignMember;
        Type campaignStateType;

        sealed class Effect
        {
            public GameObject Root;
            public TrailRenderer Trail;
            public Vector3 Origin;
            public Vector3 Direction;
            public Vector3 Previous;
            public float Age;
            public float Duration;
            public float Radius;
            public float Damage;
            public int Slot;
            public bool Ranged;
            public bool Hit;
            public bool Reverse;
        }

        readonly List<Effect> effects = new(12);
        readonly Gradient[] trailColors = new Gradient[SkillLight.Length];
        readonly AnimationCurve trailWidth = new(new Keyframe(0f, 0.1f),
            new Keyframe(0.22f, 1f), new Keyframe(1f, 0f));

        bool Playing => ActiveMode == GameScreenMode.Play;
        bool Ranged => partySlot == 1;
        bool CanAct => Playing && PlayerHp > 0f && hitstop <= 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();

            if (!CameraRig) CameraRig = UnityEngine.Object.FindFirstObjectByType<GenshinCameraRig>();
            if (!BossDirector) BossDirector = UnityEngine.Object.FindFirstObjectByType<CampaignBossDirector>();
            if (!WeatherManager) WeatherManager = UnityEngine.Object.FindFirstObjectByType<SanctuaryWeatherManager>();

            ResolveView();
            MaxStamina = Mathf.Max(1f, MaxStamina);
            Stamina = MaxStamina;
            Array.Copy(Cooldowns, SkillMaxCooldowns, Cooldowns.Length);

            if (HeroContainer) visualOrigin = HeroContainer.localPosition;

            initialized = true;
            SetActiveHeroModel(MeleeHeroIndex);
            RefreshWeapon();
            FindNearestBench();
        }

        void ResolveView()
        {
            Camera camera = CameraRig ? CameraRig.GetComponentInChildren<Camera>(true) : null;
            if (!camera) camera = Camera.main;
            view = camera ? camera.transform : CameraRig ? CameraRig.transform : null;
        }

        void Update()
        {
            if (!initialized) return;

            float dt = Time.deltaTime;
            FindNearestBench();

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (ActiveMode == GameScreenMode.Sit)
            {
                if (keyboard != null &&
                    (keyboard.fKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                    TriggerSitToggle();

                return;
            }

            if (!Playing) return;

            if (hitstop > 0f)
            {
                hitstop = Mathf.Max(0f, hitstop - Time.unscaledDeltaTime);
                if (hitstop <= 0f) RestoreAnimatorSpeed();
                return;
            }

            for (int i = 0; i < SkillCooldowns.Length; i++)
                SkillCooldowns[i] = Mathf.Max(0f, SkillCooldowns[i] - dt);

            attackLock = Mathf.Max(0f, attackLock - dt);
            dashCooldown = Mathf.Max(0f, dashCooldown - dt);
            comboTimer = Mathf.Max(0f, comboTimer - dt);
            weaponTimer = Mathf.Max(0f, weaponTimer - dt);

            if (comboTimer <= 0f) combo = 0;

            if (PlayerHp > 0f)
            {
                if (keyboard != null)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame) SwapParty(0);
                    if (keyboard.digit2Key.wasPressedThisFrame) SwapParty(1);
                    if (keyboard.fKey.wasPressedThisFrame) TriggerSitToggle();

                    if (!Playing) return;

                    if (keyboard.leftShiftKey.wasPressedThisFrame ||
                        keyboard.rightShiftKey.wasPressedThisFrame)
                        TriggerDash();

                    if (keyboard.qKey.wasPressedThisFrame) TriggerSkill(1);
                    if (keyboard.xKey.wasPressedThisFrame) TriggerSkill(2);
                    if (keyboard.eKey.wasPressedThisFrame) TriggerSkill(3);
                    if (keyboard.rKey.wasPressedThisFrame) TriggerSkill(4);
                }

                if ((keyboard != null && keyboard.kKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame))
                    TriggerSkill(0);
            }

            UpdateMovement(keyboard, dt);
            UpdateEffects(dt);
            RefreshWeapon();
        }

        Vector3 ReadDirection(Keyboard keyboard)
        {
            if (keyboard == null || PlayerHp <= 0f) return Vector3.zero;

            float x = (keyboard.dKey.isPressed ? 1f : 0f) -
                      (keyboard.aKey.isPressed ? 1f : 0f);
            float z = (keyboard.wKey.isPressed ? 1f : 0f) -
                      (keyboard.sKey.isPressed ? 1f : 0f);

            if (!view) ResolveView();

            float yaw = view ? view.eulerAngles.y : transform.eulerAngles.y;
            return Quaternion.Euler(0f, yaw, 0f) *
                   Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
        }

        void UpdateMovement(Keyboard keyboard, float dt)
        {
            if (!controller || !controller.enabled || dt <= 0f) return;

            Vector3 direction = ReadDirection(keyboard);
            bool moving = direction.sqrMagnitude > 0.01f;
            bool grounded = controller.isGrounded;
            bool dashing = dashTimer > 0f;
            bool shift = keyboard != null &&
                         (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);

            if (grounded && verticalSpeed <= 0f)
            {
                coyoteTimer = CoyoteDuration;
                verticalSpeed = -2f;
            }
            else coyoteTimer = Mathf.Max(0f, coyoteTimer - dt);

            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame &&
                coyoteTimer > 0f && !dashing && PlayerHp > 0f)
            {
                verticalSpeed = Mathf.Sqrt(2f * Gravity * JumpHeight);
                coyoteTimer = 0f;
                FireTrigger(JumpId);
            }

            bool sprinting = shift && moving && !dashing && !exhausted &&
                             Stamina > 0f && attackLock <= 0f;

            if (sprinting)
            {
                SpendStamina(SprintDrain * dt);
                if (Stamina <= 0f) exhausted = true;
            }
            else if (!dashing)
            {
                regenTimer = Mathf.Max(0f, regenTimer - dt);
                if (regenTimer <= 0f)
                    Stamina = Mathf.Min(MaxStamina, Stamina + RegenRate * dt);

                if (Stamina >= Mathf.Min(18f, MaxStamina)) exhausted = false;
            }

            if (dashing)
            {
                float step = Mathf.Min(dt, dashTimer);
                dashTimer -= step;
                planarVelocity = dashDirection * (DashSpeed * step / dt);
            }
            else
            {
                float speed = sprinting ? SprintSpeed : WalkSpeed;
                if (attackLock > 0f) speed *= 0.35f;

                planarVelocity = Vector3.MoveTowards(
                    planarVelocity, direction * speed, (grounded ? 42f : 16f) * dt);

                if (moving)
                {
                    float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw,
                        ref turnVelocity, TurnSmoothTime, Mathf.Infinity, dt);
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }

            verticalSpeed = Mathf.Max(verticalSpeed - Gravity * dt, -45f);
            float impactSpeed = verticalSpeed;
            CollisionFlags flags = controller.Move(
                (planarVelocity + Vector3.up * verticalSpeed) * dt);

            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;

            bool landed = (flags & CollisionFlags.Below) != 0;
            if (landed && !wasGrounded && impactSpeed < -4f)
                landingOffset = -Mathf.Clamp(-impactSpeed * 0.009f, 0.035f, 0.14f);

            if (landed && verticalSpeed < 0f) verticalSpeed = -2f;
            wasGrounded = landed;

            landingOffset = Mathf.SmoothDamp(landingOffset, 0f, ref landingVelocity,
                0.11f, Mathf.Infinity, dt);

            if (HeroContainer && HeroContainer != transform && !showcaseRoot)
                HeroContainer.localPosition = visualOrigin + Vector3.up * landingOffset;

            if (HasParameter(SpeedId, AnimatorControllerParameterType.Float))
            {
                // WHY: The locomotion tree has thresholds at 0, 0.5 and 1.
                float velocity = planarVelocity.magnitude;
                float blend = velocity <= WalkSpeed
                    ? 0.5f * Mathf.InverseLerp(0f, WalkSpeed, velocity)
                    : 0.5f + 0.5f * Mathf.InverseLerp(WalkSpeed, SprintSpeed, velocity);
                animator.SetFloat(SpeedId, blend, 0.09f, dt);
            }

            SetBool(GroundedId, landed);
        }

        void SpendStamina(float amount)
        {
            Stamina = Mathf.Max(0f, Stamina - amount);
            regenTimer = RegenDelay;
        }

        public void TriggerDash()
        {
            if (!CanAct || dashTimer > 0f || dashCooldown > 0f || Stamina < DashCost) return;

            dashDirection = ReadDirection(Keyboard.current);
            if (dashDirection.sqrMagnitude < 0.01f) dashDirection = transform.forward;

            dashDirection.Normalize();
            transform.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);
            turnVelocity = 0f;
            dashTimer = DashDuration;
            dashCooldown = 0.55f;
            attackLock = 0f;
            SpendStamina(DashCost);
            FireTrigger(DashId);
        }

        public void SetMode(GameScreenMode mode)
        {
            if (ActiveMode == mode) return;

            if (ActiveMode == GameScreenMode.Heroes)
            {
                RestoreShowcase();
                ShowcasePoseActive = false;
                SetBool(PoseId, false);
            }

            if (ActiveMode == GameScreenMode.Sit)
            {
                SetBool(SitId, false);
                TeleportTo(standingPosition, standingRotation.eulerAngles.y);
            }

            if (mode == GameScreenMode.Sit)
            {
                FindNearestBench();
                if (!nearestBench || NearBenchDistance > BenchInteractionRange ||
                    ActiveMode != GameScreenMode.Play) return;

                standingPosition = transform.position;
                standingRotation = transform.rotation;
                TeleportTo(nearestBench.position, nearestBench.eulerAngles.y);
                SetBool(SitId, true);
            }

            ActiveMode = mode;

            if (!Playing)
            {
                dashTimer = attackLock = hitstop = comboTimer = weaponTimer = 0f;
                planarVelocity = Vector3.zero;
                combo = 0;
                RestoreAnimatorSpeed();
                ClearEffects();
            }

            if (mode == GameScreenMode.Heroes)
            {
                ShowcaseTab = 0;
                PlaceShowcase();
            }

            RefreshWeapon();
        }

        public void SetShowcaseTab(int tab)
        {
            ShowcaseTab = Mathf.Max(0, tab);
            RefreshWeapon();
        }

        public void ToggleShowcasePose()
        {
            if (ActiveMode != GameScreenMode.Heroes) return;

            ShowcasePoseActive = !ShowcasePoseActive;
            SetBool(PoseId, ShowcasePoseActive);
            RefreshWeapon();
        }

        void PlaceShowcase()
        {
            if (!ShowcasePedestal || !HeroContainer || HeroContainer == transform ||
                ShowcasePedestal.IsChildOf(HeroContainer) || showcaseRoot) return;

            showcaseRoot = HeroContainer;
            originalParent = showcaseRoot.parent;
            originalPosition = showcaseRoot.localPosition;
            originalRotation = showcaseRoot.localRotation;
            originalScale = showcaseRoot.localScale;

            showcaseRoot.SetParent(ShowcasePedestal, false);
            showcaseRoot.localPosition = Vector3.zero;
            showcaseRoot.localRotation = Quaternion.identity;
        }

        void RestoreShowcase()
        {
            if (!showcaseRoot) return;

            showcaseRoot.SetParent(originalParent, false);
            showcaseRoot.localPosition = originalPosition;
            showcaseRoot.localRotation = originalRotation;
            showcaseRoot.localScale = originalScale;
            showcaseRoot = null;
        }

        public void SwapParty(int slot)
        {
            if (!Playing || PlayerHp <= 0f || (uint)slot > 1u) return;

            int index = slot == 0 ? MeleeHeroIndex : RangedHeroIndex;
            if (HeroModels == null || (uint)index >= (uint)HeroModels.Length ||
                !HeroModels[index]) return;

            partySlot = slot;
            combo = 0;
            comboTimer = attackLock = 0f;
            SetActiveHeroModel(index);
        }

        public void SetActiveHeroModel(int heroIndex)
        {
            if (HeroModels == null || (uint)heroIndex >= (uint)HeroModels.Length) return;

            RestoreAnimatorSpeed();
            activeHero = heroIndex;

            if (heroIndex == RangedHeroIndex) partySlot = 1;
            else if (heroIndex == MeleeHeroIndex) partySlot = 0;

            for (int i = 0; i < HeroModels.Length; i++)
                if (HeroModels[i] && HeroModels[i] != gameObject)
                    HeroModels[i].SetActive(i == heroIndex);

            GameObject model = HeroModels[heroIndex];
            animator = model ? model.GetComponentInChildren<Animator>(true) : null;
            parameters.Clear();

            if (animator && animator.runtimeAnimatorController)
            {
                animatorSpeed = animator.speed;
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                    parameters[parameter.nameHash] = parameter.type;
            }

            SetBool(PoseId, ShowcasePoseActive);
            SetBool(SitId, ActiveMode == GameScreenMode.Sit);
            RefreshWeapon();
        }

        bool HasParameter(int id, AnimatorControllerParameterType type) =>
            animator && animator.runtimeAnimatorController &&
            parameters.TryGetValue(id, out var actual) && actual == type;

        void SetBool(int id, bool value)
        {
            if (HasParameter(id, AnimatorControllerParameterType.Bool))
                animator.SetBool(id, value);
        }

        void FireTrigger(int id)
        {
            if (HasParameter(id, AnimatorControllerParameterType.Trigger))
                animator.SetTrigger(id);
        }

        bool CampaignActive()
        {
            var state = SanctuaryGameState.Instance;
            if (state == null) return false;

            Type type = state.GetType();
            if (campaignStateType != type)
            {
                campaignStateType = type;
                campaignMember = null;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;

                foreach (string name in new[] { "CampaignActive", "IsCampaignActive", "InCampaign" })
                {
                    PropertyInfo property = type.GetProperty(name, flags);
                    if (property != null && property.CanRead && property.PropertyType == typeof(bool))
                    {
                        campaignMember = property;
                        break;
                    }

                    FieldInfo field = type.GetField(name, flags);
                    if (field != null && field.FieldType == typeof(bool))
                    {
                        campaignMember = field;
                        break;
                    }
                }
            }

            return campaignMember switch
            {
                PropertyInfo property => (bool)property.GetValue(state),
                FieldInfo field => (bool)field.GetValue(state),
                _ => false
            };
        }

        void RefreshWeapon()
        {
            WeaponVisible = ActiveMode switch
            {
                GameScreenMode.Heroes => ShowcaseTab == 1 || ShowcasePoseActive,
                GameScreenMode.Play => PlayerHp > 0f && (weaponTimer > 0f || CampaignActive()),
                GameScreenMode.Campaign => true,
                _ => false
            };

            if (WeaponModels == null) return;

            for (int i = 0; i < WeaponModels.Length; i++)
            {
                GameObject weapon = WeaponModels[i];
                bool visible = WeaponVisible && i == activeHero;

                if (weapon && weapon != gameObject && weapon.activeSelf != visible)
                    weapon.SetActive(visible);
            }
        }

        public void TriggerSkill(int slot)
        {
            if (!CanAct || (uint)slot >= 5u || SkillCooldowns[slot] > 0f ||
                attackLock > 0f || dashTimer > 0f) return;

            int hit = combo;
            float damage = Damage[slot];

            if (slot == 0)
            {
                damage *= ComboDamage[hit];
                combo = (combo + 1) % 3;
                comboTimer = ComboWindow;
                FireTrigger(AttackIds[hit]);
            }
            else
            {
                combo = 0;
                comboTimer = 0f;
                FireTrigger(SkillIds[slot]);
            }

            SkillCooldowns[slot] = SkillMaxCooldowns[slot];
            attackLock = slot == 0 ? 0.21f : 0.34f;
            weaponTimer = WeaponStowDelay;
            RefreshWeapon();
            SpawnEffect(slot, damage, hit);
        }

        void EnsureEffectResources()
        {
            if (effectMaterial) return;

            if (CombatEffectMaterial)
            {
                effectMaterial = CombatEffectMaterial;
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) return;

            effectMaterial = new Material(shader) { name = "Sanctuary Starlight" };
            ownsMaterial = true;

            if (effectMaterial.HasProperty("_Surface")) effectMaterial.SetFloat("_Surface", 1f);
            if (effectMaterial.HasProperty("_SrcBlend"))
                effectMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (effectMaterial.HasProperty("_DstBlend"))
                effectMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            if (effectMaterial.HasProperty("_ZWrite")) effectMaterial.SetFloat("_ZWrite", 0f);

            if (effectMaterial.HasProperty("_Cull")) effectMaterial.SetFloat("_Cull", (float)CullMode.Off);
            effectMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            effectMaterial.renderQueue = (int)RenderQueue.Transparent;
        }

        void SpawnEffect(int slot, float damage, int hit)
        {
            EnsureEffectResources();

            Vector3 origin = transform.position + Vector3.up * 1.15f;
            Vector3 direction = transform.forward;

            if (Ranged && BossDirector && BossDirector.isActiveAndEnabled)
            {
                Vector3 aim = BossDirector.transform.position + Vector3.up * 1.1f - origin;
                if (aim.sqrMagnitude > 0.01f && Vector3.Dot(direction, aim.normalized) > 0.35f)
                    direction = aim.normalized;
            }

            var effect = new Effect
            {
                Root = new GameObject(Ranged ? "Starlight" : "Sapphire Arc"),
                Origin = origin,
                Direction = direction,
                Previous = origin,
                Duration = Ranged ? ProjectileRange / Mathf.Max(1f, ProjectileSpeed) : 0.24f,
                Radius = Ranged ? 0.85f + slot * 0.13f : MeleeRange + slot * 0.32f,
                Damage = damage,
                Slot = slot,
                Ranged = Ranged,
                Reverse = hit == 1
            };

            Transform root = effect.Root.transform;
            root.position = Ranged ? origin : ArcPosition(effect, 0f);

            if (effectMaterial)
            {
                TrailRenderer trail = effect.Root.AddComponent<TrailRenderer>();
                effect.Trail = trail;
                trail.sharedMaterial = effectMaterial;
                Color accent = SkillLight[slot];
                trail.time = Ranged ? 0.22f : 0.135f + slot * 0.012f;
                trail.widthCurve = trailWidth;
                trail.widthMultiplier = Ranged ? 0.16f : 0.21f + slot * 0.058f;
                if (trailColors[slot] == null)
                {
                    var spectrum = new Gradient();
                    spectrum.SetKeys(
                        new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(accent, 0.32f),
                            new GradientColorKey(Color.Lerp(accent, Sapphire, 0.6f), 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.84f, 0.3f),
                            new GradientAlphaKey(0f, 1f) });
                    trailColors[slot] = spectrum;
                }
                trail.colorGradient = trailColors[slot];
                trail.minVertexDistance = 0.025f;
                trail.numCornerVertices = 4;
                trail.numCapVertices = 4;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.Clear();
                trail.emitting = Ranged;
                if (!Ranged) trail.AddPosition(root.position);

                if (Ranged)
                {
                    if (!sphereMesh)
                    {
                        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        sphereMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
                        sphere.SetActive(false);
                        Destroy(sphere);
                    }

                    root.localScale = Vector3.one * (0.28f + slot * 0.045f);
                    effect.Root.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                    MeshRenderer renderer = effect.Root.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = effectMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;

                    var block = new MaterialPropertyBlock();
                    Color spark = Color.Lerp(accent, Color.white, 0.12f) * 1.65f;
                    spark.a = 1f;
                    block.SetColor("_BaseColor", spark);
                    block.SetColor("_Color", spark);
                    renderer.SetPropertyBlock(block);

                    Light glow = effect.Root.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = accent;
                    glow.range = 2.5f;
                    glow.intensity = 2.2f;
                    glow.shadows = LightShadows.None;
                }
            }

            effects.Add(effect);
        }

        static Vector3 ArcPosition(Effect effect, float t)
        {
            float halfSweep = effect.Slot == 4 ? 92f : 82f;
            float angle = Mathf.Lerp(-halfSweep, halfSweep, t) * (effect.Reverse ? -1f : 1f);
            float crest = Mathf.Sin(t * Mathf.PI);
            float height = effect.Slot switch
            {
                1 => 0.22f * crest - 0.4f,
                2 => Mathf.Lerp(-0.76f, 0.96f, t) + 0.22f * crest,
                3 => Mathf.Lerp(1.04f, -0.84f, t),
                4 => Mathf.Sin(t * Mathf.PI * 2f) * 0.65f,
                _ => crest * 0.42f - 0.18f
            };
            Vector3 radial = Quaternion.AngleAxis(angle, Vector3.up) * effect.Direction;
            return effect.Origin + radial * effect.Radius * (0.7f + 0.18f * crest) + Vector3.up * height;
        }

        void UpdateEffects(float dt)
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                Effect effect = effects[i];
                if (!effect.Root)
                {
                    effects.RemoveAt(i);
                    continue;
                }

                float previousT = effect.Age / effect.Duration;
                effect.Age += dt;
                float t = Mathf.Clamp01(effect.Age / effect.Duration);
                if (!effect.Ranged && effect.Trail)
                {
                    // WHY: A fast sweep needs more than one sample per frame at low frame rates.
                    int steps = Mathf.CeilToInt((t - previousT) * 48f);
                    for (int step = 1; step <= steps; step++)
                        effect.Trail.AddPosition(ArcPosition(effect, Mathf.Lerp(previousT, t, (float)step / steps)));
                }
                Vector3 position = effect.Ranged
                    ? effect.Origin + effect.Direction * (ProjectileRange * t)
                    : ArcPosition(effect, t);

                effect.Root.transform.position = position;

                if (!effect.Hit && BossDirector && BossDirector.isActiveAndEnabled)
                {
                    Vector3 target = BossDirector.transform.position + Vector3.up * 1.1f;
                    Vector3 offset = target - effect.Origin;
                    bool contact;

                    if (effect.Ranged)
                    {
                        Vector3 segment = position - effect.Previous;
                        float u = Mathf.Clamp01(Vector3.Dot(target - effect.Previous, segment) /
                                                Mathf.Max(segment.sqrMagnitude, 0.00001f));
                        contact = (target - effect.Previous - segment * u).sqrMagnitude
                                  <= effect.Radius * effect.Radius;
                    }
                    else
                    {
                        contact = t >= 0.32f && offset.sqrMagnitude <= effect.Radius * effect.Radius &&
                                  Vector3.Dot(effect.Direction, offset.normalized) >= -0.05f;
                    }

                    if (contact)
                    {
                        effect.Hit = true;

                        if (ApplyBossHit(effect, target))
                        {
                            hitstop = effect.Slot == 0 ? 0.045f : 0.065f;

                            if (animator && animator.speed > 0f)
                            {
                                animatorSpeed = animator.speed;
                                animator.speed = 0f;
                            }
                        }
                    }
                }

                effect.Previous = position;

                if (t < 1f && !(effect.Ranged && effect.Hit)) continue;

                if (effect.Trail)
                {
                    effect.Trail.emitting = false;
                    MeshRenderer mesh = effect.Root.GetComponent<MeshRenderer>();
                    if (mesh) mesh.enabled = false;
                    Light glow = effect.Root.GetComponent<Light>();
                    if (glow) glow.enabled = false;
                }

                Destroy(effect.Root, effect.Trail ? effect.Trail.time : 0f);
                effects.RemoveAt(i);
            }
        }

        bool ApplyBossHit(Effect effect, Vector3 point)
        {
            if (!BossDirector) return false;

            if (boundDirector != BossDirector)
            {
                boundDirector = BossDirector;
                hitMethod = null;

                foreach (MethodInfo method in BossDirector.GetType().GetMethods(
                             BindingFlags.Public | BindingFlags.Instance))
                {
                    if (method.Name != "ApplyPlayerHit" || method.ContainsGenericParameters) continue;

                    ParameterInfo[] args = method.GetParameters();
                    bool valid = false;

                    foreach (ParameterInfo arg in args)
                    {
                        Type type = arg.ParameterType;
                        if (type == typeof(float)) valid = true;
                        else if (type != typeof(int) && type != typeof(bool) &&
                                 type != typeof(Vector3) && type != typeof(string) &&
                                 type != typeof(Transform) && !arg.HasDefaultValue)
                        {
                            valid = false;
                            break;
                        }
                    }

                    if (!valid || (hitMethod != null && args.Length >= hitParameters.Length)) continue;

                    hitMethod = method;
                    hitParameters = args;
                    hitArguments = new object[args.Length];
                }

                if (hitMethod == null)
                    Debug.LogError("CampaignBossDirector requires a compatible ApplyPlayerHit method.", this);
            }

            if (hitMethod == null) return false;

            for (int i = 0; i < hitParameters.Length; i++)
            {
                ParameterInfo arg = hitParameters[i];
                Type type = arg.ParameterType;
                string name = arg.Name ?? string.Empty;

                if (type == typeof(float))
                    hitArguments[i] = name.Contains("range", StringComparison.OrdinalIgnoreCase)
                        ? effect.Radius : effect.Damage;
                else if (type == typeof(int))
                    hitArguments[i] = name.Contains("hero", StringComparison.OrdinalIgnoreCase)
                        ? activeHero : effect.Slot;
                else if (type == typeof(bool)) hitArguments[i] = effect.Ranged;
                else if (type == typeof(Transform)) hitArguments[i] = transform;
                else if (type == typeof(string))
                    hitArguments[i] = effect.Slot switch
                    {
                        1 => "Q", 2 => "X", 3 => "E", 4 => "R", _ => "Basic"
                    };
                else if (type == typeof(Vector3))
                    hitArguments[i] = name.Contains("dir", StringComparison.OrdinalIgnoreCase)
                        ? effect.Direction
                        : name.Contains("origin", StringComparison.OrdinalIgnoreCase)
                            ? effect.Origin : point;
                else hitArguments[i] = arg.DefaultValue;
            }

            object result = hitMethod.Invoke(BossDirector, hitArguments);
            return result is not bool accepted || accepted;
        }

        void FindNearestBench()
        {
            NearBenchDistance = float.PositiveInfinity;
            nearestBench = null;
            if (SitAnchors == null) return;

            foreach (Transform anchor in SitAnchors)
            {
                if (!anchor || !anchor.gameObject.activeInHierarchy) continue;

                float distance = Vector3.Distance(transform.position, anchor.position);
                if (distance >= NearBenchDistance) continue;

                NearBenchDistance = distance;
                nearestBench = anchor;
            }
        }

        public void TriggerSitToggle()
        {
            if (ActiveMode == GameScreenMode.Sit) SetMode(GameScreenMode.Play);
            else if (CanAct && dashTimer <= 0f) SetMode(GameScreenMode.Sit);
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            if (!controller) controller = GetComponent<CharacterController>();

            bool enabledBefore = controller && controller.enabled;
            if (enabledBefore) controller.enabled = false;

            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            if (enabledBefore) controller.enabled = true;

            planarVelocity = Vector3.zero;
            verticalSpeed = turnVelocity = dashTimer = coyoteTimer = 0f;
            landingOffset = landingVelocity = 0f;
            wasGrounded = false;

            if (HeroContainer && HeroContainer != transform && !showcaseRoot)
                HeroContainer.localPosition = visualOrigin;

            FindNearestBench();
        }

        public void TakePlayerDamage(float amount)
        {
            if (!Playing || PlayerHp <= 0f || amount <= 0f || !float.IsFinite(amount)) return;

            PlayerHp = Mathf.Max(0f, PlayerHp - amount);

            if (PlayerHp <= 0f)
            {
                dashTimer = attackLock = weaponTimer = hitstop = 0f;
                planarVelocity = Vector3.zero;
                RestoreAnimatorSpeed();
                ClearEffects();
                RefreshWeapon();
            }
        }

        public void HealFull()
        {
            PlayerHp = PlayerMaxHp;
            Stamina = MaxStamina;
            exhausted = false;
            regenTimer = 0f;
            RefreshWeapon();
        }

        void RestoreAnimatorSpeed()
        {
            if (animator && animator.speed == 0f)
                animator.speed = animatorSpeed;
        }

        void ClearEffects()
        {
            foreach (Effect effect in effects)
                if (effect.Root) Destroy(effect.Root);

            effects.Clear();
        }

        void OnDisable()
        {
            hitstop = 0f;
            RestoreAnimatorSpeed();
            ClearEffects();
        }

        void OnDestroy()
        {
            RestoreShowcase();
            ClearEffects();

            if (ownsMaterial && effectMaterial)
                Destroy(effectMaterial);
        }
    }
}
