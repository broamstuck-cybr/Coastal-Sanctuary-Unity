using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CoastalSanctuary.Runtime
{
    public enum HeroRole { Melee = 0, Ranged = 1 }
    public enum HeroArchetype { Swordmaster = 0, Assassin = 1, Brawler = 2, Arcane = 3 }

    public enum GameModeType
    {
        Campaign = 0,
        WorldBoss = 1,
        DemonTower = 2,
        Arena = 3,
        DailyTrial = 4
    }

    public enum StageDifficulty
    {
        Normal = 0,
        Hard = 1,
        Hell = 2
    }

    public enum EquipmentSlot
    {
        Weapon = 0,
        Armor = 1,
        Helm = 2,
        Boots = 3,
        Ring = 4,
        Amulet = 5
    }

    public enum ItemRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    public enum RuneStat
    {
        ATK = 0,
        CRIT = 1,
        HP = 2,
        DEF = 3,
        CDR = 4,
        Lifesteal = 5
    }

    [Serializable]
    public sealed class EquipmentData
    {
        public EquipmentSlot slot;
        public ItemRarity rarity = ItemRarity.Common;
        public int enhanceLevel;

        public EquipmentData() { }

        public EquipmentData(EquipmentSlot slot)
        {
            this.slot = slot;
        }

        public float GetStatBonus()
        {
            int rank = Mathf.Clamp(enhanceLevel, 0, 15);
            int quality = Mathf.Clamp((int)rarity, 0, 3);

            float rarityMultiplier = quality switch
            {
                1 => 1.35f,
                2 => 1.80f,
                3 => 2.40f,
                _ => 1f
            };

            float multiplier = rarityMultiplier *
                (1f + rank * 0.12f + (rank / 5) * 0.15f);

            return slot switch
            {
                EquipmentSlot.Weapon => 18f * multiplier,
                EquipmentSlot.Armor => 160f * multiplier,
                EquipmentSlot.Helm => 12f * multiplier,
                EquipmentSlot.Boots => 8f * multiplier,
                EquipmentSlot.Ring => 2f * multiplier,
                EquipmentSlot.Amulet => 90f * multiplier,
                _ => 0f
            };
        }
    }

    [Serializable]
    public sealed class RuneData
    {
        public RuneStat stat;
        public int level = 1;

        public RuneData() { }

        public RuneData(RuneStat stat)
        {
            this.stat = stat;
        }

        public float GetStatBonus()
        {
            int rank = Mathf.Clamp(level, 1, 10);

            return stat switch
            {
                RuneStat.ATK => 5f * rank,
                RuneStat.CRIT => 1.2f * rank,
                RuneStat.HP => 45f * rank,
                RuneStat.DEF => 3f * rank,
                RuneStat.CDR => 1.5f * rank,
                RuneStat.Lifesteal => 0.8f * rank,
                _ => 0f
            };
        }
    }

    [Serializable]
    public sealed class HeroProgressData
    {
        public int level = 1;
        public int stars = 1;
        public int[] skillLevels = { 1, 1, 1, 1 };
    }

    [Serializable]
    public class SaveData
    {
        public int schemaVersion = SanctuaryGameState.CurrentSchemaVersion;
        public int saveVersion = SanctuaryGameState.CurrentSchemaVersion;

        public int coins = 180;
        public int shards = 6;
        public int potions = 2;
        public int xp;
        public int accountLevel = 1;

        public int clears;
        public int completed;
        public int campaignWins;
        public int bestBossDamage;
        public int landmarksVisited;

        public int[] upgrades = new int[2];
        public int[] constellations = new int[SanctuaryGameState.ProgressSlotCount];
        public int constellationLevel;

        public List<string> ownedRelics = new();
        public List<string> claimedQuests = new();
        public List<int> foundLandmarks = new();

        public int wishes;
        public int pityCount;

        public int selectedMeleeIndex;
        public int selectedRangedIndex;
        public int activeSlot;

        public int selectedHeroIndex;
        public int partySlot0;
        public int partySlot1;
        public int[] squadSlots = { 0, 1, 2, 5 };

        public bool vietnamese = true;
        public bool freeLookCamera = true;
        public float cameraSensitivity = 1f;
        public float shakeStrength = 0.75f;
        public int qualityPreset = 2;
        public float volume = 0.8f;
        public bool reducedMotion;
        public int weatherIndex;
        public float timeOfDay = 12f;

        public GameModeType selectedMode = GameModeType.Campaign;
        public int selectedChapter = 1;
        public int selectedStage = 1;
        public StageDifficulty selectedDifficulty = StageDifficulty.Normal;

        public int[] stageStars = new int[27];
        public bool campaignRewardClaimed;
        public bool campaignRunActive;
        public int campaignRunChapter = 1;
        public int campaignRunStage = 1;
        public StageDifficulty campaignRunDifficulty = StageDifficulty.Normal;

        public int dailyBossAttempts;
        public int bestWorldBossDamage;
        public int bossDefeatedCount;
        public int worldBossTier = 1;
        public bool worldBossRunActive;

        public int towerFloor = 1;
        public int towerBestFloor;
        public bool towerCompleted;

        public int arenaRating = 1000;
        public string arenaTier = "Đồng";
        public int arenaWins;
        public int arenaLosses;

        public int runeDust;
        public int soulStones;
        public int dailyTrialClears;
        public int lastDailyResetUtc;

        public EquipmentData[] equipment = CreateEquipment();
        public RuneData[] runes = CreateRunes();
        public HeroProgressData[] heroes = CreateHeroProgress();

        private static EquipmentData[] CreateEquipment()
        {
            var result = new EquipmentData[6];

            for (int i = 0; i < result.Length; i++)
                result[i] = new EquipmentData((EquipmentSlot)i);

            return result;
        }

        private static RuneData[] CreateRunes()
        {
            var result = new RuneData[6];

            for (int i = 0; i < result.Length; i++)
                result[i] = new RuneData((RuneStat)i);

            return result;
        }

        private static HeroProgressData[] CreateHeroProgress()
        {
            var result = new HeroProgressData[SanctuaryGameState.ProgressSlotCount];

            for (int i = 0; i < result.Length; i++)
                result[i] = new HeroProgressData();

            return result;
        }
    }

    [Serializable]
    public class HeroMeta
    {
        public int index;
        public string id, name;
        public int rarity;
        public HeroRole role;
        public string elementEn, elementVi;
        public Color elementColor;
        public Color elementSecondaryColor;
        public string version;
        public string pathEn, pathVi;
        public HeroArchetype archetype;
        public float attackSpeed = 1f;
        public float impactScale = 1f;
        public bool usesBlade = true;
        public string[] skillNamesVi, skillNamesEn;
        public string weaponEn, weaponVi;
        public string titleEn, titleVi;
        public string passiveNameEn, passiveNameVi;
        public string passiveDescEn, passiveDescVi;
        public string quoteEn, quoteVi;
        public string[] storiesVi, storiesEn;
        public string[] constellationNamesVi, constellationNamesEn;
        public int baseHp, baseAtk, baseDef;
        public float baseCrit, baseCritDmg;

        internal HeroMeta ForHero(int position, string heroId, string displayName)
        {
            var hero = (HeroMeta)MemberwiseClone();
            hero.index = position;
            hero.id = heroId;
            hero.name = displayName;
            hero.skillNamesVi = (string[])skillNamesVi?.Clone();
            hero.skillNamesEn = (string[])skillNamesEn?.Clone();
            return hero;
        }
    }

    public struct HeroStats
    {
        public int hp, atk, def, critRate, critDmg, energy, constCount;
        public string relicLabel;
        public float lifesteal, cdr;
    }

    public struct BattleSummaryData
    {
        public bool hasPendingSummary, isVictory;
        public string stageId, stageTitle;
        public int stars, maxCombo;
        public float totalDamageDealt, durationSec, remainingHpRatio;
        public int goldEarned, soulStonesEarned, dustEarned, potionsEarned;
    }

    [Serializable]
    public class CommissionDef
    {
        public string id, titleEn, titleVi, descEn, descVi;
        public int goal, coins, shards, xp;

        public CommissionDef(
            string id, string titleEn, string titleVi,
            string descEn, string descVi,
            int goal, int coins, int shards, int xp)
        {
            this.id = id;
            this.titleEn = titleEn;
            this.titleVi = titleVi;
            this.descEn = descEn;
            this.descVi = descVi;
            this.goal = goal;
            this.coins = coins;
            this.shards = shards;
            this.xp = xp;
        }
    }

    [Serializable]
    public class ShopItemDef
    {
        public string id, nameEn, nameVi, descEn, descVi;
        public int costCoins, costShards;
        public bool isRelic;
        public int atkBonus, hpBonus;
        public int dustBonus, soulBonus, potionBonus;

        public ShopItemDef(
            string id, string nameEn, string nameVi,
            string descEn, string descVi,
            int costCoins, int costShards,
            bool isRelic, int atkBonus = 0, int hpBonus = 0)
        {
            this.id = id;
            this.nameEn = nameEn;
            this.nameVi = nameVi;
            this.descEn = descEn;
            this.descVi = descVi;
            this.costCoins = costCoins;
            this.costShards = costShards;
            this.isRelic = isRelic;
            this.atkBonus = atkBonus;
            this.hpBonus = hpBonus;
        }
    }

    public struct WishResult
    {
        public string labelEn, labelVi;
        public int rarity;
        public int coinsAwarded, shardsAwarded;
        public string relicUnlocked;
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public class SanctuaryGameState : MonoBehaviour
    {
        public const int CurrentSchemaVersion = 4;

        public const int HeroCount = 34;
        // WHY: Switching the character preserves the player's v25 level, skills and upgrades.
        internal const int ProgressSlotCount = 1;
        public const int LandmarkCount = 12;
        public const int CafeLandmarkIndex = 2;
        public const int MaxWeaponRank = 5;
        public const int MaxConstellation = 6;
        public const int MaxPotions = 9;
        public const int MaxARLevel = 60;

        public const int ChapterCount = 3;
        public const int StagesPerChapter = 3;
        public const int DifficultyCount = 3;
        public const int StageCount = ChapterCount * StagesPerChapter;
        public const int StageRatingCount = StageCount * DifficultyCount;
        public const int MaxStageStars = 3;

        public const int WorldBossId = 2204;
        public const int MaxDailyBossAttempts = 3;
        public const int MaxWorldBossTier = 10;
        public const int MaxTowerFloor = 50;
        public const int MaxDailyTrialClears = 3;

        public const int EquipmentSlotCount = 6;
        public const int MaxEquipmentLevel = 15;
        public const int RuneSocketCount = 6;
        public const int MaxRuneLevel = 10;
        public const int MaxHeroLevel = 60;
        public const int MaxHeroStars = 5;
        public const int HeroSkillCount = 4;
        public const int MaxSkillLevel = 10;

        public static SanctuaryGameState Instance { get; private set; }

        public event Action OnStateChanged;

        public SaveData Data { get; private set; } = new();
        public SaveData data => Data;
        public BattleSummaryData BattleSummary { get; private set; }

        public int Potions
        {
            get => Data.potions;
            set => SetSaved(ref Data.potions, Mathf.Clamp(value, 0, MaxPotions));
        }

        public float CameraSensitivity
        {
            get => Data.cameraSensitivity;
            set => SetSaved(ref Data.cameraSensitivity, ClampSensitivity(value));
        }

        public float ShakeStrength
        {
            get => Data.shakeStrength;
            set => SetSaved(ref Data.shakeStrength, ClampShake(value));
        }

        public int ConstellationLevel
        {
            get => Data.constellationLevel;
            set
            {
                int level = Mathf.Clamp(value, 0, MaxConstellation);
                Data.constellations[0] = level;
                SetSaved(ref Data.constellationLevel, level);
            }
        }

        public HeroMeta[] Heroes { get; private set; } =
            new[] { HeroCatalog["jingliu"].ForHero(0, "jingliu", "Jingliu") };
        private HeroProgressData SharedProgress => Data.heroes[0];
        public CommissionDef[] Commissions { get; } = CreateCommissions();
        public ShopItemDef[] ShopItems { get; } = CreateShopItems();

        public string SavePath => Path.Combine(
            Application.persistentDataPath, "coastal_los1_save.json");

        private string LegacySavePath => Path.Combine(
            Application.persistentDataPath, "coastal_sanctuary_save.json");

        public bool CampaignActive =>
            Data.campaignRunActive && !Data.campaignRewardClaimed;

        public bool IsCampaignActive => CampaignActive;
        public bool InCampaign => CampaignActive;

        public GameModeType CurrentMode => Data.selectedMode;
        public int CurrentChapter => Data.selectedChapter;
        public int CurrentStage => Data.selectedStage;
        public StageDifficulty CurrentDifficulty => Data.selectedDifficulty;

        public int RemainingBossAttempts
        {
            get
            {
                RefreshDailyProgress();
                return Mathf.Max(0, MaxDailyBossAttempts - Data.dailyBossAttempts);
            }
        }

        public int RemainingDailyTrials
        {
            get
            {
                RefreshDailyProgress();
                return Mathf.Max(0, MaxDailyTrialClears - Data.dailyTrialClears);
            }
        }

        public bool IsSaveDirty => dirty;
        public bool IsSaveReadOnly => saveReadOnly;

        private static readonly string[] ChapterNamesVi =
        {
            "Rừng Hắc Ám",
            "Thành Cổ Đổ Nát",
            "Hẻm Núi Vực Thẳm"
        };

        private static readonly string[] ChapterNamesEn =
        {
            "Dark Forest",
            "Ruined Citadel",
            "Abyssal Chasm"
        };

        private static readonly string[] StageNamesVi =
        {
            "Biên Giới Bóng Tối",
            "Đầm Lầy Tà Khí",
            "Đấu Trường Hắc Ám",
            "Cổng Thành Đổ Nát",
            "Hành Lang Tử Thần",
            "Ngai Vàng Lôi Ngục",
            "Khe Nứt Ma Giới",
            "Pháo Đài Hắc Vương",
            "Đỉnh Vực Thẳm"
        };

        private static readonly string[] StageNamesEn =
        {
            "Shadow Frontier",
            "Cursed Mire",
            "Dark Arena",
            "Ruined Gate",
            "Death Corridor",
            "Thunder Throne",
            "Demon Rift",
            "Shadow Fortress",
            "Abyss Summit"
        };

        private static readonly string[] ArenaTierNamesVi =
        {
            "Đồng",
            "Bạc",
            "Vàng",
            "Bạch Kim",
            "Kim Cương",
            "Huyền Thoại"
        };

        private static readonly string[] ArenaTierNamesEn =
        {
            "Bronze",
            "Silver",
            "Gold",
            "Platinum",
            "Diamond",
            "Legend"
        };

        private static readonly int[] ArenaTierThresholds =
        {
            0, 1200, 1500, 1800, 2200, 2600
        };

        private static readonly int[] WeaponCoinCosts =
        {
            60, 110, 180, 280, 420
        };

        private static readonly int[] WeaponShardCosts =
        {
            1, 2, 3, 4, 6
        };

        private static readonly int[] ConstellationCosts =
        {
            2, 3, 4, 5, 6, 8
        };

        private static readonly int[] EquipmentCoinCosts =
        {
            50, 80, 120, 170, 230,
            310, 410, 540, 700, 900,
            1150, 1450, 1800, 2250, 2800
        };

        private static readonly int[] RuneDustCosts =
        {
            10, 20, 35, 55, 80, 115, 160, 220, 300
        };

        private static readonly int[] SkillCoinCosts =
        {
            60, 100, 160, 240, 350, 500, 700, 950, 1250
        };

        private static readonly int[] AscensionCosts =
        {
            10, 25, 50, 100
        };

        private static readonly UTF8Encoding SaveEncoding =
            new UTF8Encoding(false, true);

        private const long MaxSaveBytes = 4L * 1024L * 1024L;

        private bool initialized;
        private bool dirty;
        private bool preserveBackup;
        private bool saveReadOnly;
        private bool saving;

        private float nextDailyCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;

            if (transform.parent != null)
                transform.SetParent(null, true);

            DontDestroyOnLoad(gameObject);

            Load();
            initialized = true;
            nextDailyCheck = Time.realtimeSinceStartup + 30f;
        }

        private void Update()
        {
            if (!initialized || Instance != this)
                return;

            if (Time.realtimeSinceStartup < nextDailyCheck)
                return;

            nextDailyCheck = Time.realtimeSinceStartup + 30f;
            RefreshDailyProgress();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!initialized || Instance != this)
                return;

            if (paused)
                Save();
            else
                RefreshDailyProgress();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && initialized && Instance == this)
                RefreshDailyProgress();
        }

        private void OnApplicationQuit()
        {
            if (initialized && Instance == this)
                Save();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            if (initialized && dirty)
                Save();

            Instance = null;
        }

        private static readonly HeroMeta BaseHero = new()
        {
            rarity = 5,
            role = HeroRole.Melee,
            elementEn = "Astral",
            elementVi = "Tinh Tú",
            elementColor = new Color32(185, 145, 255, 255),
            elementSecondaryColor = new Color32(236, 211, 255, 255),
            version = string.Empty,
            pathEn = "Destruction",
            pathVi = "Hủy Diệt",
            weaponEn = "Starblade",
            weaponVi = "Tinh Kiếm",
            titleEn = "Sovereign of Starlight",
            titleVi = "Chủ Nhân Ánh Sao",
            passiveNameEn = "Astral Resonance",
            passiveNameVi = "Cộng Hưởng Tinh Tú",
            passiveDescEn = "Increases critical rate by 8 percentage points.",
            passiveDescVi = "Tăng 8 điểm phần trăm tỷ lệ bạo kích.",
            quoteEn = "The stars remember every path we choose.",
            quoteVi = "Những vì sao luôn nhớ con đường ta đã chọn.",
            storiesEn = new[]
            {
                "A silver star fell into the bay.",
                "The Starblade traces the paths of the stars.",
                "Its light guards the sanctuary against the silence beyond the rift."
            },
            storiesVi = new[]
            {
                "Một ngôi sao bạc rơi xuống vịnh.",
                "Tinh Kiếm vạch nên quỹ đạo của những vì sao.",
                "Ánh kiếm bảo vệ thánh địa trước khoảng lặng bên kia khe nứt."
            },
            constellationNamesEn = new[]
            {
                "Silver Orbit", "Falling Star", "Heavenly Axis",
                "Celestial Crown", "Eclipse Breaker", "Infinite Firmament"
            },
            constellationNamesVi = new[]
            {
                "Quỹ Đạo Bạc", "Sao Băng", "Trục Thiên Nghi",
                "Vương Miện Tinh Tú", "Phá Nhật Thực", "Thiên Khung Vô Tận"
            },
            baseHp = 1280, baseAtk = 105, baseDef = 78,
            baseCrit = 10f, baseCritDmg = 55f
        };

        private enum Element { Ice, Lightning, Quantum, Fire, Wind, Physical, Imaginary }
        private enum StarPath { Destruction, Nihility, Harmony, Hunt, Erudition, Preservation, Abundance }

        private static readonly Dictionary<string, HeroMeta> HeroCatalog = CreateHeroCatalog();

        public static HeroArchetype GetHeroArchetype(string id) =>
            id != null && HeroCatalog.TryGetValue(id, out var hero) ? hero.archetype : BaseHero.archetype;

        private static Dictionary<string, HeroMeta> CreateHeroCatalog()
        {
            var catalog = new Dictionary<string, HeroMeta>(HeroCount, StringComparer.OrdinalIgnoreCase);

            static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

            void Add(string id, int rarity, string version, Element element, StarPath path, HeroArchetype archetype,
                (string vi, string en) q, (string vi, string en) x, (string vi, string en) e, (string vi, string en) r)
            {
                var hero = BaseHero.ForHero(0, id, id);
                hero.rarity = rarity;
                hero.version = version;
                hero.elementEn = element.ToString();
                (hero.elementVi, hero.elementColor, hero.elementSecondaryColor) = element switch
                {
                    Element.Ice => ("Băng", Rgb(0x7CE8FF), Rgb(0xD8F8FF)),
                    Element.Lightning => ("Lôi", Rgb(0xC77DFF), Rgb(0xFF4D8D)),
                    Element.Quantum => ("Lượng Tử", Rgb(0x7B6BFF), Rgb(0xFF8CF0)),
                    Element.Fire => ("Hỏa", Rgb(0xFF6B4A), Rgb(0xFFD166)),
                    Element.Wind => ("Phong", Rgb(0x5CE0A8), Rgb(0xB9FFE4)),
                    Element.Physical => ("Vật Lý", Rgb(0xD8DCE8), Rgb(0xF5C77A)),
                    Element.Imaginary => ("Số Ảo", Rgb(0xFFD86B), Rgb(0xFFF3B0)),
                    _ => throw new ArgumentOutOfRangeException(nameof(element))
                };
                hero.pathEn = path.ToString();
                hero.pathVi = path switch
                {
                    StarPath.Destruction => "Hủy Diệt",
                    StarPath.Nihility => "Hư Vô",
                    StarPath.Harmony => "Hòa Hợp",
                    StarPath.Hunt => "Săn Bắn",
                    StarPath.Erudition => "Tri Thức",
                    StarPath.Preservation => "Bảo Hộ",
                    StarPath.Abundance => "Trù Phú",
                    _ => throw new ArgumentOutOfRangeException(nameof(path))
                };
                hero.archetype = archetype;
                (hero.attackSpeed, hero.impactScale, hero.usesBlade, hero.role) = archetype switch
                {
                    HeroArchetype.Swordmaster => (1.12f, 1.04f, true, HeroRole.Melee),
                    HeroArchetype.Assassin => (1.22f, 0.96f, true, HeroRole.Melee),
                    HeroArchetype.Brawler => (1.04f, 1.18f, id != "luka" && id != "gallagher", HeroRole.Melee),
                    HeroArchetype.Arcane => (1.00f, 1.02f, false, HeroRole.Ranged),
                    _ => throw new ArgumentOutOfRangeException(nameof(archetype))
                };
                hero.skillNamesVi = new[] { q.vi, x.vi, e.vi, r.vi };
                hero.skillNamesEn = new[] { q.en, x.en, e.en, r.en };
                catalog.Add(id, hero);
            }

            Add("jingliu", 5, "v1.4", Element.Ice, StarPath.Destruction, HeroArchetype.Swordmaster,
                ("Trảm Nguyệt", "Crescent Cut"), ("Sương Giáng", "Falling Frost"),
                ("Gương Băng", "Ice Mirror"), ("Nguyệt Thực", "Lunar Eclipse"));
            Add("acheron", 5, "v2.1", Element.Lightning, StarPath.Nihility, HeroArchetype.Swordmaster,
                ("Lôi Trảm", "Thunder Slash"), ("Mưa Đỏ", "Crimson Rain"),
                ("Mộng Tàn", "Slashed Dream"), ("Hoàng Tuyền", "River of Oblivion"));
            Add("kafka", 5, "v1.2", Element.Lightning, StarPath.Nihility, HeroArchetype.Assassin,
                ("Dây Đàn", "Violin String"), ("Mưa Đạn", "Bullet Rain"),
                ("Lưới Nhện", "Spider Web"), ("Khúc Cầu Hồn", "Midnight Requiem"));
            Add("blackSwan", 5, "v2.0", Element.Wind, StarPath.Nihility, HeroArchetype.Arcane,
                ("Lá Bài Đen", "Black Card"), ("Điềm Gở", "Ill Omen"),
                ("Màn Ký Ức", "Memory Veil"), ("Bí Ẩn Cuối", "Final Arcana"));
            Add("ruanmei", 5, "v1.6", Element.Ice, StarPath.Harmony, HeroArchetype.Arcane,
                ("Dây Tơ", "Silken Strings"), ("Mai Rơi", "Plum Blossom Fall"),
                ("Hương Trà", "Tea Fragrance"), ("Khúc Sinh Thành", "Song of Creation"));
            Add("seele", 5, "v1.0", Element.Quantum, StarPath.Hunt, HeroArchetype.Assassin,
                ("Lưỡi Hái", "Reaping Scythe"), ("Bướm Đêm", "Night Butterfly"),
                ("Ẩn Thân", "Vanish into Shadow"), ("Loạn Điệp", "Butterfly Flurry"));
            Add("himeko", 5, "v1.0", Element.Fire, StarPath.Erudition, HeroArchetype.Arcane,
                ("Cưa Nhiệt", "Thermal Saw"), ("Pháo Quỹ Đạo", "Orbital Cannon"),
                ("Khiên Nhiệt", "Heat Shield"), ("Sao Băng Đỏ", "Red Comet"));
            Add("sparkle", 5, "v2.0", Element.Quantum, StarPath.Harmony, HeroArchetype.Assassin,
                ("Cá Vàng", "Golden Carp"), ("Pháo Hoa", "Festival Fireworks"),
                ("Mặt Nạ", "Fox Mask"), ("Đại Hí Kịch", "Grand Farce"));
            Add("silwolf", 5, "v1.1", Element.Quantum, StarPath.Nihility, HeroArchetype.Assassin,
                ("Mã Độc", "Malicious Code"), ("Sập Máy", "System Crash"),
                ("Tường Lửa", "Pixel Firewall"), ("Xóa Dữ Liệu", "Data Wipe"));
            Add("fuxuan", 5, "v1.3", Element.Quantum, StarPath.Preservation, HeroArchetype.Arcane,
                ("Pháp Nhãn", "Third Eye"), ("Tinh Bàn", "Star Chart"),
                ("Ma Trận", "Divination Matrix"), ("Đảo Thiên Mệnh", "Fate Reversal"));
            Add("mar7", 4, "v1.0", Element.Ice, StarPath.Preservation, HeroArchetype.Assassin,
                ("Tên Băng", "Ice Arrow"), ("Mưa Tuyết", "Snow Shower"),
                ("Khiên Pha Lê", "Crystal Shield"), ("Ảnh Băng Giá", "Frozen Snapshot"));
            Add("argenti", 5, "v1.5", Element.Physical, StarPath.Erudition, HeroArchetype.Swordmaster,
                ("Thương Hồng", "Rose Lance"), ("Mưa Cánh Hồng", "Petal Shower"),
                ("Lời Thề", "Knightly Vow"), ("Vinh Quang Idrila", "Glory of Idrila"));
            Add("aventurine", 5, "v2.1", Element.Imaginary, StarPath.Preservation, HeroArchetype.Arcane,
                ("Gieo Xúc Xắc", "Dice Roll"), ("Mưa Xu", "Coin Shower"),
                ("Cửa Thắng", "Winning Hand"), ("Tất Tay", "All In"));
            Add("bailu", 5, "CB3", Element.Lightning, StarPath.Abundance, HeroArchetype.Arcane,
                ("Đuôi Rồng", "Dragon Tail"), ("Mưa Cam Lộ", "Healing Rain"),
                ("Hồ Lô", "Medicine Gourd"), ("Cải Tử Hoàn Sinh", "Second Life"));
            Add("ren", 5, "v1.2", Element.Wind, StarPath.Destruction, HeroArchetype.Swordmaster,
                ("Kiếm Vỡ", "Shattered Sword"), ("Sen Máu", "Blood Lotus"),
                ("Thân Bất Tử", "Undying Flesh"), ("Nợ Máu", "Blood Debt"));
            Add("danheng", 4, "v1.0", Element.Wind, StarPath.Hunt, HeroArchetype.Swordmaster,
                ("Xuyên Phong", "Piercing Wind"), ("Thương Giáng", "Spearfall Strike"),
                ("Mây Che", "Cloud Cover"), ("Rồng Phá Mây", "Cloudbreaker Dragon"));
            Add("danhengil", 5, "v1.3", Element.Imaginary, StarPath.Destruction, HeroArchetype.Swordmaster,
                ("Long Trảo", "Dragon Claw"), ("Thác Đổ", "Waterfall Crash"),
                ("Vảy Ngọc", "Jade Scales"), ("Thương Long Xuất Hải", "Tidal Dragon"));
            Add("drratio", 5, "v1.6", Element.Imaginary, StarPath.Hunt, HeroArchetype.Arcane,
                ("Ném Phấn", "Chalk Toss"), ("Cột Đá", "Marble Pillar"),
                ("Phản Chứng", "Proof by Contradiction"), ("Điểm Không", "Zero Marks"));
            Add("gallagher", 4, "v2.1", Element.Fire, StarPath.Abundance, HeroArchetype.Brawler,
                ("Vuốt Lửa", "Flaming Claw"), ("Đập Ly", "Glass Smash"),
                ("Pha Chế", "Quick Mix"), ("Ly Cuối", "Last Call"));
            Add("guinaifen", 4, "v1.4", Element.Fire, StarPath.Nihility, HeroArchetype.Brawler,
                ("Phun Lửa", "Fire Breath"), ("Tràng Pháo", "Firecracker Barrage"),
                ("Múa Lân", "Lion Dance"), ("Đại Náo Phố", "Street Spectacle"));
            Add("hanya", 4, "v1.5", Element.Physical, StarPath.Harmony, HeroArchetype.Brawler,
                ("Nét Mực", "Ink Stroke"), ("Bút Phán Quan", "Judge's Brush"),
                ("Ấn Xá Tội", "Pardon Seal"), ("Sổ Sinh Tử", "Death Ledger"));
            Add("huohuo", 5, "v1.5", Element.Wind, StarPath.Abundance, HeroArchetype.Arcane,
                ("Bùa Gió", "Wind Talisman"), ("Cờ Trừ Tà", "Exorcist Banner"),
                ("Ấn Trấn Hồn", "Spirit Ward"), ("Ngài Đuôi", "Mister Tail"));
            Add("jingyuan", 5, "v1.0", Element.Lightning, StarPath.Erudition, HeroArchetype.Swordmaster,
                ("Kích Sấm", "Thunder Glaive"), ("Lôi Đình", "Thunderclap Strike"),
                ("Thế Cờ", "Opening Gambit"), ("Thần Quân", "Lightning Lord"));
            Add("luka", 4, "v1.2", Element.Physical, StarPath.Nihility, HeroArchetype.Brawler,
                ("Đấm Thẳng", "Straight Punch"), ("Cú Móc", "Rising Uppercut"),
                ("Thủ Thế", "Tight Guard"), ("Hạ Đo Ván", "Knockout Blow"));
            Add("luocha", 5, "v1.1", Element.Imaginary, StarPath.Abundance, HeroArchetype.Swordmaster,
                ("Gai Trắng", "White Thorn"), ("Linh Cữu", "Coffin Fall"),
                ("Hoa Trắng", "White Lily"), ("Vườn Tĩnh Lặng", "Silent Garden"));
            Add("lynx", 4, "v1.3", Element.Quantum, StarPath.Abundance, HeroArchetype.Arcane,
                ("Cuốc Băng", "Ice Pick"), ("Tuyết Lở", "Snow Slide"),
                ("Túi Cứu Thương", "First Aid"), ("Trại Dã Chiến", "Field Camp"));
            Add("misha", 4, "v2.0", Element.Ice, StarPath.Destruction, HeroArchetype.Brawler,
                ("Chổi Quét", "Mop Sweep"), ("Hành Lý Rơi", "Falling Luggage"),
                ("Dừng Đồng Hồ", "Stop Time"), ("Chuyến Tàu Đêm", "Midnight Express"));
            Add("qingque", 4, "CB3", Element.Quantum, StarPath.Erudition, HeroArchetype.Arcane,
                ("Bốc Bài", "Tile Draw"), ("Úp Bài", "Tile Slam"),
                ("Đổi Vận", "Lucky Break"), ("Tứ Quý", "Four of a Kind"));
            Add("tingyun", 4, "CB3", Element.Lightning, StarPath.Harmony, HeroArchetype.Arcane,
                ("Quạt Lụa", "Silk Fan"), ("Lôi Hồ", "Fox Lightning"),
                ("Ban Phúc", "Foxian Blessing"), ("Khúc Nghênh Khách", "Welcoming Song"));
            Add("topaz", 5, "v1.4", Element.Fire, StarPath.Hunt, HeroArchetype.Assassin,
                ("Giấy Nợ", "Debt Mark"), ("Numby Xung Phong", "Numby Charge"),
                ("Bảo Hiểm", "Insurance Policy"), ("Thu Hồi Vốn", "Capital Recovery"));
            Add("welt", 5, "v1.0", Element.Imaginary, StarPath.Nihility, HeroArchetype.Arcane,
                ("Sóng Trọng Lực", "Gravity Wave"), ("Thiên Thạch", "Meteor Strike"),
                ("Bẻ Cong Không Gian", "Space Warp"), ("Hố Đen", "Black Hole"));
            Add("xueyi", 4, "v1.6", Element.Quantum, StarPath.Destruction, HeroArchetype.Assassin,
                ("Song Đao", "Twin Blades"), ("Xích Hồn", "Soul Chains"),
                ("Thân Rối", "Puppet Shell"), ("Thập Vương Phán Xét", "Ten Lords' Verdict"));
            Add("yanqing", 5, "CB3", Element.Ice, StarPath.Hunt, HeroArchetype.Swordmaster,
                ("Phi Kiếm", "Flying Sword"), ("Mưa Kiếm", "Sword Rain"),
                ("Kiếm Hộ Thân", "Sword Guard"), ("Vạn Kiếm Quy Tông", "Blades Converge"));
            Add("yukong", 4, "v1.1", Element.Imaginary, StarPath.Harmony, HeroArchetype.Assassin,
                ("Tên Xé Gió", "Windsplitter Arrow"), ("Loạt Tên", "Arrow Volley"),
                ("Lệnh Xuất Quân", "Marching Orders"), ("Cung Xuyên Trời", "Skyward Bow"));
            return catalog;
        }

        private static CommissionDef[] CreateCommissions() => new[]
        {
            new CommissionDef("explore3", "Island Footsteps", "Dấu Chân Trên Đảo",
                "Discover 3 landmarks.", "Khám phá 3 địa danh.", 3, 90, 1, 100),

            new CommissionDef("visitCafe", "A Quiet Cup", "Tách Trà Bên Biển",
                "Visit the seaside café.", "Ghé quán cà phê ven biển.", 1, 60, 1, 60),

            new CommissionDef("forgeRank", "First Temper", "Lần Rèn Đầu",
                "Upgrade a weapon to +1.", "Nâng một vũ khí lên +1.", 1, 80, 1, 80),

            new CommissionDef("ownRelic", "Ancient Treasure", "Kho Báu Cổ",
                "Obtain a relic.", "Sở hữu một di vật.", 1, 100, 2, 100),

            new CommissionDef("tryWish", "A Wish Upon a Star", "Điều Ước Dưới Sao",
                "Make a wish.", "Thực hiện một lần cầu nguyện.", 1, 60, 1, 75),

            new CommissionDef("riftClear", "Beyond the Rift", "Bên Kia Khe Nứt",
                "Clear the campaign once.", "Hoàn thành chiến dịch lần đầu.",
                1, 180, 3, 200),

            new CommissionDef("exploreAll", "Coastal Cartographer", "Nhà Vẽ Bản Đồ",
                "Discover every landmark.", "Khám phá mọi địa danh.",
                LandmarkCount, 240, 4, 300),

            new CommissionDef("starCollection", "Gathering Stars", "Thu Thập Ánh Sao",
                "Make 10 wishes.", "Cầu nguyện 10 lần.", 10, 150, 3, 180),

            new CommissionDef("masterForge", "Master Blacksmith", "Bậc Thầy Rèn",
                "Upgrade a weapon to +5.", "Nâng một vũ khí lên +5.",
                5, 300, 5, 350)
        };

        private static ShopItemDef[] CreateShopItems() => new[]
        {
            new ShopItemDef("runeDust", "Rune Dust Crate", "Hộp Bụi Ngọc",
                "+25 Rune Dust", "+25 Bụi Ngọc", 100, 0, false) { dustBonus = 25 },

            new ShopItemDef("soulStones", "Hero Soul Stones", "Đá Hồn Anh Hùng",
                "+4 Soul Stones", "+4 Đá Hồn", 120, 0, false) { soulBonus = 4 },

            new ShopItemDef("astralCrystal", "Astral Crystal", "Tinh Thạch Tinh Tú",
                "+25 Rune Dust · +2 Soul Stones", "+25 Bụi Ngọc · +2 Đá Hồn",
                160, 0, false) { dustBonus = 25, soulBonus = 2 },

            new ShopItemDef("vitalityElixir", "Vitality Elixir", "Bình Hồi Sinh Lực",
                "+1 Potion · Restores 45% HP", "+1 Bình · Hồi 45% HP",
                60, 0, false) { potionBonus = 1 },

            new ShopItemDef("tidePearl", "Tide Pearl", "Ngọc Thủy Triều",
                "+120 HP.", "+120 HP.",
                140, 0, true, 0, 120),

            new ShopItemDef("emberSeal", "Ember Seal", "Ấn Hỏa Đăng",
                "+12 ATK.", "+12 tấn công.",
                180, 1, true, 12),

            new ShopItemDef("astralCrown", "Astral Crown", "Vương Miện Tinh Tú",
                "+24 ATK and +180 HP.", "+24 tấn công và +180 HP.",
                420, 5, true, 24, 180),

            new ShopItemDef("frostFeather", "Frost Feather", "Lông Vũ Băng",
                "+9 ATK and +90 HP.", "+9 tấn công và +90 HP.",
                190, 1, true, 9, 90),

            new ShopItemDef("stormCore", "Storm Core", "Lõi Tinh Lôi",
                "+18 ATK.", "+18 tấn công.",
                260, 2, true, 18),

            new ShopItemDef("moonJade", "Moon Jade", "Nguyệt Ngọc",
                "+15 ATK and +250 HP.", "+15 tấn công và +250 HP.",
                360, 4, true, 15, 250),

            new ShopItemDef("adventureJournal", "Adventure Journal", "Nhật Ký Phiêu Lưu",
                "Gain 100 adventure XP.", "Nhận 100 kinh nghiệm phiêu lưu.",
                120, 0, false)
        };

        private bool ValidHero(int index) => (uint)index < Heroes.Length;

        private static bool ValidStage(int chapter, int stage) =>
            chapter >= 1 && chapter <= ChapterCount &&
            stage >= 1 && stage <= StagesPerChapter;

        private static bool ValidDifficulty(StageDifficulty difficulty) =>
            (uint)difficulty < DifficultyCount;

        private static int StageIndex(int chapter, int stage) =>
            (chapter - 1) * StagesPerChapter + stage - 1;

        private static int RatingIndex(
            int chapter, int stage, StageDifficulty difficulty) =>
            (int)difficulty * StageCount + StageIndex(chapter, stage);

        private static int AddSafe(int value, int amount) =>
            (int)Math.Min(int.MaxValue, Math.Max(0L, (long)value + amount));

        private static int CalculateAccountLevel(int totalXp)
        {
            int level = 1;
            int remaining = Mathf.Max(0, totalXp);

            while (level < MaxARLevel)
            {
                int required = 100 + (level - 1) * 50;

                if (remaining < required)
                    break;

                remaining -= required;
                level++;
            }

            return level;
        }

        public int GetARLevel() => CalculateAccountLevel(Data.xp);

        internal void BindRoster(GameObject[] models, string[] names)
        {
            if (models == null || models.Length == 0) return;
            var roster = new HeroMeta[Mathf.Min(HeroCount, models.Length)];
            for (int i = 0; i < roster.Length; i++)
            {
                string id = models[i] ? models[i].name : string.Empty;
                string displayName = names != null && i < names.Length ? names[i] : id;
                HeroMeta template = HeroCatalog.TryGetValue(id, out var meta) ? meta : BaseHero;
                roster[i] = template.ForHero(i, id, string.IsNullOrWhiteSpace(displayName) ? id : displayName);
            }
            Heroes = roster;
        }

        public int GetActiveHeroIndex() => Mathf.Clamp(Data.selectedHeroIndex, 0, Heroes.Length - 1);

        public HeroMeta GetActiveHero() => Heroes[GetActiveHeroIndex()];

        public void SetSelectedHero(int index)
        {
            SetSaved(ref Data.selectedHeroIndex, Mathf.Clamp(index, 0, Heroes.Length - 1));
        }

        public bool SelectHero(int heroIndex)
        {
            if (!ValidHero(heroIndex)) return false;
            SetSelectedHero(heroIndex);
            return true;
        }

        public bool SetActiveSlot(int slot) => SelectHero(slot);

        public bool SetParty(int meleeHeroIndex, int rangedHeroIndex) =>
            ValidHero(rangedHeroIndex) && SelectHero(meleeHeroIndex);

        private const int SquadSize = 4;
        private static readonly int[] SquadFallback = { 0, 1, 2, 5, 3, 4, 6, 7 };

        private int[] Squad
        {
            get
            {
                if (Data.squadSlots?.Length != SquadSize) SyncPartyFields(Data);
                return Data.squadSlots;
            }
        }

        public int GetSquadSlot(int slot) => Squad[Mathf.Clamp(slot, 0, SquadSize - 1)];

        public int GetSquadSlotOfHero(int heroIndex) =>
            (uint)heroIndex < HeroCount ? Array.IndexOf(Squad, heroIndex) : -1;

        public bool SetSquadSlot(int slot, int heroIndex)
        {
            if ((uint)slot >= SquadSize || (uint)heroIndex >= HeroCount)
                return false;

            int[] slots = Squad;
            int previous = Array.IndexOf(slots, heroIndex);
            if (previous == slot) return true;
            if (previous >= 0) slots[previous] = slots[slot];
            slots[slot] = heroIndex;
            Commit();
            return true;
        }

        private static void SyncPartyFields(SaveData state)
        {
            state.selectedMeleeIndex = state.selectedRangedIndex = 0;
            state.partySlot0 = state.partySlot1 = 0;
            state.activeSlot = 0;
            state.selectedHeroIndex = Mathf.Clamp(state.selectedHeroIndex, 0, HeroCount - 1);

            int provided = state.squadSlots?.Length ?? 0;
            Array.Resize(ref state.squadSlots, SquadSize);
            int[] slots = state.squadSlots;
            // WHY: Reserve later valid picks before filling gaps left by duplicate or missing entries.
            for (int i = 0; i < slots.Length; i++)
            {
                int hero = Mathf.Clamp(slots[i], 0, HeroCount - 1);
                slots[i] = i < provided && Array.IndexOf(slots, hero, 0, i) < 0 ? hero : -1;
            }

            int fallback = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] >= 0) continue;
                while (Array.IndexOf(slots, SquadFallback[fallback]) >= 0) fallback++;
                slots[i] = SquadFallback[fallback++];
            }
        }

        public string GetChapterName(int chapter)
        {
            if (chapter < 1 || chapter > ChapterCount)
                return string.Empty;

            return Data.vietnamese
                ? ChapterNamesVi[chapter - 1]
                : ChapterNamesEn[chapter - 1];
        }

        public string GetStageName(int chapter, int stage)
        {
            if (!ValidStage(chapter, stage))
                return string.Empty;

            int index = StageIndex(chapter, stage);
            return Data.vietnamese ? StageNamesVi[index] : StageNamesEn[index];
        }

        public string GetCurrentStageName() =>
            GetStageName(Data.selectedChapter, Data.selectedStage);

        public static string CombatLandmarkName(string id, bool vietnamese) => id switch
        {
            "LanternQuay" => vietnamese ? "Đấu Trường Ải 1" : "Stage 1 Arena",
            "OffshoreBossArena" => vietnamese ? "Đấu Trường Boss 2204" : "Boss 2204 Arena",
            "RiftBossArena" => vietnamese ? "Cổng Khe Nứt Ma Giới" : "Demon Rift Gate",
            _ => null
        };

        public string GetLandmarkName(string id) => CombatLandmarkName(id, Data.vietnamese);

        // WHY: Existing scenes still serialize the old combat labels.
        public string GetLandmarkName(SanctuaryLandmark landmark) =>
            GetLandmarkName(landmark.id) ?? (Data.vietnamese ? landmark.labelVi : landmark.labelEn);

        public string GetModeName(GameModeType mode)
        {
            return mode switch
            {
                GameModeType.Campaign =>
                    Data.vietnamese ? "Chiến Dịch" : "Campaign",
                GameModeType.WorldBoss =>
                    Data.vietnamese ? "Boss Thế Giới" : "World Boss",
                GameModeType.DemonTower =>
                    Data.vietnamese ? "Tháp Ma" : "Demon Tower",
                GameModeType.Arena =>
                    Data.vietnamese ? "Quyết Đấu 1v1" : "Duel 1v1",
                GameModeType.DailyTrial =>
                    Data.vietnamese ? "Thử Thách Ngày" : "Daily Trial",
                _ => string.Empty
            };
        }

        public string GetDifficultyName(StageDifficulty difficulty)
        {
            return difficulty switch
            {
                StageDifficulty.Normal => Data.vietnamese ? "Thường" : "Normal",
                StageDifficulty.Hard => Data.vietnamese ? "Khó" : "Hard",
                StageDifficulty.Hell => Data.vietnamese ? "Địa Ngục" : "Hell",
                _ => string.Empty
            };
        }

        public bool SelectMode(GameModeType mode)
        {
            if ((uint)mode > (uint)GameModeType.DailyTrial)
                return false;

            if (Data.selectedMode == mode)
                return true;

            Data.selectedMode = mode;

            if (mode != GameModeType.Campaign)
                Data.campaignRunActive = false;

            if (mode != GameModeType.WorldBoss)
                Data.worldBossRunActive = false;

            Commit();
            return true;
        }

        public bool SelectStage(
            int chapter, int stage,
            StageDifficulty difficulty = StageDifficulty.Normal)
        {
            if (!ValidStage(chapter, stage) || !ValidDifficulty(difficulty))
                return false;

            if (!IsStageUnlocked(chapter, stage, difficulty))
                return false;

            Data.selectedMode = GameModeType.Campaign;
            Data.selectedChapter = chapter;
            Data.selectedStage = stage;
            Data.selectedDifficulty = difficulty;
            Data.campaignRunActive = false;
            Data.worldBossRunActive = false;

            Commit();
            return true;
        }

        public int GetStageStars(
            int chapter, int stage, StageDifficulty difficulty)
        {
            if (!ValidStage(chapter, stage) || !ValidDifficulty(difficulty))
                return 0;

            int index = RatingIndex(chapter, stage, difficulty);
            return Data.stageStars[index];
        }

        public int GetChapterStars(int chapter, StageDifficulty difficulty)
        {
            if (chapter < 1 || chapter > ChapterCount ||
                !ValidDifficulty(difficulty))
                return 0;

            int stars = 0;

            for (int stage = 1; stage <= StagesPerChapter; stage++)
                stars += GetStageStars(chapter, stage, difficulty);

            return stars;
        }

        public int GetTotalCampaignStars()
        {
            int total = 0;

            for (int i = 0; i < Data.stageStars.Length; i++)
                total += Data.stageStars[i];

            return total;
        }

        public bool IsStageUnlocked(
            int chapter, int stage, StageDifficulty difficulty)
        {
            if (!ValidStage(chapter, stage) || !ValidDifficulty(difficulty))
                return false;

            int index = StageIndex(chapter, stage);

            if (GetStageStars(chapter, stage, difficulty) > 0)
                return true;

            if (difficulty != StageDifficulty.Normal)
            {
                StageDifficulty previousDifficulty =
                    (StageDifficulty)((int)difficulty - 1);

                if (GetStageStars(chapter, stage, previousDifficulty) == 0)
                    return false;
            }

            if (index == 0)
                return true;

            int previousIndex = index - 1;

            return GetStageStars(
                previousIndex / StagesPerChapter + 1,
                previousIndex % StagesPerChapter + 1,
                difficulty) > 0;
        }

        public void RecordBattleSummary(BattleSummaryData summary)
        {
            summary.hasPendingSummary = true;
            summary.stars = summary.isVictory ? Mathf.Clamp(summary.stars, 1, MaxStageStars) : 0;
            summary.remainingHpRatio = Mathf.Clamp01(summary.remainingHpRatio);
            BattleSummary = summary;
            OnStateChanged?.Invoke();
        }

        public void ClearPendingBattleSummary()
        {
            if (!BattleSummary.hasPendingSummary) return;
            BattleSummary = default;
            OnStateChanged?.Invoke();
        }

        public void BeginCampaignRun()
        {
            if (!IsStageUnlocked(
                Data.selectedChapter,
                Data.selectedStage,
                Data.selectedDifficulty))
                return;

            Data.selectedMode = GameModeType.Campaign;
            Data.campaignRunChapter = Data.selectedChapter;
            Data.campaignRunStage = Data.selectedStage;
            Data.campaignRunDifficulty = Data.selectedDifficulty;

            Data.campaignRunActive = true;
            Data.campaignRewardClaimed = false;
            Data.worldBossRunActive = false;

            Commit();
        }

        public void RecordCampaignVictory(
            int coins = 150, int shards = 4, int xp = 250)
        {
            RecordCampaignVictoryWithStars(1, coins, shards, xp);
        }

        public bool RecordCampaignVictoryWithStars(
            int stars, int coins = 150, int shards = 4, int xp = 250)
        {
            if (Data.campaignRewardClaimed ||
                Data.selectedMode != GameModeType.Campaign ||
                stars < 1 || stars > MaxStageStars ||
                coins < 0 || shards < 0 || xp < 0)
                return false;

            int chapter = Data.campaignRunActive
                ? Data.campaignRunChapter
                : Data.selectedChapter;

            int stage = Data.campaignRunActive
                ? Data.campaignRunStage
                : Data.selectedStage;

            StageDifficulty difficulty = Data.campaignRunActive
                ? Data.campaignRunDifficulty
                : Data.selectedDifficulty;

            if (!IsStageUnlocked(chapter, stage, difficulty))
                return false;

            int index = RatingIndex(chapter, stage, difficulty);

            Data.stageStars[index] = Mathf.Max(Data.stageStars[index], stars);
            Data.campaignRewardClaimed = true;
            Data.campaignRunActive = false;
            Data.clears = AddSafe(Data.clears, 1);
            Data.campaignWins = Data.clears;

            Grant(coins, shards, xp);
            Commit();
            return true;
        }

        public void EndCampaignRun()
        {
            if (!Data.campaignRunActive)
                return;

            Data.campaignRunActive = false;
            Data.campaignRewardClaimed = true;
            Commit();
        }

        public bool BeginWorldBossRun()
        {
            RefreshDailyProgress();

            if (Data.worldBossRunActive ||
                Data.dailyBossAttempts >= MaxDailyBossAttempts)
                return false;

            Data.selectedMode = GameModeType.WorldBoss;
            Data.campaignRunActive = false;
            Data.dailyBossAttempts++;
            Data.worldBossRunActive = true;

            Commit();
            return true;
        }

        public bool RecordWorldBossResult(int damage, bool defeated)
        {
            if (damage < 0 || !Data.worldBossRunActive)
                return false;

            int tier = Data.worldBossTier;

            Data.worldBossRunActive = false;
            Data.bestWorldBossDamage = Mathf.Max(
                Data.bestWorldBossDamage, damage);

            Data.bestBossDamage = Mathf.Max(Data.bestBossDamage, damage);

            int participationCoins = Mathf.Min(250, damage / 1000);
            int participationDust = Mathf.Min(30, damage / 5000);

            if (defeated)
            {
                Data.bossDefeatedCount = AddSafe(Data.bossDefeatedCount, 1);
                Data.worldBossTier = Mathf.Min(MaxWorldBossTier, tier + 1);

                Data.soulStones = AddSafe(Data.soulStones, 2 + tier);
                Data.runeDust = AddSafe(Data.runeDust, 15 + tier * 5);

                Grant(200 + tier * 50, 2 + tier / 3, 150 + tier * 25);
            }

            Data.runeDust = AddSafe(Data.runeDust, participationDust);
            Grant(participationCoins, 0, damage > 0 ? 50 : 0);

            Commit();
            return true;
        }

        public bool AdvanceTowerFloor()
        {
            if (Data.towerCompleted ||
                Data.towerFloor < 1 || Data.towerFloor > MaxTowerFloor)
                return false;

            int clearedFloor = Data.towerFloor;
            bool firstClear = clearedFloor > Data.towerBestFloor;

            Data.selectedMode = GameModeType.DemonTower;
            Data.campaignRunActive = false;
            Data.worldBossRunActive = false;
            Data.towerBestFloor = Mathf.Max(Data.towerBestFloor, clearedFloor);

            if (clearedFloor == MaxTowerFloor)
                Data.towerCompleted = true;
            else
                Data.towerFloor++;

            if (firstClear)
            {
                bool milestone = clearedFloor % 5 == 0;

                Grant(
                    60 + clearedFloor * 12,
                    milestone ? 3 : 0,
                    80 + clearedFloor * 5);

                Data.runeDust = AddSafe(
                    Data.runeDust, 5 + clearedFloor / 2);

                if (milestone)
                {
                    Data.soulStones = AddSafe(
                        Data.soulStones, 3 + clearedFloor / 5);
                }
            }

            Commit();
            return true;
        }

        private static int CalculateArenaTierIndex(int rating)
        {
            for (int i = ArenaTierThresholds.Length - 1; i > 0; i--)
            {
                if (rating >= ArenaTierThresholds[i])
                    return i;
            }

            return 0;
        }

        public string GetArenaTierName()
        {
            int index = CalculateArenaTierIndex(Data.arenaRating);

            return Data.vietnamese
                ? ArenaTierNamesVi[index]
                : ArenaTierNamesEn[index];
        }

        public void RecordArenaResult(bool won)
        {
            Data.selectedMode = GameModeType.Arena;
            Data.campaignRunActive = false;
            Data.worldBossRunActive = false;

            int tier = CalculateArenaTierIndex(Data.arenaRating);

            if (won)
            {
                Data.arenaWins = AddSafe(Data.arenaWins, 1);
                Data.arenaRating = AddSafe(Data.arenaRating, 25);

                Grant(80 + tier * 20, 0, 75);
                Data.soulStones = AddSafe(Data.soulStones, 1 + tier / 2);
            }
            else
            {
                Data.arenaLosses = AddSafe(Data.arenaLosses, 1);
                Data.arenaRating = Mathf.Max(0, Data.arenaRating - 15);
            }

            Data.arenaTier =
                ArenaTierNamesVi[CalculateArenaTierIndex(Data.arenaRating)];

            Commit();
        }

        public bool RecordDailyTrialClear()
        {
            RefreshDailyProgress();

            if (Data.dailyTrialClears >= MaxDailyTrialClears)
                return false;

            Data.selectedMode = GameModeType.DailyTrial;
            Data.campaignRunActive = false;
            Data.worldBossRunActive = false;
            Data.dailyTrialClears++;

            int rewardStep = Data.dailyTrialClears;

            Data.runeDust = AddSafe(Data.runeDust, 30 + rewardStep * 10);
            Data.soulStones = AddSafe(Data.soulStones, 3 + rewardStep);

            Grant(
                100 + rewardStep * 25,
                rewardStep == MaxDailyTrialClears ? 2 : 0,
                120);

            Commit();
            return true;
        }

        private static int GetUtcDay()
        {
            DateTime now = DateTime.UtcNow;
            return now.Year * 10000 + now.Month * 100 + now.Day;
        }

        private static bool ApplyDailyReset(SaveData state)
        {
            int today = GetUtcDay();

            if (state.lastDailyResetUtc <= 0)
            {
                state.lastDailyResetUtc = today;
                return true;
            }

            if (today <= state.lastDailyResetUtc)
                return false;

            state.lastDailyResetUtc = today;
            state.dailyBossAttempts = 0;
            state.dailyTrialClears = 0;
            state.worldBossRunActive = false;
            return true;
        }

        public void RefreshDailyProgress()
        {
            if (ApplyDailyReset(Data))
                Commit();
        }

        public EquipmentData GetEquipment(EquipmentSlot slot)
        {
            return (uint)slot < EquipmentSlotCount
                ? Data.equipment[(int)slot]
                : null;
        }

        public int GetEquipmentUpgradeCost(EquipmentSlot slot)
        {
            EquipmentData item = GetEquipment(slot);

            if (item == null || (uint)item.enhanceLevel >= MaxEquipmentLevel)
                return 0;

            int rarity = Mathf.Clamp((int)item.rarity, 0, 3);
            return EquipmentCoinCosts[item.enhanceLevel] *
                (100 + rarity * 20) / 100;
        }

        public float GetEquipmentBonus(EquipmentSlot slot)
        {
            EquipmentData item = GetEquipment(slot);
            return item?.GetStatBonus() ?? 0f;
        }

        public bool UpgradeEquipment(EquipmentSlot slot)
        {
            int cost = GetEquipmentUpgradeCost(slot);

            if (cost <= 0 || !Spend(cost, 0))
                return false;

            Data.equipment[(int)slot].enhanceLevel++;
            Commit();
            return true;
        }

        public bool EquipHigherRarity(EquipmentSlot slot, ItemRarity rarity)
        {
            EquipmentData item = GetEquipment(slot);

            if (item == null ||
                (uint)rarity > (uint)ItemRarity.Legendary ||
                (int)rarity <= (int)item.rarity)
                return false;

            item.rarity = rarity;
            Commit();
            return true;
        }

        public RuneData GetRune(RuneStat stat)
        {
            return (uint)stat < RuneSocketCount
                ? Data.runes[(int)stat]
                : null;
        }

        public int GetRuneUpgradeCost(RuneStat stat)
        {
            RuneData rune = GetRune(stat);

            if (rune == null || rune.level < 1 || rune.level >= MaxRuneLevel)
                return 0;

            return RuneDustCosts[rune.level - 1];
        }

        public float GetRuneBonus(RuneStat stat)
        {
            RuneData rune = GetRune(stat);
            return rune?.GetStatBonus() ?? 0f;
        }

        public bool UpgradeRune(RuneStat stat)
        {
            int cost = GetRuneUpgradeCost(stat);

            if (cost <= 0 || Data.runeDust < cost)
                return false;

            Data.runeDust -= cost;
            Data.runes[(int)stat].level++;

            Commit();
            return true;
        }

        public HeroProgressData GetHeroProgress(int heroIndex)
        {
            return ValidHero(heroIndex) ? SharedProgress : null;
        }

        public int GetHeroLevelUpgradeCost(int heroIndex)
        {
            HeroProgressData hero = GetHeroProgress(heroIndex);

            if (hero == null || hero.level < 1 || hero.level >= MaxHeroLevel)
                return 0;

            return 40 + hero.level * 25 + hero.level * hero.level * 2;
        }

        public bool UpgradeHeroLevel(int heroIndex)
        {
            int cost = GetHeroLevelUpgradeCost(heroIndex);

            if (cost <= 0 || !Spend(cost, 0))
                return false;

            SharedProgress.level++;
            Commit();
            return true;
        }

        public int GetHeroSkillUpgradeCost(int heroIndex, int skillIdx)
        {
            if (!ValidHero(heroIndex) || (uint)skillIdx >= HeroSkillCount)
                return 0;

            int level = SharedProgress.skillLevels[skillIdx];

            if (level < 1 || level >= MaxSkillLevel)
                return 0;

            int cost = SkillCoinCosts[level - 1];
            return skillIdx == 3 ? cost * 3 / 2 : cost;
        }

        public bool UpgradeHeroSkill(int heroIndex, int skillIdx)
        {
            int cost = GetHeroSkillUpgradeCost(heroIndex, skillIdx);

            if (cost <= 0 || !Spend(cost, 0))
                return false;

            SharedProgress.skillLevels[skillIdx]++;
            Commit();
            return true;
        }

        public float GetHeroSkillMultiplier(int heroIndex, int skillIdx)
        {
            if (!ValidHero(heroIndex) || (uint)skillIdx >= HeroSkillCount)
                return 0f;

            int level = SharedProgress.skillLevels[skillIdx];
            return 1f + (level - 1) * (skillIdx == 3 ? 0.12f : 0.08f);
        }

        public int GetHeroAscensionCost(int heroIndex)
        {
            HeroProgressData hero = GetHeroProgress(heroIndex);

            if (hero == null || hero.stars < 1 || hero.stars >= MaxHeroStars)
                return 0;

            return AscensionCosts[hero.stars - 1];
        }

        public bool AscendHeroStar(int heroIndex)
        {
            int cost = GetHeroAscensionCost(heroIndex);

            if (cost <= 0 || Data.soulStones < cost)
                return false;

            Data.soulStones -= cost;
            SharedProgress.stars++;

            Commit();
            return true;
        }

        public (
            int hp,
            int atk,
            int def,
            float critRate,
            float lifesteal,
            float cdr)
            GetHeroCombatStats(int heroIndex)
        {
            if (!ValidHero(heroIndex))
                throw new ArgumentOutOfRangeException(nameof(heroIndex));

            HeroMeta hero = Heroes[heroIndex];
            HeroProgressData progress = SharedProgress;

            int rank = Data.upgrades[(int)hero.role];
            float constellationBonus = 1f + ConstellationLevel * 0.04f;

            float growth =
                1f +
                (GetARLevel() - 1) * 0.035f +
                (progress.level - 1) * 0.045f;

            float ascension = 1f + (progress.stars - 1) * 0.15f;

            int relicAtk = 0;
            int relicHp = 0;

            for (int i = 0; i < ShopItems.Length; i++)
            {
                ShopItemDef item = ShopItems[i];

                if (!item.isRelic || !Data.ownedRelics.Contains(item.id))
                    continue;

                relicAtk += item.atkBonus;
                relicHp += item.hpBonus;
            }

            float hp =
                hero.baseHp * growth * ascension +
                relicHp +
                GetEquipmentBonus(EquipmentSlot.Armor) +
                GetEquipmentBonus(EquipmentSlot.Amulet) +
                GetRuneBonus(RuneStat.HP);

            float atk =
                hero.baseAtk * (growth + rank * 0.15f) * ascension +
                relicAtk +
                GetEquipmentBonus(EquipmentSlot.Weapon) +
                GetRuneBonus(RuneStat.ATK);

            float def =
                hero.baseDef * growth * ascension +
                GetEquipmentBonus(EquipmentSlot.Helm) +
                GetEquipmentBonus(EquipmentSlot.Boots) +
                GetRuneBonus(RuneStat.DEF);

            float critRate =
                hero.baseCrit +
                (progress.stars - 1) +
                GetEquipmentBonus(EquipmentSlot.Ring) +
                GetRuneBonus(RuneStat.CRIT);

            float lifesteal = GetRuneBonus(RuneStat.Lifesteal);
            float cdr = GetRuneBonus(RuneStat.CDR);

            critRate += 8f;

            return (
                Mathf.Max(1, Mathf.RoundToInt(hp * constellationBonus)),
                Mathf.Max(1, Mathf.RoundToInt(atk * constellationBonus)),
                Mathf.Max(0, Mathf.RoundToInt(def)),
                Mathf.Clamp(critRate, 0f, 100f),
                Mathf.Clamp(lifesteal, 0f, 50f),
                Mathf.Clamp(cdr, 0f, 60f)
            );
        }

        public HeroStats GetHeroStats(int heroIndex)
        {
            var combat = GetHeroCombatStats(heroIndex);
            HeroMeta hero = Heroes[heroIndex];

            var labels = new List<string>(6);

            foreach (ShopItemDef item in ShopItems)
            {
                if (item.isRelic && Data.ownedRelics.Contains(item.id))
                    labels.Add(Data.vietnamese ? item.nameVi : item.nameEn);
            }

            return new HeroStats
            {
                hp = combat.hp,
                atk = combat.atk,
                def = combat.def,
                critRate = Mathf.RoundToInt(combat.critRate),
                critDmg = Mathf.RoundToInt(hero.baseCritDmg),
                energy = 100,
                constCount = ConstellationLevel,
                lifesteal = combat.lifesteal,
                cdr = combat.cdr,
                relicLabel = labels.Count > 0
                    ? string.Join(", ", labels)
                    : Data.vietnamese ? "Chưa có di vật" : "No relics"
            };
        }

        public int GetCommissionProgress(string id)
        {
            CommissionDef quest = Array.Find(Commissions, q => q.id == id);

            if (quest == null)
                return 0;

            int progress = id switch
            {
                "explore3" or "exploreAll" => Data.foundLandmarks.Count,
                "visitCafe" => Data.foundLandmarks.Contains(CafeLandmarkIndex)
                    ? 1 : 0,
                "forgeRank" or "masterForge" =>
                    Mathf.Max(Data.upgrades[0], Data.upgrades[1]),
                "ownRelic" => Data.ownedRelics.Count,
                "tryWish" or "starCollection" => Data.wishes,
                "riftClear" => Data.clears,
                _ => 0
            };

            return Mathf.Clamp(progress, 0, quest.goal);
        }

        public bool IsCommissionClaimed(string id) =>
            Data.claimedQuests.Contains(id);

        public bool ClaimCommission(string id)
        {
            CommissionDef quest = Array.Find(Commissions, q => q.id == id);

            if (quest == null || IsCommissionClaimed(id) ||
                GetCommissionProgress(id) < quest.goal)
                return false;

            Data.claimedQuests.Add(id);
            Data.completed = Data.claimedQuests.Count;

            Grant(quest.coins, quest.shards, quest.xp);
            Commit();
            return true;
        }

        public bool BuyItem(string id)
        {
            ShopItemDef item = Array.Find(ShopItems, i => i.id == id);

            if (item == null ||
                (item.isRelic && Data.ownedRelics.Contains(id)))
                return false;

            if (item.potionBonus > MaxPotions - Potions ||
                item.dustBonus > int.MaxValue - Data.runeDust ||
                item.soulBonus > int.MaxValue - Data.soulStones)
                return false;

            if (id == "adventureJournal" && GetARLevel() >= MaxARLevel)
                return false;

            if (!Spend(item.costCoins, item.costShards))
                return false;

            if (item.isRelic)
                Data.ownedRelics.Add(id);
            else if (id == "adventureJournal")
                Grant(0, 0, 100);

            Data.runeDust += item.dustBonus;
            Data.soulStones += item.soulBonus;
            Data.potions += item.potionBonus;
            Commit();
            return true;
        }

        public WishResult[] PerformWish(int count)
        {
            if (count != 1 && count != 10)
                return Array.Empty<WishResult>();

            int shards = count == 10 ? 8 : Data.shards > 0 ? 1 : 0;
            int coins = count == 1 && shards == 0 ? 60 : 0;

            if (!Spend(coins, shards))
                return Array.Empty<WishResult>();

            var results = new WishResult[count];

            for (int i = 0; i < count; i++)
            {
                float roll = Random.value;

                int rarity = Data.pityCount >= 9 || roll < 0.06f
                    ? 5
                    : roll < 0.30f ? 4 : 3;

                Data.pityCount = rarity == 5 ? 0 : Data.pityCount + 1;
                Data.wishes = AddSafe(Data.wishes, 1);

                var result = new WishResult { rarity = rarity };

                if (rarity == 5)
                {
                    ShopItemDef relic = null;
                    int available = 0;

                    foreach (ShopItemDef item in ShopItems)
                    {
                        if (!item.isRelic || Data.ownedRelics.Contains(item.id))
                            continue;

                        if (Random.Range(0, ++available) == 0)
                            relic = item;
                    }

                    if (relic != null)
                    {
                        Data.ownedRelics.Add(relic.id);
                        result.relicUnlocked = relic.id;
                        result.labelEn = relic.nameEn;
                        result.labelVi = relic.nameVi;
                    }
                    else
                    {
                        result.labelEn = "Celestial Treasure";
                        result.labelVi = "Kho Báu Tinh Tú";
                        result.coinsAwarded = 150;
                        result.shardsAwarded = 3;
                    }
                }
                else if (rarity == 4)
                {
                    result.labelEn = "Star Fragment";
                    result.labelVi = "Mảnh Tinh Tú";
                    result.coinsAwarded = 35;
                    result.shardsAwarded = 1;
                }
                else
                {
                    result.labelEn = "Coastal Coins";
                    result.labelVi = "Xu Ven Biển";
                    result.coinsAwarded = Random.Range(12, 26);
                }

                Grant(result.coinsAwarded, result.shardsAwarded, 0);
                results[i] = result;
            }

            Commit();
            return results;
        }

        public bool GetWeaponUpgradeCost(
            int slot, out int coins, out int shards)
        {
            coins = 0;
            shards = 0;

            if ((uint)slot >= 2)
                return false;

            int rank = Data.upgrades[slot];

            if ((uint)rank >= MaxWeaponRank)
                return false;

            coins = WeaponCoinCosts[rank];
            shards = WeaponShardCosts[rank];
            return true;
        }

        public bool UpgradeWeapon(int slot)
        {
            if (!GetWeaponUpgradeCost(slot, out int coins, out int shards) ||
                !Spend(coins, shards))
                return false;

            Data.upgrades[slot]++;
            Commit();
            return true;
        }

        public int GetConstellationUnlockCost(int nextLevel) =>
            nextLevel >= 1 && nextLevel <= MaxConstellation
                ? ConstellationCosts[nextLevel - 1] : 0;

        public int GetConstellationCost(int heroIndex) =>
            ValidHero(heroIndex) ? GetConstellationUnlockCost(ConstellationLevel + 1) : 0;

        public bool UnlockConstellation(int heroIndex = 0)
        {
            int cost = GetConstellationCost(heroIndex);

            if (cost <= 0 || Data.soulStones < cost)
                return false;

            Data.soulStones -= cost;
            ConstellationLevel++;
            return true;
        }

        public void AddPotions(int amount)
        {
            if (amount > 0)
                Potions = AddSafe(Potions, amount);
        }

        public bool TryConsumePotion()
        {
            if (Potions <= 0) return false;
            Potions--;
            return true;
        }

        public void RecordLandmarkVisited(int index)
        {
            if ((uint)index >= LandmarkCount ||
                Data.foundLandmarks.Contains(index))
                return;

            Data.foundLandmarks.Add(index);
            Data.landmarksVisited = Data.foundLandmarks.Count;

            Commit();
        }

        private void Grant(int coins, int shards, int xp)
        {
            Data.coins = AddSafe(Data.coins, coins);
            Data.shards = AddSafe(Data.shards, shards);
            Data.xp = AddSafe(Data.xp, xp);
            Data.accountLevel = CalculateAccountLevel(Data.xp);
        }

        private bool Spend(int coins, int shards)
        {
            if (coins < 0 || shards < 0 ||
                Data.coins < coins || Data.shards < shards)
                return false;

            Data.coins -= coins;
            Data.shards -= shards;
            return true;
        }

        public void NotifyStateChanged()
        {
            Normalize(Data);

            SanctuaryAudio.SetVolume(Data.volume);
            Commit();
        }

        private void SetSaved<T>(ref T field, T value) where T : IEquatable<T>
        {
            if (field.Equals(value)) return;
            field = value;
            Commit();
        }

        private static float ClampSensitivity(float value) =>
            float.IsFinite(value) ? Mathf.Clamp(value, 0.25f, 2.5f) : 1f;

        private static float ClampShake(float value) =>
            float.IsFinite(value) ? Mathf.Clamp01(value) : 0.75f;

        private void Commit()
        {
            dirty = true;
            Save();
            OnStateChanged?.Invoke();
        }

        private void Normalize(SaveData state)
        {
            state.schemaVersion = CurrentSchemaVersion;
            state.saveVersion = CurrentSchemaVersion;

            state.coins = Mathf.Max(0, state.coins);
            state.shards = Mathf.Max(0, state.shards);
            state.potions = Mathf.Clamp(state.potions, 0, MaxPotions);
            state.cameraSensitivity = ClampSensitivity(state.cameraSensitivity);
            state.shakeStrength = ClampShake(state.shakeStrength);
            state.xp = Mathf.Max(0, state.xp);
            state.accountLevel = CalculateAccountLevel(state.xp);

            state.clears = Mathf.Max(0, Mathf.Max(state.clears, state.campaignWins));
            state.campaignWins = state.clears;

            state.bestBossDamage = Mathf.Max(0, state.bestBossDamage);
            state.bestWorldBossDamage = Mathf.Max(0, state.bestWorldBossDamage);

            state.bestBossDamage = Mathf.Max(
                state.bestBossDamage, state.bestWorldBossDamage);

            state.wishes = Mathf.Max(0, state.wishes);
            state.pityCount = Mathf.Clamp(state.pityCount, 0, 9);
            SyncPartyFields(state);

            state.qualityPreset = Mathf.Clamp(state.qualityPreset, 0, 3);

            state.volume = float.IsFinite(state.volume)
                ? Mathf.Clamp01(state.volume)
                : 0.8f;

            state.weatherIndex = Mathf.Max(0, state.weatherIndex);

            state.timeOfDay = float.IsFinite(state.timeOfDay)
                ? Mathf.Clamp(state.timeOfDay, 0f, 24f)
                : 12f;

            if ((uint)state.selectedMode > (uint)GameModeType.DailyTrial)
                state.selectedMode = GameModeType.Campaign;

            state.selectedChapter = Mathf.Clamp(
                state.selectedChapter, 1, ChapterCount);

            state.selectedStage = Mathf.Clamp(
                state.selectedStage, 1, StagesPerChapter);

            if (!ValidDifficulty(state.selectedDifficulty))
                state.selectedDifficulty = StageDifficulty.Normal;

            if (!ValidStage(state.campaignRunChapter, state.campaignRunStage) ||
                !ValidDifficulty(state.campaignRunDifficulty))
            {
                state.campaignRunActive = false;
                state.campaignRunChapter = state.selectedChapter;
                state.campaignRunStage = state.selectedStage;
                state.campaignRunDifficulty = state.selectedDifficulty;
            }

            if (state.campaignRewardClaimed ||
                state.selectedMode != GameModeType.Campaign)
                state.campaignRunActive = false;

            Array.Resize(ref state.stageStars, StageRatingCount);

            for (int i = 0; i < StageRatingCount; i++)
            {
                state.stageStars[i] = Mathf.Clamp(
                    state.stageStars[i], 0, MaxStageStars);
            }

            state.dailyBossAttempts = Mathf.Clamp(
                state.dailyBossAttempts, 0, MaxDailyBossAttempts);

            state.bossDefeatedCount = Mathf.Max(0, state.bossDefeatedCount);
            state.worldBossTier = Mathf.Clamp(
                state.worldBossTier, 1, MaxWorldBossTier);

            if (state.selectedMode != GameModeType.WorldBoss ||
                state.dailyBossAttempts == 0)
                state.worldBossRunActive = false;

            state.towerFloor = Mathf.Clamp(state.towerFloor, 1, MaxTowerFloor);
            state.towerBestFloor = Mathf.Clamp(
                state.towerBestFloor, 0, MaxTowerFloor);

            if (state.towerCompleted || state.towerBestFloor == MaxTowerFloor)
            {
                state.towerFloor = MaxTowerFloor;
                state.towerBestFloor = MaxTowerFloor;
                state.towerCompleted = true;
            }
            else
            {
                state.towerBestFloor = Mathf.Max(
                    state.towerBestFloor, state.towerFloor - 1);

                state.towerFloor = Mathf.Min(
                    MaxTowerFloor, state.towerBestFloor + 1);
            }

            state.arenaRating = Mathf.Max(0, state.arenaRating);
            state.arenaWins = Mathf.Max(0, state.arenaWins);
            state.arenaLosses = Mathf.Max(0, state.arenaLosses);

            state.arenaTier =
                ArenaTierNamesVi[CalculateArenaTierIndex(state.arenaRating)];

            state.runeDust = Mathf.Max(0, state.runeDust);
            state.soulStones = Mathf.Max(0, state.soulStones);

            state.dailyTrialClears = Mathf.Clamp(
                state.dailyTrialClears, 0, MaxDailyTrialClears);

            if (!IsValidUtcDay(state.lastDailyResetUtc))
                state.lastDailyResetUtc = 0;

            Array.Resize(ref state.upgrades, 2);
            Array.Resize(ref state.constellations, ProgressSlotCount);

            for (int i = 0; i < state.upgrades.Length; i++)
                state.upgrades[i] = Mathf.Clamp(state.upgrades[i], 0, MaxWeaponRank);

            state.constellationLevel = Mathf.Clamp(state.constellationLevel, 0, MaxConstellation);
            state.constellations[0] = state.constellationLevel;

            NormalizeEquipment(state);
            NormalizeRunes(state);
            NormalizeHeroes(state);
            NormalizeCollections(state);
        }

        private static bool IsValidUtcDay(int value)
        {
            int year = value / 10000;
            int month = value / 100 % 100;
            int day = value % 100;

            return year >= 1 && year <= 9999 &&
                month >= 1 && month <= 12 &&
                day >= 1 && day <= DateTime.DaysInMonth(year, month);
        }

        private static void NormalizeEquipment(SaveData state)
        {
            Array.Resize(ref state.equipment, EquipmentSlotCount);

            for (int i = 0; i < EquipmentSlotCount; i++)
            {
                EquipmentData item = state.equipment[i] ??=
                    new EquipmentData((EquipmentSlot)i);

                item.slot = (EquipmentSlot)i;

                item.rarity = (ItemRarity)Mathf.Clamp(
                    (int)item.rarity, 0, (int)ItemRarity.Legendary);

                item.enhanceLevel = Mathf.Clamp(
                    item.enhanceLevel, 0, MaxEquipmentLevel);
            }
        }

        private static void NormalizeRunes(SaveData state)
        {
            Array.Resize(ref state.runes, RuneSocketCount);

            for (int i = 0; i < RuneSocketCount; i++)
            {
                RuneData rune = state.runes[i] ??=
                    new RuneData((RuneStat)i);

                rune.stat = (RuneStat)i;
                rune.level = Mathf.Clamp(rune.level, 1, MaxRuneLevel);
            }
        }

        private static void NormalizeHeroes(SaveData state)
        {
            Array.Resize(ref state.heroes, ProgressSlotCount);

            for (int i = 0; i < ProgressSlotCount; i++)
            {
                HeroProgressData hero = state.heroes[i] ??=
                    new HeroProgressData();

                hero.level = Mathf.Clamp(hero.level, 1, MaxHeroLevel);
                hero.stars = Mathf.Clamp(hero.stars, 1, MaxHeroStars);

                Array.Resize(ref hero.skillLevels, HeroSkillCount);

                for (int j = 0; j < HeroSkillCount; j++)
                {
                    hero.skillLevels[j] = Mathf.Clamp(
                        hero.skillLevels[j], 1, MaxSkillLevel);
                }
            }
        }

        private void NormalizeCollections(SaveData state)
        {
            state.ownedRelics ??= new List<string>();
            state.claimedQuests ??= new List<string>();
            state.foundLandmarks ??= new List<int>();

            var relics = new HashSet<string>(StringComparer.Ordinal);
            var quests = new HashSet<string>(StringComparer.Ordinal);
            var landmarks = new HashSet<int>();

            state.ownedRelics.RemoveAll(id => string.IsNullOrEmpty(id) || !relics.Add(id));

            state.claimedQuests.RemoveAll(id =>
                string.IsNullOrEmpty(id) ||
                !quests.Add(id) ||
                !Array.Exists(Commissions, q => q.id == id));

            state.foundLandmarks.RemoveAll(index =>
                (uint)index >= LandmarkCount || !landmarks.Add(index));

            state.completed = state.claimedQuests.Count;
            state.landmarksVisited = state.foundLandmarks.Count;
        }

        [Serializable]
        private sealed class SaveHeader
        {
            public int schemaVersion;
            public int saveVersion;
            public int coins = int.MinValue;
            public int shards = int.MinValue;
        }

        private enum ReadStatus
        {
            Missing,
            Valid,
            Invalid,
            UnsupportedVersion,
            Unavailable
        }

        private static void MigrateLegacy(SaveData state, string json)
        {
            // WHY: The main character occupied slot 2 before schema 3. Preserve progress before resizing.
            const int legacyHero = 2;
            state.selectedHeroIndex = 0;
            if (state.heroes != null && state.heroes.Length > legacyHero && state.heroes[legacyHero] != null)
                state.heroes[0] = state.heroes[legacyHero];
            if (state.constellations != null && state.constellations.Length > legacyHero)
                state.constellations[0] = state.constellations[legacyHero];
            SyncPartyFields(state);

            state.campaignWins = Mathf.Max(state.campaignWins, state.clears);
            state.clears = state.campaignWins;

            if (state.campaignWins > 0 &&
                !json.Contains("\"stageStars\""))
            {
                state.stageStars = new int[StageRatingCount];
                state.stageStars[0] = 1;
            }

            if (!json.Contains("\"bestWorldBossDamage\""))
                state.bestWorldBossDamage = Mathf.Max(0, state.bestBossDamage);

            state.schemaVersion = CurrentSchemaVersion;
            state.saveVersion = CurrentSchemaVersion;
        }

        private ReadStatus TryRead(
            string path, out SaveData state, out bool migrated)
        {
            state = null;
            migrated = false;

            try
            {
                var info = new FileInfo(path);

                if (!info.Exists)
                    return ReadStatus.Missing;

                if (info.Length < 2 || info.Length > MaxSaveBytes)
                    return ReadStatus.Invalid;

                string json = File.ReadAllText(path, SaveEncoding).Trim();

                if (json.Length < 2 || json[0] != '{' || json[^1] != '}')
                    return ReadStatus.Invalid;

                var header = new SaveHeader();
                JsonUtility.FromJsonOverwrite(json, header);

                if (header.schemaVersion > CurrentSchemaVersion ||
                    header.saveVersion > CurrentSchemaVersion)
                    return ReadStatus.UnsupportedVersion;

                if (header.schemaVersion < 0 || header.saveVersion < 0 ||
                    header.coins == int.MinValue || header.shards == int.MinValue)
                    return ReadStatus.Invalid;

                var loaded = new SaveData();
                JsonUtility.FromJsonOverwrite(json, loaded);

                migrated = header.schemaVersion < CurrentSchemaVersion;

                if (header.schemaVersion < 3)
                    MigrateLegacy(loaded, json);

                if (migrated && loaded.constellations != null && loaded.constellations.Length > 0)
                    loaded.constellationLevel = loaded.constellations[0];

                Normalize(loaded);
                state = loaded;

                return ReadStatus.Valid;
            }
            catch (Exception ex) when (
                ex is FileNotFoundException ||
                ex is DirectoryNotFoundException)
            {
                return ReadStatus.Missing;
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is NotSupportedException)
            {
                Debug.LogWarning($"Could not access sanctuary save: {ex.Message}");
                return ReadStatus.Unavailable;
            }
            catch (Exception ex) when (
                ex is ArgumentException ||
                ex is FormatException ||
                ex is OverflowException)
            {
                Debug.LogWarning($"Invalid sanctuary save: {ex.Message}");
                return ReadStatus.Invalid;
            }
        }

        public void Load()
        {
            BattleSummary = default;
            // WHY: Captures need the starting quest and must never migrate or overwrite a player's save.
            if (SanctuaryPlaytestCapture.Requested)
            {
                saveReadOnly = true;
                Data = new SaveData();
                Normalize(Data);
                ApplyDailyReset(Data);
                SanctuaryAudio.SetVolume(Data.volume);
                if (initialized) OnStateChanged?.Invoke();
                return;
            }

            string path = SavePath;
            string legacy = LegacySavePath;

            string[] candidates =
            {
                path,
                path + ".tmp",
                path + ".bak",
                legacy,
                legacy + ".tmp",
                legacy + ".bak"
            };

            SaveData loaded = null;
            bool requiresSave = false;
            bool foundInvalid = false;
            bool unavailable = false;
            bool unsupported = false;

            preserveBackup = false;
            saveReadOnly = false;

            for (int i = 0; i < candidates.Length; i++)
            {
                ReadStatus status = TryRead(
                    candidates[i], out SaveData candidate, out bool migrated);

                if (status == ReadStatus.Valid)
                {
                    loaded = candidate;
                    requiresSave = i != 0 || migrated;
                    preserveBackup = i != 0;
                    break;
                }

                if (status == ReadStatus.UnsupportedVersion)
                {
                    unsupported = true;
                    break;
                }

                if (status == ReadStatus.Unavailable)
                {
                    unavailable = true;

                    if (i == 0)
                        break;
                }

                if (status == ReadStatus.Invalid)
                    foundInvalid = true;
            }

            if (unsupported || (loaded == null && (unavailable || foundInvalid)))
            {
                saveReadOnly = true;
                dirty = false;

                if (!initialized)
                {
                    Data = new SaveData();
                    Normalize(Data);
                    ApplyDailyReset(Data);
                }

                Debug.LogError(unsupported
                    ? "A newer sanctuary save was detected. Saving is disabled."
                    : "Sanctuary progress could not be recovered. Existing files were preserved.");
            }
            else
            {
                Data = loaded ?? new SaveData();

                Normalize(Data);

                bool reset = ApplyDailyReset(Data);
                dirty = requiresSave || loaded == null || reset;

                if (dirty)
                    Save();
            }

            SanctuaryAudio.SetVolume(Data.volume);

            if (initialized)
                OnStateChanged?.Invoke();
        }

        public bool Save()
        {
            if (saveReadOnly || saving)
                return false;

            saving = true;
            dirty = true;

            try
            {
                Normalize(Data);
                ApplyDailyReset(Data);

                string directory = Application.persistentDataPath;

                if (string.IsNullOrWhiteSpace(directory))
                {
                    Debug.LogError("Persistent storage is unavailable.");
                    return false;
                }

                Directory.CreateDirectory(directory);

                string path = SavePath;
                string temp = path + ".tmp";
                string backup = path + ".bak";
                string staging = path + ".writing";

                string json = JsonUtility.ToJson(Data, true);
                byte[] bytes = SaveEncoding.GetBytes(json);

                if (bytes.LongLength > MaxSaveBytes)
                {
                    Debug.LogError("Sanctuary save exceeds the allowed size.");
                    return false;
                }

                using (var stream = new FileStream(
                    staging,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    FileOptions.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(temp))
                {
                    File.Replace(staging, temp, null);
                }
                else
                {
                    File.Move(staging, temp);
                }

                if (File.Exists(path))
                {
                    File.Replace(temp, path, preserveBackup ? null : backup);
                }
                else
                {
                    File.Move(temp, path);
                }

                preserveBackup = false;
                dirty = false;
                return true;
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is NotSupportedException ||
                ex is ArgumentException ||
                ex is System.Security.SecurityException)
            {
                Debug.LogError($"Could not save sanctuary progress: {ex.Message}");
                return false;
            }
            finally
            {
                saving = false;
            }
        }
    }
}
