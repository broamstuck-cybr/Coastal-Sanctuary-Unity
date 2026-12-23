using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CoastalSanctuary.Runtime
{
    [DisallowMultipleComponent]
    public sealed class SanctuaryLivingWorld : MonoBehaviour
    {
        public Transform PlayerTransform;
        public GenshinUIManager UIManager;
        public GameObject TreasureChestModel;
        public GameObject StarbladeModel;
        public GameObject CafeNpcModel;
        public GameObject ForgeNpcModel;
        public RuntimeAnimatorController HeroController;
        public Texture2D SoftParticleTex;
        public Material GlowGoldTemplate;
        public Material GlowSapphireTemplate;
        public Material PetalTemplate;
        public Material GullBodyTemplate;
        public Material GullTipTemplate;
        public Material ShrineStone;
        public Material ShrineAlloy;

        private sealed class Gull
        {
            public Transform root;
            public Transform leftWing;
            public Transform rightWing;
            public Vector3 center;
            public float rx, rz, speed, phase, flapSpeed, bobAmp;
        }

        private sealed class ChestSlot
        {
            public string id;
            public Transform root;
            public Transform aura;
            public bool opened;
        }

        private readonly List<Gull> gulls = new();
        private readonly List<ChestSlot> chests = new();
        private enum Interaction { None, Chest, Cafe, Forge, Rest, Stand, Gate, Quay, Crown }
        private GenshinCombatController combat;
        private Transform cafe, forge;
        private int lastInteractionFrame = -1;
        private float nextDiscoveryTime;
        private Transform starbladePivot;
        private ParticleSystem fireflies;
        private ParticleSystem petals;
        private Material glowGoldMat;
        private Material glowSapphireMat;
        private Material gullBodyMat;
        private Material gullTipMat;
        private Material petalMat;
        private Material basalt;
        private Material bronze;
        private SanctuaryGameState State => SanctuaryGameState.Instance;

        private void Start()
        {
            combat = PlayerTransform ? PlayerTransform.GetComponent<GenshinCombatController>()
                : FindFirstObjectByType<GenshinCombatController>();
            if (combat) PlayerTransform = combat.transform;
            if (!UIManager) UIManager = FindFirstObjectByType<GenshinUIManager>();

            CreateSharedMaterials();
            BuildSeagulls();
            BuildAmbientParticles();
            BuildTreasureChests();
            BuildNpcs();
            BuildStarbladeShrine();
        }

        private void CreateSharedMaterials()
        {
            Shader part = Shader.Find("CoastalSanctuary/Particles");
            glowGoldMat = GlowGoldTemplate ? new Material(GlowGoldTemplate) : MakeGlow(part, new Color(1f, 0.78f, 0.34f, 0.65f));
            glowSapphireMat = GlowSapphireTemplate ? new Material(GlowSapphireTemplate) : MakeGlow(part, new Color(0.28f, 0.78f, 1f, 0.56f));
            if (SoftParticleTex)
            {
                glowGoldMat.SetTexture("_BaseMap", SoftParticleTex);
                glowSapphireMat.SetTexture("_BaseMap", SoftParticleTex);
            }

            gullBodyMat = GullBodyTemplate ? new Material(GullBodyTemplate)
                : MakeFeathers(new Color(0.95f, 0.96f, 0.98f), 0.25f);
            gullTipMat = GullTipTemplate ? new Material(GullTipTemplate)
                : MakeFeathers(new Color(0.18f, 0.22f, 0.29f), 0.18f);

            basalt = ShrineMaterial(ShrineStone, new Color(0.35f, 0.39f, 0.48f), 0.08f, 0.36f);
            bronze = ShrineMaterial(ShrineAlloy, new Color(0.8f, 0.52f, 0.26f), 0.85f, 0.64f);
            petalMat = PetalTemplate ? new Material(PetalTemplate) : new Material(part);
            petalMat.SetColor("_BaseColor", new Color(1f, 0.94f, 0.97f, 0.84f));
            if (SoftParticleTex) petalMat.SetTexture("_BaseMap", SoftParticleTex);
        }

        private static Material MakeFeathers(Color tint, float smoothness)
        {
            var material = new Material(Shader.Find("HDRP/Lit"));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            HDMaterial.ValidateMaterial(material);
            return material;
        }

        private Material ShrineMaterial(Material template, Color tint, float metal, float polish)
        {
            var material = new Material(template ? template : gullTipMat);
            material.SetColor("_BaseColor", tint);
            // WHY: The generated plinth has no baked lightmap chart.
            if (material.HasProperty("_HasGI")) material.SetFloat("_HasGI", 0f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metal);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", polish);
            return material;
        }

        private void OnDestroy()
        {
            Destroy(basalt);
            Destroy(bronze);
            Destroy(glowGoldMat);
            Destroy(glowSapphireMat);
            Destroy(gullBodyMat);
            Destroy(gullTipMat);
            Destroy(petalMat);
        }

        private static Material MakeGlow(Shader shader, Color color)
        {
            var m = new Material(shader);
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.renderQueue = 3050;
            return m;
        }

        private void BuildSeagulls()
        {
            Transform parent = new GameObject("CoastalSeagulls").transform;
            parent.SetParent(transform, false);

            for (int i = 0; i < 8; i++)
            {
                var root = new GameObject("Seagull_" + i).transform;
                root.SetParent(parent, false);

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(root, false);
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.transform.localScale = new Vector3(0.24f, 0.42f, 0.18f);
                body.GetComponent<Renderer>().sharedMaterial = gullBodyMat;
                body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Destroy(body.GetComponent<Collider>());

                Transform lw = MakeWing(root, -1f);
                Transform rw = MakeWing(root, 1f);

                gulls.Add(new Gull
                {
                    root = root,
                    leftWing = lw,
                    rightWing = rw,
                    center = new Vector3((i % 2 == 0 ? -4f : 6f), 15f + (i % 4) * 2.8f, -6f + (i % 3) * 8f),
                    rx = 18f + (i % 4) * 5.5f,
                    rz = 14f + ((i + 1) % 3) * 6.5f,
                    speed = 0.18f + (i % 3) * 0.055f,
                    phase = i * 0.785f,
                    flapSpeed = 3.2f + (i % 3) * 0.65f,
                    bobAmp = 0.45f + (i % 2) * 0.25f
                });
            }
        }

        private Transform MakeWing(Transform parent, float side)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.08f, 0.04f, 0f);

            var inner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inner.transform.SetParent(pivot, false);
            inner.transform.localPosition = new Vector3(side * 0.34f, 0f, -0.02f);
            inner.transform.localScale = new Vector3(0.66f, 0.045f, 0.24f);
            inner.GetComponent<Renderer>().sharedMaterial = gullBodyMat;
            inner.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Destroy(inner.GetComponent<Collider>());

            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tip.transform.SetParent(pivot, false);
            tip.transform.localPosition = new Vector3(side * 0.78f, 0f, -0.08f);
            tip.transform.localRotation = Quaternion.Euler(0f, side * 14f, 0f);
            tip.transform.localScale = new Vector3(0.32f, 0.03f, 0.15f);
            tip.GetComponent<Renderer>().sharedMaterial = gullTipMat;
            tip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Destroy(tip.GetComponent<Collider>());
            return pivot;
        }

        private void BuildAmbientParticles()
        {
            fireflies = MakeBoxParticles(
                "LanternFireflies",
                new Vector3(0f, 2.8f, 0f),
                new Vector3(34f, 5.5f, 34f),
                48,
                10f,
                0.08f,
                glowGoldMat,
                new Color(1f, 0.86f, 0.45f, 0.92f),
                new Vector3(0f, 0.16f, 0f));

            petals = MakeBoxParticles(
                "SakuraDriftPetals",
                new Vector3(0f, 5.5f, 2f),
                new Vector3(30f, 3.5f, 30f),
                64,
                14f,
                0.078f,
                petalMat,
                new Color(1f, 0.86f, 0.91f, 0.76f),
                new Vector3(0.55f, -0.62f, 0.28f));
            var fade = petals.colorOverLifetime;
            fade.enabled = true;
            var blush = new Gradient();
            blush.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = blush;
        }

        private ParticleSystem MakeBoxParticles(
            string name, Vector3 center, Vector3 size, int maxCount, float rate,
            float particleSize, Material mat, Color tint, Vector3 vel)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxCount;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(particleSize * 0.6f, particleSize * 1.3f);
            main.startSpeed = 0f;
            main.startColor = tint;
            main.prewarm = true;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;

            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(vel.x - 0.18f, vel.x + 0.18f);
            v.y = new ParticleSystem.MinMaxCurve(vel.y - 0.12f, vel.y + 0.12f);
            v.z = new ParticleSystem.MinMaxCurve(vel.z - 0.18f, vel.z + 0.18f);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        private void BuildTreasureChests()
        {
            Transform parent = new GameObject("SanctuaryTreasureChests").transform;
            parent.SetParent(transform, false);

            var specs = new (string id, Vector3 pos, float yaw)[]
            {
                ("chest_0", new Vector3(-6.4f, 0.0f, -2.6f), 42f),
                ("chest_1", new Vector3(11.6f, 0.0f, -2.2f), -58f),
                ("chest_2", new Vector3(-11.4f, 0.0f, 6.2f), 115f)
            };

            foreach (var (id, pos, yaw) in specs)
            {
                bool alreadyOpen = State != null && State.Data.ownedRelics.Contains(id);
                var slotRoot = new GameObject("TreasureChest_" + id).transform;
                slotRoot.SetParent(parent, false);
                slotRoot.position = pos;
                slotRoot.rotation = Quaternion.Euler(0f, yaw, 0f);

                if (TreasureChestModel)
                {
                    var model = Instantiate(TreasureChestModel, slotRoot, false);
                    NormalizeHeight(model, 1.05f);
                    // WHY: chest_emit is embedded in the single PBR material, independent of the ground aura.
                    SetEmissionTint(model, new Color(50f, 190f, 340f));
                    var clasp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    clasp.name = "Bronze Keeper";
                    clasp.transform.SetParent(slotRoot, false);
                    clasp.transform.localPosition = new Vector3(0f, 0.53f, -0.44f);
                    clasp.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    clasp.transform.localScale = new Vector3(0.14f, 0.14f, 0.055f);
                    clasp.GetComponent<Renderer>().sharedMaterial = bronze;
                    Destroy(clasp.GetComponent<Collider>());
                }
                else
                {
                    var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    fallback.transform.SetParent(slotRoot, false);
                    fallback.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    fallback.transform.localScale = new Vector3(1.1f, 0.72f, 0.72f);
                    fallback.GetComponent<Renderer>().sharedMaterial = gullTipMat;
                }

                var aura = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                aura.SetParent(slotRoot, false);
                aura.localPosition = new Vector3(0f, 0.04f, 0f);
                aura.localScale = new Vector3(1.85f, 0.03f, 1.85f);
                aura.GetComponent<Renderer>().sharedMaterial = glowGoldMat;
                aura.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Destroy(aura.GetComponent<Collider>());
                aura.gameObject.SetActive(!alreadyOpen);

                chests.Add(new ChestSlot { id = id, root = slotRoot, aura = aura, opened = alreadyOpen });
            }
        }

        private void BuildNpcs()
        {
            Transform parent = new GameObject("SanctuaryNPCs").transform;
            parent.SetParent(transform, false);

            var weather = combat ? combat.WeatherManager : null;
            Vector3 cafePos = weather && weather.TryGetLandmark("CafePergola", out var host)
                ? host.position : new Vector3(8.2f, 0f, -4.6f);
            Vector3 forgePos = weather && weather.TryGetLandmark("ArtisanForge", out var smith)
                ? smith.position : new Vector3(-9.2f, 0f, -4.4f);
            cafe = SpawnNpc(parent, CafeNpcModel, "NPC_CafeHost", cafePos, -135f);
            forge = SpawnNpc(parent, ForgeNpcModel, "NPC_ForgeMaster", forgePos, 125f);
        }

        private Transform SpawnNpc(Transform parent, GameObject prefab, string name, Vector3 pos, float yaw)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (prefab)
            {
                var inst = Instantiate(prefab, root, false);
                inst.SetActive(true);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                var anim = inst.GetComponentInChildren<Animator>(true);
                if (anim && HeroController)
                {
                    anim.runtimeAnimatorController = HeroController;
                    anim.applyRootMotion = false;
                }
            }

            return root;
        }

        private void BuildStarbladeShrine()
        {
            if (!StarbladeModel) return;
            var shrine = new GameObject("StarbladeShrine").transform;
            shrine.SetParent(transform, false);
            shrine.position = new Vector3(-7.4f, 0.0f, -5.8f);

            void Tier(string name, float center, float height, float diameter, Material mat, bool solid = false)
            {
                var tier = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tier.name = name;
                tier.transform.SetParent(shrine, false);
                tier.transform.localPosition = Vector3.up * center;
                tier.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
                tier.GetComponent<Renderer>().sharedMaterial = mat;
                if (!solid) Destroy(tier.GetComponent<Collider>());
            }

            Tier("Basalt Foot", 0.064f, 0.148f, 1.48f, basalt);
            Tier("Lower Fillet", 0.16f, 0.048f, 1.36f, bronze);
            Tier("Carved Drum", 0.375f, 0.39f, 1.22f, basalt, true);
            Tier("Bronze Collar", 0.594f, 0.052f, 1.31f, bronze);
            Tier("Crown", 0.66f, 0.086f, 1.38f, basalt);
            Tier("Blade Socket", 0.716f, 0.028f, 0.76f, bronze);
            Tier("Inlay", 0.734f, 0.01f, 0.65f, basalt);

            starbladePivot = new GameObject("StarbladePivot").transform;
            starbladePivot.SetParent(shrine, false);
            starbladePivot.localPosition = new Vector3(0f, 0.95f, 0f);
            var blade = Instantiate(StarbladeModel, starbladePivot, false);
            NormalizeHeight(blade, 2.4f);
            SetEmissionTint(blade, new Color(240f, 640f, 1050f));
        }

        private static void SetEmissionTint(GameObject model, Color nits)
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("_EmissiveColor")) continue;
                renderer.GetPropertyBlock(block);
                block.SetVector("_EmissiveColor", nits);
                renderer.SetPropertyBlock(block);
            }
        }

        private static void NormalizeHeight(GameObject go, float desiredHeight)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            if (b.size.y > 0.001f)
            {
                float s = desiredHeight / b.size.y;
                go.transform.localScale *= s;
                b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                Vector3 localOffset = go.transform.parent.InverseTransformVector(
                    new Vector3(go.transform.position.x - b.center.x, go.transform.position.y - b.min.y, go.transform.position.z - b.center.z));
                go.transform.localPosition += localOffset;
            }
        }

        public int GetOpenedChestCount()
        {
            int count = 0;
            if (State == null) return 0;
            if (State.Data.ownedRelics.Contains("chest_0")) count++;
            if (State.Data.ownedRelics.Contains("chest_1")) count++;
            if (State.Data.ownedRelics.Contains("chest_2")) count++;
            return count;
        }

        private void Update()
        {
            float t = Time.time;
            if (t >= nextDiscoveryTime && combat && combat.ActiveMode == GameScreenMode.Play &&
                combat.PlayerHp > 0f && Time.timeScale > 0f)
            {
                nextDiscoveryTime = t + 0.25f;
                DiscoverNearby(combat.transform.position);
            }

            for (int i = 0; i < gulls.Count; i++)
            {
                Gull g = gulls[i];
                float a = t * g.speed + g.phase;
                Vector3 pos = g.center + new Vector3(
                    Mathf.Cos(a) * g.rx,
                    Mathf.Sin(a * 1.8f) * g.bobAmp,
                    Mathf.Sin(a) * g.rz);
                Vector3 next = g.center + new Vector3(
                    Mathf.Cos(a + 0.06f) * g.rx,
                    Mathf.Sin((a + 0.06f) * 1.8f) * g.bobAmp,
                    Mathf.Sin(a + 0.06f) * g.rz);
                g.root.position = pos;
                g.root.LookAt(next);
                float flap = Mathf.Sin(t * g.flapSpeed + g.phase) * 24f;
                g.leftWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
                g.rightWing.localRotation = Quaternion.Euler(0f, 0f, flap);
            }

            if (starbladePivot)
            {
                starbladePivot.localRotation = Quaternion.Euler(0f, t * 28f, 0f);
                starbladePivot.localPosition = new Vector3(0f, 0.98f + Mathf.Sin(t * 2.1f) * 0.08f, 0f);
            }
        }

        private void DiscoverNearby(Vector3 playerPos)
        {
            var weather = combat.WeatherManager;
            if (!weather || weather.Landmarks == null || !State ||
                State.Data.foundLandmarks.Count >= SanctuaryGameState.LandmarkCount) return;

            foreach (var point in weather.Landmarks)
            {
                // WHY: The arena beacons stand 11.5 m from the deck centers.
                float radius = point.id is "LanternQuay" or "OffshoreBossArena"
                    ? 14f : GenshinCombatController.WarTableRange;
                if ((point.position - playerPos).sqrMagnitude <= radius * radius)
                    State.RecordLandmarkVisited(point.index);
            }
        }

        private Interaction Resolve(Vector3 playerPos, out ChestSlot chest, out float distance)
        {
            chest = null;
            distance = float.PositiveInfinity;
            if (!combat || !State || Time.timeScale <= 0f || combat.PlayerHp <= 0f) return Interaction.None;
            var boss = combat.BossDirector;
            if (boss && boss.IsActive) return Interaction.None;
            if (combat.ActiveMode == GameScreenMode.Sit)
            {
                distance = 0f;
                return Interaction.Stand;
            }
            if (combat.ActiveMode != GameScreenMode.Play) return Interaction.None;

            Interaction best = Interaction.None;
            ChestSlot selected = null;
            float closest = float.PositiveInfinity;
            void Consider(Interaction kind, Vector3 position, float radius, ChestSlot candidate = null)
            {
                float d = (playerPos - position).sqrMagnitude;
                if (d > radius * radius || d >= closest) return;
                best = kind;
                selected = candidate;
                closest = d;
            }

            foreach (var slot in chests)
            {
                if (slot.opened || !slot.root || !slot.root.gameObject.activeInHierarchy) continue;
                Consider(Interaction.Chest, slot.root.position, 3.2f, slot);
            }
            if (UIManager && UIManager.isActiveAndEnabled)
            {
                if (cafe) Consider(Interaction.Cafe, cafe.position, 3.8f);
                if (forge) Consider(Interaction.Forge, forge.position, 3.8f);
                if (starbladePivot) Consider(Interaction.Forge, starbladePivot.parent.position, 2.4f);
                Consider(Interaction.Gate, combat.WarTablePosition, GenshinCombatController.WarTableRange);
            }
            if (combat.CanSit && combat.SitAnchors != null)
                foreach (var seat in combat.SitAnchors)
                    if (seat && seat.gameObject.activeInHierarchy)
                        Consider(Interaction.Rest, seat.position, combat.BenchInteractionRange);
            if (boss && boss.TryGetBeaconPosition(GameModeType.Campaign, out var quay))
                Consider(Interaction.Quay, quay, CampaignBossDirector.BeaconRadius);
            if (boss && boss.TryGetBeaconPosition(GameModeType.WorldBoss, out var crown))
                Consider(Interaction.Crown, crown, CampaignBossDirector.BeaconRadius);

            chest = selected;
            distance = Mathf.Sqrt(closest);
            return best;
        }

        public bool TryGetBestInteract(Vector3 playerPos, out string keyLabel, out string actionLabel, out float distance)
        {
            var kind = Resolve(playerPos, out _, out distance);
            keyLabel = kind == Interaction.None ? "" : "F";
            bool vi = State && State.Data.vietnamese;
            actionLabel = kind switch
            {
                Interaction.Chest => vi ? "Mở Rương" : "Open Chest",
                Interaction.Cafe => vi ? "Quán Cà Phê" : "Café",
                Interaction.Forge => vi ? "Vào Lò Rèn" : "Visit Forge",
                Interaction.Rest => vi ? "Ngồi nghỉ" : "Rest",
                Interaction.Stand => vi ? "Đứng dậy" : "Stand up",
                Interaction.Gate => State.GetLandmarkName("RiftBossArena"),
                Interaction.Quay => State.GetLandmarkName("LanternQuay"),
                Interaction.Crown => State.GetLandmarkName("OffshoreBossArena"),
                _ => ""
            };
            return kind != Interaction.None;
        }

        public bool TryExecuteBestInteract(Vector3 playerPos)
        {
            if (lastInteractionFrame == Time.frameCount) return false;
            var kind = Resolve(playerPos, out var chest, out _);
            if (kind == Interaction.None) return false;
            lastInteractionFrame = Time.frameCount;
            switch (kind)
            {
                case Interaction.Chest:
                    chest.opened = true;
                    chest.aura.gameObject.SetActive(false);
                    SanctuaryAudio.PlayChestOpen();
                    State.Data.ownedRelics.Add(chest.id);
                    State.Data.coins += 120;
                    State.Data.runeDust += 15;
                    State.Data.soulStones += 3;
                    State.NotifyStateChanged();
                    if (UIManager) UIManager.ShowNotice(State.Data.vietnamese
                        ? "Mở rương! +120 Vàng · +15 Bụi Ngọc · +3 Đá Hồn"
                        : "Chest opened! +120 Gold · +15 Dust · +3 Souls");
                    break;
                case Interaction.Rest:
                case Interaction.Stand:
                    combat.TriggerSitToggle();
                    break;
                case Interaction.Quay:
                case Interaction.Crown:
                    return combat.BossDirector.TryStartBeacon(kind == Interaction.Quay
                        ? GameModeType.Campaign : GameModeType.WorldBoss);
                case Interaction.Cafe:
                case Interaction.Forge:
                case Interaction.Gate:
                    if (kind == Interaction.Cafe) State.RecordLandmarkVisited(SanctuaryGameState.CafeLandmarkIndex);
                    UIManager.OpenWorldMenu(kind == Interaction.Gate ? GameScreenMode.Campaign : GameScreenMode.Shop,
                        kind == Interaction.Forge);
                    break;
            }
            return true;
        }
    }
}
