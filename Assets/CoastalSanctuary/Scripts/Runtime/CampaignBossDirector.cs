using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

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
    public class CampaignBossDirector : MonoBehaviour
    {
        public bool IsInCampaign { get; private set; }
        public int CurrentWave { get; private set; }
        public int TotalWaves => 4;
        public bool BossActive { get; private set; }
        public string BossName => "2204 · Tide Warden";
        public float BossHp { get; private set; }
        public float BossMaxHp { get; private set; }
        public int RemainingFoes { get; private set; }
        public string LastBanner { get; private set; } = string.Empty;
        public float BannerUntil { get; private set; }
        public readonly List<FloatingPopup> Popups = new List<FloatingPopup>();

        public Transform PlayerTransform;
        public GenshinCombatController CombatController;

        [Header("Campaign")]
        [SerializeField, Min(4f)] private float spawnRadius = 10f;
        [SerializeField, Min(0.1f)] private float waveDelay = 2.2f;
        [SerializeField, Min(10f)] private float fallbackPlayerHp = 1000f;
        [SerializeField] private LayerMask groundLayers = ~0;

        private enum FoeType
        {
            Sentinel,
            Lancer,
            Warden,
            Guard,
            Boss
        }

        private sealed class Foe
        {
            public FoeType type;
            public Transform root;
            public Transform body;
            public Transform core;
            public Transform[] crown;
            public Transform leftArm;
            public Transform rightArm;
            public float hp;
            public float maxHp;
            public float speed;
            public float range;
            public float damage;
            public float radius;
            public float cooldown;
            public float nextAttack;
            public float windupEnd;
            public float phase;
            public float flashUntil;
            public float groundY;
            public float nextGroundCheck;
            public int attackCount;
            public bool IsBoss => type == FoeType.Boss;
        }

        private sealed class Telegraph
        {
            public Foe owner;
            public Transform root;
            public Transform outer;
            public Transform inner;
            public Vector3 center;
            public float start;
            public float duration;
            public float radius;
            public float damage;
            public float previousRadius;
            public bool shockwave;
            public bool hit;
        }

        private readonly List<Foe> foes = new List<Foe>(5);
        private readonly List<Telegraph> attacks = new List<Telegraph>(16);
        private readonly List<Material> materials = new List<Material>(12);
        private readonly RaycastHit[] groundHits = new RaycastHit[32];

        private static readonly string[] WaveNames =
        {
            "Construct Sentinels",
            "Frost Lancers",
            "Abyssal Wardens",
            "Tide Warden"
        };

        private Transform campaignRoot;
        private CharacterController playerCharacter;
        private Collider playerCollider;
        private Mesh crystalMesh;
        private Mesh ringMesh;
        private Material obsidian;
        private Material steel;
        private Material gold;
        private Material sapphire;
        private Material frost;
        private Material abyss;
        private Material amber;
        private Material warning;
        private Material warningEdge;
        private Material whiteGlow;

        private MethodInfo damageMethod;
        private MemberInfo healthMember;
        private MemberInfo deadMember;
        private object[] damageArguments;
        private GenshinCombatController boundCombat;

        private Vector3 arenaCenter;
        private float nextWaveAt;
        private float localHp;
        private float playerGroundY;
        private bool waitingForWave;
        private bool victoryRecorded;
        private bool initialized;

        private const float PopupLifetime = 1.25f;
        private const float JumpClearance = 0.72f;
        private const float ShockwaveWidth = 0.48f;
        private const int MaxPopups = 96;

        private void Awake()
        {
            ResolvePlayer();
        }

        private void OnDisable()
        {
            if (IsInCampaign)
                EndCampaign(string.Empty, 0f);
        }

        private void OnDestroy()
        {
            ClearActors();

            for (int i = 0; i < materials.Count; i++)
                if (materials[i] != null)
                    Destroy(materials[i]);

            if (crystalMesh != null)
                Destroy(crystalMesh);

            if (ringMesh != null)
                Destroy(ringMesh);
        }

        private void ResolvePlayer()
        {
            if (CombatController == null && PlayerTransform != null)
                CombatController = PlayerTransform.GetComponentInParent<GenshinCombatController>();

            if (CombatController == null)
                CombatController = UnityEngine.Object.FindFirstObjectByType<GenshinCombatController>();

            if (PlayerTransform == null && CombatController != null)
                PlayerTransform = CombatController.transform;

            if (PlayerTransform != null)
            {
                playerCharacter = PlayerTransform.GetComponent<CharacterController>();
                playerCollider = PlayerTransform.GetComponent<Collider>();
            }

            BindCombat();
        }

        private void BindCombat()
        {
            if (CombatController == null || boundCombat == CombatController)
                return;

            boundCombat = CombatController;
            Type type = CombatController.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;

            damageMethod = null;
            damageArguments = null;

            string[] names = { "TakeDamage", "ApplyDamage", "ReceiveDamage", "TakeHit" };

            foreach (string methodName in names)
            {
                foreach (MethodInfo method in type.GetMethods(flags))
                {
                    if (method.Name != methodName || method.ContainsGenericParameters)
                        continue;

                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length == 0)
                        continue;

                    Type first = parameters[0].ParameterType;
                    if (first != typeof(float) && first != typeof(int))
                        continue;

                    bool supported = true;
                    for (int i = 1; i < parameters.Length; i++)
                    {
                        if (!parameters[i].HasDefaultValue &&
                            parameters[i].ParameterType != typeof(Vector3))
                            supported = false;
                    }

                    if (!supported)
                        continue;

                    damageMethod = method;
                    damageArguments = new object[parameters.Length];

                    for (int i = 1; i < parameters.Length; i++)
                        damageArguments[i] = parameters[i].HasDefaultValue
                            ? parameters[i].DefaultValue
                            : Vector3.zero;

                    break;
                }

                if (damageMethod != null)
                    break;
            }

            healthMember = FindMember(type, "CurrentHp", "CurrentHP", "Hp", "HP", "Health");
            deadMember = FindMember(type, "IsDead", "IsDefeated", "Dead");
        }

        private static MemberInfo FindMember(Type type, params string[] names)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;

            foreach (string memberName in names)
            {
                PropertyInfo property = type.GetProperty(memberName, flags);
                if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
                    return property;

                FieldInfo field = type.GetField(memberName, flags);
                if (field != null)
                    return field;
            }

            return null;
        }

        private object ReadCombatMember(MemberInfo member)
        {
            if (CombatController == null)
                return null;

            if (member is PropertyInfo property)
                return property.GetValue(CombatController);

            if (member is FieldInfo field)
                return field.GetValue(CombatController);

            return null;
        }

        private bool PlayerDefeated()
        {
            if (PlayerTransform == null)
                return true;

            if (ReadCombatMember(deadMember) is bool dead && dead)
                return true;

            object health = ReadCombatMember(healthMember);

            if (health is float hp && hp <= 0f)
                return true;

            if (health is int integerHp && integerHp <= 0)
                return true;

            return localHp <= 0f;
        }

        public void StartCampaign()
        {
            if (IsInCampaign || !isActiveAndEnabled)
                return;

            ResolvePlayer();

            if (PlayerTransform == null)
            {
                ShowBanner("Player unavailable", 3f);
                return;
            }

            InitializeGraphics();

            if (!initialized)
                return;

            ClearActors();
            Popups.Clear();

            localHp = fallbackPlayerHp;
            if (PlayerDefeated())
            {
                ShowBanner("Recover before entering the sanctuary", 3f);
                return;
            }

            arenaCenter = PlayerTransform.position;
            arenaCenter.y = GroundHeight(arenaCenter, arenaCenter.y);
            playerGroundY = arenaCenter.y;

            campaignRoot = new GameObject("Coastal Sanctuary · Campaign").transform;
            CurrentWave = 0;
            BossHp = 0f;
            BossMaxHp = 0f;
            BossActive = false;
            victoryRecorded = false;
            waitingForWave = false;
            IsInCampaign = true;

            SpawnWave();
        }

        public void RetreatCampaign()
        {
            if (IsInCampaign)
                EndCampaign("Retreated from the sanctuary", 2.5f);
        }

        private void EndCampaign(string message, float duration)
        {
            IsInCampaign = false;
            waitingForWave = false;
            BossActive = false;
            BossHp = 0f;
            RemainingFoes = 0;

            ClearActors();
            Popups.Clear();
            ShowBanner(message, duration);
        }

        private void CompleteCampaign()
        {
            if (!IsInCampaign || victoryRecorded)
                return;

            victoryRecorded = true;
            EndCampaign("VICTORY · Coastal Sanctuary Cleared", 6f);
            SanctuaryGameState.Instance?.RecordCampaignVictory(150, 4, 250);
        }

        private void ShowBanner(string message, float duration)
        {
            LastBanner = message;
            BannerUntil = Time.time + duration;
        }

        private void ClearActors()
        {
            attacks.Clear();
            foes.Clear();

            if (campaignRoot != null)
            {
                campaignRoot.gameObject.SetActive(false);
                Destroy(campaignRoot.gameObject);
                campaignRoot = null;
            }
        }

        private void SpawnWave()
        {
            waitingForWave = false;

            FoeType type = (FoeType)CurrentWave;
            float offset = 45f + CurrentWave * 23f;

            for (int i = 0; i < 4; i++)
            {
                float angle = (offset + i * 90f) * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                SpawnFoe(type, arenaCenter + direction * spawnRadius, i);
            }

            if (CurrentWave == 3)
            {
                Vector3 forward = Vector3.ProjectOnPlane(PlayerTransform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.01f)
                    forward = Vector3.forward;

                SpawnFoe(FoeType.Boss, arenaCenter + forward.normalized * (spawnRadius + 4f), 4);
            }

            RemainingFoes = foes.Count;

            ShowBanner(CurrentWave == 3
                ? "FINAL WAVE · " + BossName
                : $"WAVE {CurrentWave + 1} / {TotalWaves} · {WaveNames[CurrentWave]}", 3.2f);
        }

        private void SpawnFoe(FoeType type, Vector3 position, int index)
        {
            Foe foe = new Foe { type = type };

            switch (type)
            {
                case FoeType.Sentinel:
                    SetStats(foe, 240f, 2.35f, 2.6f, 32f, 1.65f, 3.2f);
                    break;
                case FoeType.Lancer:
                    SetStats(foe, 340f, 3.1f, 4.6f, 46f, 1.9f, 3.4f);
                    break;
                case FoeType.Warden:
                    SetStats(foe, 520f, 2.65f, 4.2f, 60f, 2.4f, 3.6f);
                    break;
                case FoeType.Guard:
                    SetStats(foe, 430f, 2.9f, 3.2f, 52f, 2f, 3.4f);
                    break;
                case FoeType.Boss:
                    SetStats(foe, 4800f, 2.05f, 8f, 105f, 3.8f, 3.1f);
                    BossActive = true;
                    BossHp = BossMaxHp = foe.maxHp;
                    break;
            }

            position.y = GroundHeight(position, arenaCenter.y);
            foe.groundY = position.y;
            foe.phase = index * 1.37f + CurrentWave;
            foe.nextAttack = Time.time + 1.5f + index * 0.38f;

            foe.root = NewTransform(foe.IsBoss ? BossName : type.ToString(), campaignRoot);
            foe.root.position = position;
            foe.body = NewTransform("Floating chassis", foe.root);

            float scale = foe.IsBoss ? 2.65f : type == FoeType.Warden ? 1.2f : 1f;
            foe.body.localScale = Vector3.one * scale;
            foe.body.localPosition = Vector3.up * (1.25f * scale);

            BuildConstruct(foe);
            foes.Add(foe);
        }

        private static void SetStats(Foe foe, float hp, float speed, float range,
            float damage, float radius, float cooldown)
        {
            foe.hp = foe.maxHp = hp;
            foe.speed = speed;
            foe.range = range;
            foe.damage = damage;
            foe.radius = radius;
            foe.cooldown = cooldown;
        }

        private void Update()
        {
            float now = Time.time;

            for (int i = Popups.Count - 1; i >= 0; i--)
                if (now - Popups[i].bornTime >= PopupLifetime)
                    Popups.RemoveAt(i);

            if (!IsInCampaign)
                return;

            if (CombatController != null && CombatController != boundCombat)
                BindCombat();

            if (PlayerDefeated())
            {
                EndCampaign("DEFEAT · Sanctuary Lost", 4f);
                return;
            }

            playerGroundY = GroundHeight(PlayerTransform.position, playerGroundY);

            if (waitingForWave)
            {
                if (now >= nextWaveAt)
                {
                    CurrentWave++;
                    SpawnWave();
                }

                return;
            }

            for (int i = 0; i < foes.Count; i++)
                UpdateFoe(foes[i], now, Time.deltaTime);

            for (int i = attacks.Count - 1; i >= 0 && IsInCampaign; i--)
                UpdateTelegraph(i, now);
        }

        private void UpdateFoe(Foe foe, float now, float dt)
        {
            Vector3 position = foe.root.position;
            Vector3 toward = PlayerTransform.position - position;
            toward.y = 0f;

            float distance = toward.magnitude;
            Vector3 direction = distance > 0.001f ? toward / distance : foe.root.forward;
            bool winding = now < foe.windupEnd;

            if (!winding)
            {
                Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
                foe.root.rotation = Quaternion.Slerp(foe.root.rotation, target, 1f - Mathf.Exp(-8f * dt));

                Vector3 movement = distance > foe.range * 0.78f ? direction : Vector3.zero;

                for (int i = 0; i < foes.Count; i++)
                {
                    Foe other = foes[i];
                    if (other == foe)
                        continue;

                    Vector3 away = position - other.root.position;
                    away.y = 0f;
                    float separation = foe.IsBoss || other.IsBoss ? 3.1f : 1.55f;

                    if (away.sqrMagnitude < separation * separation)
                        movement += away.normalized * (1f - away.magnitude / separation);
                }

                position += Vector3.ClampMagnitude(movement, 1f) * (foe.speed * dt);

                if (now >= foe.nextGroundCheck)
                {
                    foe.groundY = GroundHeight(position, foe.groundY);
                    foe.nextGroundCheck = now + 0.12f;
                }

                position.y = Mathf.Lerp(position.y, foe.groundY, 1f - Mathf.Exp(-12f * dt));
                foe.root.position = position;

                if (distance <= foe.range && now >= foe.nextAttack)
                    BeginAttack(foe, now);
            }

            float scale = foe.body.localScale.x;
            float bob = Mathf.Sin(now * 2.35f + foe.phase) * 0.105f;
            float charge = winding ? 0.12f : 0f;
            foe.body.localPosition = Vector3.up * ((1.25f + bob + charge) * scale);
            foe.body.localRotation = Quaternion.Euler(
                winding ? -8f : Mathf.Sin(now * 1.8f + foe.phase) * 2f,
                0f, Mathf.Sin(now * 1.45f + foe.phase) * 2.5f);

            float armAngle = winding ? -62f : Mathf.Sin(now * 2f + foe.phase) * 7f;
            foe.leftArm.localRotation = Quaternion.Euler(armAngle, 0f, -12f);
            foe.rightArm.localRotation = Quaternion.Euler(armAngle, 0f, 12f);

            float pulse = 1f + Mathf.Sin(now * 4.5f + foe.phase) * 0.085f;
            if (winding)
                pulse *= 1.3f;
            if (now < foe.flashUntil)
                pulse *= 1.35f;

            foe.core.localScale = new Vector3(0.28f, 0.38f, 0.28f) * pulse;
            foe.core.Rotate(0f, 95f * dt, 0f, Space.Self);

            if (foe.crown == null)
                return;

            for (int i = 0; i < foe.crown.Length; i++)
            {
                float spin = now * (i % 2 == 0 ? 27f : -39f);
                foe.crown[i].localRotation = Quaternion.Euler(22f + i * 31f, spin, 13f + i * 28f);
            }
        }

        private void BeginAttack(Foe foe, float now)
        {
            foe.attackCount++;
            bool shockwave = foe.IsBoss && foe.attackCount % 3 == 0;
            float duration = shockwave ? 1.25f : foe.IsBoss ? 1.65f : 1.15f;
            Vector3 center = shockwave ? foe.root.position : PlayerTransform.position;
            center.y = GroundHeight(center, playerGroundY) + 0.045f;

            Telegraph attack = new Telegraph
            {
                owner = foe,
                center = center,
                start = now,
                duration = duration,
                radius = shockwave ? 15f : foe.radius,
                damage = foe.damage * (shockwave ? 1.2f : 1f),
                shockwave = shockwave,
                root = NewTransform(shockwave ? "Tidal shockwave" : "Impact warning", campaignRoot)
            };

            attack.root.position = center;
            attack.outer = MeshPart("Boundary", attack.root, ringMesh, warningEdge,
                Vector3.zero, Vector3.one);
            attack.inner = MeshPart("Pulse", attack.root, ringMesh, warning,
                Vector3.up * 0.012f, Vector3.one);

            SetRingRadius(attack.outer, shockwave ? 1f : attack.radius);
            SetRingRadius(attack.inner, 0.05f);

            attacks.Add(attack);
            foe.windupEnd = now + duration;
            foe.nextAttack = now + duration + foe.cooldown;

            if (shockwave)
                ShowBanner("Tidal Surge · Jump over the ring!", 2.2f);
        }

        private void UpdateTelegraph(int index, float now)
        {
            Telegraph attack = attacks[index];
            float elapsed = now - attack.start;
            float progress = Mathf.Clamp01(elapsed / attack.duration);

            Vector3 offset = PlayerTransform.position - attack.center;
            offset.y = 0f;
            float distance = offset.magnitude;

            if (attack.shockwave)
            {
                if (progress < 1f)
                {
                    SetRingRadius(attack.outer, 1f + progress * 0.5f);
                    SetRingRadius(attack.inner, 0.15f + progress * 1.35f);
                    return;
                }

                float travel = Mathf.Clamp01((elapsed - attack.duration) / 2.3f);
                float radius = Mathf.Lerp(1.5f, attack.radius, travel);

                SetRingRadius(attack.outer, radius);
                SetRingRadius(attack.inner, Mathf.Max(0.05f, radius - 0.32f));

                float previous = Mathf.Max(1.5f, attack.previousRadius);
                float width = Mathf.Max(ShockwaveWidth, radius * 0.045f);

                if (!attack.hit && distance >= previous - width &&
                    distance <= radius + width && !PlayerAboveAttack())
                {
                    attack.hit = true;
                    DamagePlayer(attack);
                    if (!IsInCampaign)
                        return;
                }

                attack.previousRadius = radius;

                if (travel >= 1f)
                    RemoveAttack(index);

                return;
            }

            SetRingRadius(attack.inner, attack.radius * Mathf.Max(0.025f, progress));

            if (progress < 1f)
                return;

            if (distance <= attack.radius && !PlayerAboveAttack())
            {
                DamagePlayer(attack);
                if (!IsInCampaign)
                    return;
            }

            RemoveAttack(index);
        }

        private bool PlayerAboveAttack()
        {
            float feet = PlayerTransform.position.y;

            if (playerCharacter != null && playerCharacter.enabled)
                feet = playerCharacter.bounds.min.y;
            else if (playerCollider != null && playerCollider.enabled)
                feet = playerCollider.bounds.min.y;

            return feet - playerGroundY > JumpClearance;
        }

        private void DamagePlayer(Telegraph attack)
        {
            float damage = attack.damage;

            if (CombatController != null && damageMethod != null)
            {
                ParameterInfo[] parameters = damageMethod.GetParameters();

                damageArguments[0] = parameters[0].ParameterType == typeof(int)
                    ? (object)Mathf.RoundToInt(damage)
                    : damage;

                for (int i = 1; i < parameters.Length; i++)
                    if (parameters[i].ParameterType == typeof(Vector3))
                        damageArguments[i] = attack.owner.root.position;

                object result = damageMethod.Invoke(CombatController, damageArguments);

                if (result is bool accepted && !accepted)
                    return;

                if (healthMember == null && deadMember == null)
                    localHp -= damage;
            }
            else
            {
                localHp -= damage;
            }

            SpawnPopup(PlayerTransform.position + Vector3.up * 1.8f,
                "-" + Mathf.RoundToInt(damage), new Color(1f, 0.24f, 0.19f), false);

            if (PlayerDefeated())
                EndCampaign("DEFEAT · Sanctuary Lost", 4f);
        }

        private void RemoveAttack(int index)
        {
            Telegraph attack = attacks[index];

            if (attack.root != null)
            {
                attack.root.gameObject.SetActive(false);
                Destroy(attack.root.gameObject);
            }

            attacks.RemoveAt(index);
        }

        public int ApplyPlayerHit(Vector3 center, float reach, float baseDamage,
            bool isCrit, Color color)
        {
            if (!IsInCampaign || waitingForWave || reach <= 0f || baseDamage <= 0f ||
                !float.IsFinite(reach) || !float.IsFinite(baseDamage))
                return 0;

            int hitCount = 0;

            for (int i = foes.Count - 1; i >= 0; i--)
            {
                Foe foe = foes[i];
                Vector3 offset = foe.root.position - center;
                float vertical = Mathf.Abs(offset.y);
                offset.y = 0f;

                float hitRadius = reach + (foe.IsBoss ? 1.65f : 0.48f);

                if (offset.sqrMagnitude > hitRadius * hitRadius ||
                    vertical > (foe.IsBoss ? 6f : 3f) + reach * 0.25f)
                    continue;

                hitCount++;
                foe.hp = Mathf.Max(0f, foe.hp - baseDamage);
                foe.flashUntil = Time.time + 0.12f;

                if (foe.IsBoss)
                    BossHp = foe.hp;

                SpawnPopup(foe.body.position + Vector3.up * (foe.IsBoss ? 2.4f : 1f),
                    Mathf.CeilToInt(baseDamage).ToString(), color, isCrit);

                if (foe.hp > 0f)
                    continue;

                for (int j = attacks.Count - 1; j >= 0; j--)
                    if (attacks[j].owner == foe)
                        RemoveAttack(j);

                if (foe.IsBoss)
                {
                    BossActive = false;
                    BossHp = 0f;
                }

                foe.root.gameObject.SetActive(false);
                Destroy(foe.root.gameObject);
                foes.RemoveAt(i);
            }

            RemainingFoes = foes.Count;

            if (RemainingFoes == 0 && hitCount > 0)
            {
                if (CurrentWave == TotalWaves - 1)
                    CompleteCampaign();
                else
                {
                    waitingForWave = true;
                    nextWaveAt = Time.time + waveDelay;
                    ShowBanner($"Wave {CurrentWave + 1} Cleared", waveDelay);
                }
            }

            return hitCount;
        }

        public void SpawnPopup(Vector3 pos, string text, Color color, bool isCrit)
        {
            if (string.IsNullOrEmpty(text))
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

        private float GroundHeight(Vector3 position, float fallback)
        {
            Vector3 origin = position + Vector3.up * 2.5f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits,
                80f, groundLayers, QueryTriggerInteraction.Ignore);

            float closest = float.PositiveInfinity;
            float height = fallback;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];

                if (hit.collider == null || hit.normal.y < 0.45f || hit.distance >= closest)
                    continue;

                Transform target = hit.collider.transform;

                if (PlayerTransform != null &&
                    (target == PlayerTransform || target.IsChildOf(PlayerTransform)))
                    continue;

                if (campaignRoot != null && target.IsChildOf(campaignRoot))
                    continue;

                closest = hit.distance;
                height = hit.point.y;
            }

            return height;
        }

        private void InitializeGraphics()
        {
            if (initialized)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
            {
                ShowBanner("URP Lit shader unavailable", 4f);
                Debug.LogError("CampaignBossDirector requires Universal Render Pipeline/Lit.", this);
                return;
            }

            obsidian = CreateMaterial(shader, "Obsidian", new Color(0.035f, 0.065f, 0.12f), 0.78f, 0.72f);
            steel = CreateMaterial(shader, "Moonsteel", new Color(0.24f, 0.39f, 0.51f), 0.72f, 0.64f);
            gold = CreateMaterial(shader, "Ancient gold", new Color(0.88f, 0.57f, 0.19f), 0.8f, 0.58f);
            sapphire = CreateMaterial(shader, "Sapphire", new Color(0.025f, 0.42f, 1f), 0.35f, 0.78f, 3.8f);
            frost = CreateMaterial(shader, "Frost", new Color(0.23f, 0.88f, 1f), 0.18f, 0.7f, 2.8f);
            abyss = CreateMaterial(shader, "Abyss", new Color(0.48f, 0.18f, 0.91f), 0.3f, 0.68f, 2.7f);
            amber = CreateMaterial(shader, "Amber", new Color(1f, 0.45f, 0.08f), 0.3f, 0.6f, 2.5f);
            warning = CreateMaterial(shader, "Tidal warning", new Color(1f, 0.035f, 0.015f), 0f, 0.2f, 2.8f);
            warningEdge = CreateMaterial(shader, "Impact edge", new Color(1f, 0.13f, 0.045f), 0f, 0.2f, 4f);
            whiteGlow = CreateMaterial(shader, "Starlight", new Color(0.65f, 0.95f, 1f), 0.2f, 0.8f, 4f);

            crystalMesh = BuildCrystalMesh();
            ringMesh = BuildRingMesh();
            initialized = true;
        }

        private Material CreateMaterial(Shader shader, string materialName, Color color,
            float metallic, float smoothness, float emission = 0f)
        {
            Material material = new Material(shader)
            {
                name = materialName,
                enableInstancing = true,
                hideFlags = HideFlags.DontSave
            };

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);

            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            materials.Add(material);
            return material;
        }

        private void BuildConstruct(Foe foe)
        {
            Transform body = foe.body;
            Material glow = foe.type switch
            {
                FoeType.Lancer => frost,
                FoeType.Warden => abyss,
                FoeType.Sentinel => amber,
                _ => sapphire
            };

            Material armor = foe.type == FoeType.Lancer ? steel : obsidian;
            Material trim = foe.IsBoss || foe.type == FoeType.Guard ? gold : steel;

            Crystal("Thorax", body, armor, 0f, 0.02f, 0f, 0.62f, 0.72f, 0.44f);
            Crystal("Chest bezel", body, trim, 0f, 0.1f, 0.27f, 0.42f, 0.49f, 0.18f);
            foe.core = Crystal("Resonance core", body, glow, 0f, 0.12f, 0.41f, 0.28f, 0.38f, 0.28f);

            Crystal("Helm", body, armor, 0f, 0.79f, 0f, 0.37f, 0.39f, 0.35f);
            Crystal("Visor", body, glow, 0f, 0.8f, 0.3f, 0.27f, 0.075f, 0.09f);
            Crystal("Keel", body, trim, 0f, -0.62f, 0f, 0.33f, 0.39f, 0.28f);
            Crystal("Levitation shard", body, glow, 0f, -0.95f, 0f, 0.13f, 0.23f, 0.13f);

            for (int side = -1; side <= 1; side += 2)
            {
                Transform arm = NewTransform(side < 0 ? "Left arm" : "Right arm", body);
                arm.localPosition = new Vector3(side * 0.67f, 0.32f, 0f);

                if (side < 0)
                    foe.leftArm = arm;
                else
                    foe.rightArm = arm;

                Crystal("Pauldron", arm, trim, 0f, 0f, 0f, 0.34f, 0.34f, 0.36f);
                Crystal("Gauntlet", arm, armor, side * 0.09f, -0.49f, 0f, 0.23f, 0.42f, 0.25f);
                Crystal("Joint", arm, glow, side * 0.05f, -0.26f, 0.12f, 0.12f, 0.13f, 0.13f);

                Transform fin = Crystal("Crest", body, trim, side * 0.26f, 1.01f, -0.03f,
                    0.095f, 0.36f, 0.12f);
                fin.localRotation = Quaternion.Euler(-15f, 0f, -side * 26f);

                if (foe.type == FoeType.Warden || foe.IsBoss)
                {
                    Transform blade = Crystal("Dorsal blade", body, armor,
                        side * 0.56f, 0.28f, -0.34f, 0.2f, 0.87f, 0.16f);
                    blade.localRotation = Quaternion.Euler(-22f, 0f, -side * 31f);

                    Crystal("Blade inlay", blade, glow, 0f, 0.15f, 0.78f, 0.45f, 0.73f, 0.32f);
                }
            }

            if (foe.type == FoeType.Lancer || foe.type == FoeType.Guard)
            {
                Transform spear = NewTransform("Ceremonial lance", foe.rightArm);
                spear.localPosition = new Vector3(0.16f, -0.5f, 0.24f);
                spear.localRotation = Quaternion.Euler(33f, 0f, -8f);

                Crystal("Shaft", spear, trim, 0f, 0f, 0f, 0.055f, 1.32f, 0.055f);
                Crystal("Spearhead", spear, glow, 0f, 1.17f, 0f, 0.17f, 0.48f, 0.14f);
            }

            if (!foe.IsBoss)
                return;

            foe.crown = new Transform[3];

            for (int i = 0; i < foe.crown.Length; i++)
            {
                Transform orbit = NewTransform("Astrolabe orbit " + (i + 1), body);
                orbit.localPosition = Vector3.up * 1.39f;
                foe.crown[i] = orbit;

                float radius = 0.78f + i * 0.17f;

                MeshPart("Celestial band", orbit, ringMesh, i == 1 ? sapphire : gold,
                    Vector3.zero, Vector3.one * radius);

                for (int j = 0; j < 6; j++)
                {
                    float angle = j * Mathf.PI / 3f;
                    Crystal("Star", orbit, j % 2 == 0 ? whiteGlow : sapphire,
                        Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius,
                        0.065f, 0.11f, 0.065f);
                }
            }

            Crystal("Crown jewel", body, whiteGlow, 0f, 1.49f, 0f, 0.15f, 0.25f, 0.15f);
        }

        private Transform Crystal(string partName, Transform parent, Material material,
            float x, float y, float z, float sx, float sy, float sz)
        {
            return MeshPart(partName, parent, crystalMesh, material,
                new Vector3(x, y, z), new Vector3(sx, sy, sz));
        }

        private static Transform NewTransform(string objectName, Transform parent)
        {
            Transform result = new GameObject(objectName).transform;
            result.SetParent(parent, false);
            return result;
        }

        private static Transform MeshPart(string partName, Transform parent, Mesh mesh,
            Material material, Vector3 position, Vector3 scale)
        {
            Transform part = NewTransform(partName, parent);
            part.localPosition = position;
            part.localScale = scale;

            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            if (mesh.name == "Astrolabe Ring")
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return part;
        }

        private static void SetRingRadius(Transform ring, float radius)
        {
            ring.localScale = new Vector3(radius, 1f, radius);
        }

        private static Mesh BuildCrystalMesh()
        {
            const int sides = 8;
            List<Vector3> vertices = new List<Vector3>(sides * 12);
            List<int> triangles = new List<int>(sides * 12);

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int index = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);
            }

            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float b = (i + 1) * Mathf.PI * 2f / sides;

                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                Vector3 upperA = p * 0.86f + Vector3.up * 0.45f;
                Vector3 upperB = q * 0.86f + Vector3.up * 0.45f;
                Vector3 lowerA = p + Vector3.down * 0.28f;
                Vector3 lowerB = q + Vector3.down * 0.28f;

                Triangle(Vector3.up, upperB, upperA);
                Triangle(upperA, upperB, lowerA);
                Triangle(upperB, lowerB, lowerA);
                Triangle(Vector3.down, lowerA, lowerB);
            }

            Mesh mesh = new Mesh { name = "Faceted Sanctuary Crystal" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRingMesh()
        {
            const int segments = 96;
            const int crossSections = 6;
            Vector3[] vertices = new Vector3[segments * crossSections];
            int[] triangles = new int[segments * crossSections * 6];
            int cursor = 0;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                for (int j = 0; j < crossSections; j++)
                {
                    float section = j * Mathf.PI * 2f / crossSections;
                    int a = i * crossSections + j;
                    int b = ((i + 1) % segments) * crossSections + j;
                    int c = i * crossSections + (j + 1) % crossSections;
                    int d = ((i + 1) % segments) * crossSections + (j + 1) % crossSections;

                    vertices[a] = radial * (1f + Mathf.Cos(section) * 0.032f)
                        + Vector3.up * (Mathf.Sin(section) * 0.032f);

                    triangles[cursor++] = a;
                    triangles[cursor++] = c;
                    triangles[cursor++] = b;
                    triangles[cursor++] = b;
                    triangles[cursor++] = c;
                    triangles[cursor++] = d;
                }
            }

            Mesh mesh = new Mesh
            {
                name = "Astrolabe Ring",
                vertices = vertices,
                triangles = triangles
            };

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
