using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using BlendMode = UnityEngine.Rendering.BlendMode;

namespace CoastalSanctuary.Runtime
{
    public enum GameScreenMode
    {
        Loading, Title, Play, Heroes, System, Shop, Inventory,
        Quests, Campaign, Map, TimeWeather, Settings, Sit, Showcase
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public class GenshinCombatController : MonoBehaviour
    {
        [Header("Scene")]
        public GenshinCameraRig CameraRig;
        public Transform HeroContainer;
        public Transform ShowcasePedestal;
        public GameObject[] HeroModels = new GameObject[1];
        public string[] HeroNames = { "Jingliu" };
        public GameObject[] WeaponModels = new GameObject[1];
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
        public int RangedHeroIndex;
        [Min(0.1f)] public float MeleeRange = 3.4f;
        [Min(1f)] public float ProjectileSpeed = 24f;
        [Min(1f)] public float ProjectileRange = 38f;
        public Texture2D VfxSlashArc, VfxAstrolabe, VfxShockwave, VfxStarFlare;
        public Texture2D VfxSlashRibbon, VfxAegisHex, VfxVortexCurtain, VfxImpactBurst, VfxBurstMandala;
        public Material SkillVfxRibbonAdd, SkillVfxShieldDome, SkillVfxVortexAdd;
        public Material SkillVfxBurstAdd, SkillVfxMandalaAdd, SkillVfxRingAdd;

        public GameScreenMode ActiveMode { get; private set; } = GameScreenMode.Loading;
        public float Stamina { get; private set; } = 100f;
        public float PlayerHp { get; private set; }
        public float PlayerMaxHp { get; private set; }
        public float MaxHp => PlayerMaxHp;
        public float Atk { get; private set; }
        public float Def { get; private set; }
        public float CritRate { get; private set; }
        public float Lifesteal { get; private set; }
        public float Cdr { get; private set; }
        public bool IsDashing => dashTimer > 0f;
        public float LastDamagedTime { get; private set; } = float.NegativeInfinity;
        public float LastDamageTaken { get; private set; }
        public const float PotionCooldownMax = 4f;
        public float PotionCooldownRemaining { get; private set; }
        public float[] SkillCooldowns { get; } = new float[5];
        public float[] SkillMaxCooldowns { get; } = new float[5];
        internal float DashCooldownRemaining => dashCooldown;
        internal Vector3 CaptureMove { get; set; }
        public int ActiveHeroIndex { get; private set; }
        public string ActiveHeroName => HeroNames != null && ActiveHeroIndex < HeroNames.Length &&
            !string.IsNullOrWhiteSpace(HeroNames[ActiveHeroIndex]) ? HeroNames[ActiveHeroIndex] : "Jingliu";
        public bool WeaponVisible { get; private set; }
        public bool ShowcasePoseActive { get; private set; }
        public bool ShowcaseStandbyEnabled { get; private set; } = true;
        public bool ShowcasePaused { get; private set; }
        public float ShowcasePlaybackSpeed { get; private set; } = 1f;
        public string ShowcaseAction { get; private set; } = "Standby";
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
        const float InputBuffer = 0.12f;
        const int DashAction = 5;
        const float HitstopScale = 0.05f;
        static readonly float[] MeleeContact = { 0.18f, 0.22f, 0.55f };
        const float SlamDuration = 0.78f;
        const float PreviewFlight = .30f;

        static readonly float[] Cooldowns = { 0.31f, 7f, 9f, 12f, 20f };
        static readonly float[] Damage = { 18f, 46f, 62f, 85f, 145f };
        static readonly float[] ComboDamage = { 1f, 1.2f, 1.65f };

        static readonly int LocomotionId = Animator.StringToHash("Base Layer.Locomotion");
        static readonly int NeutralIdleId = Animator.StringToHash("Base Layer.NeutralIdle");
        static readonly string[] PreviewAttacks = { "Attack1", "Attack2", "Attack3" };
        static readonly string[] PreviewSkills = { "SkillQ", "SkillX", "SkillE", "SkillR" };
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

        static readonly int WetnessId = Shader.PropertyToID("_SanctuaryWetness");
        SanctuaryGameState state;
        SanctuaryLivingWorld world;
        GenshinUIManager ui;
        Vector3 lastSafeGroundPos;
        float stride;
        CharacterController controller;
        Transform view;
        Transform nearestBench;
        Animator animator;
        readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();

        int bufferedAction = -1;
        float bufferedUntil;
        float preImpactScale;
        int combo;
        float comboTimer;
        float verticalSpeed;
        float turnVelocity;
        float coyoteTimer;
        float dashTimer;
        float dashCooldown;
        float regenTimer;
        float weaponTimer;
        float swapCooldown;
        float activeAttackSpeed = 1f;
        float activeImpactScale = 1f;
        int showcaseActionFrame;
        float hitstop;
        float aegisUntil;
        float attackLock;
        float landingOffset;
        float landingVelocity;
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

        struct Effect
        {
            public Vector3 Origin, Direction, Center;
            public float Age, Duration, ImpactAge, Radius, Damage;
            public float Rate, ImpactScale, TravelSpeed;
            public (Color main, Color accent) Palette;
            public int Slot, Combo;
            public bool Projectile;
            public bool Slam => !Projectile && Slot == 0 && Combo == 2;
        }

        readonly List<Effect> effects = new(12);
        internal Vector3 WarTablePosition { get; private set; } = new(0f, 5.2f, 26f);
        internal const float WarTableRange = 4.2f;
        internal bool CanSit => CanAct && !IsDashing && hitstop <= 0f && attackLock <= 0f &&
            (!BossDirector || !BossDirector.IsActive);
        public float LastTravelTime { get; private set; } = float.NegativeInfinity;
        public bool NearWarTable => Playing && PlayerHp > 0f && (!BossDirector || !BossDirector.IsActive)
            && (transform.position - WarTablePosition).sqrMagnitude <= WarTableRange * WarTableRange;

        bool Playing => ActiveMode == GameScreenMode.Play;
        bool Showcasing => ActiveMode == GameScreenMode.Showcase;
        Transform EffectAnchor => Showcasing && ActiveModel ? ActiveModel.transform : transform;
        bool CanAct => Playing && PlayerHp > 0f && Time.timeScale > 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();

            if (!CameraRig) CameraRig = UnityEngine.Object.FindFirstObjectByType<GenshinCameraRig>();
            if (!BossDirector) BossDirector = UnityEngine.Object.FindFirstObjectByType<CampaignBossDirector>();
            if (!WeatherManager) WeatherManager = UnityEngine.Object.FindFirstObjectByType<SanctuaryWeatherManager>();

            // WHY: Prefer the imported landmark, which includes the glTF Z conversion.
            if (WeatherManager && WeatherManager.TryGetLandmark("RiftBossArena", out var gate))
                WarTablePosition = gate.position;
            ResolveView();
            MaxStamina = Mathf.Max(1f, MaxStamina);
            Stamina = MaxStamina;
            lastSafeGroundPos = transform.position;
            state = SanctuaryGameState.Instance;
            ui = FindFirstObjectByType<GenshinUIManager>();
            world = FindFirstObjectByType<SanctuaryLivingWorld>();

            if (HeroContainer) visualOrigin = HeroContainer.localPosition;

            initialized = true;
            state.BindRoster(HeroModels, HeroNames);
            SetActiveHeroModel(state.GetActiveHeroIndex());
            FindNearestBench();
        }

        public void RefreshCombatStats()
        {
            int selected = state.GetActiveHeroIndex();
            if (ActiveHeroIndex != selected) SetActiveHeroModel(selected);
            var stats = state.GetHeroCombatStats(ActiveHeroIndex);
            float ratio = PlayerMaxHp > 0f ? Mathf.Clamp01(PlayerHp / PlayerMaxHp) : 1f;
            if (PlayerMaxHp != stats.hp)
            {
                PlayerMaxHp = stats.hp;
                PlayerHp = PlayerMaxHp * ratio;
            }
            Atk = stats.atk;
            Def = stats.def;
            CritRate = stats.critRate * .01f;
            Lifesteal = stats.lifesteal * .01f;
            Cdr = Mathf.Clamp(stats.cdr * .01f, 0f, .45f);
            for (int i = 0; i < Cooldowns.Length; i++)
            {
                float previous = SkillMaxCooldowns[i];
                SkillMaxCooldowns[i] = Cooldowns[i] * (1f - Cdr) / (i == 0 ? activeAttackSpeed : 1f);
                if (previous > 0f) SkillCooldowns[i] *= SkillMaxCooldowns[i] / previous;
            }
        }

        public float GetSkillDamageMultiplier(int slotIndex) =>
            slotIndex == 0 ? 1f : state.GetHeroSkillMultiplier(ActiveHeroIndex, slotIndex - 1);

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
            if (Showcasing)
            {
                if (!ShowcasePaused) UpdateEffects(dt * ShowcasePlaybackSpeed);
                return;
            }
            FindNearestBench();

            Keyboard keyboard = SanctuaryPlaytestCapture.Requested ? null : Keyboard.current;
            Mouse mouse = SanctuaryPlaytestCapture.Requested ? null : Mouse.current;
            var focus = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (focus && (focus.TryGetComponent<TMPro.TMP_InputField>(out var tmp) && tmp.isFocused ||
                          focus.TryGetComponent<UnityEngine.UI.InputField>(out var input) && input.isFocused))
                keyboard = null;

            if (Time.timeScale <= 0f || (!Playing && ActiveMode != GameScreenMode.Sit))
            {
                bufferedAction = -1;
                return;
            }

            if (Playing && (!BossDirector || !BossDirector.IsActive) && transform.position.y < -1.1f)
            {
                TeleportTo(lastSafeGroundPos + Vector3.up * .15f, transform.eulerAngles.y);
                if (ui) ui.ShowNotice(state.Data.vietnamese ? "Đã quay về bến đá an toàn" : "Back on safe ground");
                return;
            }

            if (keyboard != null && keyboard.fKey.wasPressedThisFrame && world &&
                world.TryExecuteBestInteract(transform.position)) return;
            if (ActiveMode == GameScreenMode.Sit)
            {
                if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) TriggerSitToggle();
                return;
            }

            if (hitstop > 0f)
            {
                hitstop -= Time.unscaledDeltaTime;
                if (hitstop <= 0f) EndHitstop();
            }

            for (int i = 0; i < SkillCooldowns.Length; i++)
                SkillCooldowns[i] = Mathf.Max(0f, SkillCooldowns[i] - dt);

            PotionCooldownRemaining = Mathf.Max(0f, PotionCooldownRemaining - dt);
            if (attackLock > 0f)
            {
                attackLock = Mathf.Max(0f, attackLock - dt);
                if (attackLock <= 0f && animator) animator.speed = 1f;
            }
            swapCooldown = Mathf.Max(0f, swapCooldown - dt);
            dashCooldown = Mathf.Max(0f, dashCooldown - dt);
            comboTimer = Mathf.Max(0f, comboTimer - dt);
            weaponTimer = Mathf.Max(0f, weaponTimer - dt);

            if (comboTimer <= 0f) combo = 0;

            if (PlayerHp > 0f)
            {
                if (keyboard != null)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame) SwapParty(0);
                    else if (keyboard.digit2Key.wasPressedThisFrame) SwapParty(1);
                    else if (keyboard.digit3Key.wasPressedThisFrame) SwapParty(2);
                    else if (keyboard.digit4Key.wasPressedThisFrame) SwapParty(3);

                    if (keyboard.hKey.wasPressedThisFrame) TryUsePotion();

                    if (keyboard.leftShiftKey.wasPressedThisFrame ||
                        keyboard.rightShiftKey.wasPressedThisFrame)
                        TriggerDash();

                    if (keyboard.qKey.wasPressedThisFrame) TriggerSkill(1);
                    if (keyboard.xKey.wasPressedThisFrame) TriggerSkill(2);
                    if (keyboard.eKey.wasPressedThisFrame) TriggerSkill(3);
                    if (keyboard.rKey.wasPressedThisFrame) TriggerSkill(4);
                }

                if ((keyboard != null && keyboard.kKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                     (keyboard == null || (!keyboard.leftAltKey.isPressed && !keyboard.rightAltKey.isPressed)) &&
                     (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject())))
                    TriggerSkill(0);

                FlushInput();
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
            if (CaptureMove != Vector3.zero && PlayerHp > 0f) return CaptureMove;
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
                coyoteTimer > 0f && !dashing && attackLock <= 0f && hitstop <= 0f && PlayerHp > 0f)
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
            Vector3 beforeMove = transform.position;
            Vector3 stepTarget = beforeMove + (planarVelocity + Vector3.up * verticalSpeed) * dt;
            if (BossDirector && BossDirector.IsActive) stepTarget = BossDirector.ClampToArena(stepTarget);
            CollisionFlags flags = controller.Move(stepTarget - transform.position);

            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;

            bool landed = (flags & CollisionFlags.Below) != 0;
            if (landed && !wasGrounded && impactSpeed < -4f)
                landingOffset = -Mathf.Clamp(-impactSpeed * 0.009f, 0.035f, 0.14f);

            if (landed && verticalSpeed < 0f) verticalSpeed = -2f;
            wasGrounded = landed;

            Vector3 position = transform.position;
            if (landed && position.y >= .25f && Time.frameCount % 5 == 0 &&
                (!BossDirector || !BossDirector.IsActive))
                lastSafeGroundPos = position;

            if (landed && moving && !dashing)
            {
                stride += Vector3.ProjectOnPlane(position - beforeMove, Vector3.up).magnitude;
                float stepLength = sprinting ? 2.05f : 1.65f;
                if (stride >= stepLength)
                {
                    stride %= stepLength;
                    SanctuaryAudio.PlayFootstep(sprinting, Shader.GetGlobalFloat(WetnessId) > .45f);
                }
            }
            else stride = 0f;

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

        bool Ready(int action)
        {
            if (!CanAct || dashTimer > 0f) return false;

            float cooldown = action == DashAction ? dashCooldown : SkillCooldowns[action];
            if (cooldown > InputBuffer) return false;
            if (attackLock > 0f || hitstop > 0f || cooldown > 0f)
            {
                bufferedAction = action;
                bufferedUntil = Time.time + InputBuffer;
                return false;
            }

            bufferedAction = -1;
            return true;
        }

        void FlushInput()
        {
            if (bufferedAction < 0) return;
            if (Time.time > bufferedUntil)
            {
                bufferedAction = -1;
                return;
            }
            if (attackLock > 0f || hitstop > 0f) return;

            int action = bufferedAction;
            if ((action == DashAction ? dashCooldown : SkillCooldowns[action]) > 0f) return;
            bufferedAction = -1;
            if (action == DashAction) TriggerDash();
            else TriggerSkill(action);
        }

        public void TriggerDash()
        {
            if (Stamina < DashCost || !Ready(DashAction)) return;

            dashDirection = ReadDirection(Keyboard.current);
            if (dashDirection.sqrMagnitude < 0.01f) dashDirection = transform.forward;

            dashDirection.Normalize();
            transform.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);
            turnVelocity = 0f;
            dashTimer = DashDuration;
            dashCooldown = 0.55f;
            SpendStamina(DashCost);
            FireTrigger(DashId);
        }

        public void SetMode(GameScreenMode mode)
        {
            if (ActiveMode == mode) return;

            if (ActiveMode is GameScreenMode.Heroes or GameScreenMode.Showcase)
            {
                if (Showcasing)
                {
                    ClearEffects();
                    ShowcaseStandbyEnabled = true;
                    ShowcasePaused = false;
                    ShowcasePlaybackSpeed = 1f;
                    ShowcaseAction = "Standby";
                    ResetShowcaseAnimator();
                }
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
                bufferedAction = -1;
                EndHitstop();
                if (mode is GameScreenMode.Sit or GameScreenMode.Title or GameScreenMode.Loading or GameScreenMode.Showcase)
                {
                    EndAttack();
                    dashTimer = comboTimer = weaponTimer = 0f;
                    planarVelocity = Vector3.zero;
                    combo = 0;
                    ClearEffects();
                }
            }

            if (mode is GameScreenMode.Heroes or GameScreenMode.Showcase)
            {
                ShowcaseTab = 0;
                SetCastLift(0f);
                PlaceShowcase();
                if (Showcasing) ResetShowcaseAnimator();
            }

            RefreshWeapon();
        }

        public void SetShowcaseTab(int tab)
        {
            ShowcaseTab = Mathf.Max(0, tab);
            RefreshWeapon();
        }

        public void SetShowcaseStandby(bool enabled)
        {
            if (!Showcasing) return;
            ShowcaseStandbyEnabled = enabled;
            ShowcaseAction = "Standby";
            ClearEffects();
            ResetShowcaseAnimator();
            RefreshWeapon();
        }

        public void SetShowcasePaused(bool paused)
        {
            if (!Showcasing) return;
            ShowcasePaused = paused;
            if (animator) animator.speed = paused ? 0f : ShowcasePlaybackSpeed;
        }

        public void SetShowcasePlaybackSpeed(float speed)
        {
            if (!Showcasing || !float.IsFinite(speed)) return;
            ShowcasePlaybackSpeed = Mathf.Clamp(speed, .1f, 2f);
            if (!ShowcasePaused && animator) animator.speed = ShowcasePlaybackSpeed;
        }

        int ShowcaseIdleId => !ShowcaseStandbyEnabled && animator.HasState(0, NeutralIdleId)
            ? NeutralIdleId : LocomotionId;

        void ResetShowcaseAnimator()
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            animator.speed = ShowcasePaused ? 0f : ShowcasePlaybackSpeed;
            PreparePreview(0f);
            animator.Play(ShowcaseIdleId, 0, 0f);
            animator.Update(0f);
        }

        void PreparePreview(float speed)
        {
            foreach (var parameter in parameters)
                if (parameter.Value == AnimatorControllerParameterType.Trigger)
                    animator.ResetTrigger(parameter.Key);
            SetBool(SitId, false);
            SetBool(GroundedId, true);
            if (HasParameter(SpeedId, AnimatorControllerParameterType.Float)) animator.SetFloat(SpeedId, speed);
        }

        bool ShowcaseActionUsesBlade() => ShowcaseAction is
            "Attack1" or "Attack2" or "Attack3" or "SkillQ" or "SkillX" or "SkillE" or "SkillR";

        public void PreviewShowcaseAction(string action)
        {
            if (!Showcasing || fx == null || !animator || !animator.isActiveAndEnabled) return;
            int hit = Array.IndexOf(PreviewAttacks, action);
            int slot = Array.IndexOf(PreviewSkills, action) + 1;
            bool attack = hit >= 0 || slot > 0;
            if (!attack && action is not ("Standby" or "Walk" or "Run")) return;

            ClearEffects();
            ShowcaseAction = action;
            showcaseActionFrame = Time.frameCount;
            SetShowcasePaused(false);
            PreparePreview(action == "Walk" ? .5f : action == "Run" ? 1f : 0f);
            int stateId = attack ? Animator.StringToHash("Base Layer." + action)
                : action == "Standby" ? ShowcaseIdleId : LocomotionId;
            animator.CrossFadeInFixedTime(stateId, .08f, 0, 0f);
            RefreshWeapon();
            if (attack) SpawnEffect(slot, 0f, Mathf.Max(0, hit));
        }

        public void ToggleShowcasePose()
        {
            if (ActiveMode != GameScreenMode.Heroes && ActiveMode != GameScreenMode.Showcase) return;

            ShowcasePoseActive = !ShowcasePoseActive;
            SetBool(PoseId, ShowcasePoseActive);
            RefreshWeapon();
        }

        void PlaceShowcase()
        {
            if (!ShowcasePedestal || showcaseRoot) return;
            Transform model = HeroContainer;
            // WHY: The master scene puts the controller on HeroContainer. Move only its visual child.
            if (!model || model == transform)
            {
                if (ActiveMode != GameScreenMode.Showcase || !ActiveModel) return;
                model = ActiveModel.transform;
            }
            if (model == transform || ShowcasePedestal.IsChildOf(model)) return;

            showcaseRoot = model;
            originalParent = showcaseRoot.parent;
            originalPosition = showcaseRoot.localPosition;
            originalRotation = showcaseRoot.localRotation;
            originalScale = showcaseRoot.localScale;

            showcaseRoot.SetParent(ShowcasePedestal, false);
            showcaseRoot.localPosition = Vector3.up * originalPosition.y;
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

        GameObject ActiveModel => HeroModels != null && ActiveHeroIndex < HeroModels.Length
            ? HeroModels[ActiveHeroIndex] : null;

        public int SwapParty(int slot)
        {
            if ((uint)slot >= 4 || !CanAct || fx == null || swapCooldown > 0f) return ActiveHeroIndex;
            int target = state.GetSquadSlot(slot);
            if (target == ActiveHeroIndex || HeroModels == null || (uint)target >= HeroModels.Length)
                return ActiveHeroIndex;

            SetActiveHeroModel(target);
            if (ActiveHeroIndex != target) return ActiveHeroIndex;
            swapCooldown = .35f;
            SanctuaryAudio.PlayUiClick();
            effects.Add(new Effect
            {
                Slot = -1, Center = transform.position, Duration = .34f, Rate = 1f,
                Palette = fx.Palette
            });
            return ActiveHeroIndex;
        }

        public void SetActiveHeroModel(int index)
        {
            if (HeroModels == null || HeroModels.Length == 0) return;
            index = Mathf.Clamp(index, 0, HeroModels.Length - 1);
            if (index >= state.Heroes.Length) return;
            GameObject model = HeroModels[index];
            if (!model || model == gameObject) return;
            var next = model.GetComponentInChildren<Animator>(true);
            if (!next || !next.runtimeAnimatorController || !next.avatar || !next.avatar.isValid || !next.avatar.isHuman)
            {
                Debug.LogError($"Invalid Humanoid animator for {model.name}.", model);
                return;
            }

            if (index != ActiveHeroIndex || animator != next || !model.activeSelf || !next.enabled)
            {
                bufferedAction = -1;
                if (Showcasing)
                {
                    ClearEffects();
                    ShowcaseAction = "Standby";
                }
                else SetCastLift(0f);
                RestoreShowcase();
                for (int i = 0; i < HeroModels.Length; i++)
                {
                    if (i == index) continue;
                    if (HeroModels[i] && HeroModels[i] != gameObject && HeroModels[i].activeSelf)
                        HeroModels[i].SetActive(false);
                    SetWeaponVisible(i, false);
                }

                ActiveHeroIndex = MeleeHeroIndex = RangedHeroIndex = index;
                weaponTimer = Playing && BossDirector && BossDirector.IsActive ? WeaponStowDelay : 0f;
                var meta = state.Heroes[index];
                activeAttackSpeed = meta.attackSpeed;
                activeImpactScale = meta.impactScale;
                fx?.SetPalette(meta.elementColor, meta.elementSecondaryColor);
                model.SetActive(true);
                if (ActiveMode is GameScreenMode.Heroes or GameScreenMode.Showcase) PlaceShowcase();
                visual = model.GetComponentInChildren<HeroVisualUpgrader>(true);
                animator = next;
                animator.enabled = true;
                animator.Rebind();
                animator.speed = Showcasing ? (ShowcasePaused ? 0f : ShowcasePlaybackSpeed) : 1f;
                parameters.Clear();
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                    parameters[parameter.nameHash] = parameter.type;

                // WHY: Evaluate immediately even while the roster has paused the world.
                animator.Play(Showcasing ? ShowcaseIdleId : LocomotionId, 0, 0f);
                SetBool(PoseId, ShowcasePoseActive);
                SetBool(SitId, ActiveMode == GameScreenMode.Sit);
                animator.Update(0f);
            }

            state.SetSelectedHero(index);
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
            var meta = state.GetActiveHero();
            bool allowBlade = meta == null || meta.usesBlade;
            WeaponVisible = ActiveMode switch
            {
                GameScreenMode.Heroes => ShowcaseTab == 1 || (allowBlade && ShowcasePoseActive),
                GameScreenMode.Showcase => allowBlade && (ShowcasePoseActive || ShowcaseActionUsesBlade()),
                GameScreenMode.Play => allowBlade && PlayerHp > 0f && (weaponTimer > 0f || (BossDirector && BossDirector.IsActive)),
                GameScreenMode.Campaign => allowBlade,
                _ => false
            };

            SetWeaponVisible(ActiveHeroIndex, WeaponVisible);
        }

        void SetWeaponVisible(int index, bool visible)
        {
            if (WeaponModels == null || index >= WeaponModels.Length) return;
            GameObject weapon = WeaponModels[index];
            if (weapon && weapon != gameObject && weapon.activeSelf != visible)
                weapon.SetActive(visible);
        }

        public void ResetCooldownsForCapture()
        {
            Array.Clear(SkillCooldowns, 0, SkillCooldowns.Length);
            combo = 0;
            PotionCooldownRemaining = 0f;
            dashTimer = dashCooldown = swapCooldown = comboTimer = aegisUntil = 0f;
            EndAttack();
            ClearEffects();
        }

        void EndAttack()
        {
            attackLock = 0f;
            if (animator && !Showcasing) animator.speed = 1f;
        }

        internal void ReleaseSlamForCapture()
        {
            // WHY: The still camera layers Q over the third slash before its ribbon fades.
            EndAttack();
            bufferedAction = -1;
            EndHitstop();
        }

        public void TriggerSkill(int slot)
        {
            if (fx == null || (uint)slot >= (uint)SkillCooldowns.Length || !Ready(slot)) return;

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
                SanctuaryAudio.PlaySkillCast(slot);
            }

            SkillCooldowns[slot] = SkillMaxCooldowns[slot];
            if (slot == 3) aegisUntil = Time.time + 6f;
            attackLock = (slot != 0 ? 0.34f : hit == 2 ? SlamDuration : 0.24f) / activeAttackSpeed;
            if (animator) animator.speed = activeAttackSpeed;
            if (slot == 4 && CameraRig) CameraRig.TriggerBurstCamera(0.95f);
            weaponTimer = WeaponStowDelay;
            RefreshWeapon();
            SpawnEffect(slot, damage, hit);
        }

        void SpawnEffect(int slot, float damage, int hit)
        {
            var anchor = EffectAnchor;
            Vector3 origin = anchor.position;
            Vector3 direction = anchor.forward;
            Vector3 target = default;
            bool aimed = Playing && TryTarget(out target);
            Vector3 offset = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            bool bolt = slot == 0 && state.GetActiveHero().archetype == HeroArchetype.Arcane;
            bool projectile = slot == 1 || bolt;
            if (aimed && offset.sqrMagnitude > 0.001f && (slot == 2 || slot == 4 || (projectile && Vector3.Dot(direction, offset.normalized) > 0.35f)))
                direction = offset.normalized;

            float reach = MeleeRange + slot * 0.32f;
            Vector3 center = slot == 2 && Playing ? (aimed ? target : origin + direction * 6f) : origin;
            // WHY: Keep the preview wave on the pedestal instead of firing it through the camera.
            float speed = Showcasing ? 2.4f : Mathf.Max(ProjectileSpeed, 1f) * (bolt ? 1.4f : 1f);
            float flight = Showcasing ? PreviewFlight : ProjectileRange / speed;
            effects.Add(new Effect
            {
                Slot = slot, Combo = hit, Origin = origin, Center = center, Direction = direction,
                Rate = Playing && slot == 0 && !bolt ? activeAttackSpeed : 1f,
                ImpactScale = activeImpactScale, TravelSpeed = speed, Palette = fx.Palette,
                Duration = slot switch
                {
                    _ when projectile => flight + 0.42f,
                    0 when hit == 2 => SlamDuration,
                    0 => 0.43f, 2 => 1.48f, 3 => 6f, _ => 2.15f
                },
                Radius = bolt ? 1.9f : projectile ? 2.25f : reach,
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

        void ResolveImpact(ref Effect e, float lastAge)
        {
            if (e.ImpactAge >= 0f) return;
            if (e.Projectile)
            {
                float range = Showcasing ? PreviewFlight * e.TravelSpeed : ProjectileRange;
                float travel = Mathf.Min(range, e.Age * e.TravelSpeed);
                Vector3 tip = e.Origin + e.Direction * travel;
                if (Playing && TryTarget(out Vector3 target))
                {
                    float along = Mathf.Clamp(Vector3.Dot(target - e.Origin, e.Direction),
                        Mathf.Min(lastAge * e.TravelSpeed, travel), travel);
                    Vector3 nearest = e.Origin + e.Direction * along;
                    if ((target - nearest).sqrMagnitude <= e.Radius * e.Radius)
                        tip = nearest;
                    else if (travel < range) return;
                }
                else if (travel < range) return;
                e.Center = tip;
                e.Duration = e.Age + 0.42f;
            }
            else if (e.Age < (e.Slot switch
            {
                0 => MeleeContact[e.Combo], 2 => 0.39f, 4 => 0.47f, _ => 0.09f
            })) return;

            if (e.Slot == 0 && !e.Projectile) e.Origin = e.Center = EffectAnchor.position;

            e.ImpactAge = e.Age;
            if (!Playing || !BossDirector || !BossDirector.IsActive) return;
            if (e.Slot == 0 && !e.Projectile &&
                (!TryTarget(out Vector3 foe) || Vector3.Dot(e.Direction, (foe - e.Origin).normalized) < -0.05f))
                return;

            bool hit = BossDirector.ApplyPlayerHit(e.Origin, e.Center, e.Radius, e.Damage, e.Slot,
                e.Projectile || e.Slot == 2 || e.Slot == 4);
            if (!hit) return;
            bool critical = BossDirector.LastHitCritical;
            SanctuaryAudio.PlayHit(critical);
            if (!BossDirector.IsActive || !CanAct) return;

            if (CameraRig) CameraRig.AddImpact(e.Direction,
                e.ImpactScale * (e.Slot != 0 ? 0.62f : e.Slam ? 0.48f : 0.28f));
            if (hitstop <= 0f)
            {
                preImpactScale = Time.timeScale;
                Time.timeScale = preImpactScale * HitstopScale;
            }
            hitstop = Mathf.Max(hitstop, critical ? .08f : e.Slot != 0 ? .07f : e.Slam ? .045f : .025f);
        }

        void UpdateEffects(float dt)
        {
            if (effects.Count == 0) return;
            float lift = 0f;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                Effect e = effects[i];
                float lastAge = e.Age;
                e.Age += dt * e.Rate;
                if (Playing && e.Slot == 0 && !e.Projectile)
                {
                    float swing = MeleeContact[e.Combo] - 0.11f;
                    if (lastAge < swing && e.Age >= swing) SanctuaryAudio.PlaySlash(e.Combo);
                }
                if (e.Slot >= 0) ResolveImpact(ref e, lastAge);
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
                    lift = 0.55f * arc * arc;
                }
                effects[i] = e;
            }
            SetCastLift(lift);
        }

        void OnEnable()
        {
            state.OnStateChanged += RefreshCombatStats;
            RefreshCombatStats();
            fx = new ElementalMesh(this);
            var meta = state.GetActiveHero();
            fx.SetPalette(meta.elementColor, meta.elementSecondaryColor);
        }

        // WHY: DrawMesh needs a submission even on frames where hit stop freezes effect age.
        void LateUpdate()
        {
            if (fx == null) return;
            if (!Playing && !Showcasing) { fx.HideLights(); return; }
            if (Showcasing && !ShowcasePaused && ShowcaseActionUsesBlade() && showcaseActionFrame != Time.frameCount &&
                animator && !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == LocomotionId)
            {
                ShowcaseAction = "Standby";
                if (!ShowcaseStandbyEnabled && ShowcaseIdleId == NeutralIdleId)
                    animator.CrossFadeInFixedTime(NeutralIdleId, .12f, 0, 0f);
                RefreshWeapon();
            }
            fx.Begin();
            for (int i = 0; i < effects.Count; i++)
                fx.Draw(effects[i], EffectAnchor.position);
            fx.Flush();
        }

        void SetCastLift(float height)
        {
            if (liftRoot) liftRoot.localPosition = liftRest;
            liftRoot = null;
            if (height <= 0f || !ActiveModel) return;
            Transform model = ActiveModel.transform;
            if (model == transform) return;
            liftRoot = model;
            liftRest = model.localPosition;
            model.localPosition = liftRest + Vector3.up * height;
        }

        sealed class ElementalMesh : IDisposable
        {
            const float Tau = Mathf.PI * 2f;
            static readonly Vector3 Up = Vector3.up;
            Color main, accent;
            public (Color main, Color accent) Palette { get; private set; }

            public void SetPalette(Color primary, Color secondary)
            {
                static Color Glow(Color tint)
                {
                    Color linear = tint.linear;
                    float peak = Mathf.Lerp(2.45f, 1.55f, linear.grayscale);
                    linear *= peak / Mathf.Max(.01f, linear.maxColorComponent);
                    linear.a = 1f;
                    return linear;
                }

                Palette = (Glow(primary), Glow(secondary));
            }

            static readonly int Tint = Shader.PropertyToID("_BaseColor");
            static readonly int Rim = Shader.PropertyToID("_RimColor");
            static readonly int Map = Shader.PropertyToID("_MainTex");
            static readonly int Mask = Shader.PropertyToID("_SoftMask");

            readonly GenshinCombatController owner;
            readonly MaterialPropertyBlock props = new();
            readonly List<Mesh> shapes = new(12);
            readonly Mesh sweep, cleave, arch, trail, globe, curtain, spiral, disc, ripple, flash, crystal;
            readonly Light[] lights = new Light[2];
            readonly (Vector3 point, Color tint, float cd)[] pulses = new (Vector3, Color, float)[2];

            public ElementalMesh(GenshinCombatController owner)
            {
                this.owner = owner;
                sweep = Arc(174f);
                cleave = Arc(220f);
                arch = Surface("Tidal arch", 32, 6, (u, v) =>
                {
                    float a = (u - .5f) * 2.85f;
                    float crest = Mathf.Cos(a), w = v - .5f;
                    return new Vector3(Mathf.Sin(a) * (2.38f + w * .45f),
                        crest * (1.03f + w * 1.68f), (crest - 1f) * 1.56f + .28f - w*w*1.52f);
                });
                trail = Surface("Comet wake", 24, 6, (u, v) =>
                {
                    float a = u * 4.3f + v * 4.9f;
                    return Up * (u * 6.4f) + Vector3.right * (u*u*1.35f) + Polar(a) * (.13f + .31f*u);
                });
                globe = Surface("Aegis", 32, 18, (u, v) =>
                {
                    float latitude = (v - .5f) * Mathf.PI;
                    return Polar(u*Tau) * Mathf.Cos(latitude) + Up * Mathf.Sin(latitude);
                }, sphere: true);
                curtain = Surface("Nebula", 36, 12, (u, v) =>
                    Polar(u*Tau + v*.76f) * Mathf.Lerp(2.3f, 3.6f, v) + Up*(v*6.5f));
                spiral = Surface("Helix", 56, 4, (u, v) =>
                    Polar(u*Tau*1.42f + .36f*v) * (1.34f + u*1.34f + .19f*Mathf.Sin(v*Mathf.PI))
                    + Up*(u*6.15f + v*.98f));
                disc = Surface("Seal", 48, 1, (u, v) => Polar(u*Tau)*v, radial: true);
                ripple = Surface("Shock front", 48, 10, (u, v) =>
                    Polar(u*Tau)*v + Up*(.16f*Mathf.Exp(-58f*(v-.77f)*(v-.77f))), radial: true);
                flash = Surface("Crystal impact", 24, 5, (u, v) =>
                    Polar(u*Tau)*v + Up*(.31f*(1f-v*v)), radial: true);
                crystal = FacetedCrystal();
                for (int i = 0; i < lights.Length; i++)
                {
                    var lamp = new GameObject(i == 0 ? "Skill radiance" : "Skill impact");
                    lamp.transform.SetParent(owner.transform, false);
                    lamp.AddHDLight(LightType.Point).affectsVolumetric = false;
                    var light = lights[i] = lamp.GetComponent<Light>();
                    light.enabled = false;
                    light.shadows = LightShadows.None;
                    light.range = i == 0 ? 12f : 10f;
                    light.lightUnit = LightUnit.Candela;
                    light.useColorTemperature = false;
                }
            }

            static Vector3 Polar(float a) => new(Mathf.Cos(a), 0f, Mathf.Sin(a));
            static Quaternion Yaw(float degrees) => Quaternion.AngleAxis(degrees, Up);

            Mesh Arc(float angle) => Surface("Crescent", 28, 6, (u, v) =>
            {
                float a = (u-.5f)*angle*Mathf.Deg2Rad;
                float w = (v-.5f)*Mathf.Sin(u*Mathf.PI);
                float radius = 1f + .39f*w + .055f*Mathf.Cos(w*Mathf.PI);
                return new Vector3(radius*Mathf.Sin(a), w*(.42f + .33f*Mathf.Sin(a)) + .12f*w*w,
                    radius*Mathf.Cos(a));
            });

            Mesh Surface(string name, int columns, int rows, Func<float, float, Vector3> point,
                bool radial = false, bool sphere = false)
            {
                int stride = columns + 1;
                var vertices = new Vector3[stride * (rows + 1)];
                var uv = new Vector2[vertices.Length];
                var colors = new Color[vertices.Length];
                var triangles = new List<int>(columns * rows * 6);
                for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    int k = y * stride + x;
                    float u = (float)x / columns, v = (float)y / rows;
                    Vector3 p = vertices[k] = point(u, v);
                    uv[k] = radial ? new Vector2(.5f + .5f*p.x, .5f + .5f*p.z) : new Vector2(u, v);
                    colors[k] = Color.white;
                    if (x == columns || y == rows) continue;
                    if (y > 0 || !(sphere || radial))
                    {
                        triangles.Add(k); triangles.Add(k+stride); triangles.Add(k+1);
                    }
                    if (!sphere || y < rows-1)
                    {
                        triangles.Add(k+1); triangles.Add(k+stride); triangles.Add(k+stride+1);
                    }
                }
                var mesh = new Mesh { name = name, vertices = vertices, uv = uv, colors = colors };
                mesh.SetTriangles(triangles, 0);
                if (sphere) mesh.normals = vertices;
                else mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                shapes.Add(mesh);
                return mesh;
            }

            Mesh FacetedCrystal()
            {
                var vertices = new Vector3[24];
                var colors = new Color[24];
                var indices = new int[24];
                for (int face = 0; face < 8; face++)
                {
                    int k = 3*face;
                    float sign = face < 4 ? 1f : -1f;
                    vertices[k] = Up*sign;
                    vertices[k+1] = Polar(face*Tau/4f) + Up*.17f;
                    vertices[k+2] = Polar((face+sign)*Tau/4f) + Up*.17f;
                    float value = .24f + .29f*((face*3)%4);
                    colors[k] = new Color(1.3f, 1.3f, 1.3f);
                    colors[k+1] = new Color(value, value, value);
                    colors[k+2] = new Color(.46f*value, .46f*value, .46f*value);
                }
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                var mesh = new Mesh { name = "Star crystal", vertices = vertices, colors = colors, triangles = indices };
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                shapes.Add(mesh);
                return mesh;
            }

            public void Dispose()
            {
                HideLights();
                foreach (Light lamp in lights)
                    if (lamp) UnityEngine.Object.Destroy(lamp.gameObject);
                foreach (Mesh mesh in shapes) UnityEngine.Object.Destroy(mesh);
            }

            public void HideLights()
            {
                foreach (Light lamp in lights)
                    if (lamp) lamp.enabled = false;
            }

            public void Begin() => pulses[0] = pulses[1] = default;

            void Pulse(int index, Vector3 point, Color tint, float cd)
            {
                if (cd > pulses[index].cd) pulses[index] = (point, tint, cd);
            }

            public void Flush()
            {
                for (int i = 0; i < lights.Length; i++)
                {
                    var (point, tint, cd) = pulses[i];
                    var lamp = lights[i];
                    bool active = cd > 1f;
                    if (lamp.enabled != active) lamp.enabled = active;
                    if (!active) continue;
                    lamp.transform.position = point;
                    lamp.color = (tint / tint.maxColorComponent).gamma;
                    lamp.intensity = cd;
                }
            }

            void Render(Mesh mesh, Material material, Vector3 p, Quaternion rotation, Vector3 scale,
                Color color, float alpha, Texture texture = null)
            {
                if (!material || alpha <= .001f) return;
                props.Clear();
                color.a = Mathf.Clamp01(alpha);
                props.SetVector(Tint, color);
                props.SetVector(Rim, accent);
                if (texture) props.SetTexture(Map, texture);
                if (mesh == crystal) props.SetFloat(Mask, 0f);
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(p, rotation, scale), material, owner.gameObject.layer,
                    null, 0, props, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }

            void Shard(Vector3 p, Vector3 axis, float width, float length, Color tint, float glow, float spin)
            {
                Render(crystal, owner.SkillVfxBurstAdd, p, Quaternion.FromToRotation(Up, axis)*Yaw(spin),
                    new Vector3(width, length, width), tint, glow, Texture2D.whiteTexture);
            }

            void Ring(Vector3 p, float radius, float age, Color tint, float glow)
            {
                Render(ripple, owner.SkillVfxRingAdd, p, Yaw(100f*age), new Vector3(radius, 1f, radius), tint, glow);
            }

            void Impact(Vector3 p, float life, float size, float cd)
            {
                if (life < 0f || life >= 1f) return;
                float fade = 1f - life;
                Vector3 axis = owner.view ? owner.view.position - p : Up;
                Render(flash, owner.SkillVfxBurstAdd, p, Quaternion.FromToRotation(Up, axis),
                    Vector3.one * size * (.52f + life), main, fade*fade);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 v = Polar(i*2.4f) * (.6f + i%3*.68f) + Up*(.76f + i%4*.7f);
                    Shard(p + (v - Up*(life*2.15f))*life*size, v-Up*(life*4.3f),
                        .032f*fade, .16f*fade, i%3 == 0 ? main : accent, fade*.72f, i*61f);
                }
                Pulse(1, p + Up*.41f, main, cd*fade*fade*fade);
            }

            public void Draw(Effect e, Vector3 hero)
            {
                // WHY: A projectile already in flight keeps its caster's colors through a swap.
                (main, accent) = e.Palette;
                Vector3 floor = e.Center + Up*.065f;
                switch (e.Slot)
                {
                    case -1:
                        float t = e.Age / e.Duration;
                        Ring(floor, Mathf.SmoothStep(.36f, 1.42f, t), t, main, 1f-t);
                        Ring(floor, Mathf.SmoothStep(.24f, 1.09f, t), t, accent, .66f*(1f-t));
                        break;
                    case 0 when e.Projectile:
                    case 1: DrawWave(e); break;
                    case 0: DrawCrescent(e, hero); break;
                    case 2: DrawStarfall(floor, e.Age, e.Direction); break;
                    case 3: DrawAegis(hero, e.Age); break;
                    case 4: DrawVortex(e, floor); break;
                }
            }

            void DrawCrescent(Effect e, Vector3 hero)
            {
                bool slam = e.Slam;
                float t = e.Age - (MeleeContact[e.Combo] - (slam ? .26f : .17f));
                if (t <= 0f) return;
                float progress = Mathf.SmoothStep(0f, 1f, t/(slam ? .31f : .34f));
                float glow = Mathf.Clamp01(t*18f)*Mathf.Clamp01((e.Duration-e.Age)/.16f);
                float tilt = slam ? -85f : e.Combo == 1 ? 0f : 32f;
                float yaw = slam ? Mathf.Lerp(-59f, 17f, progress) : Mathf.Lerp(-56f, 57f, progress);
                if (e.Combo == 1) yaw *= -1.4f;
                Quaternion plane = Quaternion.LookRotation(e.Direction) * Quaternion.AngleAxis(tilt, Vector3.forward);
                Quaternion rotation = plane * Yaw(yaw);
                Vector3 pos = hero + Up*(slam ? 1.32f : 1.03f);
                float radius = slam ? 2.18f : e.Combo == 1 ? 2.24f : 1.98f;
                Mesh arc = e.Combo == 1 ? cleave : sweep;
                Render(arc, owner.SkillVfxRibbonAdd, pos, rotation, Vector3.one*radius, main, glow);
                Render(arc, owner.SkillVfxRibbonAdd, pos, rotation*Yaw(6f),
                    new Vector3(.88f, .41f, .88f)*radius, accent, glow*.86f);
                if (e.ImpactAge < 0f) return;
                Vector3 contact = e.Origin + e.Direction*2f;
                Impact(contact + Up*(slam ? .34f : 1f), (e.Age-e.ImpactAge)/(e.Duration-e.ImpactAge),
                    slam ? 1.52f : 1f, slam ? 535f : 325f);
            }

            void DrawWave(Effect e)
            {
                Vector3 p = (e.ImpactAge < 0f ? e.Origin + e.Direction*(e.Age*e.TravelSpeed) : e.Center) + Up*.09f;
                Quaternion facing = Quaternion.LookRotation(e.Direction);
                float glow = Mathf.Clamp01((e.Duration-e.Age)/.36f);
                bool bolt = e.Slot == 0;
                if (bolt)
                {
                    Vector3 tip = p + Up*.92f;
                    Shard(tip, e.Direction, .14f, .51f, main, glow, e.Age*620f);
                    Shard(tip, e.Direction, .08f, .66f, accent, glow, -e.Age*480f);
                    Render(trail, owner.SkillVfxRibbonAdd, tip, Quaternion.FromToRotation(Up, -e.Direction),
                        new Vector3(.22f, .41f, .22f), main, glow);
                }
                else
                {
                    float scale = owner.Showcasing ? .64f : 1f;
                    Render(arch, owner.SkillVfxRibbonAdd, p, facing, Vector3.one*scale, main, glow);
                    Render(arch, owner.SkillVfxRibbonAdd, p - e.Direction*.28f, facing,
                        new Vector3(.92f, 1.26f, .94f)*scale, accent, glow*.67f);
                    Render(sweep, owner.SkillVfxRibbonAdd, p - e.Direction*(2.1f*scale), facing,
                        new Vector3(2.68f, .28f, 2.05f)*scale, main, glow*.78f);
                }
                if (e.ImpactAge < 0f) return;
                float life = (e.Age-e.ImpactAge)/.42f;
                float size = bolt || owner.Showcasing ? .44f : 1f;
                Ring(p, (1f + life*4f)*size, life, accent, 1f-life);
                Impact(p + Up*.74f, life, 1.96f*size, 610f*size);
            }

            void DrawStarfall(Vector3 floor, float t, Vector3 direction)
            {
                float fade = Mathf.Clamp01(t*7f)*Mathf.Clamp01((1.48f-t)*3f);
                Render(disc, owner.SkillVfxMandalaAdd, floor, Yaw(-t*72f), Vector3.one*2.1f, main, fade);
                Vector3 side = Vector3.Cross(Up, direction);
                for (int i = 0; i < 5; i++)
                {
                    float age = t - i*.09f;
                    if (age < 0f || age >= .95f) continue;
                    Vector3 p = floor + Polar(i*2.4f)*(i == 0 ? 0f : 1.42f);
                    float flight = age/.39f;
                    if (flight < 1f)
                    {
                        Vector3 path = Up*8.5f + side*(4.2f+i*.36f) - direction*3.4f;
                        Vector3 tip = p + path*(1f-flight*(.68f+.32f*flight));
                        Quaternion tilt = Quaternion.FromToRotation(Up, path);
                        Render(trail, owner.SkillVfxRibbonAdd, tip, tilt*Yaw(i*71f), Vector3.one, main, .92f);
                        Shard(tip, path, .23f, .64f, main, .82f, age*560f);
                        Shard(tip, path, .14f, .72f, accent, .47f, -age*370f);
                    }
                    else
                    {
                        float life = (age-.39f)/.56f;
                        Ring(p, .32f+life*2.58f, life, main, .73f*(1f-life));
                        Impact(p + Up*.24f, life, 1.17f, 488f);
                    }
                }
            }

            void DrawAegis(Vector3 hero, float t)
            {
                float glow = Mathf.Clamp01(t*6f)*Mathf.Clamp01((6f-t)*3f);
                Vector3 center = hero + Up*.98f;
                Render(globe, owner.SkillVfxShieldDome, center, Quaternion.identity, Vector3.one*1.48f, main, glow);
                Render(disc, owner.SkillVfxMandalaAdd, hero + Up*.06f, Yaw(t*36f),
                    Vector3.one*1.66f, accent, glow*.67f, owner.VfxAstrolabe);
                for (int i = 0; i < 6; i++)
                {
                    float a = Tau*i/6f + t*1.46f;
                    Vector3 radial = Polar(a);
                    Vector3 pos = center + radial*1.56f + Up*(.54f*Mathf.Sin(a*2f+t));
                    Shard(pos, Up + radial*.26f, .106f, .29f, i%2 == 0 ? main : accent, glow*.67f, t*148f+i*31f);
                }
                Pulse(0, center + Up*.27f + owner.EffectAnchor.forward*.87f, main, 118f*glow);
            }

            void DrawVortex(Effect e, Vector3 floor)
            {
                float t = e.Age;
                float glow = Mathf.SmoothStep(0f, 1f, t/.35f) * Mathf.Clamp01((e.Duration-t)*1.7f);
                float open = Mathf.SmoothStep(.14f, 1f, t/.46f);
                Vector3 scale = new(open, open, open);
                Render(disc, owner.SkillVfxMandalaAdd, floor, Yaw(-t*65f), scale*4.6f, main, glow);
                Render(disc, owner.SkillVfxMandalaAdd, floor + Up*.025f, Yaw(t*92f), scale*3.12f,
                    accent, glow*.69f, owner.VfxAstrolabe);
                Render(curtain, owner.SkillVfxVortexAdd, floor, Yaw(-t*58f), scale, main, glow*.71f);
                for (int i = 0; i < 2; i++)
                {
                    Render(spiral, owner.SkillVfxRibbonAdd, floor, Yaw(t*148f + i*180f), scale,
                        i == 0 ? main : accent, glow*.68f);
                    float life = (t - .23f - i*.26f)/1.18f;
                    if (life > 0f && life < 1f)
                        Ring(floor + Up*(life*.82f), .75f+life*5.35f, life, i == 0 ? accent : main, glow*(1f-life));
                }
                for (int i = 0; i < 14; i++)
                {
                    float life = Mathf.Repeat(t*.74f + i*.37f, 1f);
                    Vector3 radial = Polar(i*2.4f - t*1.6f);
                    Vector3 p = floor + (radial*(1.35f + life*1.62f) + Up*(life*6.15f))*open;
                    Shard(p, Up + radial*.46f, .076f, .18f + .074f*(i%3), i%3 == 0 ? accent : main,
                        glow*Mathf.Sin(life*Mathf.PI)*.68f, t*155f + i*74f);
                }
                float peak = glow*(.29f + .71f*Mathf.Exp(-8f*Mathf.Abs(t-.47f)));
                Pulse(0, floor + Up*1.43f + Vector3.Cross(Up, e.Direction)*1.06f, main, 716f*peak);
                Pulse(1, floor + Up*1.12f + e.Direction*2.65f, accent, 472f*peak);
            }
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
            else if (CanSit) SetMode(GameScreenMode.Sit);
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            if (!controller) controller = GetComponent<CharacterController>();

            ClearEffects();
            EndAttack();
            comboTimer = weaponTimer = 0f;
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
            verticalSpeed = turnVelocity = dashTimer = coyoteTimer = stride = 0f;
            landingOffset = landingVelocity = 0f;
            wasGrounded = false;

            if (HeroContainer && HeroContainer != transform && !showcaseRoot)
                HeroContainer.localPosition = visualOrigin;

            FindNearestBench();
        }

        public void TakePlayerDamage(float amount)
        {
            if (!Playing || PlayerHp <= 0f || amount <= 0f || !float.IsFinite(amount)) return;

            float mitigated = amount * (100f / (100f + Mathf.Max(0f, Def) * .55f));
            if (Time.time < aegisUntil) mitigated *= .55f;
            LastDamageTaken = Mathf.Min(PlayerHp, Mathf.Max(1f, mitigated));
            LastDamagedTime = Time.unscaledTime;
            PlayerHp -= LastDamageTaken;
            if (CameraRig) CameraRig.AddTrauma(Mathf.Clamp(.16f + 2.4f * LastDamageTaken / PlayerMaxHp, .16f, .85f));
            SanctuaryAudio.PlayPlayerHurt();

            if (PlayerHp <= 0f)
            {
                EndAttack();
                dashTimer = weaponTimer = 0f;
                planarVelocity = Vector3.zero;
                ClearEffects();
                RefreshWeapon();
            }
        }

        public void Heal(float amount)
        {
            if (PlayerHp > 0f && amount > 0f && float.IsFinite(amount))
                PlayerHp = Mathf.Min(PlayerMaxHp, PlayerHp + amount);
        }

        public bool TryUsePotion()
        {
            if (!CanAct) return false;
            bool vi = state.Data.vietnamese;
            if (PotionCooldownRemaining > 0f || PlayerHp >= PlayerMaxHp || !state.TryConsumePotion())
            {
                SanctuaryAudio.PlayError();
                if (ui) ui.ShowNotice(PotionCooldownRemaining > 0f ? (vi ? "Bình đang hồi" : "Potion cooling down") :
                    PlayerHp >= PlayerMaxHp ? (vi ? "Đã đầy máu" : "Health full") : (vi ? "Hết bình máu" : "No potions"));
                return false;
            }

            PotionCooldownRemaining = PotionCooldownMax;
            Heal(.45f * PlayerMaxHp);
            SanctuaryAudio.PlayHeal();
            if (ui) ui.ShowNotice(vi ? $"Đã hồi máu · Còn {state.Potions} bình" : $"Healed · {state.Potions} potions left");
            return true;
        }

        public void HealFull()
        {
            PlayerHp = PlayerMaxHp;
            Stamina = MaxStamina;
            exhausted = false;
            regenTimer = 0f;
            RefreshWeapon();
        }

        void EndHitstop()
        {
            // WHY: A blocking menu may have taken ownership of timeScale mid-impact.
            if (preImpactScale > 0f && Mathf.Approximately(Time.timeScale, preImpactScale * HitstopScale))
                Time.timeScale = preImpactScale;
            hitstop = preImpactScale = 0f;
        }

        void ClearEffects()
        {
            bufferedAction = -1;
            EndHitstop();
            effects.Clear();
            SetCastLift(0f);
            fx?.HideLights();
        }

        void OnDisable()
        {
            if (state) state.OnStateChanged -= RefreshCombatStats;
            ClearEffects();
            fx?.Dispose();
            fx = null;
        }

        void OnDestroy()
        {
            RestoreShowcase();
            ClearEffects();
            fx?.Dispose();
        }
    }

    // WHY: One dynamic mesh per emitter, with a submesh for each texture shared across casts.
    internal sealed class FlowBatch : IDisposable
    {
        readonly List<Vector3> vertices = new(256);
        readonly List<Vector2> uv = new(256);
        readonly List<Color> colors = new(256);
        readonly List<int>[] indices;
        readonly GameObject root;
        readonly Mesh mesh;
        readonly Material[] materials;

        public FlowBatch(string name, params Texture2D[] textures)
        {
            Shader shader = Shader.Find("CoastalSanctuary/Particles");
            if (!shader)
            {
                Debug.LogError("Missing CoastalSanctuary/Particles shader.");
                return;
            }

            indices = new List<int>[textures.Length];
            materials = new Material[textures.Length];
            for (int i = 0; i < textures.Length; i++)
            {
                indices[i] = new List<int>(96);
                if (!textures[i]) continue;
                var mat = new Material(shader) { name = textures[i].name + " additive" };
                mat.SetTexture("_BaseMap", textures[i]);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.One);
                materials[i] = mat;
            }

            root = new GameObject(name);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Begin()
        {
            if (!mesh) return;
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            foreach (var list in indices) list.Clear();
        }

        public void Ground(int textureIndex, Vector3 center, float radius, float degrees, Color hdrTint, float alpha)
        {
            Quaternion yaw = Quaternion.AngleAxis(degrees, Vector3.up);
            Quad(textureIndex, center, yaw*Vector3.right*radius, yaw*Vector3.forward*radius, hdrTint, alpha);
        }

        public void Quad(int textureIndex, Vector3 center, Vector3 halfRight, Vector3 halfUp, Color hdrTint, float alpha)
        {
            Panel(textureIndex, center-halfRight-halfUp, center+halfRight-halfUp,
                center-halfRight+halfUp, center+halfRight+halfUp, hdrTint, alpha);
        }

        public void Panel(int index, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float alpha)
        {
            if (!mesh || !materials[index] || alpha <= 0f) return;
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
            tint.a = Mathf.Clamp01(alpha);
            for (int i = 0; i < 4; i++) colors.Add(tint);
            var tris = indices[index];
            tris.Add(n); tris.Add(n+1); tris.Add(n+2);
            tris.Add(n+2); tris.Add(n+1); tris.Add(n+3);
        }

        public void Flush()
        {
            if (!mesh) return;
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++)
                mesh.SetTriangles(indices[i], i, false);
            mesh.RecalculateBounds();
        }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
            if (mesh) UnityEngine.Object.Destroy(mesh);
            if (materials == null) return;
            foreach (var mat in materials)
                if (mat) UnityEngine.Object.Destroy(mat);
        }
    }
}
