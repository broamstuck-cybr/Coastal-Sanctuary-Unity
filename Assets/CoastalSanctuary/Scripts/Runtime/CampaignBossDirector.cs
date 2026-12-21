using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CoastalSanctuary.Runtime
{
    [Serializable]
    public struct FloatingPopup
    {
        public Vector3 worldPos;
        public string text;
        public Color color;
        public bool isCrit;
        public float bornTime;
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public class CampaignBossDirector : MonoBehaviour
    {
        public Transform PlayerTransform;
        public GenshinCombatController CombatController;

        public bool IsActive { get; private set; }
        public bool IsBossAlive { get; private set; }
        public int CurrentWave { get; private set; }
        public int TotalWaves { get; private set; }
        public string CurrentBossName { get; private set; } = string.Empty;
        public float BossHp { get; private set; }
        public float BossMaxHp { get; private set; }
        public float BossStagger { get; private set; }
        public int ComboCount { get; private set; }
        public float ComboTimer { get; private set; }
        public string StatusBanner { get; private set; } = string.Empty;
        public GameModeType ActiveMode { get; private set; }

        public int CurrentChapter { get; private set; }
        public int CurrentStage { get; private set; }
        public int CurrentTowerFloor { get; private set; }
        public StageDifficulty Difficulty { get; private set; }
        public float TrialTimeRemaining { get; private set; }
        public float TotalDamage { get; private set; }
        public float CombatTime { get; private set; }
        public float DamagePerSecond => TotalDamage / Mathf.Max(CombatTime, 1f);
        public float BossBreakRemaining => Mathf.Max(0f, breakRemaining);
        public bool IsBossBroken => breakRemaining > 0f;
        public int ArenaRating => Progress.rating;
        public string ArenaTier => GetArenaTier(ArenaRating);
        public int RuneDust => Progress.runeDust;
        public int SoulStones => Progress.soulStones;
        public int UnlockedTowerFloor => Progress.towerFloor;
        public int UnlockedCampaignStage => Progress.campaignStage;
        public int RemainingFoes => enemies.Count;
        public bool IsInCampaign => IsActive;
        public bool BossActive => IsBossAlive;
        public string BossName => CurrentBossName;
        public string LastBanner => StatusBanner;
        public float BannerUntil { get; private set; }

        public readonly List<FloatingPopup> Popups = new List<FloatingPopup>(32);

        public event Action<GameModeType> OnModeStarted;
        public event Action<GameModeType, bool> OnModeFinished;
        public event Action<int, int> OnWaveStarted;
        public event Action<int, int, int> OnRewardsGranted;

        [Header("Encounter")]
        [SerializeField, Min(4f)] private float spawnRadius = 7.5f;
        [SerializeField, Min(0.1f)] private float waveDelay = 1.65f;
        [SerializeField, Min(10f)] private float trialDuration = 90f;
        [SerializeField, Min(10f)] private float fallbackPlayerHp = 100f;
        [SerializeField] private LayerMask groundLayers = ~0;
        [SerializeField] private Transform arenaAnchor;
        [SerializeField] private GameObject boss2204Model;
        [SerializeField] private GameObject eliteSentinelModel;
        [SerializeField] private Shader litShader;

        [Header("Combat")]
        [SerializeField, Min(0.1f)] private float comboLifetime = 3.5f;
        [SerializeField, Min(0.1f)] private float staggerDuration = 2.5f;
        [SerializeField, Min(1f)] private float vulnerableMultiplier = 1.65f;
        [SerializeField, Min(1f)] private float arenaRadius = 15f;

        private const string ProgressKey = "CoastalSanctuary.CombatProgress.v2";
        private const float PopupLifetime = 1.05f;
        private const float WarningDuration = 1.15f;
        private const float AirRise = 0.21f;
        private const float AirHang = 0.19f;
        private const float AirFall = 0.24f;
        private const int MaxPopups = 64;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissiveColor");
        private static readonly int LeftFootId = Shader.PropertyToID("_SanctuaryBossLeftFoot");
        private static readonly int RightFootId = Shader.PropertyToID("_SanctuaryBossRightFoot");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private static readonly FieldInfo DashTimerField =
            typeof(GenshinCombatController).GetField(
                "dashTimer",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Color Cyan = new Color32(46, 236, 255, 255);
        private static readonly Color Gold = new Color32(255, 205, 94, 255);
        private static readonly Color WarningRed = new Color32(255, 78, 58, 255);
        private static readonly Color HitWhite = new Color32(255, 250, 228, 255);
        private static readonly Color ShadowViolet = new Color32(172, 104, 255, 255);

        private static readonly string[] StageBossNames =
        {
            "Saltbound Sentinel",
            "Breaker of Chains",
            "The Tide Marshal",
            "Ashen Castellan",
            "The Hollow Admiral",
            "Oracle of the Deep",
            "Nightfall Executioner",
            "The Sunken King",
            "Sovereign of the Rift"
        };

        private enum EnemyKind
        {
            Sentinel,
            Lancer,
            Shadow,
            Guardian,
            StageBoss,
            Titan,
            MiniBoss,
            Duelist,
            Bladedancer,
            Ally
        }

        private enum ActionState
        {
            Pursue,
            Windup,
            Recover,
            Dodge,
            Airborne,
            Broken
        }

        [Serializable]
        private sealed class CombatProgress
        {
            public int campaignStage;
            public int towerFloor = 1;
            public int rating = 1000;
            public int runeDust;
            public int soulStones;
            public int[] campaignClears = new int[3];
            public int highestTowerClear;
            public float bestWorldBossDps;
        }

        private sealed class Fighter
        {
            public EnemyKind kind;
            public ActionState state;
            public Transform root;
            public Transform body;
            public Transform weapon;
            public Transform core;
            public Transform leftLeg;
            public Transform rightLeg;
            public Transform leftArm;
            public Transform rightArm;
            public Renderer[] renderers;
            public Vector3 baseBodyPosition;
            public Vector3 velocity;
            public Vector3 dodgeDirection;
            public Vector3 attackPoint;
            public Quaternion weaponRest;
            public Quaternion leftArmRest;
            public Quaternion rightArmRest;
            public float maxHp;
            public float hp;
            public float speed;
            public float range;
            public float damage;
            public float radius;
            public float cooldown;
            public float attackCooldown;
            public float stateTime;
            public float stateDuration;
            public float dodgeCooldown;
            public float flashTime;
            public float hitLock;
            public float groundY;
            public float groundTimer;
            public float airHeight;
            public float airStart;
            public float airPeak;
            public float phase;
            public float size;
            public int attackIndex;
            public bool flashing;
            public bool slam;
            public bool targetsPlayer;
            public Fighter target;
            public Telegraph telegraph;

            public bool IsBoss =>
                kind == EnemyKind.StageBoss ||
                kind == EnemyKind.Titan ||
                kind == EnemyKind.MiniBoss;

            public bool IsDuelist =>
                kind == EnemyKind.Duelist ||
                kind == EnemyKind.Bladedancer ||
                kind == EnemyKind.Ally;

            public bool IsAlly => kind == EnemyKind.Ally;
        }

        private sealed class Telegraph
        {
            public Fighter owner;
            public Transform root;
            public Transform boundary;
            public Transform expanding;
            public Vector3 center;
            public float radius;
            public float elapsed;
            public float duration;
        }

        private sealed class Impact
        {
            public Transform root;
            public float elapsed;
            public float radius;
            public float duration;
        }

        private readonly List<Fighter> enemies = new List<Fighter>(12);
        private readonly List<Telegraph> telegraphs = new List<Telegraph>(8);
        private readonly List<Impact> impacts = new List<Impact>(16);
        private readonly List<Material> materials = new List<Material>(16);
        private readonly RaycastHit[] groundHits = new RaycastHit[32];

        private CombatProgress progress;
        private SanctuaryGameState gameState;
        private Fighter boss;
        private Fighter ally;
        private Transform encounterRoot;
        private Transform targetingAnchor;
        private Vector3 arenaCenter;
        private Vector3 arenaForward;
        private Vector3 arenaRight;
        private float waveCountdown;
        private float breakRemaining;
        private float fallbackHp;
        private float playerInvulnerability;
        private float staggerDelay;
        private float hudCountdown;
        private float encounterClock;
        private bool waitingForWave;
        private bool finishing;
        private bool graphicsReady;
        private bool worldDamageStarted;
        private int runCoins;
        private int runDust;
        private int runStones;
        private int runId;

        private Mesh armorMesh;
        private Mesh bladeMesh;
        private Mesh ringMesh;
        private Material obsidian;
        private Material darkSteel;
        private Material bronze;
        private Material polishedGold;
        private Material silver;
        private Material riftGlow;
        private Material shadowGlow;
        private Material redGlow;
        private Material goldGlow;
        private Material allyGlow;
        private Material warningMaterial;
        private Material countdownMaterial;
        private Material sapphireRune;
        private Material wardenArmor;
        private Material whiteGlow;
        private MaterialPropertyBlock flashBlock;

        private CombatProgress Progress
        {
            get
            {
                if (progress == null)
                    LoadProgress();

                return progress;
            }
        }

        // WHY: The existing combat controller uses BossDirector.transform as its aim point.
        public new Transform transform =>
            IsActive && targetingAnchor ? targetingAnchor : base.transform;

        private void Awake()
        {
            ResolvePlayer();
            LoadProgress();
        }

        private void OnDisable()
        {
            StopCampaign();
        }

        private void OnDestroy()
        {
            ClearEncounter();

            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i])
                    Destroy(materials[i]);
            }

            materials.Clear();

            if (armorMesh)
                Destroy(armorMesh);

            if (bladeMesh)
                Destroy(bladeMesh);

            if (ringMesh)
                Destroy(ringMesh);

            graphicsReady = false;
        }

        private void ResolvePlayer()
        {
            gameState = SanctuaryGameState.Instance;

            if (!CombatController && PlayerTransform)
                CombatController = PlayerTransform.GetComponentInParent<GenshinCombatController>();

            if (!CombatController)
                CombatController = FindFirstObjectByType<GenshinCombatController>();

            if (!PlayerTransform && CombatController)
                PlayerTransform = CombatController.transform;

            if (CombatController && CombatController.BossDirector != this)
                CombatController.BossDirector = this;
        }

        public void StartCampaign()
        {
            if (IsActive)
                return;

            ResolvePlayer();

            int index = Mathf.Clamp(Progress.campaignStage, 0, 8);

            StartMode(
                GameModeType.Campaign,
                index / 3,
                index % 3,
                StageDifficulty.Normal);
        }

        public void StartMode(
            GameModeType mode,
            int chapter = 0,
            int stage = 0,
            StageDifficulty difficulty = StageDifficulty.Normal,
            int towerFloor = 1)
        {
            if (!isActiveAndEnabled || finishing)
                return;

            if ((uint)mode > (uint)GameModeType.DailyTrial)
                return;

            ResolvePlayer();

            if (!PlayerTransform)
            {
                ShowBanner("Player unavailable", 3f);
                return;
            }

            if (!gameState)
            {
                ShowBanner("Game state unavailable", 3f);
                return;
            }

            if (!InitializeGraphics())
            {
                ShowBanner("URP Lit shader unavailable", 3f);
                return;
            }

            StopCampaign();

            runId++;
            ActiveMode = mode;
            CurrentChapter = Mathf.Clamp(chapter, 0, 2);
            CurrentStage = Mathf.Clamp(stage, 0, 2);
            Difficulty = (StageDifficulty)Mathf.Clamp((int)difficulty, 0, 2);
            CurrentTowerFloor = Mathf.Clamp(towerFloor, 1, 50);

            TotalWaves = mode switch
            {
                GameModeType.Campaign => 4,
                GameModeType.WorldBoss => 1,
                GameModeType.DemonTower => 3,
                GameModeType.Arena => 1,
                GameModeType.DailyTrial => 5,
                _ => 1
            };

            CurrentWave = 0;
            ComboCount = 0;
            ComboTimer = 0f;
            BossHp = 0f;
            BossMaxHp = 0f;
            BossStagger = 0f;
            CurrentBossName = string.Empty;
            IsBossAlive = false;
            TotalDamage = 0f;
            CombatTime = 0f;
            TrialTimeRemaining = mode == GameModeType.DailyTrial ? trialDuration : 0f;
            breakRemaining = 0f;
            staggerDelay = 0f;
            encounterClock = 0f;
            waveCountdown = 0f;
            playerInvulnerability = 0f;
            hudCountdown = 0f;
            fallbackHp = fallbackPlayerHp;
            waitingForWave = false;
            worldDamageStarted = false;
            runCoins = 0;
            runDust = 0;
            runStones = 0;

            if (CombatController)
            {
                CombatController.SetMode(GameScreenMode.Play);
                CombatController.HealFull();
            }

            SetupArena();

            encounterRoot = new GameObject("Coastal Sanctuary · " + mode).transform;
            targetingAnchor = Node("Combat Target", encounterRoot, Vector3.zero);
            targetingAnchor.position = arenaCenter;

            IsActive = true;

            if (mode == GameModeType.Campaign)
                gameState.BeginCampaignRun();

            SpawnWave();
            UpdateTargetingAnchor();
            OnModeStarted?.Invoke(mode);
        }

        public void StopCampaign()
        {
            runId++;
            IsActive = false;
            IsBossAlive = false;
            waitingForWave = false;
            breakRemaining = 0f;
            playerInvulnerability = 0f;
            staggerDelay = 0f;
            ComboCount = 0;
            ComboTimer = 0f;
            CurrentWave = 0;
            TotalWaves = 0;
            CurrentBossName = string.Empty;
            BossHp = 0f;
            BossMaxHp = 0f;
            BossStagger = 0f;
            TrialTimeRemaining = 0f;
            StatusBanner = string.Empty;
            BannerUntil = 0f;

            ClearEncounter();
            Popups.Clear();
        }

        public void RetreatCampaign()
        {
            if (!IsActive)
                return;

            GameModeType previousMode = ActiveMode;
            StopCampaign();
            ShowBanner("Retreated", 2.5f);
            OnModeFinished?.Invoke(previousMode, false);
        }

        private void SetupArena()
        {
            Vector3 start = PlayerTransform.position;
            Vector3 forward = Flat(PlayerTransform.forward);

            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.forward;

            forward.Normalize();

            if (ActiveMode == GameModeType.Arena)
            {
                Transform anchor = arenaAnchor;

                if (!anchor)
                {
                    GameObject marker = GameObject.Find("HeroSpawn");

                    if (marker)
                        anchor = marker.transform;
                }

                if (anchor)
                {
                    start = anchor.position;
                    forward = Flat(anchor.forward).normalized;

                    if (forward.sqrMagnitude < 0.001f)
                        forward = Vector3.forward;

                    start.y = GroundHeight(start, start.y);

                    if (CombatController)
                    {
                        CombatController.TeleportTo(
                            start,
                            Quaternion.LookRotation(forward).eulerAngles.y);
                    }
                    else
                    {
                        PlayerTransform.SetPositionAndRotation(
                            start,
                            Quaternion.LookRotation(forward));
                    }
                }
            }

            arenaForward = forward;
            arenaRight = Vector3.Cross(Vector3.up, arenaForward).normalized;
            arenaCenter = start + forward * 3.2f;
            arenaCenter.y = GroundHeight(arenaCenter, start.y);
        }

        private void LateUpdate()
        {
            if (boss == null || boss.kind != EnemyKind.Titan || !boss.body)
                return;

            // WHY: The unrigged 3.6 m scan has sole centers at ±12.5% of its height.
            Vector3 center = boss.body.position;
            Vector3 halfStride = boss.body.right * 0.45f;
            Vector3 left = center - halfStride;
            Vector3 right = center + halfStride;
            Shader.SetGlobalVector(LeftFootId, new Vector4(left.x, left.y, left.z, 1f));
            Shader.SetGlobalVector(RightFootId, new Vector4(right.x, right.y, right.z, 1f));
        }

        private static void ClearFootWakes()
        {
            Shader.SetGlobalVector(LeftFootId, Vector4.zero);
            Shader.SetGlobalVector(RightFootId, Vector4.zero);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (dt <= 0f)
                return;

            UpdatePopups(dt);

            if (!IsActive)
                return;

            if (!PlayerTransform || !encounterRoot)
            {
                StopCampaign();
                return;
            }

            if (CombatController && CombatController.ActiveMode != GameScreenMode.Play)
                return;

            if (PlayerDefeated())
            {
                Finish(false, "Defeated");
                return;
            }

            encounterClock += dt;
            playerInvulnerability = Mathf.Max(0f, playerInvulnerability - dt);

            if (ActiveMode != GameModeType.WorldBoss || worldDamageStarted)
                CombatTime += dt;

            if (ComboTimer > 0f)
            {
                ComboTimer = Mathf.Max(0f, ComboTimer - dt);

                if (ComboTimer <= 0f)
                    ComboCount = 0;
            }

            if (ActiveMode == GameModeType.DailyTrial)
            {
                TrialTimeRemaining = Mathf.Max(0f, TrialTimeRemaining - dt);

                if (TrialTimeRemaining <= 0f)
                {
                    Finish(false, "Time's up");
                    return;
                }
            }

            UpdateBreak(dt);
            UpdateImpacts(dt);

            if (waitingForWave)
            {
                waveCountdown -= dt;

                if (waveCountdown <= 0f)
                {
                    waitingForWave = false;
                    SpawnWave();
                }

                UpdateTargetingAnchor();
                return;
            }

            int version = runId;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Fighter fighter = enemies[i];

                if (!fighter.root)
                {
                    RemoveFighter(fighter, false);
                    continue;
                }

                TickFighter(fighter, dt);

                if (!IsActive || version != runId)
                    return;
            }

            if (ally != null && ally.root && ally.hp > 0f)
                TickFighter(ally, dt);

            if (!IsActive || version != runId)
                return;

            UpdateTelegraphs(dt);
            UpdateTargetingAnchor();
            UpdateHud(dt);

            if (PlayerDefeated())
            {
                Finish(false, "Defeated");
                return;
            }

            if (enemies.Count == 0 && !waitingForWave)
                CompleteWave();
        }

        private void SpawnWave()
        {
            CurrentWave++;
            waitingForWave = false;

            int stageIndex = CurrentChapter * 3 + CurrentStage;
            float difficultyScale = Difficulty switch
            {
                StageDifficulty.Hard => 1.45f,
                StageDifficulty.Hell => 2.1f,
                _ => 1f
            };

            switch (ActiveMode)
            {
                case GameModeType.Campaign:
                {
                    float scale = (1f + stageIndex * 0.14f) * difficultyScale;

                    if (CurrentWave == TotalWaves)
                    {
                        Spawn(
                            EnemyKind.StageBoss,
                            SpawnPosition(0, 1),
                            scale,
                            StageBossNames[stageIndex]);

                        if (CurrentChapter > 0)
                        {
                            Spawn(EnemyKind.Sentinel, SpawnPosition(0, 2), scale);
                            Spawn(EnemyKind.Lancer, SpawnPosition(1, 2), scale);
                        }

                        ShowBanner(CurrentBossName, 2.5f);
                    }
                    else
                    {
                        int count = 2 + CurrentWave + CurrentChapter;

                        for (int i = 0; i < count; i++)
                        {
                            EnemyKind kind = ((i + CurrentWave) % 3) switch
                            {
                                0 => EnemyKind.Lancer,
                                1 => EnemyKind.Sentinel,
                                _ => CurrentWave >= 2
                                    ? EnemyKind.Shadow
                                    : EnemyKind.Sentinel
                            };

                            Spawn(kind, SpawnPosition(i, count), scale);
                        }

                        ShowBanner(
                            $"GO →  {CurrentChapter + 1}-{CurrentStage + 1}  ·  {CurrentWave}/{TotalWaves}",
                            1.5f);
                    }

                    break;
                }

                case GameModeType.WorldBoss:
                {
                    Spawn(
                        EnemyKind.Titan,
                        SpawnPosition(0, 1),
                        1f,
                        "2204 — Abyssal Rift Warden");

                    ShowBanner(CurrentBossName, 3f);
                    break;
                }

                case GameModeType.DemonTower:
                {
                    float scale = 1f + (CurrentTowerFloor - 1) * 0.065f;
                    bool miniBoss = CurrentTowerFloor % 5 == 0 &&
                                    CurrentWave == TotalWaves;

                    int count = 2 + CurrentWave + CurrentTowerFloor / 15;

                    if (miniBoss)
                    {
                        Spawn(
                            EnemyKind.MiniBoss,
                            SpawnPosition(0, 1),
                            scale,
                            $"Floor {CurrentTowerFloor} · Shadow Castellan");

                        count = 2 + CurrentTowerFloor / 20;
                    }

                    for (int i = 0; i < count; i++)
                    {
                        EnemyKind kind = i % 3 == 2
                            ? EnemyKind.Lancer
                            : EnemyKind.Shadow;

                        Spawn(kind, SpawnPosition(i, count), scale);
                    }

                    ShowBanner(
                        miniBoss
                            ? CurrentBossName
                            : $"GO →  Tower {CurrentTowerFloor}  ·  {CurrentWave}/{TotalWaves}",
                        1.8f);

                    break;
                }

                case GameModeType.Arena:
                {
                    float scale = Mathf.Clamp(
                        1f + (Progress.rating - 1000) / 3500f,
                        0.8f,
                        2.4f);

                    Vector3 rivalCenter = arenaCenter + arenaForward * 3.8f;

                    Spawn(EnemyKind.Duelist, rivalCenter - arenaRight * 1.65f, scale);
                    Spawn(EnemyKind.Bladedancer, rivalCenter + arenaRight * 1.65f, scale);

                    ally = Spawn(
                        EnemyKind.Ally,
                        PlayerTransform.position + arenaRight * 1.8f,
                        1f);

                    ShowBanner($"2v2  ·  {ArenaTier}  ·  {ArenaRating}", 2.5f);
                    break;
                }

                case GameModeType.DailyTrial:
                {
                    int count = 2 + CurrentWave;
                    float scale = 0.9f + CurrentWave * 0.12f;

                    for (int i = 0; i < count; i++)
                        Spawn(EnemyKind.Guardian, SpawnPosition(i, count), scale);

                    ShowBanner($"Gold & Rune Vault  ·  {CurrentWave}/{TotalWaves}", 1.5f);
                    break;
                }
            }

            UpdateTargetingAnchor();
            OnWaveStarted?.Invoke(CurrentWave, TotalWaves);
        }

        private Vector3 SpawnPosition(int index, int count)
        {
            float t = count <= 1 ? 0.5f : index / (float)(count - 1);
            float angle = Mathf.Lerp(-66f, 66f, t);
            float distance = spawnRadius + (index % 2) * 0.9f;

            Vector3 position = arenaCenter +
                               Quaternion.AngleAxis(angle, Vector3.up) *
                               arenaForward * (distance * 0.72f);

            Vector3 fromPlayer = Flat(position - PlayerTransform.position);

            if (fromPlayer.sqrMagnitude < 16f)
            {
                Vector3 direction = fromPlayer.sqrMagnitude > 0.01f
                    ? fromPlayer.normalized
                    : arenaForward;

                position = PlayerTransform.position + direction * 4.5f;
            }

            position.y = GroundHeight(position, arenaCenter.y);
            return position;
        }

        private Fighter Spawn(
            EnemyKind kind,
            Vector3 position,
            float scale,
            string displayName = null)
        {
            position.y = GroundHeight(position, arenaCenter.y);

            Fighter f = new Fighter
            {
                kind = kind,
                root = Node(displayName ?? kind.ToString(), encounterRoot, Vector3.zero),
                phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                groundY = position.y,
                groundTimer = UnityEngine.Random.Range(0f, 0.12f),
                attackCooldown = UnityEngine.Random.Range(0.4f, 1.1f),
                dodgeCooldown = UnityEngine.Random.Range(0.8f, 1.8f),
                state = ActionState.Pursue,
                size = 1f,
                radius = 0.46f,
                speed = 3.15f,
                range = 1.65f,
                damage = 5f,
                cooldown = 1.7f,
                maxHp = 86f
            };

            f.root.position = position;

            switch (kind)
            {
                case EnemyKind.Lancer:
                    f.maxHp = 105f;
                    f.range = 2.65f;
                    f.damage = 7f;
                    f.speed = 3.45f;
                    f.cooldown = 1.95f;
                    break;

                case EnemyKind.Shadow:
                    f.maxHp = 112f;
                    f.speed = 4.15f;
                    f.cooldown = 1.35f;
                    f.damage = 5.5f;
                    f.size = 0.96f;
                    break;

                case EnemyKind.Guardian:
                    f.maxHp = 95f;
                    f.speed = 2.8f;
                    f.damage = 5f;
                    f.size = 1.1f;
                    f.radius = 0.55f;
                    break;

                case EnemyKind.StageBoss:
                    f.maxHp = 2204f;
                    f.speed = 2.7f;
                    f.damage = 13f;
                    f.range = 3.15f;
                    f.cooldown = 2.1f;
                    f.radius = 0.95f;
                    f.size = 1.55f;
                    break;

                case EnemyKind.Titan:
                    f.maxHp = 12500f;
                    f.speed = 2.35f;
                    f.range = 3.65f;
                    f.damage = 18f;
                    f.cooldown = 2.25f;
                    f.radius = 1.18f;
                    f.size = 1.8f;
                    break;

                case EnemyKind.MiniBoss:
                    f.maxHp = 780f;
                    f.speed = 3.1f;
                    f.range = 2.75f;
                    f.damage = 11f;
                    f.cooldown = 1.8f;
                    f.radius = 0.81f;
                    f.size = 1.38f;
                    break;

                case EnemyKind.Duelist:
                    f.maxHp = 490f;
                    f.speed = 4.9f;
                    f.range = 2.1f;
                    f.damage = 8f;
                    f.cooldown = 1.25f;
                    break;

                case EnemyKind.Bladedancer:
                    f.maxHp = 410f;
                    f.speed = 5.45f;
                    f.range = 1.85f;
                    f.damage = 6.5f;
                    f.cooldown = 0.95f;
                    f.size = 0.94f;
                    break;

                case EnemyKind.Ally:
                    f.maxHp = 330f;
                    f.speed = 4.8f;
                    f.range = 2.15f;
                    f.damage = 27f;
                    f.cooldown = 1.05f;
                    break;
            }

            f.maxHp *= scale;
            f.hp = f.maxHp;

            if (!f.IsAlly)
                f.damage *= Mathf.Pow(scale, 0.38f);

            f.body = Node("Rig", f.root, Vector3.zero);

            if (kind == EnemyKind.Titan && TryAttachTitanModel(f)) { }
            else if ((kind == EnemyKind.Guardian || kind == EnemyKind.MiniBoss || kind == EnemyKind.StageBoss) && TryAttachEliteModel(f)) { }
            else
                BuildFighterRig(f);

            f.baseBodyPosition = f.body.localPosition;
            f.renderers = f.body.GetComponentsInChildren<Renderer>(true);

            if (f.weapon)
                f.weaponRest = f.weapon.localRotation;

            if (f.leftArm)
                f.leftArmRest = f.leftArm.localRotation;

            if (f.rightArm)
                f.rightArmRest = f.rightArm.localRotation;

            Vector3 facing = Flat(PlayerTransform.position - f.root.position);

            if (facing.sqrMagnitude > 0.001f)
                f.root.rotation = Quaternion.LookRotation(facing);

            if (!f.IsAlly)
                enemies.Add(f);

            if (f.IsBoss)
            {
                boss = f;
                IsBossAlive = true;
                CurrentBossName = displayName ?? kind.ToString();
                BossHp = f.hp;
                BossMaxHp = f.maxHp;
                BossStagger = 0f;
                breakRemaining = 0f;
            }

            return f;
        }

        private void TickFighter(Fighter f, float dt)
        {
            if (f.hp <= 0f || !f.root)
                return;

            f.attackCooldown = Mathf.Max(0f, f.attackCooldown - dt);
            f.dodgeCooldown = Mathf.Max(0f, f.dodgeCooldown - dt);
            f.hitLock = Mathf.Max(0f, f.hitLock - dt);
            f.stateTime += dt;
            f.phase += dt;

            if (f.flashTime > 0f)
            {
                f.flashTime -= dt;

                if (f.flashTime <= 0f)
                    SetFlash(f, false);
            }

            Vector3 position = f.root.position;
            position += f.velocity * dt;
            f.velocity *= Mathf.Exp(-13f * dt);

            if (f.state == ActionState.Airborne)
            {
                TickAirborne(f);
                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            if (f.state == ActionState.Broken)
            {
                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            if (f.state == ActionState.Dodge)
            {
                float t = Mathf.Clamp01(f.stateTime / f.stateDuration);
                position += f.dodgeDirection * (10f * (1f - t * 0.55f) * dt);

                if (t >= 1f)
                    SetState(f, ActionState.Pursue);

                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 1f);
                return;
            }

            // WHY: A slam commits its ground target, but the Warden can still watch the player.
            if (f.kind == EnemyKind.Titan && (f.state == ActionState.Recover ||
                (f.state == ActionState.Windup && f.slam) || f.hitLock > 0f))
            {
                Vector3 toHero = Flat(PlayerTransform.position - position);
                if (toHero.sqrMagnitude > 0.001f)
                    f.root.rotation = Quaternion.RotateTowards(f.root.rotation,
                        Quaternion.LookRotation(toHero), 240f * dt);
            }

            if (f.state == ActionState.Windup)
            {
                if (f.stateTime >= f.stateDuration)
                {
                    if (!f.slam)
                        ResolveSlash(f);

                    SetState(f, ActionState.Recover, f.IsBoss ? 0.55f : 0.25f);
                    f.attackCooldown = f.cooldown;
                }

                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            if (f.state == ActionState.Recover)
            {
                if (f.stateTime >= f.stateDuration)
                    SetState(f, ActionState.Pursue);

                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            if (f.hitLock > 0f)
            {
                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            if (!AcquireTarget(f, out Vector3 target))
            {
                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            Vector3 delta = Flat(target - position);
            float distance = delta.magnitude;
            Vector3 direction = distance > 0.001f ? delta / distance : f.root.forward;

            f.root.rotation = Quaternion.RotateTowards(
                f.root.rotation,
                Quaternion.LookRotation(direction),
                (f.IsBoss ? 240f : 640f) * dt);

            if (f.IsDuelist && f.dodgeCooldown <= 0f &&
                distance < 3.6f && distance > 0.65f)
            {
                float side = Mathf.Sin(f.phase * 2.7f) >= 0f ? 1f : -1f;

                f.dodgeDirection = (
                    Vector3.Cross(Vector3.up, direction) * side -
                    direction * 0.22f).normalized;

                f.dodgeCooldown = UnityEngine.Random.Range(2.3f, 3.8f);
                SetState(f, ActionState.Dodge, 0.22f);

                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 1f);
                return;
            }

            bool canSlam = f.IsBoss &&
                           f.attackCooldown <= 0f &&
                           distance <= 7f &&
                           (f.attackIndex % 3 == 0 ||
                            (f.kind == EnemyKind.Titan && f.hp < f.maxHp * 0.4f));

            if (canSlam || (distance <= f.range && f.attackCooldown <= 0f))
            {
                BeginAttack(f, target, canSlam);
                SetGroundedPosition(f, position, dt);
                AnimateFighter(f, 0f);
                return;
            }

            float movement = 0f;

            if (distance > f.range * 0.82f)
            {
                Vector3 separation = Separation(f);
                Vector3 travel = (direction + separation * 0.85f).normalized;
                float step = Mathf.Min(f.speed * dt, Mathf.Max(0f, distance - f.range * 0.72f));

                position += travel * step;
                movement = 1f;
            }
            else if (f.IsDuelist && f.attackCooldown > 0.25f)
            {
                float side = f.kind == EnemyKind.Bladedancer ? -1f : 1f;
                position += Vector3.Cross(Vector3.up, direction) * (side * 1.75f * dt);
                movement = 0.65f;
            }

            SetGroundedPosition(f, position, dt);
            AnimateFighter(f, movement);
        }

        private bool AcquireTarget(Fighter f, out Vector3 position)
        {
            f.targetsPlayer = false;
            f.target = null;

            if (f.IsAlly)
            {
                float best = float.PositiveInfinity;

                for (int i = 0; i < enemies.Count; i++)
                {
                    Fighter candidate = enemies[i];

                    if (!candidate.root || candidate.hp <= 0f)
                        continue;

                    float distance = Flat(candidate.root.position - f.root.position).sqrMagnitude;

                    if (distance < best)
                    {
                        best = distance;
                        f.target = candidate;
                    }
                }

                if (f.target != null)
                {
                    position = f.target.root.position;
                    return true;
                }

                position = f.root.position;
                return false;
            }

            position = PlayerTransform.position;
            f.targetsPlayer = true;

            if (ActiveMode == GameModeType.Arena &&
                ally != null && ally.root && ally.hp > 0f)
            {
                float playerDistance = Flat(position - f.root.position).sqrMagnitude;
                float allyDistance = Flat(ally.root.position - f.root.position).sqrMagnitude;
                float preference = f.kind == EnemyKind.Bladedancer ? 1.6f : 0.65f;

                if (allyDistance < playerDistance * preference)
                {
                    f.targetsPlayer = false;
                    f.target = ally;
                    position = ally.root.position;
                }
            }

            return true;
        }

        private Vector3 Separation(Fighter f)
        {
            Vector3 separation = Vector3.zero;

            for (int i = 0; i < enemies.Count; i++)
            {
                Fighter other = enemies[i];

                if (other == f || !other.root || other.hp <= 0f)
                    continue;

                Vector3 away = Flat(f.root.position - other.root.position);
                float limit = f.radius + other.radius + 0.25f;
                float sqr = away.sqrMagnitude;

                if (sqr < 0.0001f || sqr >= limit * limit)
                    continue;

                float distance = Mathf.Sqrt(sqr);
                separation += away / distance * (1f - distance / limit);
            }

            return separation;
        }

        private void BeginAttack(Fighter f, Vector3 target, bool slam)
        {
            f.attackIndex++;
            f.slam = slam;
            f.attackPoint = target;

            if (slam)
            {
                float radius = f.kind == EnemyKind.Titan ? 4.8f : 3.65f;
                float duration = f.kind == EnemyKind.Titan ? WarningDuration : 0.95f;

                if (f.hp < f.maxHp * 0.35f)
                    duration *= 0.85f;

                Vector3 center = f.attackIndex % 2 == 0
                    ? f.root.position
                    : target;

                center.y = GroundHeight(center, f.groundY);

                f.attackPoint = center;
                f.telegraph = CreateTelegraph(f, center, radius, duration);
                SetState(f, ActionState.Windup, duration);
            }
            else
            {
                float duration = f.IsBoss ? 0.58f : f.IsDuelist ? 0.24f : 0.42f;
                SetState(f, ActionState.Windup, duration);
            }
        }

        private void ResolveSlash(Fighter f)
        {
            Vector3 target;

            if (f.targetsPlayer)
            {
                if (!PlayerTransform)
                    return;

                target = PlayerTransform.position;
            }
            else
            {
                if (f.target == null || !f.target.root || f.target.hp <= 0f)
                    return;

                target = f.target.root.position;
            }

            Vector3 offset = Flat(target - f.root.position);

            if (offset.sqrMagnitude > (f.range + 0.45f) * (f.range + 0.45f))
                return;

            if (offset.sqrMagnitude > 0.01f &&
                Vector3.Dot(f.root.forward, offset.normalized) < 0.12f)
                return;

            if (Mathf.Abs(target.y - f.root.position.y) > 1.55f)
                return;

            if (f.targetsPlayer)
            {
                DamagePlayer(f.damage);
            }
            else if (f.target != null)
            {
                float damage = f.IsAlly ? f.damage : f.damage * 2.2f;

                DamageFighter(
                    f.target,
                    damage,
                    f.root.position,
                    false,
                    false,
                    false);
            }
        }

        private static void SetState(Fighter f, ActionState state, float duration = 0f)
        {
            f.state = state;
            f.stateTime = 0f;
            f.stateDuration = duration;
        }

        private void SetGroundedPosition(Fighter f, Vector3 position, float dt)
        {
            if (ActiveMode == GameModeType.Arena)
            {
                Vector3 fromCenter = Flat(position - arenaCenter);

                if (fromCenter.sqrMagnitude > arenaRadius * arenaRadius)
                    position = arenaCenter + fromCenter.normalized * arenaRadius;
            }

            f.groundTimer -= dt;

            if (f.groundTimer <= 0f)
            {
                f.groundTimer = 0.1f;
                float sampled = GroundHeight(position, f.groundY);

                if (Mathf.Abs(sampled - f.groundY) < 1.25f)
                    f.groundY = sampled;
            }

            position.y = f.groundY + f.airHeight;
            f.root.position = position;
        }

        private void Launch(Fighter f)
        {
            CancelTelegraph(f);

            f.airStart = f.airHeight;
            f.airPeak = Mathf.Min(
                f.IsBoss ? 1.1f : 2.65f,
                f.airHeight + (f.IsBoss ? 0.85f : 1.85f));

            SetState(f, ActionState.Airborne, AirRise + AirHang + AirFall);
        }

        private void TickAirborne(Fighter f)
        {
            float t = f.stateTime;

            if (t < AirRise)
            {
                float u = Mathf.Clamp01(t / AirRise);
                f.airHeight = Mathf.Lerp(f.airStart, f.airPeak, 1f - (1f - u) * (1f - u));
            }
            else if (t < AirRise + AirHang)
            {
                f.airHeight = f.airPeak;
            }
            else
            {
                float u = Mathf.Clamp01((t - AirRise - AirHang) / AirFall);
                f.airHeight = f.airPeak * (1f - u * u);

                if (u >= 1f)
                {
                    f.airHeight = 0f;

                    Vector3 landing = f.root.position;
                    landing.y = f.groundY;

                    SpawnImpact(landing, 0.95f, whiteGlow, 0.18f);
                    SetState(f, ActionState.Recover, 0.22f);
                }
            }
        }

        private void AnimateFighter(Fighter f, float movement)
        {
            if (!f.body)
                return;

            float stride = Mathf.Sin(f.phase * (f.IsBoss ? 6.5f : 11f)) * movement;
            float bob = Mathf.Abs(stride) * 0.045f;
            float lean = 0f;
            float swing = 0f;
            float roll = 0f;

            switch (f.state)
            {
                case ActionState.Windup:
                {
                    float t = Mathf.Clamp01(f.stateTime / Mathf.Max(0.01f, f.stateDuration));
                    swing = Mathf.SmoothStep(0f, f.slam ? -125f : -72f, t);
                    lean = -12f * t;
                    roll = f.slam ? 0f : -18f * t;
                    break;
                }

                case ActionState.Recover:
                {
                    float t = Mathf.Clamp01(f.stateTime / Mathf.Max(0.01f, f.stateDuration));
                    swing = Mathf.Lerp(f.slam ? 72f : 55f, 0f, t);
                    lean = Mathf.Lerp(f.slam ? 25f : 14f, 0f, t);
                    roll = Mathf.Lerp(14f, 0f, t);
                    break;
                }

                case ActionState.Dodge:
                    lean = 20f;
                    roll = 22f * Mathf.Sign(Vector3.Dot(f.dodgeDirection, f.root.right));
                    bob = -0.1f;
                    break;

                case ActionState.Airborne:
                    lean = -24f;
                    roll = Mathf.Sin(f.stateTime * 8f) * 13f;
                    break;

                case ActionState.Broken:
                    lean = 29f;
                    bob = -0.18f;
                    swing = 24f;
                    break;
            }

            f.body.localPosition = f.baseBodyPosition + Vector3.up * bob;
            f.body.localRotation = Quaternion.Euler(lean, 0f, roll);

            if (f.leftLeg)
                f.leftLeg.localRotation = Quaternion.Euler(stride * 27f, 0f, 0f);

            if (f.rightLeg)
                f.rightLeg.localRotation = Quaternion.Euler(-stride * 27f, 0f, 0f);

            if (f.leftArm)
                f.leftArm.localRotation = f.leftArmRest *
                                          Quaternion.Euler(-stride * 18f + swing * 0.45f, 0f, 0f);

            if (f.rightArm)
                f.rightArm.localRotation = f.rightArmRest *
                                           Quaternion.Euler(stride * 18f + swing, 0f, 0f);

            if (f.weapon)
                f.weapon.localRotation = f.weaponRest *
                                         Quaternion.Euler(swing * 0.18f, 0f, 0f);

            if (f.core)
            {
                float pulse = 1f + Mathf.Sin(f.phase * (f.state == ActionState.Broken ? 15f : 4f)) * 0.065f;
                f.core.localScale = Vector3.one * pulse;
            }
        }

        public void ApplyPlayerAttack(
            Vector3 origin,
            float radius,
            float damage,
            bool launchAir = false,
            bool isSkill = false)
        {
            ApplyAttack(origin, radius, damage, launchAir, isSkill);
        }

        public bool ApplyPlayerHit(
            Vector3 origin,
            Vector3 point,
            float range,
            float damage,
            int slot,
            bool ranged)
        {
            Vector3 center = ranged ? point : origin;
            float radius = ranged ? Mathf.Max(range, 1.05f) : range;
            bool launch = slot == 2 || slot == 4;

            return ApplyAttack(center, radius, damage, launch, slot > 0) > 0;
        }

        private int ApplyAttack(
            Vector3 origin,
            float radius,
            float damage,
            bool launchAir,
            bool isSkill)
        {
            if (!IsActive || waitingForWave || finishing ||
                radius <= 0f || damage <= 0f ||
                !float.IsFinite(radius) || !float.IsFinite(damage) ||
                !Finite(origin))
                return 0;

            int hits = 0;
            int version = runId;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Fighter f = enemies[i];

                if (!f.root || f.hp <= 0f || f.state == ActionState.Dodge)
                    continue;

                Vector3 delta = f.root.position - origin;
                float reach = radius + f.radius;

                if (Flat(delta).sqrMagnitude > reach * reach)
                    continue;

                if (Mathf.Abs(delta.y) > Mathf.Max(3.1f, radius + 0.6f))
                    continue;

                DamageFighter(f, damage, origin, launchAir, isSkill, true);
                hits++;

                if (!IsActive || version != runId)
                    break;
            }

            if (hits > 0 && IsActive && version == runId)
            {
                ComboCount += hits;
                ComboTimer = comboLifetime;
                UpdateTargetingAnchor();
            }

            return hits;
        }

        private void DamageFighter(
            Fighter f,
            float damage,
            Vector3 origin,
            bool launchAir,
            bool isSkill,
            bool playerAttack)
        {
            if (f == null || !f.root || f.hp <= 0f ||
                f.state == ActionState.Dodge || damage <= 0f)
                return;

            bool vulnerable = f == boss && breakRemaining > 0f;

            if (vulnerable)
                damage *= vulnerableMultiplier;

            float dealt = Mathf.Min(f.hp, damage);
            f.hp = Mathf.Max(0f, f.hp - dealt);

            if (playerAttack)
            {
                TotalDamage += dealt;

                if (ActiveMode == GameModeType.WorldBoss)
                    worldDamageStarted = true;
            }

            Vector3 away = Flat(f.root.position - origin);

            if (away.sqrMagnitude < 0.001f)
                away = PlayerTransform ? Flat(PlayerTransform.forward) : Vector3.forward;

            float impulse = f.IsBoss
                ? vulnerable ? 2.6f : 0.65f
                : isSkill ? 8.5f : 5.3f;

            f.velocity = away.normalized * impulse;
            f.flashTime = 0.085f;
            SetFlash(f, true);

            SpawnPopup(
                f.root.position + Vector3.up * (1.75f * f.size) +
                Vector3.right * UnityEngine.Random.Range(-0.23f, 0.23f),
                Mathf.CeilToInt(dealt).ToString(),
                vulnerable ? Cyan : isSkill ? Gold : HitWhite,
                vulnerable || isSkill);

            if (f == boss)
            {
                BossHp = f.hp;

                if (!vulnerable && f.hp > 0f && playerAttack)
                {
                    float staggerGain = dealt / Mathf.Max(1f, f.maxHp) *
                                        (f.kind == EnemyKind.Titan ? 3.8f : 2.2f);

                    staggerGain += isSkill ? 0.085f : 0.022f;
                    BossStagger = Mathf.Clamp01(BossStagger + staggerGain);
                    staggerDelay = 2.4f;

                    if (BossStagger >= 1f)
                        BreakBoss(f);
                }
            }

            if (f.hp <= 0f)
            {
                RemoveFighter(f, true);
                return;
            }

            if (launchAir && !f.IsBoss)
            {
                Launch(f);
            }
            else if (!f.IsBoss && f.state != ActionState.Airborne)
            {
                f.hitLock = isSkill ? 0.2f : 0.105f;

                if (f.state == ActionState.Windup && isSkill)
                {
                    CancelTelegraph(f);
                    SetState(f, ActionState.Recover, 0.22f);
                    f.attackCooldown = 0.4f;
                }
            }
        }

        private void BreakBoss(Fighter f)
        {
            CancelTelegraph(f);

            BossStagger = 1f;
            breakRemaining = staggerDuration;
            f.velocity = Vector3.zero;
            f.airHeight = 0f;

            SetState(f, ActionState.Broken, staggerDuration);
            SpawnImpact(f.root.position, 2.8f, riftGlow, 0.35f);

            SpawnPopup(
                f.root.position + Vector3.up * 3.2f,
                "BREAK",
                Cyan,
                true);

            ShowBanner("BREAK  ·  Vulnerable", staggerDuration);
        }

        private void UpdateBreak(float dt)
        {
            if (boss == null || !boss.root || !IsBossAlive)
                return;

            if (breakRemaining > 0f)
            {
                breakRemaining = Mathf.Max(0f, breakRemaining - dt);
                BossStagger = Mathf.Clamp01(breakRemaining / staggerDuration);

                if (breakRemaining <= 0f)
                {
                    BossStagger = 0f;
                    boss.attackCooldown = 0.8f;
                    SetState(boss, ActionState.Pursue);
                }

                return;
            }

            staggerDelay = Mathf.Max(0f, staggerDelay - dt);

            if (staggerDelay <= 0f)
                BossStagger = Mathf.MoveTowards(BossStagger, 0f, dt * 0.035f);
        }

        private void RemoveFighter(Fighter f, bool defeated)
        {
            CancelTelegraph(f);

            if (f.root)
            {
                if (defeated)
                {
                    SpawnImpact(
                        f.root.position,
                        f.IsBoss ? 3.4f : 1.1f,
                        f.kind == EnemyKind.Guardian ? goldGlow : riftGlow,
                        f.IsBoss ? 0.5f : 0.22f);
                    SpawnLootBeam(f.root.position, f.IsBoss || f.kind == EnemyKind.Guardian);
                }

                f.root.gameObject.SetActive(false);
                Destroy(f.root.gameObject);
            }

            if (f == boss)
            {
                ClearFootWakes();
                boss = null;
                IsBossAlive = false;
                BossHp = 0f;
                BossStagger = 0f;
                breakRemaining = 0f;
            }

            if (f == ally)
            {
                ally = null;

                if (defeated)
                    ShowBanner("Ally defeated", 1.4f);

                return;
            }

            enemies.Remove(f);

            if (defeated && ActiveMode == GameModeType.DailyTrial)
            {
                int coins = 65 + CurrentWave * 15;
                int dust = 4 + CurrentWave;
                int stones = CurrentWave >= 3 ? 2 : 1;

                GrantRewards(coins, dust, stones);

                if (f.root)
                {
                    SpawnPopup(
                        f.root.position + Vector3.up * 1.25f,
                        $"+{coins} Gold  +{dust} Dust  +{stones} Souls",
                        Gold,
                        true);
                }
            }
        }

        public bool TryGetNearestEnemy(
            Vector3 origin,
            float maxRange,
            out Transform enemy)
        {
            enemy = null;

            if (!IsActive || maxRange <= 0f ||
                float.IsNaN(maxRange) || !Finite(origin))
                return false;

            float closest = maxRange * maxRange;

            for (int i = 0; i < enemies.Count; i++)
            {
                Fighter f = enemies[i];

                if (!f.root || f.hp <= 0f)
                    continue;

                float distance = Flat(f.root.position - origin).sqrMagnitude;

                if (distance > closest)
                    continue;

                closest = distance;
                enemy = f.root;
            }

            return enemy != null;
        }

        private void UpdateTargetingAnchor()
        {
            if (!targetingAnchor || !PlayerTransform)
                return;

            Fighter best = null;
            float bestScore = float.PositiveInfinity;
            Vector3 forward = Flat(PlayerTransform.forward).normalized;

            for (int i = 0; i < enemies.Count; i++)
            {
                Fighter f = enemies[i];

                if (!f.root || f.hp <= 0f)
                    continue;

                Vector3 delta = Flat(f.root.position - PlayerTransform.position);
                float distance = delta.magnitude;

                float direction = distance > 0.001f
                    ? Vector3.Dot(forward, delta / distance)
                    : 1f;

                float score = distance + (1f - direction) * 2.5f;

                if (direction < -0.05f)
                    score += 10f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = f;
                }
            }

            targetingAnchor.position = best != null
                ? best.root.position
                : PlayerTransform.position + arenaForward * 1000f;
        }

        private void DamagePlayer(float amount)
        {
            if (!IsActive || amount <= 0f || playerInvulnerability > 0f)
                return;

            if (CombatController)
            {
                if (DashTimerField != null &&
                    DashTimerField.GetValue(CombatController) is float dash &&
                    dash > 0f)
                    return;

                if (CombatController.ActiveMode != GameScreenMode.Play)
                    return;

                CombatController.TakePlayerDamage(amount);
            }
            else
            {
                fallbackHp = Mathf.Max(0f, fallbackHp - amount);
            }

            playerInvulnerability = 0.32f;

            SpawnPopup(
                PlayerTransform.position + Vector3.up * 1.9f,
                "-" + Mathf.CeilToInt(amount),
                WarningRed,
                false);
        }

        private bool PlayerDefeated()
        {
            return CombatController
                ? CombatController.PlayerHp <= 0f
                : fallbackHp <= 0f;
        }

        private Telegraph CreateTelegraph(
            Fighter owner,
            Vector3 center,
            float radius,
            float duration)
        {
            Telegraph t = new Telegraph
            {
                owner = owner,
                center = center,
                radius = radius,
                duration = duration,
                root = Node("Rift Slam Warning", encounterRoot, Vector3.zero)
            };

            t.root.position = center + Vector3.up * 0.055f;

            t.boundary = MeshPart(
                "Danger Boundary",
                t.root,
                ringMesh,
                warningMaterial,
                Vector3.zero,
                Vector3.one);

            t.expanding = MeshPart(
                "Impact Countdown",
                t.root,
                ringMesh,
                countdownMaterial,
                Vector3.up * 0.012f,
                Vector3.one);

            SetRingRadius(t.boundary, radius);
            SetRingRadius(t.expanding, 0.07f);

            telegraphs.Add(t);
            return t;
        }

        private void UpdateTelegraphs(float dt)
        {
            for (int i = telegraphs.Count - 1; i >= 0; i--)
            {
                Telegraph t = telegraphs[i];

                if (!t.root || t.owner == null || !t.owner.root ||
                    t.owner.hp <= 0f || t.owner.state == ActionState.Broken)
                {
                    DestroyTelegraphAt(i);
                    continue;
                }

                t.elapsed += dt;
                float u = Mathf.Clamp01(t.elapsed / t.duration);

                SetRingRadius(t.expanding, Mathf.Lerp(0.07f, t.radius, u));

                if (u < 1f)
                    continue;

                Vector3 delta = PlayerTransform.position - t.center;

                if (Flat(delta).sqrMagnitude <= t.radius * t.radius &&
                    Mathf.Abs(delta.y) <= 1.2f)
                {
                    DamagePlayer(t.owner.damage * 1.4f);
                }

                if (ally != null && ally.root && ally.hp > 0f)
                {
                    Vector3 allyDelta = Flat(ally.root.position - t.center);

                    if (allyDelta.sqrMagnitude <= t.radius * t.radius)
                    {
                        DamageFighter(
                            ally,
                            t.owner.damage * 1.4f,
                            t.center,
                            false,
                            false,
                            false);
                    }
                }

                SpawnImpact(t.center, t.radius * 1.08f, warningMaterial, 0.32f);
                SpawnImpact(t.center, t.radius * 0.78f, riftGlow, 0.23f);
                DestroyTelegraphAt(i);
            }
        }

        private void CancelTelegraph(Fighter f)
        {
            if (f == null || f.telegraph == null)
                return;

            int index = telegraphs.IndexOf(f.telegraph);

            if (index >= 0)
                DestroyTelegraphAt(index);

            f.telegraph = null;
        }

        private void DestroyTelegraphAt(int index)
        {
            Telegraph t = telegraphs[index];

            if (t.owner != null && t.owner.telegraph == t)
                t.owner.telegraph = null;

            if (t.root)
            {
                t.root.gameObject.SetActive(false);
                Destroy(t.root.gameObject);
            }

            telegraphs.RemoveAt(index);
        }

        private void SpawnImpact(Vector3 center, float radius, Material material, float duration)
        {
            if (!encounterRoot || !ringMesh || !material)
                return;

            Transform ring = MeshPart(
                "Impact",
                encounterRoot,
                ringMesh,
                material,
                Vector3.zero,
                Vector3.one);

            center.y = GroundHeight(center, center.y);
            ring.position = center + Vector3.up * 0.065f;
            SetRingRadius(ring, 0.08f);

            impacts.Add(new Impact
            {
                root = ring,
                radius = radius,
                duration = duration
            });
        }

        private void UpdateImpacts(float dt)
        {
            for (int i = impacts.Count - 1; i >= 0; i--)
            {
                Impact impact = impacts[i];
                impact.elapsed += dt;

                if (!impact.root || impact.elapsed >= impact.duration)
                {
                    if (impact.root)
                        Destroy(impact.root.gameObject);

                    impacts.RemoveAt(i);
                    continue;
                }

                float u = impact.elapsed / impact.duration;
                SetRingRadius(impact.root, impact.radius * (1f - (1f - u) * (1f - u)));
            }
        }

        private void CompleteWave()
        {
            if (CurrentWave >= TotalWaves)
            {
                Finish(true, "Victory");
                return;
            }

            waitingForWave = true;
            waveCountdown = waveDelay;
            ShowBanner($"GO →  {CurrentWave + 1}/{TotalWaves}", waveDelay);
        }

        private void Finish(bool victory, string message)
        {
            if (!IsActive || finishing)
                return;

            finishing = true;
            IsActive = false;

            GameModeType completedMode = ActiveMode;
            string result = message;

            if (victory)
            {
                switch (completedMode)
                {
                    case GameModeType.Campaign:
                    {
                        int index = CurrentChapter * 3 + CurrentStage;
                        int multiplier = 1 + (int)Difficulty;
                        int coins = (150 + index * 35) * multiplier;
                        int shards = 4 + (int)Difficulty * 2;
                        int xp = (250 + index * 45) * multiplier;

                        Progress.campaignStage = Mathf.Max(
                            Progress.campaignStage,
                            Mathf.Min(index + 1, 8));

                        Progress.campaignClears[(int)Difficulty] |= 1 << index;

                        if (gameState)
                            gameState.RecordCampaignVictory(coins, shards, xp);

                        runCoins += coins;

                        int dust = (10 + index * 2) * multiplier;
                        int stones = 2 * multiplier;
                        GrantRewards(0, dust, stones);

                        result = $"Stage {CurrentChapter + 1}-{CurrentStage + 1} cleared  ·  +{coins} Gold";
                        break;
                    }

                    case GameModeType.WorldBoss:
                    {
                        Progress.bestWorldBossDps = Mathf.Max(
                            Progress.bestWorldBossDps,
                            DamagePerSecond);

                        GrantRewards(1250, 160, 25);
                        result = $"Warden defeated  ·  {TotalDamage:N0} DMG  ·  {DamagePerSecond:N1} DPS";
                        break;
                    }

                    case GameModeType.DemonTower:
                    {
                        bool milestone = CurrentTowerFloor % 5 == 0;
                        int coins = 90 + CurrentTowerFloor * 18;
                        int dust = 12 + CurrentTowerFloor * 3;
                        int stones = milestone ? 12 : 3;

                        Progress.highestTowerClear = Mathf.Max(
                            Progress.highestTowerClear,
                            CurrentTowerFloor);

                        Progress.towerFloor = Mathf.Max(
                            Progress.towerFloor,
                            Mathf.Min(50, CurrentTowerFloor + 1));

                        GrantRewards(coins, dust, stones);

                        result = CurrentTowerFloor >= 50
                            ? "Demon Tower conquered"
                            : $"Floor {CurrentTowerFloor} cleared  ·  Floor {Progress.towerFloor} unlocked";

                        break;
                    }

                    case GameModeType.Arena:
                    {
                        int gain = ally != null && ally.hp > 0f ? 32 : 24;
                        Progress.rating = SafeAdd(Progress.rating, gain);

                        GrantRewards(220, 24, 5);
                        result = $"Victory  ·  +{gain} Rating  ·  {ArenaTier}";
                        break;
                    }

                    case GameModeType.DailyTrial:
                    {
                        GrantRewards(500, 60, 10);
                        result = $"Vault cleared  ·  {runCoins} Gold  ·  {runDust} Dust  ·  {runStones} Souls";
                        break;
                    }
                }
            }
            else if (completedMode == GameModeType.WorldBoss)
            {
                result = $"{message}  ·  {TotalDamage:N0} DMG  ·  {DamagePerSecond:N1} DPS";
            }
            else if (completedMode == GameModeType.DailyTrial)
            {
                result = $"{message}  ·  {runCoins} Gold  ·  {runDust} Dust  ·  {runStones} Souls";
            }

            SaveProgress();

            IsBossAlive = false;
            BossHp = 0f;
            BossStagger = 0f;
            breakRemaining = 0f;
            waitingForWave = false;
            ComboCount = 0;
            ComboTimer = 0f;

            ClearEncounter();
            ShowBanner(result, 5f);

            finishing = false;
            OnModeFinished?.Invoke(completedMode, victory);
        }

        private void GrantRewards(int coins, int dust, int stones)
        {
            coins = Mathf.Max(0, coins);
            dust = Mathf.Max(0, dust);
            stones = Mathf.Max(0, stones);

            runCoins = SafeAdd(runCoins, coins);
            runDust = SafeAdd(runDust, dust);
            runStones = SafeAdd(runStones, stones);

            Progress.runeDust = SafeAdd(Progress.runeDust, dust);
            Progress.soulStones = SafeAdd(Progress.soulStones, stones);

            if (gameState && gameState.Data != null)
            {
                gameState.Data.coins = SafeAdd(gameState.Data.coins, coins);
                gameState.NotifyStateChanged();
            }

            SaveProgress();
            OnRewardsGranted?.Invoke(coins, dust, stones);
        }

        private void LoadProgress()
        {
            progress = new CombatProgress();

            if (PlayerPrefs.HasKey(ProgressKey))
            {
                string json = PlayerPrefs.GetString(ProgressKey, string.Empty);

                if (!string.IsNullOrWhiteSpace(json))
                {
                    try
                    {
                        CombatProgress loaded = JsonUtility.FromJson<CombatProgress>(json);

                        if (loaded != null)
                            progress = loaded;
                    }
                    catch (ArgumentException)
                    {
                        Debug.LogWarning("Combat progress could not be read.", this);
                    }
                }
            }

            progress.campaignStage = Mathf.Clamp(progress.campaignStage, 0, 8);
            progress.towerFloor = Mathf.Clamp(progress.towerFloor, 1, 50);
            progress.highestTowerClear = Mathf.Clamp(progress.highestTowerClear, 0, 50);
            progress.rating = Mathf.Max(0, progress.rating);
            progress.runeDust = Mathf.Max(0, progress.runeDust);
            progress.soulStones = Mathf.Max(0, progress.soulStones);

            if (!float.IsFinite(progress.bestWorldBossDps))
                progress.bestWorldBossDps = 0f;

            if (progress.campaignClears == null || progress.campaignClears.Length != 3)
                progress.campaignClears = new int[3];
        }

        private void SaveProgress()
        {
            if (progress == null)
                return;

            PlayerPrefs.SetString(ProgressKey, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
        }

        private static int SafeAdd(int value, int amount)
        {
            return (int)Math.Min(int.MaxValue, (long)Math.Max(0, value) + Math.Max(0, amount));
        }

        private static string GetArenaTier(int rating)
        {
            if (rating >= 2400) return "Legend";
            if (rating >= 2100) return "Master";
            if (rating >= 1800) return "Diamond";
            if (rating >= 1500) return "Platinum";
            if (rating >= 1250) return "Gold";
            if (rating >= 1000) return "Silver";
            return "Bronze";
        }

        private void UpdateHud(float dt)
        {
            hudCountdown -= dt;

            if (hudCountdown > 0f || Time.time < BannerUntil)
                return;

            hudCountdown = 0.2f;

            string combo = ComboCount >= 2 ? $"  ·  {ComboCount} HIT" : string.Empty;

            if (ActiveMode == GameModeType.WorldBoss)
            {
                ShowBanner(
                    $"{TotalDamage:N0} DMG  ·  {DamagePerSecond:N1} DPS  ·  {BossStagger:P0} BREAK{combo}",
                    0.21f);
            }
            else if (ActiveMode == GameModeType.DailyTrial)
            {
                int seconds = Mathf.CeilToInt(TrialTimeRemaining);

                ShowBanner(
                    $"{seconds / 60:00}:{seconds % 60:00}  ·  {runCoins} Gold  ·  {runDust} Dust{combo}",
                    0.21f);
            }
            else if (ActiveMode == GameModeType.Arena)
            {
                string allyStatus = ally != null && ally.hp > 0f
                    ? $"Ally {Mathf.CeilToInt(ally.hp)} HP"
                    : "Ally down";

                ShowBanner($"{allyStatus}  ·  {enemies.Count} rivals{combo}", 0.21f);
            }
            else if (IsBossAlive)
            {
                ShowBanner($"BREAK {BossStagger:P0}{combo}", 0.21f);
            }
            else if (ComboCount >= 2)
            {
                ShowBanner($"{ComboCount} HIT  ·  {RemainingFoes} foes", 0.21f);
            }
        }

        private void ShowBanner(string text, float duration)
        {
            StatusBanner = text ?? string.Empty;
            BannerUntil = Time.time + Mathf.Max(0f, duration);
        }

        public void SpawnPopup(Vector3 pos, string text, Color color, bool isCrit)
        {
            if (!Finite(pos) || string.IsNullOrEmpty(text))
                return;

            if (Popups.Count >= MaxPopups)
                Popups.RemoveAt(0);

            Popups.Add(new FloatingPopup
            {
                worldPos = pos,
                text = text,
                color = color,
                isCrit = isCrit,
                bornTime = Time.time
            });
        }

        private void UpdatePopups(float dt)
        {
            for (int i = Popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup popup = Popups[i];
                float age = Time.time - popup.bornTime;

                if (age >= PopupLifetime)
                {
                    Popups.RemoveAt(i);
                    continue;
                }

                popup.worldPos += Vector3.up * ((popup.isCrit ? 1.55f : 1.1f) * dt);
                popup.color.a = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(0.5f, PopupLifetime, age));

                Popups[i] = popup;
            }
        }

        private void ClearEncounter()
        {
            ClearFootWakes();
            if (encounterRoot)
            {
                encounterRoot.gameObject.SetActive(false);
                Destroy(encounterRoot.gameObject);
            }

            encounterRoot = null;
            targetingAnchor = null;
            boss = null;
            ally = null;

            enemies.Clear();
            telegraphs.Clear();
            impacts.Clear();
        }

        private float GroundHeight(Vector3 position, float fallback)
        {
            Vector3 origin = new Vector3(position.x, fallback + 3.5f, position.z);

            int count = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                groundHits,
                9f,
                groundLayers,
                QueryTriggerInteraction.Ignore);

            float best = float.PositiveInfinity;
            float height = fallback;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];

                if (!hit.collider || hit.normal.y < 0.55f)
                    continue;

                Transform hitTransform = hit.collider.transform;

                if (PlayerTransform &&
                    (hitTransform == PlayerTransform || hitTransform.IsChildOf(PlayerTransform)))
                    continue;

                if (encounterRoot &&
                    (hitTransform == encounterRoot || hitTransform.IsChildOf(encounterRoot)))
                    continue;

                float difference = Mathf.Abs(hit.point.y - fallback);

                if (difference < best)
                {
                    best = difference;
                    height = hit.point.y;
                }
            }

            return height;
        }

        private void SetFlash(Fighter f, bool enabled)
        {
            if (f.flashing == enabled || f.renderers == null)
                return;

            f.flashing = enabled;

            for (int i = 0; i < f.renderers.Length; i++)
            {
                Renderer renderer = f.renderers[i];

                if (!renderer)
                    continue;

                if (enabled)
                {
                    flashBlock.Clear();
                    flashBlock.SetColor(BaseColorId, HitWhite);
                    flashBlock.SetColor(EmissionId, Color.white * 2.4f);
                    renderer.SetPropertyBlock(flashBlock);
                }
                else
                {
                    renderer.SetPropertyBlock(null);
                }
            }
        }

        private bool InitializeGraphics()
        {
            if (graphicsReady)
                return true;

            if (!litShader || litShader.name != "HDRP/Lit")
                litShader = Shader.Find("HDRP/Lit");

            if (!litShader || !litShader.isSupported)
            {
                Debug.LogError("CampaignBossDirector requires HDRP/Lit.", this);
                return false;
            }

            flashBlock = new MaterialPropertyBlock();
            armorMesh = BuildFacetedMesh(false);
            bladeMesh = BuildFacetedMesh(true);
            ringMesh = BuildRingMesh();

            obsidian = CreateMaterial(
                "Obsidian",
                new Color32(25, 31, 42, 255),
                0.78f,
                0.55f);

            darkSteel = CreateMaterial(
                "Forged Steel",
                new Color32(65, 78, 92, 255),
                0.85f,
                0.62f);

            bronze = CreateMaterial(
                "Ancient Bronze",
                new Color32(164, 100, 54, 255),
                0.86f,
                0.58f);

            polishedGold = CreateMaterial(
                "Vault Gold",
                new Color32(225, 164, 65, 255),
                0.9f,
                0.68f);

            silver = CreateMaterial(
                "Moonsteel",
                new Color32(168, 190, 205, 255),
                0.83f,
                0.72f);

            riftGlow = CreateMaterial("Rift Core", Cyan, 0.2f, 0.65f, 3.8f);
            shadowGlow = CreateMaterial("Shadow Flame", ShadowViolet, 0.2f, 0.5f, 2.6f);
            redGlow = CreateMaterial("Ember Blade", new Color32(255, 91, 48, 255), 0.3f, 0.6f, 2.2f);
            goldGlow = CreateMaterial("Vault Light", Gold, 0.35f, 0.7f, 2.5f);
            allyGlow = CreateMaterial("Ally Light", new Color32(91, 255, 168, 255), 0.2f, 0.6f, 2.5f);
            warningMaterial = CreateMaterial("Slam Warning", new Color32(236, 34, 14, 255), 0f, 0.3f, 1.2f);
            countdownMaterial = CreateMaterial("Slam Countdown", new Color32(255, 137, 45, 255), 0f, 0.3f, 0.9f);
            sapphireRune = CreateMaterial("Warden Inlay", new Color32(32, 114, 214, 255), 0.48f, 0.74f, 0.8f);
            whiteGlow = CreateMaterial("Impact Light", HitWhite, 0f, 0.5f, 1.8f);

            graphicsReady = true;
            return true;
        }

        private Material CreateMaterial(
            string materialName,
            Color color,
            float metallic,
            float smoothness,
            float emission = 0f)
        {
            Material material = new Material(litShader)
            {
                name = "Sanctuary · " + materialName,
                enableInstancing = true,
                hideFlags = HideFlags.DontSave
            };

            material.SetColor(BaseColorId, color);
            material.SetFloat(MetallicId, metallic);
            material.SetFloat(SmoothnessId, smoothness);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            HDMaterial.SetEmissiveColor(material, color.linear * emission);
            HDMaterial.ValidateMaterial(material);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            materials.Add(material);
            return material;
        }

        private bool TryAttachTitanModel(Fighter f)
        {
            GameObject source = boss2204Model;

            if (!source)
                source = Resources.Load<GameObject>("Boss2204Model");

            if (!source)
            {
                Transform[] sceneTransforms = FindObjectsByType<Transform>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                for (int i = 0; i < sceneTransforms.Length; i++)
                {
                    Transform candidate = sceneTransforms[i];

                    if (candidate.name != "Boss2204Model" ||
                        !candidate.gameObject.scene.IsValid() ||
                        candidate.IsChildOf(encounterRoot))
                        continue;

                    source = candidate.gameObject;
                    break;
                }
            }

            if (!source)
                return false;

            if (source.GetComponentInChildren<CampaignBossDirector>(true) ||
                source.GetComponentInChildren<GenshinCombatController>(true))
                return false;

            GameObject instance = Instantiate(source, f.body, false);
            instance.name = "Abyssal Rift Warden";
            instance.SetActive(true);

            Transform model = instance.transform;
            model.localPosition = Vector3.zero;
            // WHY: UniGLTF reverses Z on the A100 mesh. Keep gameplay forward on the root.
            model.localRotation = source == boss2204Model ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;

            Rigidbody[] rigidbodies = instance.GetComponentsInChildren<Rigidbody>(true);

            for (int i = 0; i < rigidbodies.Length; i++)
            {
                rigidbodies[i].isKinematic = true;
                rigidbodies[i].detectCollisions = false;
            }

            Animator[] animators = instance.GetComponentsInChildren<Animator>(true);

            for (int i = 0; i < animators.Length; i++)
                animators[i].applyRootMotion = false;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);

            bool found = false;
            Bounds bounds = default;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer)
                    continue;

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!found || bounds.size.y <= 0.01f || !float.IsFinite(bounds.size.y))
            {
                instance.SetActive(false);
                Destroy(instance);
                return false;
            }

            float scale = 3.6f / bounds.size.y;
            Vector3 localCenter = f.body.InverseTransformPoint(bounds.center);
            float localBottom = f.body.InverseTransformPoint(bounds.min).y;

            model.localScale *= scale;
            model.localPosition = new Vector3(
                -localCenter.x * scale,
                -localBottom * scale,
                -localCenter.z * scale);

            if (source == boss2204Model && renderers.Length == 1)
            {
                Material armor = renderers[0].sharedMaterial;
                if (armor && armor.HasProperty(EmissionId))
                {
                    if (!wardenArmor)
                    {
                        wardenArmor = new Material(armor) { hideFlags = HideFlags.DontSave };
                        wardenArmor.SetFloat("_EmissiveExposureWeight", 0f);
                        HDMaterial.SetEmissiveColor(wardenArmor, new Color(0.006f, 0.024f, 0.052f));
                        materials.Add(wardenArmor);
                    }
                    renderers[0].sharedMaterial = wardenArmor;
                }
            }

            Transform[] bones = instance.GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];

                if (bone.name.Equals("RiftCore", StringComparison.OrdinalIgnoreCase) ||
                    bone.name.Equals("ChestCore", StringComparison.OrdinalIgnoreCase))
                {
                    f.core = Node("Rift Pulse", bone, Vector3.zero);
                    BladePart("Core Light", f.core, sapphireRune, Vector3.zero,
                        new Vector3(0.045f, 0.13f, 0.035f));

                    break;
                }
            }

            if (!f.core)
            {
                Transform socket = Node("Rift Cuirass", f.body, new Vector3(0f, 2.5f, 0.43f));
                Part("Moonsteel Bezel", socket, silver, Vector3.zero, new Vector3(0.2f, 0.245f, 0.075f));
                Part("Obsidian Recess", socket, obsidian, Vector3.forward * 0.036f,
                    new Vector3(0.175f, 0.218f, 0.061f));
                f.core = Node("Rift Sigil", socket, Vector3.forward * 0.1f);
                BladePart("Keystone", f.core, sapphireRune, Vector3.zero, new Vector3(0.044f, 0.148f, 0.026f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Transform tine = BladePart("Fork", f.core, sapphireRune,
                        new Vector3(side * 0.073f, 0.018f, -0.011f), new Vector3(0.018f, 0.092f, 0.018f));
                    tine.localRotation = Quaternion.Euler(0f, 0f, -side * 34f);
                }
            }

            return true;
        }

        private void BuildFighterRig(Fighter f)
        {
            bool titan = f.kind == EnemyKind.Titan;
            bool heavy = f.IsBoss || f.kind == EnemyKind.Guardian;
            bool dancer = f.kind == EnemyKind.Bladedancer;
            bool lancer = f.kind == EnemyKind.Lancer;
            bool shadow = f.kind == EnemyKind.Shadow || f.kind == EnemyKind.MiniBoss;

            Material armor = f.kind switch
            {
                EnemyKind.Guardian => polishedGold,
                EnemyKind.Ally => silver,
                EnemyKind.Duelist => darkSteel,
                EnemyKind.Lancer => darkSteel,
                _ => obsidian
            };

            Material trim = f.kind switch
            {
                EnemyKind.Guardian => bronze,
                EnemyKind.Bladedancer => silver,
                EnemyKind.Ally => darkSteel,
                EnemyKind.Shadow => darkSteel,
                _ => heavy ? bronze : silver
            };

            Material glow = f.kind switch
            {
                EnemyKind.Guardian => goldGlow,
                EnemyKind.Ally => allyGlow,
                EnemyKind.Bladedancer => shadowGlow,
                EnemyKind.Duelist => redGlow,
                EnemyKind.Shadow => shadowGlow,
                EnemyKind.MiniBoss => shadowGlow,
                EnemyKind.Lancer => redGlow,
                _ => riftGlow
            };

            f.body.localScale = Vector3.one * f.size;

            float width = heavy ? 1.2f : dancer ? 0.82f : 1f;

            Part("Pelvis", f.body, armor,
                new Vector3(0f, 0.83f, 0f),
                new Vector3(0.28f * width, 0.18f, 0.19f));

            Part("Waist Guard", f.body, trim,
                new Vector3(0f, 0.98f, 0f),
                new Vector3(0.29f * width, 0.095f, 0.21f));

            Part("Abdomen", f.body, darkSteel,
                new Vector3(0f, 1.12f, 0f),
                new Vector3(0.25f * width, 0.23f, 0.17f));

            Part("Breastplate", f.body, armor,
                new Vector3(0f, 1.35f, 0f),
                new Vector3(0.38f * width, 0.32f, 0.23f));

            Part("Gorget", f.body, trim,
                new Vector3(0f, 1.55f, 0f),
                new Vector3(0.28f * width, 0.105f, 0.23f));

            Part("Helm", f.body, armor,
                new Vector3(0f, 1.73f, 0f),
                new Vector3(0.19f, 0.235f, 0.19f));

            Part("Face Guard", f.body, trim,
                new Vector3(0f, 1.68f, 0.145f),
                new Vector3(0.145f, 0.15f, 0.07f));

            Part("Visor", f.body, glow,
                new Vector3(0f, 1.765f, 0.19f),
                new Vector3(0.155f, 0.026f, 0.035f));

            f.core = Node("Heart", f.body, new Vector3(0f, 1.34f, 0.232f));

            Part("Core Housing", f.core, trim,
                Vector3.zero,
                new Vector3(0.145f, 0.19f, 0.065f));

            Part("Core", f.core, glow,
                new Vector3(0f, 0f, 0.048f),
                new Vector3(0.088f, 0.147f, 0.052f));

            for (int side = -1; side <= 1; side += 2)
            {
                Transform leg = Node(
                    side < 0 ? "Left Leg" : "Right Leg",
                    f.body,
                    new Vector3(side * 0.145f * width, 0.84f, 0f));

                if (side < 0)
                    f.leftLeg = leg;
                else
                    f.rightLeg = leg;

                Part("Thigh", leg, armor,
                    new Vector3(0f, -0.19f, 0f),
                    new Vector3(0.135f * width, 0.24f, 0.135f));

                Part("Knee", leg, trim,
                    new Vector3(0f, -0.4f, 0.065f),
                    new Vector3(0.13f * width, 0.12f, 0.12f));

                Part("Greave", leg, armor,
                    new Vector3(0f, -0.58f, 0f),
                    new Vector3(0.12f * width, 0.235f, 0.13f));

                Part("Boot", leg, darkSteel,
                    new Vector3(0f, -0.75f, 0.065f),
                    new Vector3(0.14f * width, 0.09f, 0.205f));

                Transform arm = Node(
                    side < 0 ? "Left Arm" : "Right Arm",
                    f.body,
                    new Vector3(side * 0.365f * width, 1.44f, 0f));

                if (side < 0)
                    f.leftArm = arm;
                else
                    f.rightArm = arm;

                arm.localRotation = Quaternion.Euler(-8f, 0f, side * 9f);

                Part("Upper Arm", arm, darkSteel,
                    new Vector3(0f, -0.17f, 0f),
                    new Vector3(0.12f * width, 0.22f, 0.125f));

                Part("Vambrace", arm, armor,
                    new Vector3(0f, -0.43f, 0.035f),
                    new Vector3(0.135f * width, 0.225f, 0.145f));

                Part("Gauntlet", arm, trim,
                    new Vector3(0f, -0.63f, 0.075f),
                    new Vector3(0.115f * width, 0.12f, 0.115f));

                Transform shoulder = Part("Pauldron", arm, armor,
                    new Vector3(side * 0.045f, 0.015f, 0f),
                    new Vector3(0.215f * width, 0.19f, 0.225f));

                shoulder.localRotation = Quaternion.Euler(0f, 0f, -side * 15f);

                if (heavy)
                {
                    for (int layer = 0; layer < 3; layer++)
                    {
                        Transform plate = Part(
                            "Layered Pauldron",
                            arm,
                            layer == 1 ? trim : armor,
                            new Vector3(
                                side * (0.075f + layer * 0.035f),
                                0.115f - layer * 0.08f,
                                -0.018f),
                            new Vector3(
                                0.265f - layer * 0.012f,
                                0.105f,
                                0.255f));

                        plate.localRotation = Quaternion.Euler(
                            -8f,
                            side * 10f,
                            -side * (15f + layer * 5f));
                    }

                    Transform horn = BladePart(
                        "Helm Horn",
                        f.body,
                        trim,
                        new Vector3(side * 0.155f, 1.848f, -0.025f),
                        new Vector3(0.055f, 0.17f, 0.06f));

                    horn.localRotation = Quaternion.Euler(-18f, 0f, -side * 31f);

                    Transform hip = Part(
                        "Hip Tasset",
                        f.body,
                        armor,
                        new Vector3(side * 0.26f, 0.79f, 0f),
                        new Vector3(0.14f, 0.255f, 0.16f));

                    hip.localRotation = Quaternion.Euler(0f, 0f, side * 13f);
                }

                if (titan)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        Transform fissure = BladePart(
                            "Rift Fissure",
                            f.body,
                            riftGlow,
                            new Vector3(
                                side * (0.112f + j * 0.073f),
                                1.35f + j * 0.045f,
                                0.231f - j * 0.019f),
                            new Vector3(0.016f, 0.092f, 0.016f));

                        fissure.localRotation = Quaternion.Euler(
                            0f,
                            0f,
                            side * (40f + j * 7f));
                    }

                    Transform spine = BladePart(
                        "Dorsal Armor",
                        f.body,
                        obsidian,
                        new Vector3(side * 0.29f, 1.51f, -0.21f),
                        new Vector3(0.095f, 0.37f, 0.12f));

                    spine.localRotation = Quaternion.Euler(-25f, 0f, -side * 28f);

                    Part("Knee Rune", leg, glow,
                        new Vector3(0f, -0.4f, 0.174f),
                        new Vector3(0.037f, 0.08f, 0.025f));
                }

                if (shadow || dancer)
                {
                    Transform scarf = BladePart(
                        "Trailing Mantle",
                        f.body,
                        glow,
                        new Vector3(side * 0.15f, 1.23f, -0.265f),
                        new Vector3(0.085f, 0.44f, 0.035f));

                    scarf.localRotation = Quaternion.Euler(
                        29f,
                        0f,
                        side * 13f);
                }
            }

            if (lancer)
            {
                f.weapon = BuildSpear(f.rightArm, trim, glow);
            }
            else if (dancer)
            {
                f.weapon = BuildSword(f.rightArm, silver, glow, 0.68f, false);
                Transform offhand = BuildSword(f.leftArm, silver, glow, 0.62f, false);

                offhand.localRotation = Quaternion.Euler(144f, 0f, -18f);

                Transform crest = BladePart(
                    "Crescent Crest",
                    f.body,
                    shadowGlow,
                    new Vector3(0f, 1.93f, -0.1f),
                    new Vector3(0.07f, 0.23f, 0.09f));

                crest.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            }
            else
            {
                f.weapon = BuildSword(
                    f.rightArm,
                    titan ? darkSteel : trim,
                    glow,
                    titan ? 1.4f : heavy ? 1.12f : 0.88f,
                    heavy);
            }

            if (f.kind == EnemyKind.Duelist)
            {
                Transform plume = BladePart(
                    "Ember Plume",
                    f.body,
                    redGlow,
                    new Vector3(0f, 1.91f, -0.06f),
                    new Vector3(0.055f, 0.26f, 0.09f));

                plume.localRotation = Quaternion.Euler(-28f, 0f, 0f);

                Part(
                    "Buckler",
                    f.leftArm,
                    bronze,
                    new Vector3(-0.08f, -0.42f, 0.18f),
                    new Vector3(0.27f, 0.32f, 0.075f));
            }

            if (f.kind == EnemyKind.Guardian)
            {
                Part(
                    "Vault Lock",
                    f.body,
                    goldGlow,
                    new Vector3(0f, 0.985f, 0.218f),
                    new Vector3(0.105f, 0.12f, 0.045f));
            }
        }

        private Transform BuildSword(
            Transform hand,
            Material metal,
            Material glow,
            float length,
            bool heavy)
        {
            Transform sword = Node(
                heavy ? "Runic Greatsword" : "Sword",
                hand,
                new Vector3(0f, -0.61f, 0.12f));

            sword.localRotation = Quaternion.Euler(59f, 0f, -12f);

            float width = heavy ? 0.15f : 0.072f;

            Part("Grip", sword, obsidian,
                new Vector3(0f, 0.025f, 0f),
                new Vector3(0.038f, 0.2f, 0.038f));

            Part("Pommel", sword, bronze,
                new Vector3(0f, -0.17f, 0f),
                new Vector3(0.067f, 0.085f, 0.067f));

            Part("Crossguard", sword, bronze,
                new Vector3(0f, 0.205f, 0f),
                new Vector3(heavy ? 0.32f : 0.21f, 0.065f, 0.08f));

            BladePart("Blade", sword, metal,
                new Vector3(0f, 0.2f + length * 0.5f, 0f),
                new Vector3(width, length * 0.55f, 0.052f));

            BladePart("Runic Channel", sword, glow,
                new Vector3(0f, 0.2f + length * 0.48f, 0.049f),
                new Vector3(width * 0.19f, length * 0.43f, 0.012f));

            if (heavy)
            {
                for (int i = 0; i < 5; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;

                    Transform rune = Part(
                        "Sword Rune",
                        sword,
                        glow,
                        new Vector3(
                            side * width * 0.27f,
                            0.32f + length * (0.1f + i * 0.135f),
                            0.05f),
                        new Vector3(width * 0.28f, 0.015f, 0.013f));

                    rune.localRotation = Quaternion.Euler(0f, 0f, side * 36f);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    Transform quillon = BladePart(
                        "Guard Fang",
                        sword,
                        bronze,
                        new Vector3(side * 0.23f, 0.27f, 0f),
                        new Vector3(0.055f, 0.15f, 0.065f));

                    quillon.localRotation = Quaternion.Euler(0f, 0f, -side * 32f);
                }
            }

            return sword;
        }

        private Transform BuildSpear(Transform hand, Material metal, Material glow)
        {
            Transform spear = Node(
                "Rift Lance",
                hand,
                new Vector3(0f, -0.56f, 0.1f));

            spear.localRotation = Quaternion.Euler(57f, 0f, -7f);

            Part("Shaft", spear, metal,
                new Vector3(0f, 0.23f, 0f),
                new Vector3(0.031f, 1.02f, 0.031f));

            BladePart("Spearhead", spear, silver,
                new Vector3(0f, 1.29f, 0f),
                new Vector3(0.105f, 0.29f, 0.045f));

            BladePart("Lance Rune", spear, glow,
                new Vector3(0f, 1.29f, 0.045f),
                new Vector3(0.028f, 0.21f, 0.014f));

            return spear;
        }

        private Transform Part(
            string partName,
            Transform parent,
            Material material,
            Vector3 position,
            Vector3 scale)
        {
            return MeshPart(partName, parent, armorMesh, material, position, scale);
        }

        private Transform BladePart(
            string partName,
            Transform parent,
            Material material,
            Vector3 position,
            Vector3 scale)
        {
            return MeshPart(partName, parent, bladeMesh, material, position, scale);
        }

        private static Transform Node(string objectName, Transform parent, Vector3 position)
        {
            Transform node = new GameObject(objectName).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        private Transform MeshPart(
            string partName,
            Transform parent,
            Mesh mesh,
            Material material,
            Vector3 position,
            Vector3 scale)
        {
            Transform part = Node(partName, parent, position);
            part.localScale = scale;

            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            if (mesh == ringMesh)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            return part;
        }

        private static Mesh BuildFacetedMesh(bool blade)
        {
            int sides = blade ? 4 : 8;

            float[] levels = blade
                ? new[] { -1f, -0.84f, 0.62f, 1f }
                : new[] { -1f, -0.64f, 0.48f, 1f };

            float[] radii = blade
                ? new[] { 0.5f, 0.92f, 1f, 0f }
                : new[] { 0.55f, 1f, 0.96f, 0.56f };

            List<Vector3> vertices = new List<Vector3>(192);
            List<int> triangles = new List<int>(192);
            List<Vector2> uv = new List<Vector2>(192);

            Vector3 Vertex(int level, int index)
            {
                float angle = index * Mathf.PI * 2f / sides;
                float radius = radii[level];

                return new Vector3(
                    Mathf.Cos(angle) * radius,
                    levels[level],
                    Mathf.Sin(angle) * radius);
            }

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 0.0000001f)
                    return;

                int first = vertices.Count;

                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);

                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);

                uv.Add(new Vector2(a.x * 0.5f + 0.5f, a.y * 0.5f + 0.5f));
                uv.Add(new Vector2(b.x * 0.5f + 0.5f, b.y * 0.5f + 0.5f));
                uv.Add(new Vector2(c.x * 0.5f + 0.5f, c.y * 0.5f + 0.5f));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;

                for (int level = 0; level < levels.Length - 1; level++)
                {
                    Vector3 a = Vertex(level, i);
                    Vector3 b = Vertex(level, next);
                    Vector3 c = Vertex(level + 1, i);
                    Vector3 d = Vertex(level + 1, next);

                    Triangle(a, c, b);
                    Triangle(b, c, d);
                }

                Triangle(Vector3.down, Vertex(0, i), Vertex(0, next));

                if (!blade)
                {
                    int top = levels.Length - 1;
                    Triangle(Vector3.up, Vertex(top, next), Vertex(top, i));
                }
            }

            Mesh mesh = new Mesh
            {
                name = blade ? "Sanctuary Faceted Blade" : "Sanctuary Faceted Armor",
                hideFlags = HideFlags.DontSave
            };

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        private static Mesh BuildRingMesh()
        {
            const int segments = 96;
            const float innerRadius = 0.979f;
            const float outerRadius = 1f;

            Vector3[] vertices = new Vector3[segments * 2];
            Vector3[] normals = new Vector3[segments * 2];
            Vector2[] uv = new Vector2[segments * 2];
            int[] triangles = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                int a = i * 2;
                int b = a + 1;
                int c = ((i + 1) % segments) * 2;
                int d = c + 1;

                vertices[a] = radial * (i % 8 == 0 ? 0.937f : innerRadius);
                vertices[b] = radial * outerRadius;

                normals[a] = Vector3.up;
                normals[b] = Vector3.up;

                uv[a] = new Vector2(i / (float)segments, 0f);
                uv[b] = new Vector2(i / (float)segments, 1f);

                int index = i * 6;

                triangles[index] = a;
                triangles[index + 1] = c;
                triangles[index + 2] = b;
                triangles[index + 3] = b;
                triangles[index + 4] = c;
                triangles[index + 5] = d;
            }

            Mesh mesh = new Mesh
            {
                name = "Sanctuary Ground Ring",
                hideFlags = HideFlags.DontSave,
                vertices = vertices,
                normals = normals,
                uv = uv,
                triangles = triangles
            };

            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SetRingRadius(Transform ring, float radius)
        {
            if (!ring)
                return;

            radius = Mathf.Max(0.001f, radius);
            ring.localScale = new Vector3(radius, 1f, radius);
        }

        private bool TryAttachEliteModel(Fighter f)
        {
            if (!eliteSentinelModel) return false;
            GameObject instance = Instantiate(eliteSentinelModel, f.body, false);
            instance.name = "EliteRiftSentinel";
            instance.SetActive(true);
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Destroy(instance); return false; }
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y <= 0.01f) { Destroy(instance); return false; }
            float targetH = f.kind == EnemyKind.StageBoss || f.kind == EnemyKind.MiniBoss ? 2.8f : 2.25f;
            float scale = targetH / b.size.y;
            Vector3 lc = f.body.InverseTransformPoint(b.center);
            float lb = f.body.InverseTransformPoint(b.min).y;
            instance.transform.localScale *= scale;
            instance.transform.localPosition = new Vector3(-lc.x * scale, -lb * scale, -lc.z * scale);
            return true;
        }

        private void SpawnLootBeam(Vector3 position, bool legendary)
        {
            if (!encounterRoot) return;
            Shader unlit = Shader.Find("CoastalSanctuary/Particles");
            if (!unlit) return;
            var beamRoot = new GameObject(legendary ? "LootDropBeam_Gold" : "LootDropBeam_Sapphire");
            beamRoot.transform.SetParent(encounterRoot, true);
            beamRoot.transform.position = new Vector3(position.x, position.y + 0.05f, position.z);

            var mat = new Material(unlit);
            Color col = legendary ? new Color(1f, 0.80f, 0.28f, 0.42f) : new Color(0.28f, 0.78f, 1f, 0.36f);
            mat.SetColor("_BaseColor", col);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.renderQueue = 3060;

            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.transform.SetParent(beamRoot.transform, false);
            pillar.transform.localPosition = new Vector3(0f, legendary ? 2.4f : 1.5f, 0f);
            pillar.transform.localScale = new Vector3(legendary ? 0.34f : 0.22f, legendary ? 2.4f : 1.5f, legendary ? 0.34f : 0.22f);
            pillar.GetComponent<Renderer>().sharedMaterial = mat;
            pillar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(pillar.GetComponent<Collider>());

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(beamRoot.transform, false);
            orb.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            orb.transform.localScale = Vector3.one * (legendary ? 0.38f : 0.26f);
            orb.GetComponent<Renderer>().sharedMaterial = mat;
            orb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(orb.GetComponent<Collider>());

            var pickup = beamRoot.AddComponent<LootDropPickup>();
            pickup.BeamMaterial = mat;
            pickup.Coins = legendary ? 45 : 20;
            pickup.Dust = legendary ? 6 : 2;
        }

        private sealed class LootDropPickup : MonoBehaviour
        {
            public int Coins;
            public int Dust;
            public Material BeamMaterial;
            private void OnDestroy()
            {
                if (BeamMaterial) Destroy(BeamMaterial);
            }

            private float born;
            private void Start() => born = Time.time;
            private void Update()
            {
                if (Time.time - born > 20f) { Destroy(gameObject); return; }
                transform.Rotate(0f, Time.deltaTime * 60f, 0f);
                var combat = FindFirstObjectByType<GenshinCombatController>();
                if (combat && Vector3.Distance(combat.transform.position, transform.position) <= 2.4f)
                {
                    var st = SanctuaryGameState.Instance;
                    if (st != null)
                    {
                        st.Data.coins += Coins;
                        st.Data.runeDust += Dust;
                        st.NotifyStateChanged();
                    }
                    Destroy(gameObject);
                }
            }
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }

        private static bool Finite(Vector3 value)
        {
            return float.IsFinite(value.x) &&
                   float.IsFinite(value.y) &&
                   float.IsFinite(value.z);
        }
    }
}
