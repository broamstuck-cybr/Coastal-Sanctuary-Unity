using System;
using System.Collections.Generic;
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
        float aegisUntil;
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
        HeroVisualUpgrader visual;
        ElementalMesh fx;
        Transform liftRoot;
        Vector3 liftRest;

        sealed class Effect
        {
            public Vector3 Origin, Direction, Center;
            public float Age, Duration, ImpactAge, Radius, Damage;
            public int Slot, Combo;
            public bool Projectile;
        }

        readonly List<Effect> effects = new(12);
        Vector3 warTable = new(0f, 5.2f, -26f);
        public float LastTravelTime { get; private set; } = float.NegativeInfinity;
        public bool NearWarTable => Playing && PlayerHp > 0f && (!BossDirector || !BossDirector.IsActive)
            && (transform.position - warTable).sqrMagnitude <= 4.2f * 4.2f;

        bool Playing => ActiveMode == GameScreenMode.Play;
        bool Ranged => partySlot == 1;
        bool CanAct => Playing && PlayerHp > 0f && hitstop <= 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();

            if (!CameraRig) CameraRig = UnityEngine.Object.FindFirstObjectByType<GenshinCameraRig>();
            if (!BossDirector) BossDirector = UnityEngine.Object.FindFirstObjectByType<CampaignBossDirector>();
            if (!WeatherManager) WeatherManager = UnityEngine.Object.FindFirstObjectByType<SanctuaryWeatherManager>();

            // WHY: Prefer the imported landmark, which includes the glTF Z conversion.
            if (WeatherManager && WeatherManager.TryGetLandmark("RiftBossArena", out var gate))
                warTable = gate.position;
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
                    if (keyboard.fKey.wasPressedThisFrame && !NearWarTable) TriggerSitToggle();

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
            if (visual)
            {
                visual.SetMotion(planarVelocity.magnitude / SprintSpeed, turnVelocity, controller.isGrounded);
                bool aimed = TryTarget(out Vector3 target);
                visual.ApplyGaze(target + Vector3.up * 1.45f, aimed ? 1f : 0f);
            }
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
            Vector3 stepTarget = transform.position + (planarVelocity + Vector3.up * verticalSpeed) * dt;
            if (BossDirector && BossDirector.IsActive) stepTarget = BossDirector.ClampToArena(stepTarget);
            CollisionFlags flags = controller.Move(stepTarget - transform.position);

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
            SetCastLift(0f);
            activeHero = heroIndex;

            if (heroIndex == RangedHeroIndex) partySlot = 1;
            else if (heroIndex == MeleeHeroIndex) partySlot = 0;

            for (int i = 0; i < HeroModels.Length; i++)
                if (HeroModels[i] && HeroModels[i] != gameObject)
                    HeroModels[i].SetActive(i == heroIndex);

            GameObject model = HeroModels[heroIndex];
            visual = model ? model.GetComponentInChildren<HeroVisualUpgrader>(true) : null;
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

        void RefreshWeapon()
        {
            WeaponVisible = ActiveMode switch
            {
                GameScreenMode.Heroes => ShowcaseTab == 1 || ShowcasePoseActive,
                GameScreenMode.Play => PlayerHp > 0f && (weaponTimer > 0f || (BossDirector && BossDirector.IsActive)),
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
            if (slot == 3) aegisUntil = Time.time + 6f;
            attackLock = slot == 0 ? 0.21f : 0.34f;
            weaponTimer = WeaponStowDelay;
            RefreshWeapon();
            SpawnEffect(slot, damage, hit);
        }

        void SpawnEffect(int slot, float damage, int hit)
        {
            Vector3 origin = transform.position;
            Vector3 direction = transform.forward;
            bool aimed = TryTarget(out Vector3 target);
            Vector3 offset = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            bool projectile = slot == 1 || (slot == 0 && Ranged);
            if (aimed && offset.sqrMagnitude > 0.001f && (slot == 2 || slot == 4 || (projectile && Vector3.Dot(direction, offset.normalized) > 0.35f)))
                direction = offset.normalized;

            float reach = MeleeRange + slot * 0.32f;
            Vector3 center = slot switch
            {
                2 => aimed ? target : origin + direction * 6f,
                4 when Ranged => aimed ? target : origin + direction * 5f,
                _ => origin
            };
            float flight = ProjectileRange / Mathf.Max(ProjectileSpeed, 1f);
            effects.Add(new Effect
            {
                Slot = slot, Combo = hit, Origin = origin, Center = center, Direction = direction,
                Duration = projectile ? flight + 0.42f : slot switch
                {
                    0 => 0.38f, 2 => 1.48f, 3 => 6f, _ => 2.15f
                },
                Radius = projectile ? (slot == 1 ? 2.25f : 0.85f) : reach,
                Projectile = projectile, Damage = damage, ImpactAge = -1f
            });
        }

        bool TryTarget(out Vector3 point)
        {
            point = Vector3.zero;
            if (!BossDirector || !BossDirector.IsActive || BossDirector.RemainingFoes == 0)
                return false;
            point = BossDirector.transform.position;
            return (point - transform.position).sqrMagnitude <= ProjectileRange * ProjectileRange;
        }

        void ResolveImpact(Effect e, float lastAge)
        {
            if (e.ImpactAge >= 0f) return;
            if (e.Projectile)
            {
                float travel = Mathf.Min(ProjectileRange, e.Age * ProjectileSpeed);
                Vector3 tip = e.Origin + e.Direction * travel;
                if (TryTarget(out Vector3 target))
                {
                    float along = Mathf.Clamp(Vector3.Dot(target - e.Origin, e.Direction),
                        Mathf.Min(lastAge * ProjectileSpeed, travel), travel);
                    Vector3 nearest = e.Origin + e.Direction * along;
                    if ((target - nearest).sqrMagnitude <= e.Radius * e.Radius)
                        tip = nearest;
                    else if (travel < ProjectileRange) return;
                }
                else if (travel < ProjectileRange) return;
                e.Center = tip;
                e.Duration = e.Age + 0.42f;
            }
            else if (e.Age < (e.Slot switch { 2 => 0.39f, 4 => 0.47f, _ => 0.085f })) return;

            e.ImpactAge = e.Age;
            if (e.Slot == 4 && CameraRig) CameraRig.AddShake(0.26f);
            if (!BossDirector || !BossDirector.IsActive) return;
            if (e.Slot == 0 && !e.Projectile &&
                (!TryTarget(out Vector3 foe) || Vector3.Dot(e.Direction, (foe - e.Origin).normalized) < -0.05f))
                return;

            bool hit = BossDirector.ApplyPlayerHit(e.Origin, e.Center, e.Radius, e.Damage, e.Slot,
                e.Projectile || e.Slot == 2 || e.Slot == 4);
            if (!hit || !BossDirector.IsActive) return;

            hitstop = Mathf.Max(hitstop, e.Slot == 0 ? (e.Combo == 2 ? 0.035f : 0.016f) : 0.065f);
            if (animator && animator.speed > 0f)
            {
                animatorSpeed = animator.speed;
                animator.speed = 0f;
            }
        }

        void UpdateEffects(float dt)
        {
            if (effects.Count == 0) return;
            if (fx == null) fx = new ElementalMesh(CombatEffectMaterial);
            fx.Begin(view ? view.forward : transform.forward);
            float lift = 0f;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                Effect e = effects[i];
                float lastAge = e.Age;
                e.Age += dt;
                ResolveImpact(e, lastAge);
                // WHY: A killing blow can finish the encounter and teleport during ApplyPlayerHit.
                if (effects.Count == 0) return;
                if (e.Age >= e.Duration)
                {
                    effects.RemoveAt(i);
                    continue;
                }
                if (e.Slot == 4 && e.Age < 0.92f)
                {
                    float arc = Mathf.Sin(Mathf.PI * e.Age / 0.92f);
                    lift = 0.48f * arc * arc;
                }
                fx.Draw(e, transform.position, ProjectileSpeed);
            }
            SetCastLift(lift);
            fx.Flush();
        }

        void SetCastLift(float height)
        {
            if (liftRoot) liftRoot.localPosition = liftRest;
            liftRoot = null;
            if (height <= 0f || HeroModels == null || (uint)activeHero >= HeroModels.Length || !HeroModels[activeHero]) return;
            Transform model = HeroModels[activeHero].transform;
            if (model == transform) return;
            liftRoot = model;
            liftRest = model.localPosition;
            model.localPosition = liftRest + Vector3.up * height;
        }

        // WHY: Batch all ribbons, facets and ballistic particles into one additive draw per frame.
        sealed class ElementalMesh : IDisposable
        {
            const float Tau = Mathf.PI * 2f;
            static readonly Color Blue = new(0.08f, 0.43f, 2.8f);
            static readonly Color Cyan = new(0.12f, 2.3f, 2.55f);
            static readonly Color Gold = new(3.2f, 1.55f, 0.26f);
            static readonly Color Violet = new(0.76f, 0.16f, 2.7f);
            static readonly Vector3 Up = Vector3.up;
            readonly List<Vector3> vertices = new(8192);
            readonly List<Vector2> uv = new(8192);
            readonly List<Color> colors = new(8192);
            readonly List<int> indices = new(12288);
            readonly GameObject root;
            readonly Mesh mesh;
            readonly Material material;
            readonly Texture2D ramp;
            Vector3 sight;

            public ElementalMesh(Material template)
            {
                Shader shader = template && template.shader.name == "CoastalSanctuary/Particles"
                    ? template.shader : Shader.Find("CoastalSanctuary/Particles");
                if (!shader)
                {
                    Debug.LogError("Missing CoastalSanctuary/Particles shader.");
                    return;
                }
                ramp = new Texture2D(64, 1, TextureFormat.RGBA32, false, true)
                    { name = "Starlight falloff", wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < 64; x++)
                {
                    float d = Mathf.Abs(x / 31.5f - 1f);
                    float alpha = 0.72f * Mathf.Exp(-100f * d * d) + 0.28f * (1f-d) * (1f-d);
                    ramp.SetPixel(x, 0, new Color(1f, 1f, 1f, alpha));
                }
                ramp.Apply(false, true);
                material = new Material(shader) { name = "Starlight additive" };
                material.SetTexture("_BaseMap", ramp);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                root = new GameObject("Elemental effects");
                mesh = new Mesh { name = "Elemental ribbons" };
                mesh.MarkDynamic();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            public void Dispose()
            {
                if (root) Destroy(root);
                if (mesh) Destroy(mesh);
                if (material) Destroy(material);
                if (ramp) Destroy(ramp);
            }

            public void Begin(Vector3 forward)
            {
                sight = forward;
                vertices.Clear();
                uv.Clear();
                colors.Clear();
                indices.Clear();
            }

            public void Flush()
            {
                if (!mesh) return;
                mesh.Clear();
                if (vertices.Count == 0) return;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
            }

            static Vector3 Polar(float a) => new(Mathf.Cos(a), 0f, Mathf.Sin(a));
            static float Fade(float t) => Mathf.Clamp01(1f - t) * Mathf.Clamp01(8f * t);

            void Band(Vector3 a, Vector3 b, Vector3 da, Vector3 db, Color color, float alpha,
                bool solid = false)
            {
                int n = vertices.Count;
                vertices.Add(a - da); vertices.Add(a + da);
                vertices.Add(b - db); vertices.Add(b + db);
                color.a = Mathf.Clamp01(alpha);
                for (int j = 0; j < 4; j++)
                {
                    colors.Add(color);
                    uv.Add(new Vector2(solid ? 0.5f : j % 2, 0.5f));
                }
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                indices.Add(n+2); indices.Add(n+1); indices.Add(n+3);
            }

            void Beam(Vector3 a, Vector3 b, float width, Color color, float alpha)
            {
                Vector3 side = Vector3.Cross(sight, b - a).normalized * width;
                Band(a, b, side, side, color, alpha);
            }

            void Star(Vector3 p, float size, Color color, float alpha)
            {
                Vector3 side = Vector3.Cross(sight, Up).normalized * size * 0.46f;
                Band(p - Up*size, p, Vector3.zero, side, color, alpha, true);
                Band(p, p + Up*size, side, Vector3.zero, color, alpha, true);
                Beam(p-side*2f, p+side*2f, size*0.34f, color, alpha);
            }

            void Ring(Vector3 p, float radius, float width, Color c, float alpha,
                float roll = 0f, float phase = 0f)
            {
                Quaternion rotation = Quaternion.Euler(0f, phase, roll);
                Vector3 prev = rotation * Vector3.right;
                for (int i = 1; i <= 64; i++)
                {
                    Vector3 next = rotation * Polar(i * Tau / 64);
                    Band(p + prev * radius, p + next * radius, prev * width, next * width, c, alpha);
                    prev = next;
                }
            }

            void Dial(Vector3 p, float radius, float phase, Color color, float alpha)
            {
                Ring(p, radius, 0.17f, color, alpha);
                Ring(p, radius * 0.85f, 0.066f, Gold, alpha);
                for (int k = 0; k < 24; k++)
                {
                    float a = phase + Tau * k / 24;
                    Vector3 v = Polar(a) * radius;
                    Beam(p + v * 0.9f, p + v * (k%3 == 0 ? 1.11f : 0.97f), 0.043f, Gold, alpha);
                    if (k%3 == 0)
                        Beam(p + v * 0.85f, p + Polar(a + Tau * 0.375f) * radius * 0.85f, 0.048f, color, alpha);
                }
            }

            void Burst(Vector3 p, float t, int count, Color tint)
            {
                if (t <= 0f || t >= 1f) return;
                for (int j = 0; j < count; j++)
                {
                    Vector3 v = Polar(j * 2.4f) * (0.6f + (j%7)*0.41f) + Up * (1f + j%5 * 0.61f);
                    Vector3 q = p + v*t - Up*(2.7f*t*t);
                    Beam(q, q - (v - Up*(5.4f*t))*0.082f, 0.055f*(1f-t), j%3==0 ? Gold : tint, Fade(t));
                }
            }

            public void Draw(Effect e, Vector3 hero, float speed)
            {
                if (!mesh) return;
                Vector3 floor = e.Center + Up*0.07f;
                switch (e.Slot)
                {
                    case 0:
                    case 1: DrawCrescent(e, floor, speed); break;
                    case 2: DrawStarfall(floor, e.Age, e.Direction); break;
                    case 3: DrawAegis(hero, e.Age); break;
                    case 4: DrawVortex(e, floor); break;
                }
            }

            void DrawCrescent(Effect e, Vector3 floor, float speed)
            {
                float t = e.Age, u = t / e.Duration;
                bool wave = e.Slot == 1;
                Vector3 tip = e.ImpactAge >= 0f ? e.Center : e.Origin + e.Direction * (e.Projectile ? t * speed : 0f);
                float fade = e.ImpactAge < 0f ? 1f : Mathf.Clamp01((e.Duration - t)/0.32f);
                float radius = wave ? 3.4f : e.Projectile ? 1.45f : MeleeRangeVisual(e);
                Vector3 pivot = tip - e.Direction * (e.Projectile ? radius : 0f);
                for (int layer = 0; layer < 3; layer++)
                {
                    Vector3 prev = default, prevWidth = default;
                    for (int i = 0; i <= 38; i++)
                    {
                        float f = i/38f, crest = Mathf.Sin(f * Mathf.PI);
                        float sweep = (e.Combo == 1 ? -1f : 1f) * (e.Projectile ? 0f : 112f * (u-0.45f));
                        Vector3 radial = Quaternion.AngleAxis(sweep + (f-0.5f)*(wave ? 112f : 148f), Up) * e.Direction;
                        float y = wave ? 0.28f + 0.65f*crest : 1.05f + (f-0.5f)*(e.Combo==1 ? -1.4f : 1.4f);
                        Vector3 q = pivot + radial * (radius - layer*0.12f) + Up * (y + layer*0.15f);
                        Vector3 width = (wave ? Up : (radial + Up*0.55f).normalized) *
                            (crest * (layer==0 ? (wave ? 1.15f : 0.64f) : 0.13f));
                        Color tint = layer==2 ? (wave ? Color.white : Gold) : layer==1 ? Cyan : wave ? Cyan : Blue;
                        if (i>0) Band(prev, q, prevWidth, width, tint, fade * (0.45f + 0.55f*crest));
                        prev = q; prevWidth = width;
                    }
                }
                if (wave && e.ImpactAge < 0f)
                {
                    for (int j=0; j<44; j++)
                    {
                        float life = Mathf.Repeat(t*3.2f + j*0.618f, 1f);
                        Vector3 side = Vector3.Cross(Up,e.Direction) * (Mathf.Sin(j*3.71f)*2.6f);
                        Vector3 q = tip + side - e.Direction*(life*4.7f + 0.17f*side.sqrMagnitude)
                            + Up*(0.12f + life*(1f-life)*(3f+j%6));
                        Star(q, 0.04f + 0.02f*(j%4), j%2==0 ? Cyan : Color.white, Fade(life));
                    }
                }
                if (e.ImpactAge >= 0f)
                {
                    float impact = (t-e.ImpactAge)/Mathf.Max(0.001f, e.Duration-e.ImpactAge);
                    if (wave) Ring(floor, 0.5f+impact*3.5f, 0.35f, Cyan, Fade(impact));
                    Burst(e.Projectile ? floor + Up*0.35f : floor + e.Direction*1.8f + Up, impact,
                        e.Combo==2 || wave ? 36 : 20, wave ? Cyan : Blue);
                }
            }

            void DrawStarfall(Vector3 floor, float t, Vector3 direction)
            {
                for (int j=0; j<5; j++)
                {
                    float age = t - j*0.124f;
                    if (age < 0f) continue;
                    Vector3 p = floor + Polar(j*2.4f)*(j==0 ? 0f : 1.65f);
                    float flight = age/0.39f;
                    if (flight < 1f)
                    {
                        Vector3 path = Up*12f + Vector3.right*(5.4f+j*0.3f) - direction*4f;
                        Vector3 q = p + path*(1f-flight*flight);
                        Vector3 flare = Vector3.Cross(sight, path).normalized;
                        Band(q, q+path*0.41f, flare*0.67f, Vector3.zero, Violet, 0.84f);
                        Band(q, q+path*0.29f, flare*0.38f, Vector3.zero, Gold, 1f);
                        Star(q, 0.54f, Gold, 1f);
                    }
                    else
                    {
                        float impact = (age-0.39f)/0.56f;
                        Dial(p, 0.28f+impact*2.35f, t+j, j%2==0 ? Gold : Violet, Fade(impact));
                        Burst(p, impact, 22, new Color(3f,0.52f,0.12f));
                    }
                }
            }

            void DrawAegis(Vector3 hero, float t)
            {
                float glow = Mathf.Clamp01(t*6f) * Mathf.Clamp01((6f-t)*3f);
                Vector3 p = hero + Up;
                Ring(p, 1.45f, 0.12f, Gold, glow, 32f, t*62f);
                Ring(p, 1.48f, 0.21f, Blue, glow, -32f, t*62f);
                for (int i=0; i<16; i++)
                {
                    float a = Tau*i/16 + t*0.78f;
                    Vector3 a0 = Polar(a), a1 = Polar(a+Tau/16);
                    Vector3 low = p - Up*0.97f + (a0+a1)*0.51f;
                    Vector3 high = p + Up*1.42f;
                    Vector3 mid = p + (a0+a1)*0.72f;
                    Vector3 side = (a1-a0)*0.72f;
                    Band(low, mid, side*0.71f, side, Blue, glow*0.061f, true);
                    Band(mid, high, side, Vector3.zero, i%2==0 ? Cyan : Blue, glow*0.054f, true);
                    Beam(mid-side, high, 0.032f, Blue, glow*0.55f);
                    Star(p + a0*1.51f + Up*(0.7f*Mathf.Sin(a*3f+t)), 0.12f, i%2==0 ? Gold : Cyan, glow);
                }
            }

            void DrawVortex(Effect e, Vector3 floor)
            {
                float t = e.Age;
                float glow = Mathf.Clamp01(t*3f) * Mathf.Clamp01((e.Duration-t)*1.6f);
                float radius = e.Radius * Mathf.SmoothStep(0.1f, 1f, t/0.47f);
                Dial(floor, radius, -t*0.82f, Cyan, glow);
                for (int arm=0; arm<6; arm++)
                {
                    float phase = arm*Tau/6 + t*3.4f;
                    Color tint = arm%3==0 ? Violet : arm%3==1 ? Cyan : Gold;
                    Vector3 basePoint = floor + Polar(t*0.51f+arm*Tau/6)*radius*0.86f;
                    float h = Mathf.Clamp01((t-0.28f)*2.7f)*(4.2f + Mathf.Sin(arm+t*5f));
                    Beam(basePoint, basePoint+Up*h, 0.44f, tint, glow*0.66f);
                    Vector3 prev = floor;
                    for (int j=1; j<=48; j++)
                    {
                        float s = j/48f;
                        Vector3 next = floor + Polar(phase - s*5f) * (s*radius)
                            + Up*(0.2f + s*s*2.25f + 0.18f*Mathf.Sin(t*6f+phase));
                        Beam(prev, next, (1f-s)*0.44f+0.09f, tint, glow*0.75f);
                        if (j%5==0) Star(next+Up*0.22f, 0.09f, Color.white, glow);
                        prev = next;
                    }
                }
            }

            static float MeleeRangeVisual(Effect e) => e.Radius * (e.Combo == 2 ? 0.94f : 0.79f);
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

            ClearEffects();
            RestoreAnimatorSpeed();
            attackLock = hitstop = comboTimer = weaponTimer = 0f;
            combo = 0;
            if ((transform.position - pos).sqrMagnitude > 16f)
            {
                LastTravelTime = Time.unscaledTime;
                if (CameraRig) CameraRig.AlignAfterTeleport(yaw);
            }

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

            if (Time.time < aegisUntil) amount *= 0.55f;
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
            effects.Clear();
            SetCastLift(0f);
            fx?.Dispose();
            fx = null;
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
        }
    }
}
