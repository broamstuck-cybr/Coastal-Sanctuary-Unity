using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CoastalSanctuary.Runtime
{
    public enum HeroRole { Melee = 0, Ranged = 1 }

    [Serializable]
    public class SaveData
    {
        public int coins = 180;
        public int shards = 6;
        public int xp;
        public int clears;
        public int completed;
        public int[] upgrades = new int[2];
        public int[] constellations = new int[6];
        public List<string> ownedRelics = new();
        public List<string> claimedQuests = new();
        public List<int> foundLandmarks = new();
        public int wishes;
        public int pityCount;
        public int selectedMeleeIndex = 2;
        public int selectedRangedIndex = 0;
        public int activeSlot;
        public bool vietnamese = true;
        public bool freeLookCamera = true;
        public int qualityPreset = 2;
        public float volume = 0.8f;
        public bool reducedMotion;
        public bool campaignRewardClaimed;
        public int saveVersion = 1;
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
        public string weaponEn, weaponVi;
        public string titleEn, titleVi;
        public string passiveNameEn, passiveNameVi;
        public string passiveDescEn, passiveDescVi;
        public string quoteEn, quoteVi;
        public string[] storiesVi, storiesEn;
        public string[] constellationNamesVi, constellationNamesEn;
        public int baseHp, baseAtk, baseDef;
        public float baseCrit, baseCritDmg;
    }

    public struct HeroStats
    {
        public int hp, atk, def, critRate, critDmg, energy, constCount;
        public string relicLabel;
    }

    [Serializable]
    public class CommissionDef
    {
        public string id, titleEn, titleVi, descEn, descVi;
        public int goal, coins, shards, xp;

        public CommissionDef(string id, string titleEn, string titleVi,
            string descEn, string descVi, int goal, int coins, int shards, int xp)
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

        public ShopItemDef(string id, string nameEn, string nameVi,
            string descEn, string descVi, int costCoins, int costShards,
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
        public const int HeroCount = 6;
        public const int LandmarkCount = 8;
        public const int CafeLandmarkIndex = 2;
        public const int MaxWeaponRank = 5;
        public const int MaxConstellation = 6;
        public const int MaxARLevel = 60;

        public static SanctuaryGameState Instance { get; private set; }
        public event Action OnStateChanged;

        public SaveData Data { get; private set; } = new();
        public SaveData data => Data;
        public HeroMeta[] Heroes { get; } = CreateHeroes();
        public CommissionDef[] Commissions { get; } = CreateCommissions();
        public ShopItemDef[] ShopItems { get; } = CreateShopItems();

        public string SavePath => Path.Combine(
            Application.persistentDataPath, "coastal_sanctuary_save.json");

        private static readonly int[] WeaponCoinCosts = { 60, 110, 180, 280, 420 };
        private static readonly int[] WeaponShardCosts = { 1, 2, 3, 4, 6 };
        private static readonly int[] ConstellationCosts = { 2, 3, 4, 5, 6, 8 };

        private bool initialized;
        private bool dirty;
        private bool preserveBackup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent != null)
                transform.SetParent(null);

            DontDestroyOnLoad(gameObject);
            Load();
            initialized = true;
            AudioListener.volume = Data.volume;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && initialized && Instance == this)
                Save();
        }

        private void OnApplicationQuit()
        {
            if (initialized && Instance == this)
                Save();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (initialized && dirty) Save();
            Instance = null;
        }

        private static HeroMeta[] CreateHeroes() => new[]
        {
            new HeroMeta
            {
                index = 0, id = "traveler", name = "Traveler",
                rarity = 4, role = HeroRole.Melee,
                elementEn = "Hydro", elementVi = "Thủy Triều",
                elementColor = new Color32(66, 176, 239, 255),
                weaponEn = "Runeblade", weaponVi = "Kiếm Phù Văn",
                titleEn = "Wanderer of the Tides", titleVi = "Lữ Khách Thủy Triều",
                passiveNameEn = "Returning Tide", passiveNameVi = "Triều Dâng",
                passiveDescEn = "Increases maximum HP by 12%.",
                passiveDescVi = "Tăng 12% HP tối đa.",
                quoteEn = "Every shore holds another beginning.",
                quoteVi = "Mỗi bờ biển đều mở ra một hành trình mới.",
                storiesEn = new[]
                {
                    "A broken compass brought Traveler to the sanctuary.",
                    "The runes on their blade awaken beneath the waves.",
                    "Somewhere beyond the horizon, an old promise waits."
                },
                storiesVi = new[]
                {
                    "Chiếc la bàn hỏng đã đưa Traveler đến vùng biển này.",
                    "Phù văn trên lưỡi kiếm thức tỉnh dưới làn sóng.",
                    "Bên kia chân trời vẫn còn một lời hẹn năm xưa."
                },
                constellationNamesEn = new[]
                {
                    "First Wave", "Sea Glass", "Quiet Current",
                    "Moonlit Reef", "Deepwater Oath", "Endless Horizon"
                },
                constellationNamesVi = new[]
                {
                    "Sóng Đầu Mùa", "Thủy Tinh Biển", "Dòng Chảy Lặng",
                    "Rạn San Hô Trăng", "Lời Thề Biển Sâu", "Chân Trời Vô Tận"
                },
                baseHp = 1120, baseAtk = 76, baseDef = 68,
                baseCrit = 5f, baseCritDmg = 50f
            },
            new HeroMeta
            {
                index = 1, id = "yuna", name = "Yuna",
                rarity = 4, role = HeroRole.Melee,
                elementEn = "Pyro", elementVi = "Hỏa Đăng",
                elementColor = new Color32(249, 103, 64, 255),
                weaponEn = "Runeblade", weaponVi = "Kiếm Phù Văn",
                titleEn = "Keeper of the Flame", titleVi = "Người Giữ Lửa",
                passiveNameEn = "Ember Heart", passiveNameVi = "Trái Tim Rực Lửa",
                passiveDescEn = "Increases attack by 10%.",
                passiveDescVi = "Tăng 10% tấn công.",
                quoteEn = "A little spark can guide an entire fleet home.",
                quoteVi = "Một đốm lửa nhỏ cũng có thể dẫn cả đoàn thuyền về nhà.",
                storiesEn = new[]
                {
                    "Yuna grew up tending the lanterns along the harbor.",
                    "Her first sword was forged from a lighthouse bell.",
                    "She still lights a lantern for every ship lost at sea."
                },
                storiesVi = new[]
                {
                    "Yuna lớn lên bên những ngọn đèn dọc bến cảng.",
                    "Thanh kiếm đầu tiên của cô được rèn từ chuông hải đăng.",
                    "Cô vẫn thắp đèn cho từng con thuyền mất tích ngoài khơi."
                },
                constellationNamesEn = new[]
                {
                    "Kindling", "Crimson Wick", "Dancing Sparks",
                    "Golden Hearth", "Beacon of Dawn", "Undying Flame"
                },
                constellationNamesVi = new[]
                {
                    "Mồi Lửa", "Bấc Đèn Đỏ", "Tàn Lửa Nhảy Múa",
                    "Bếp Lửa Vàng", "Đèn Hiệu Bình Minh", "Lửa Bất Diệt"
                },
                baseHp = 980, baseAtk = 89, baseDef = 57,
                baseCrit = 8f, baseCritDmg = 55f
            },
            new HeroMeta
            {
                index = 2, id = "roxie", name = "Roxie",
                rarity = 5, role = HeroRole.Melee,
                elementEn = "Astral", elementVi = "Tinh Tú",
                elementColor = new Color32(185, 145, 255, 255),
                weaponEn = "Celestial Spear", weaponVi = "Thương Thiên Nghi",
                titleEn = "Sovereign of Starlight", titleVi = "Chủ Nhân Ánh Sao",
                passiveNameEn = "Astral Resonance", passiveNameVi = "Cộng Hưởng Tinh Tú",
                passiveDescEn = "Increases critical rate by 8 percentage points.",
                passiveDescVi = "Tăng 8 điểm phần trăm tỷ lệ bạo kích.",
                quoteEn = "The stars remember every path we choose.",
                quoteVi = "Những vì sao luôn nhớ con đường ta đã chọn.",
                storiesEn = new[]
                {
                    "Roxie appeared when a silver star fell into the bay.",
                    "Her spear follows the hidden movements of the heavens.",
                    "She guards the sanctuary against the silence beyond the rift."
                },
                storiesVi = new[]
                {
                    "Roxie xuất hiện khi một ngôi sao bạc rơi xuống vịnh.",
                    "Mũi thương của cô chuyển động theo quỹ đạo bí ẩn của bầu trời.",
                    "Cô bảo vệ thánh địa trước khoảng lặng bên kia khe nứt."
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
                baseCrit = 10f, baseCritDmg = 65f
            },
            new HeroMeta
            {
                index = 3, id = "mira", name = "Mira",
                rarity = 4, role = HeroRole.Ranged,
                elementEn = "Cryo", elementVi = "Băng Lam",
                elementColor = new Color32(126, 221, 245, 255),
                weaponEn = "Starfall Bow", weaponVi = "Cung Thiên Tinh",
                titleEn = "Archer of the Frost", titleVi = "Cung Thủ Sương Lam",
                passiveNameEn = "Clear Winter", passiveNameVi = "Đông Trong Trẻo",
                passiveDescEn = "Increases critical damage by 20 percentage points.",
                passiveDescVi = "Tăng 20 điểm phần trăm sát thương bạo kích.",
                quoteEn = "Listen closely. Even the snow has a song.",
                quoteVi = "Lắng nghe nhé. Tuyết cũng có bài ca của riêng mình.",
                storiesEn = new[]
                {
                    "Mira learned archery on the frozen northern cliffs.",
                    "She crossed the sea following a flock of white birds.",
                    "Her arrows carry the stillness of a winter morning."
                },
                storiesVi = new[]
                {
                    "Mira học bắn cung trên vách đá băng giá phương Bắc.",
                    "Cô vượt biển theo một đàn chim trắng.",
                    "Mũi tên của cô mang theo sự tĩnh lặng của buổi sớm mùa đông."
                },
                constellationNamesEn = new[]
                {
                    "First Snow", "Frozen Feather", "Glass Arrow",
                    "Silent Glacier", "Winter Moon", "Everlasting Frost"
                },
                constellationNamesVi = new[]
                {
                    "Tuyết Đầu Mùa", "Lông Vũ Băng", "Mũi Tên Pha Lê",
                    "Sông Băng Tĩnh Lặng", "Trăng Đông", "Băng Giá Vĩnh Hằng"
                },
                baseHp = 900, baseAtk = 87, baseDef = 49,
                baseCrit = 9f, baseCritDmg = 60f
            },
            new HeroMeta
            {
                index = 4, id = "orla", name = "Orla",
                rarity = 4, role = HeroRole.Ranged,
                elementEn = "Electro", elementVi = "Tinh Lôi",
                elementColor = new Color32(176, 116, 242, 255),
                weaponEn = "Starfall Bow", weaponVi = "Cung Thiên Tinh",
                titleEn = "Storm Chaser", titleVi = "Người Đuổi Bão",
                passiveNameEn = "Charged String", passiveNameVi = "Dây Cung Tích Điện",
                passiveDescEn = "Increases energy recharge by 25 percentage points.",
                passiveDescVi = "Tăng 25 điểm phần trăm hiệu quả nạp năng lượng.",
                quoteEn = "Thunder is just the sky cheering us on!",
                quoteVi = "Tiếng sấm là bầu trời đang cổ vũ chúng ta đấy!",
                storiesEn = new[]
                {
                    "Orla built a weather vane from a shipwreck.",
                    "A bolt of lightning once struck her bow during a storm.",
                    "She now charts the thunderstorms gathering above the islands."
                },
                storiesVi = new[]
                {
                    "Orla làm chiếc chong chóng đo gió từ xác một con tàu.",
                    "Một tia sét từng đánh trúng cây cung của cô giữa cơn bão.",
                    "Giờ cô vẽ bản đồ những trận giông trên quần đảo."
                },
                constellationNamesEn = new[]
                {
                    "Static Spark", "Storm Signal", "Violet Bolt",
                    "Thundercloud", "Tempest Eye", "Skybreaker"
                },
                constellationNamesVi = new[]
                {
                    "Tia Điện Nhỏ", "Tín Hiệu Bão", "Sét Tím",
                    "Mây Giông", "Mắt Bão", "Xé Tan Bầu Trời"
                },
                baseHp = 940, baseAtk = 91, baseDef = 51,
                baseCrit = 7f, baseCritDmg = 55f
            },
            new HeroMeta
            {
                index = 5, id = "lyra", name = "Lyra",
                rarity = 5, role = HeroRole.Ranged,
                elementEn = "Dendro", elementVi = "Nguyệt Ngọc",
                elementColor = new Color32(129, 211, 122, 255),
                weaponEn = "Starfall Bow", weaponVi = "Cung Thiên Tinh",
                titleEn = "Guardian of the Moon Grove", titleVi = "Hộ Vệ Rừng Trăng",
                passiveNameEn = "Jade Bloom", passiveNameVi = "Ngọc Nở Hoa",
                passiveDescEn = "Increases maximum HP and attack by 8%.",
                passiveDescVi = "Tăng 8% HP tối đa và tấn công.",
                quoteEn = "Let the moonlight show you where life begins.",
                quoteVi = "Hãy để ánh trăng dẫn bạn đến nơi sự sống bắt đầu.",
                storiesEn = new[]
                {
                    "Lyra was raised beneath the oldest tree on the island.",
                    "Her bow grew from a branch touched by moonlight.",
                    "Every seed she plants preserves a memory of the forest."
                },
                storiesVi = new[]
                {
                    "Lyra lớn lên dưới tán cây cổ thụ lâu đời nhất trên đảo.",
                    "Cây cung của cô mọc từ một nhành cây đón ánh trăng.",
                    "Mỗi hạt giống cô gieo đều lưu giữ một ký ức của khu rừng."
                },
                constellationNamesEn = new[]
                {
                    "Jade Seed", "Silver Leaf", "Moonlit Blossom",
                    "Ancient Roots", "Emerald Canopy", "Garden of Eternity"
                },
                constellationNamesVi = new[]
                {
                    "Hạt Ngọc", "Lá Bạc", "Hoa Dưới Trăng",
                    "Rễ Cổ Thụ", "Tán Cây Ngọc Bích", "Khu Vườn Vĩnh Cửu"
                },
                baseHp = 1100, baseAtk = 101, baseDef = 63,
                baseCrit = 12f, baseCritDmg = 70f
            }
        };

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
                "Clear the campaign once.", "Hoàn thành chiến dịch lần đầu.", 1, 180, 3, 200),
            new CommissionDef("exploreAll", "Coastal Cartographer", "Nhà Vẽ Bản Đồ",
                "Discover every landmark.", "Khám phá mọi địa danh.", LandmarkCount, 240, 4, 300),
            new CommissionDef("starCollection", "Gathering Stars", "Thu Thập Ánh Sao",
                "Make 10 wishes.", "Cầu nguyện 10 lần.", 10, 150, 3, 180),
            new CommissionDef("masterForge", "Master Blacksmith", "Bậc Thầy Rèn",
                "Upgrade a weapon to +5.", "Nâng một vũ khí lên +5.", 5, 300, 5, 350)
        };

        private static ShopItemDef[] CreateShopItems() => new[]
        {
            new ShopItemDef("tidePearl", "Tide Pearl", "Ngọc Thủy Triều",
                "+120 HP for all heroes.", "+120 HP cho mọi nhân vật.", 140, 0, true, 0, 120),
            new ShopItemDef("emberSeal", "Ember Seal", "Ấn Hỏa Đăng",
                "+12 ATK for all heroes.", "+12 tấn công cho mọi nhân vật.", 180, 1, true, 12),
            new ShopItemDef("astralCrown", "Astral Crown", "Vương Miện Tinh Tú",
                "+24 ATK and +180 HP.", "+24 tấn công và +180 HP.", 420, 5, true, 24, 180),
            new ShopItemDef("frostFeather", "Frost Feather", "Lông Vũ Băng",
                "+9 ATK and +90 HP.", "+9 tấn công và +90 HP.", 190, 1, true, 9, 90),
            new ShopItemDef("stormCore", "Storm Core", "Lõi Tinh Lôi",
                "+18 ATK for all heroes.", "+18 tấn công cho mọi nhân vật.", 260, 2, true, 18),
            new ShopItemDef("moonJade", "Moon Jade", "Nguyệt Ngọc",
                "+15 ATK and +250 HP.", "+15 tấn công và +250 HP.", 360, 4, true, 15, 250),
            new ShopItemDef("starShard", "Star Shard", "Mảnh Sao",
                "Obtain 1 star shard.", "Nhận 1 mảnh sao.", 75, 0, false),
            new ShopItemDef("adventureJournal", "Adventure Journal", "Nhật Ký Phiêu Lưu",
                "Gain 100 adventure XP.", "Nhận 100 kinh nghiệm phiêu lưu.", 120, 0, false)
        };

        public int GetARLevel()
        {
            int level = 1;
            int remaining = Data.xp;
            while (level < MaxARLevel)
            {
                int required = 100 + (level - 1) * 50;
                if (remaining < required) break;
                remaining -= required;
                level++;
            }
            return level;
        }

        public int GetActiveHeroIndex() =>
            Data.activeSlot == 1 ? Data.selectedRangedIndex : Data.selectedMeleeIndex;

        public HeroMeta GetActiveHero() => Heroes[GetActiveHeroIndex()];

        public bool SelectHero(int heroIndex)
        {
            if ((uint)heroIndex >= HeroCount) return false;
            HeroRole role = Heroes[heroIndex].role;
            if (role == HeroRole.Melee) Data.selectedMeleeIndex = heroIndex;
            else Data.selectedRangedIndex = heroIndex;
            Data.activeSlot = (int)role;
            Commit();
            return true;
        }

        public bool SetActiveSlot(int slot)
        {
            if ((uint)slot >= 2) return false;
            if (Data.activeSlot == slot) return true;
            Data.activeSlot = slot;
            Commit();
            return true;
        }

        public HeroStats GetHeroStats(int heroIndex)
        {
            if ((uint)heroIndex >= HeroCount)
                throw new ArgumentOutOfRangeException(nameof(heroIndex));

            HeroMeta hero = Heroes[heroIndex];
            int rank = Data.upgrades[(int)hero.role];
            int stars = Data.constellations[heroIndex];
            int level = GetARLevel() - 1;
            float growth = 1f + level * 0.035f + stars * 0.05f;
            int relicAtk = 0, relicHp = 0;
            var labels = new List<string>();

            foreach (ShopItemDef item in ShopItems)
            {
                if (!item.isRelic || !Data.ownedRelics.Contains(item.id)) continue;
                relicAtk += item.atkBonus;
                relicHp += item.hpBonus;
                labels.Add(Data.vietnamese ? item.nameVi : item.nameEn);
            }

            float hp = hero.baseHp * growth + relicHp;
            float atk = hero.baseAtk * (growth + rank * 0.15f) + relicAtk;
            if (heroIndex == 0) hp *= 1.12f;
            if (heroIndex == 1) atk *= 1.10f;
            if (heroIndex == 5) { hp *= 1.08f; atk *= 1.08f; }

            return new HeroStats
            {
                hp = Mathf.RoundToInt(hp),
                atk = Mathf.RoundToInt(atk),
                def = Mathf.RoundToInt(hero.baseDef * growth),
                critRate = Mathf.Clamp(Mathf.RoundToInt(hero.baseCrit) + stars * 2
                    + (heroIndex == 2 ? 8 : 0), 0, 100),
                critDmg = Mathf.RoundToInt(hero.baseCritDmg) + stars * 5
                    + (heroIndex == 3 ? 20 : 0),
                energy = 100 + stars * 5 + (heroIndex == 4 ? 25 : 0),
                constCount = stars,
                relicLabel = labels.Count > 0 ? string.Join(", ", labels)
                    : Data.vietnamese ? "Chưa có di vật" : "No relics"
            };
        }

        public int GetCommissionProgress(string id)
        {
            CommissionDef quest = Array.Find(Commissions, q => q.id == id);
            if (quest == null) return 0;

            int progress = id switch
            {
                "explore3" or "exploreAll" => Data.foundLandmarks.Count,
                "visitCafe" => Data.foundLandmarks.Contains(CafeLandmarkIndex) ? 1 : 0,
                "forgeRank" or "masterForge" => Mathf.Max(Data.upgrades[0], Data.upgrades[1]),
                "ownRelic" => Data.ownedRelics.Count,
                "tryWish" or "starCollection" => Data.wishes,
                "riftClear" => Data.clears,
                _ => 0
            };
            return Mathf.Clamp(progress, 0, quest.goal);
        }

        public bool IsCommissionClaimed(string id) => Data.claimedQuests.Contains(id);

        public bool ClaimCommission(string id)
        {
            CommissionDef quest = Array.Find(Commissions, q => q.id == id);
            if (quest == null || IsCommissionClaimed(id) ||
                GetCommissionProgress(id) < quest.goal) return false;

            Data.claimedQuests.Add(id);
            Data.completed = Data.claimedQuests.Count;
            Grant(quest.coins, quest.shards, quest.xp);
            Commit();
            return true;
        }

        public bool BuyItem(string id)
        {
            ShopItemDef item = Array.Find(ShopItems, i => i.id == id);
            if (item == null || (item.isRelic && Data.ownedRelics.Contains(id)))
                return false;
            if (id == "starShard" && Data.shards == int.MaxValue) return false;
            if (id == "adventureJournal" && GetARLevel() >= MaxARLevel) return false;
            if (!Spend(item.costCoins, item.costShards)) return false;

            if (item.isRelic) Data.ownedRelics.Add(id);
            else if (id == "starShard") Grant(0, 1, 0);
            else Grant(0, 0, 100);
            Commit();
            return true;
        }

        public WishResult[] PerformWish(int count)
        {
            if (count != 1 && count != 10) return Array.Empty<WishResult>();
            int shards = count == 10 ? 8 : Data.shards > 0 ? 1 : 0;
            int coins = count == 1 && shards == 0 ? 60 : 0;
            if (!Spend(coins, shards)) return Array.Empty<WishResult>();

            var results = new WishResult[count];
            for (int i = 0; i < count; i++)
            {
                float roll = Random.value;
                int rarity = Data.pityCount >= 9 || roll < 0.06f ? 5 : roll < 0.30f ? 4 : 3;
                Data.pityCount = rarity == 5 ? 0 : Data.pityCount + 1;
                Data.wishes = AddSafe(Data.wishes, 1);

                var result = new WishResult { rarity = rarity };
                if (rarity == 5)
                {
                    ShopItemDef relic = null;
                    int available = 0;
                    foreach (ShopItemDef item in ShopItems)
                    {
                        if (!item.isRelic || Data.ownedRelics.Contains(item.id)) continue;
                        if (Random.Range(0, ++available) == 0) relic = item;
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

        public bool GetWeaponUpgradeCost(int slot, out int coins, out int shards)
        {
            coins = shards = 0;
            if ((uint)slot >= 2) return false;
            int rank = Data.upgrades[slot];
            if ((uint)rank >= MaxWeaponRank) return false;
            coins = WeaponCoinCosts[rank];
            shards = WeaponShardCosts[rank];
            return true;
        }

        public bool UpgradeWeapon(int slot)
        {
            if (!GetWeaponUpgradeCost(slot, out int coins, out int shards) ||
                !Spend(coins, shards)) return false;
            Data.upgrades[slot]++;
            Commit();
            return true;
        }

        public int GetConstellationCost(int heroIndex)
        {
            if ((uint)heroIndex >= HeroCount) return 0;
            int rank = Data.constellations[heroIndex];
            return (uint)rank < MaxConstellation ? ConstellationCosts[rank] : 0;
        }

        public bool UnlockConstellation(int heroIndex)
        {
            int cost = GetConstellationCost(heroIndex);
            if (cost == 0 || !Spend(0, cost)) return false;
            Data.constellations[heroIndex]++;
            Commit();
            return true;
        }

        public void BeginCampaignRun()
        {
            if (!Data.campaignRewardClaimed) return;
            Data.campaignRewardClaimed = false;
            Commit();
        }

        public void RecordCampaignVictory(int coins = 150, int shards = 4, int xp = 250)
        {
            if (Data.campaignRewardClaimed || coins < 0 || shards < 0 || xp < 0) return;
            Data.campaignRewardClaimed = true;
            Data.clears = AddSafe(Data.clears, 1);
            Grant(coins, shards, xp);
            Commit();
        }

        public void RecordLandmarkVisited(int index)
        {
            if ((uint)index >= LandmarkCount || Data.foundLandmarks.Contains(index)) return;
            Data.foundLandmarks.Add(index);
            Commit();
        }

        private static int AddSafe(int value, int amount) =>
            (int)Math.Min(int.MaxValue, (long)value + amount);

        private void Grant(int coins, int shards, int xp)
        {
            Data.coins = AddSafe(Data.coins, coins);
            Data.shards = AddSafe(Data.shards, shards);
            Data.xp = AddSafe(Data.xp, xp);
        }

        private bool Spend(int coins, int shards)
        {
            if (coins < 0 || shards < 0 || Data.coins < coins || Data.shards < shards)
                return false;
            Data.coins -= coins;
            Data.shards -= shards;
            return true;
        }

        public void NotifyStateChanged()
        {
            Normalize(Data);
            AudioListener.volume = Data.volume;
            Commit();
        }

        private void Commit()
        {
            dirty = true;
            Save();
            OnStateChanged?.Invoke();
        }

        private void Normalize(SaveData state)
        {
            state.coins = Mathf.Max(0, state.coins);
            state.shards = Mathf.Max(0, state.shards);
            state.xp = Mathf.Max(0, state.xp);
            state.clears = Mathf.Max(0, state.clears);
            state.wishes = Mathf.Max(0, state.wishes);
            state.pityCount = Mathf.Clamp(state.pityCount, 0, 9);
            state.activeSlot = Mathf.Clamp(state.activeSlot, 0, 1);
            if ((uint)state.selectedMeleeIndex >= 3) state.selectedMeleeIndex = 2;
            if (state.selectedRangedIndex < 3 || state.selectedRangedIndex >= HeroCount)
                state.selectedRangedIndex = 3;
            state.qualityPreset = Mathf.Clamp(state.qualityPreset, 0, 3);
            state.volume = float.IsFinite(state.volume) ? Mathf.Clamp01(state.volume) : 0.8f;

            Array.Resize(ref state.upgrades, 2);
            Array.Resize(ref state.constellations, HeroCount);
            for (int i = 0; i < state.upgrades.Length; i++)
                state.upgrades[i] = Mathf.Clamp(state.upgrades[i], 0, MaxWeaponRank);
            for (int i = 0; i < HeroCount; i++)
                state.constellations[i] = Mathf.Clamp(state.constellations[i], 0, MaxConstellation);

            state.ownedRelics ??= new List<string>();
            state.claimedQuests ??= new List<string>();
            state.foundLandmarks ??= new List<int>();
            var relics = new HashSet<string>();
            var quests = new HashSet<string>();
            var landmarks = new HashSet<int>();
            state.ownedRelics.RemoveAll(id => !relics.Add(id) ||
                !Array.Exists(ShopItems, i => i.isRelic && i.id == id));
            state.claimedQuests.RemoveAll(id => !quests.Add(id) ||
                !Array.Exists(Commissions, q => q.id == id));
            state.foundLandmarks.RemoveAll(i => (uint)i >= LandmarkCount || !landmarks.Add(i));
            state.completed = state.claimedQuests.Count;
            state.saveVersion = 1;
        }

        private bool TryRead(string path, out SaveData state)
        {
            state = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (json.Length < 2 || json[0] != '{' || json[^1] != '}' ||
                    !json.Contains("\"coins\"") || !json.Contains("\"shards\""))
                    return false;

                var loaded = new SaveData();
                JsonUtility.FromJsonOverwrite(json, loaded);
                Normalize(loaded);
                state = loaded;
                return true;
            }
            catch (Exception ex) when (ex is IOException ||
                ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning($"Could not read sanctuary save: {ex.Message}");
                return false;
            }
        }

        public void Load()
        {
            string path = SavePath;
            preserveBackup = false;

            if (TryRead(path, out SaveData loaded))
            {
                Data = loaded;
                dirty = false;
            }
            else
            {
                preserveBackup = true;
                if (TryRead(path + ".tmp", out loaded) || TryRead(path + ".bak", out loaded))
                    Data = loaded;
                else
                    Data = new SaveData();

                Normalize(Data);
                dirty = true;
                Save();
            }

            AudioListener.volume = Data.volume;
            if (initialized) OnStateChanged?.Invoke();
        }

        public bool Save()
        {
            string path = SavePath;
            string temp = path + ".tmp";
            string backup = path + ".bak";

            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                string json = JsonUtility.ToJson(Data, true);
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                using (var stream = new FileStream(temp, FileMode.Create,
                    FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temp, path, preserveBackup ? null : backup);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        if (!preserveBackup) File.Copy(path, backup, true);
                        File.Copy(temp, path, true);
                        File.Delete(temp);
                    }
                }
                else
                {
                    File.Move(temp, path);
                }

                preserveBackup = false;
                dirty = false;
                return true;
            }
            catch (Exception ex) when (ex is IOException ||
                ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                dirty = true;
                Debug.LogError($"Could not save sanctuary progress: {ex.Message}");
                return false;
            }
        }
    }
}
