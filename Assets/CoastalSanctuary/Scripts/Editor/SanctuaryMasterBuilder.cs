#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using BlendMode = UnityEngine.Rendering.BlendMode;
using UnityEngine.SceneManagement;
using CoastalSanctuary.Runtime;
using Object = UnityEngine.Object;

namespace CoastalSanctuary.Editor
{
    public static class SanctuaryMasterBuilder
    {
        private const string Root = "Assets/CoastalSanctuary";
        private const string Settings = Root + "/Settings";
        private const string Materials = Root + "/Materials";
        private const string SkillMaterials = Materials + "/VFX";
        private const string Scenes = Root + "/Scenes";
        private const string UI = Root + "/Art/UI";
        private const string ScenePath = Scenes + "/CoastalSanctuary.unity";
        private const string PipelinePath = Settings + "/CoastalHDRPAsset.asset";
        private const string WaterPath = Materials + "/CoastalAfterlightWater.mat";

        private const string ShotDirectory = "Builds/Verification/";

        private const int ShotWidth = 1280;
        private const int ShotHeight = 720;
        private const int RoxieIndex = 2;

        private static readonly string[] HeroNames =
        {
            "Traveler", "Yuna", "Roxie", "Mira", "Orla", "Lyra"
        };

        private static readonly string[] HeroFiles =
        {
            "Traveler.vrm", "Yuna.vrm", "Alicia.vrm",
            "Mira.vrm", "Orla.vrm", "Lyra.glb"
        };

        private static readonly Color[] HeroColors =
        {
            new Color(0.76f, 0.58f, 0.28f),
            new Color(0.25f, 0.63f, 0.77f),
            new Color(0.72f, 0.19f, 0.25f),
            new Color(0.44f, 0.33f, 0.73f),
            new Color(0.24f, 0.61f, 0.48f),
            new Color(0.33f, 0.45f, 0.79f)
        };

        [MenuItem("Coastal Sanctuary/1. Build Complete Game")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build the sanctuary in Edit Mode.");

            if (!CanReplaceScene())
                return;

            try
            {
                ShowProgress("Preparing project settings", 0.04f);

                EnsureFolder(Settings);
                EnsureFolder(Materials);
                EnsureFolder(Scenes);

                EnsureRenderPipeline();

                if (PlayerSettings.colorSpace != ColorSpace.Linear)
                    PlayerSettings.colorSpace = ColorSpace.Linear;

                ShowProgress("Importing interface artwork", 0.14f);

                Sprite loading = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "/loading-sanctuary.jpg");
                var portraits = new Sprite[HeroNames.Length];

                for (int i = 0; i < HeroNames.Length; i++)
                    portraits[i] = ImportSprite(
                        UI + "/Portraits/" + HeroNames[i] + ".png", 256);

                ShowProgress("Preparing shaders and materials", 0.24f);

                Shader characterShader = RequireShader("CoastalGenshinCharacter");
                Shader waterShader = RequireShader("CoastalAfterlightWater");
                Material waterMaterial = EnsureMaterial(WaterPath, waterShader);

                ShowProgress("Building the sanctuary", 0.32f);

                Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var world = SanctuaryWorldBuilder.BuildSanctuaryWorld(waterMaterial, characterShader);

                if (world.HeroSpawn == null)
                    throw new InvalidOperationException("The world has no hero spawn.");

                var systems = new GameObject("GameSystems");
                systems.AddComponent<SanctuaryGameState>();

                var boss = systems.AddComponent<CampaignBossDirector>();
                var ui = systems.AddComponent<GenshinUIManager>();
                systems.AddComponent<SanctuaryPlaytestCapture>();

                var player = new GameObject("HeroContainer");
                player.transform.SetPositionAndRotation(
                    world.HeroSpawn.position, world.HeroSpawn.rotation);

                var controller = player.AddComponent<CharacterController>();
                controller.height = 1.8f;
                controller.radius = 0.35f;
                controller.center = new Vector3(0f, 0.9f, 0f);
                controller.stepOffset = 0.3f;
                controller.slopeLimit = 48f;
                controller.skinWidth = 0.035f;
                controller.minMoveDistance = 0f;

                var combat = player.AddComponent<GenshinCombatController>();
                var heroes = new GameObject[HeroNames.Length];
                var weapons = new GameObject[HeroNames.Length];

                ShowProgress("Building real CC0 Humanoid animation controller", 0.38f);
                RuntimeAnimatorController heroController =
                    HumanoidAnimationControllerBuilder.BuildOrLoad();

                GameObject astrolabe = LoadModel("Astrolabe.glb");

                for (int i = 0; i < HeroNames.Length; i++)
                {
                    ShowProgress("Preparing " + HeroNames[i], 0.42f + i * 0.06f);

                    GameObject source = LoadModel(HeroFiles[i]);
                    GameObject hero = source != null
                        ? InstantiateModel(source, player.transform)
                        : CreateStandIn(i, player.transform, characterShader);

                    hero.name = source != null
                        ? HeroNames[i]
                        : HeroNames[i] + " [PENDING_UNIVRM_IMPORT]";

                    hero.transform.localPosition = Vector3.zero;
                    hero.transform.localRotation = Quaternion.identity;
                    hero.SetActive(true);

                    if (heroController != null)
                    {
                        var anim = GetOrAdd<Animator>(hero);
                        // Keep native Humanoid avatar on VRM heroes so real CC0 mocap retargets cleanly!
                        anim.runtimeAnimatorController = heroController;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }

                    var visual = GetOrAdd<HeroVisualUpgrader>(hero);
                    visual.HeroName = HeroNames[i];
                    visual.IsGoddess = false;
                    // Keep UniVRM's native MToon look clean on VRMs or upgrade gently without breaking skin
                    if (!HeroFiles[i].EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                    {
                        visual.UpgradeMaterials(Materials + "/Heroes/" + HeroNames[i]);
                    }
                    else
                    {
                        visual.UpgradeMaterials(Materials + "/Heroes/" + HeroNames[i]);
                    }

                    if (!HeroFiles[i].EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                        GetOrAdd<HeroSecondaryMotion>(hero);

                    if (i == RoxieIndex && astrolabe != null)
                    {
                        GameObject weapon = InstantiateModel(astrolabe, hero.transform);
                        SanctuaryWorldBuilder.UpgradeModelMaterials(weapon, AssetDatabase.GetAssetPath(astrolabe));
                        weapon.name = "Astrolabe";
                        weapon.SetActive(true);
                        foreach (Transform child in weapon.GetComponentsInChildren<Transform>(true))
                        {
                            if (child.name == "Chiffon_L" || child.name == "Chiffon_R" ||
                                child.name == "Evenstar" || child.name == "Lunette" ||
                                child.name == "Talon_L" || child.name == "Talon_R")
                            {
                                child.gameObject.SetActive(false);
                            }
                        }

                        if (visual.BindWeaponSocket(weapon, false) != null)
                        {
                            weapon.transform.localRotation = Quaternion.Euler(14f, 0f, -12f);
                        }
                        weapons[i] = weapon;
                    }

                    heroes[i] = hero;
                    hero.SetActive(i == RoxieIndex);
                }

                AssetDatabase.SaveAssets();

                ShowProgress("Connecting camera and gameplay", 0.82f);

                Camera camera = CreateMainCamera(player.transform);
                var rig = GetOrAdd<GenshinCameraRig>(camera.gameObject);

                // Plaza HDR ReflectionProbe for metallic bronze rails, Starblade steel, obsidian Boss 2204, and wet stone
                var probeGo = new GameObject("PlazaHDRReflectionProbe");
                probeGo.transform.position = new Vector3(0f, 4.5f, 0f);
                var probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                probe.resolution = 256;
                probe.hdr = true;
                probe.boxProjection = true;
                probe.size = new Vector3(85f, 36f, 85f);
                probe.intensity = 1.05f;
                var hdProbe = GetOrAdd<HDAdditionalReflectionData>(probeGo);
                hdProbe.mode = ProbeSettings.Mode.Realtime;
                hdProbe.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
                hdProbe.influenceVolume.boxSize = probe.size;

                rig.GameplayTarget = player.transform;
                rig.ShowcaseTarget = world.ShowcasePedestal;
                rig.FreeLookEnabled = true;
                rig.ReducedMotion = false;

                combat.CameraRig = rig;
                combat.HeroContainer = player.transform;
                combat.ShowcasePedestal = world.ShowcasePedestal;
                combat.HeroModels = heroes;
                combat.WeaponModels = weapons;
                combat.MeleeHeroIndex = RoxieIndex;
                combat.RangedHeroIndex = 5; // Lyra
                combat.SitAnchors = world.SitAnchors;
                combat.BossDirector = boss;
                combat.WeatherManager = world.WeatherManager;

                boss.PlayerTransform = player.transform;
                boss.CombatController = combat;

                var bossSO = new SerializedObject(boss);
                bossSO.FindProperty("boss2204Model").objectReferenceValue = PrepareColabPrefab("boss_2204");
                bossSO.FindProperty("eliteSentinelModel").objectReferenceValue = PrepareColabPrefab("elite_rift_sentinel");
                bossSO.ApplyModifiedPropertiesWithoutUndo();

                ui.LoadingArtwork = loading;
                ui.HeroPortraits = portraits;
                string headingFontPath = File.Exists(UI + "/Fonts/CormorantGaramond-Bold.ttf")
                    ? UI + "/Fonts/CormorantGaramond-Bold.ttf"
                    : File.Exists(UI + "/Fonts/PlayfairDisplay-Bold.ttf")
                        ? UI + "/Fonts/PlayfairDisplay-Bold.ttf"
                        : UI + "/Fonts/NotoSerif-Bold.ttf";
                if (File.Exists(headingFontPath))
                {
                    AssetDatabase.ImportAsset(headingFontPath, ImportAssetOptions.ForceSynchronousImport);
                    ui.HeadingFont = AssetDatabase.LoadAssetAtPath<Font>(headingFontPath);
                }
                string bodyFontPath = File.Exists(UI + "/Fonts/BeVietnamPro-SemiBold.ttf")
                    ? UI + "/Fonts/BeVietnamPro-SemiBold.ttf"
                    : UI + "/Fonts/NotoSans-Medium.ttf";
                if (File.Exists(bodyFontPath))
                {
                    AssetDatabase.ImportAsset(bodyFontPath, ImportAssetOptions.ForceSynchronousImport);
                    ui.BodyFont = AssetDatabase.LoadAssetAtPath<Font>(bodyFontPath);
                }
                string chromeDir = UI + "/Chrome";
                ui.UiBtnGold = ImportChromeSprite(chromeDir + "/ui_btn_gold.png", Vector4.zero);
                ui.UiHpFrame = ImportChromeSprite(chromeDir + "/ui_hp_frame.png", new Vector4(54, 14, 54, 14));
                ui.UiHpFillJade = ImportChromeSprite(chromeDir + "/ui_hp_fill_jade.png", Vector4.zero);
                ui.UiBossHpFrame = ImportChromeSprite(chromeDir + "/ui_boss_hp_frame.png", Vector4.zero);
                ui.UiBossFillCrimson = ImportChromeSprite(chromeDir + "/ui_boss_fill_crimson.png", Vector4.zero);
                ui.UiPartySlot = ImportChromeSprite(chromeDir + "/ui_party_slot.png", Vector4.zero);
                ui.UiQuestPlaque = ImportChromeSprite(chromeDir + "/ui_quest_plaque.png", Vector4.zero);
                ui.UiModalFrame = ImportChromeSprite(chromeDir + "/ui_modal_frame.png", new Vector4(96, 96, 96, 96));
                ui.UiTabActive = ImportChromeSprite(chromeDir + "/ui_tab_active.png", Vector4.zero);
                ui.UiCardFrame = ImportChromeSprite(chromeDir + "/ui_card_frame.png", new Vector4(56, 52, 56, 52));
                ui.UiDividerGold = ImportChromeSprite(chromeDir + "/ui_divider_gold.png", Vector4.zero);
                ui.UiMinimapRing = ImportChromeSprite(chromeDir + "/ui_minimap_ring.png", Vector4.zero);
                ui.UiKeycap = ImportChromeSprite(chromeDir + "/ui_keycap.png", Vector4.zero);
                string aliciaPortraitPath = UI + "/Portraits/portrait_alicia.png";
                if (File.Exists(aliciaPortraitPath))
                {
                    var aliciaPortrait = ImportChromeSprite(aliciaPortraitPath, Vector4.zero);
                    if (aliciaPortrait && portraits != null && portraits.Length > RoxieIndex)
                        portraits[RoxieIndex] = aliciaPortrait;
                    ui.HeroPortraits = portraits;
                }
                ui.HudCombatIcon = ImportChromeSprite(chromeDir + "/hud_combat.png", Vector4.zero);
                ui.HudHeroesIcon = ImportChromeSprite(chromeDir + "/hud_heroes.png", Vector4.zero);
                ui.HudGearIcon = ImportChromeSprite(chromeDir + "/hud_gear.png", Vector4.zero);
                ui.HudShopIcon = ImportChromeSprite(chromeDir + "/hud_shop.png", Vector4.zero);
                ui.HudWeatherIcon = ImportChromeSprite(chromeDir + "/hud_weather.png", Vector4.zero);
                ui.HudMapIcon = ImportChromeSprite(chromeDir + "/hud_map.png", Vector4.zero);
                ui.HudSettingsIcon = ImportChromeSprite(chromeDir + "/hud_settings.png", Vector4.zero);
                ui.HudCloseIcon = ImportChromeSprite(chromeDir + "/hud_close.png", Vector4.zero);
                ui.HudQuestStarIcon = ImportChromeSprite(chromeDir + "/hud_quest_star.png", Vector4.zero);
                ui.VfxSlashArc = ImportChromeSprite(Root + "/Art/VFX/vfx_slash_arc.png", Vector4.zero);
                ui.VfxAstrolabe = ImportChromeSprite(Root + "/Art/VFX/vfx_astrolabe_circle.png", Vector4.zero);
                ui.VfxShockwave = ImportChromeSprite(Root + "/Art/VFX/vfx_shockwave_ring.png", Vector4.zero);
                ui.VfxStarFlare = ImportChromeSprite(Root + "/Art/VFX/vfx_star_flare.png", Vector4.zero);
                if (!ui.VfxSlashArc || !ui.VfxAstrolabe || !ui.VfxShockwave || !ui.VfxStarFlare)
                    throw new InvalidOperationException("Missing elemental sprite in Art/VFX.");
                combat.VfxSlashArc = ui.VfxSlashArc.texture;
                boss.VfxAstrolabe = combat.VfxAstrolabe = ui.VfxAstrolabe.texture;
                boss.VfxShockwave = combat.VfxShockwave = ui.VfxShockwave.texture;
                combat.VfxStarFlare = ui.VfxStarFlare.texture;
                CreateSkillVfx(combat);
                ui.EquipmentIcons = LoadSpriteBatch(UI + "/Icons", new[]
                {
                    "eq_weapon.png", "eq_armor.png", "eq_helm.png",
                    "eq_boots.png", "eq_ring.png", "eq_amulet.png"
                });
                ui.RuneIcons = LoadSpriteBatch(UI + "/Icons", new[]
                {
                    "rune_atk.png", "rune_crit.png", "rune_hp.png",
                    "rune_def.png", "rune_cdr.png", "rune_lifesteal.png"
                });
                ui.SkillIcons = LoadSpriteBatch(UI + "/Icons", new[]
                {
                    "skill_attack.png", "skill_q.png", "skill_w.png",
                    "skill_e.png", "skill_r.png", "skill_dash.png"
                });

                var living = systems.AddComponent<SanctuaryLivingWorld>();
                living.PlayerTransform = player.transform;
                living.ShrineStone = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/World_Stone_0.mat");
                living.ShrineAlloy = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/World_Stone_1.mat");
                living.UIManager = ui;
                living.HeroController = heroController;
                string softDotPath = Root + "/Art/Environment/PBR/soft_particle_dot.png";
                Texture2D softDot = null;
                if (File.Exists(softDotPath))
                {
                    AssetDatabase.ImportAsset(softDotPath, ImportAssetOptions.ForceSynchronousImport);
                    softDot = AssetDatabase.LoadAssetAtPath<Texture2D>(softDotPath);
                    living.SoftParticleTex = softDot;
                }
                Shader partS = RequireShader("CoastalSanctuary/Particles");
                Shader litS = RequireShader("HDRP/Lit");
                var gm = EnsureSimpleMat("LivingGlowGold", partS, new Color(1f, 0.78f, 0.34f, 0.72f), true, softDot);
                var sm = EnsureSimpleMat("LivingGlowSapphire", partS, new Color(0.28f, 0.78f, 1f, 0.62f), true, softDot);
                var pm = EnsureSimpleMat("LivingPetalSoft", partS, new Color(1f, 0.94f, 0.97f, 0.81f), false, softDot);
                living.GlowGoldTemplate = gm;
                living.GlowSapphireTemplate = sm;
                living.PetalTemplate = pm;
                living.GullBodyTemplate = EnsureSimpleMat("LivingGullBody", litS, new Color(0.95f, 0.96f, 0.98f, 1f), false, null, true);
                living.GullTipTemplate = EnsureSimpleMat("LivingGullTip", litS, new Color(0.18f, 0.22f, 0.29f, 1f), false, null, true);
                living.CafeNpcModel = heroes.Length > 4 ? heroes[4] : null;
                living.ForgeNpcModel = heroes.Length > 0 ? heroes[0] : null;
                living.TreasureChestModel = PrepareColabPrefab("sanctuary_treasure_chest");
                living.StarbladeModel = PrepareColabPrefab("legendary_starblade");
                ui.Combat = combat;
                ui.CameraRig = rig;
                ui.Weather = world.WeatherManager;
                ui.Boss = boss;

                ShowProgress("Baking Vietnamese TMP SDF fonts & top-down minimap", 0.91f);
                SanctuaryUiAssetBaker.BakeAndWireFonts(ui);
                SanctuaryUiAssetBaker.BakeAndWireTopDownMinimap(ui, world.WeatherManager, player);

                ShowProgress("Saving the game scene", 0.95f);

                EditorSceneManager.MarkSceneDirty(scene);

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save " + ScenePath);

                RegisterBuildScene();
                AssetDatabase.SaveAssets();

                Selection.activeGameObject = player;

                Debug.Log("Coastal Sanctuary built successfully at " + ScenePath);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Coastal Sanctuary/2. Capture Verification Shots")]
        public static void CaptureVerificationShots()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Capture verification shots in Edit Mode.");

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new FileNotFoundException("Build Coastal Sanctuary first.", ScenePath);

            if (!CanReplaceScene())
                return;

            Directory.CreateDirectory(ShotDirectory);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Camera mainCamera = Camera.main;

            if (mainCamera == null)
                mainCamera = Object.FindFirstObjectByType<Camera>();

            if (mainCamera == null)
                throw new InvalidOperationException("The sanctuary has no camera.");

            var captureObject = new GameObject("VerificationCamera")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            GameObject rain = null;
            Material rainMaterial = null;
            Light sun = FindSun();

            Quaternion oldSunRotation = sun != null
                ? sun.transform.rotation
                : Quaternion.identity;

            Color oldSunColor = sun != null ? sun.color : Color.white;
            float oldSunIntensity = sun != null ? sun.intensity : 1f;

            float oldWetness = Shader.GetGlobalFloat("_SanctuaryWetness");
            float oldCloud = Shader.GetGlobalFloat("_SanctuaryCloud");
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var weather = Object.FindFirstObjectByType<SanctuaryWeatherManager>();
            Material rainSky = null;

            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Shader.SetGlobalFloat("_SanctuaryWetness", 1f);
                Shader.SetGlobalFloat("_SanctuaryCloud", 0.48f);
                Camera camera = captureObject.AddComponent<Camera>();
                camera.CopyFrom(mainCamera);
                camera.enabled = false;
                camera.targetTexture = null;
                camera.aspect = (float)ShotWidth / ShotHeight;
                camera.nearClipPlane = 0.04f;
                camera.farClipPlane = Mathf.Max(1000f, camera.farClipPlane);
                camera.allowHDR = true;
                camera.allowMSAA = false;
                camera.useOcclusionCulling = false;

                ConfigureCamera(camera);

                var combat = Object.FindFirstObjectByType<GenshinCombatController>();
                Transform player = combat != null
                    ? combat.transform
                    : FindLandmark(scene, "HeroContainer", "HeroSpawn");

                Vector3 origin = player != null ? player.position : Vector3.zero;

                GameObject roxie = combat != null &&
                    combat.HeroModels != null &&
                    combat.HeroModels.Length > RoxieIndex
                    ? combat.HeroModels[RoxieIndex]
                    : null;

                Vector3 plaza = LandmarkPosition(
                    scene, origin, "PlazaFountain", "Fountain", "CentralPlaza", "Plaza");

                Vector3 cafe = LandmarkPosition(
                    scene, new Vector3(21.9f, 0f, -0.7f),
                    "CafePergola", "CaféPergola", "Pergola", "Cafe", "Café");

                Vector3 garden = LandmarkPosition(
                    scene, new Vector3(-20.5f, 0f, -0.7f),
                    "WinterGarden", "Garden");

                SetSun(sun, new Vector3(21f, -118f, 0f),
                    new Color(1f, 0.78f, 0.54f), 5.80f);

                if (roxie != null && roxie.TryGetComponent<HeroVisualUpgrader>(out var roxieUp))
                    roxieUp.ApplyGracefulIdleFallback();

                ShowProgress("Capturing Afterlight Arched Hall & Reflecting Pool", 0.16f);
                Capture(camera, "01-afterlight-plaza-mirror.png",
                    new Vector3(5.6f, 2.5f, 8.8f),
                    new Vector3(-5.8f, 2.4f, -3.2f), 50f);

                ShowProgress("Capturing Afterlight Coastal Café Alcove", 0.34f);
                Capture(camera, "02-afterlight-cafe-pbr.png",
                    new Vector3(-0.5f, 2.4f, 6.8f),
                    new Vector3(10.0f, 1.55f, -0.8f), 50f);

                ShowProgress("Capturing Afterlight Sea Horizon & Colonnade", 0.52f);
                Capture(camera, "03-unity-terrain-mountains.png",
                    new Vector3(-6.2f, 3.2f, -7.8f),
                    new Vector3(3.2f, 1.2f, 9.5f), 52f);

                ShowProgress("Capturing Arched Mullions & Sunbeams", 0.68f);
                Capture(camera, "10-afterlight-winter-garden.png",
                    new Vector3(6.8f, 2.2f, -7.2f),
                    new Vector3(-11.2f, 3.4f, 1.2f), 52f);

                ShowProgress("Capturing Afterlight rain across wet stone & pool", 0.86f);
                SetSun(sun, new Vector3(18f, 118f, 0f),
                    new Color(0.62f, 0.76f, 0.96f), 4.2f);

                Shader.SetGlobalFloat("_SanctuaryWetness", 1.0f);
                Shader.SetGlobalFloat("_SanctuaryCloud", 0.92f);
                var storm = captureObject.AddComponent<Volume>();
                storm.isGlobal = true;
                storm.priority = 100f;
                var fog = storm.profile.Add<Fog>();
                fog.colorMode.Override(FogColorMode.SkyColor);
                fog.meanFreePath.Override(180f);
                fog.albedo.Override(new Color(0.66f, 0.76f, 0.90f));

                rain = CreateVerificationRain(
                    new Vector3(0f, 1.5f, 2.0f), out rainMaterial);

                Capture(camera, "09-afterlight-rain-wet.png",
                    new Vector3(5.6f, 2.5f, 8.8f),
                    new Vector3(-5.8f, 2.4f, -3.2f), 50f);

                Debug.Log("Saved verification shots to " + ShotDirectory);
            }
            finally
            {
                if (sun != null)
                {
                    sun.transform.rotation = oldSunRotation;
                    sun.color = oldSunColor;
                    sun.intensity = oldSunIntensity;
                }

                Shader.SetGlobalFloat("_SanctuaryWetness", oldWetness);
                Shader.SetGlobalFloat("_SanctuaryCloud", oldCloud);
                ShaderUtil.allowAsyncCompilation = oldAsync;
                if (rainSky) Object.DestroyImmediate(rainSky);

                if (rain != null)
                    Object.DestroyImmediate(rain);

                if (rainMaterial != null)
                    Object.DestroyImmediate(rainMaterial);

                Object.DestroyImmediate(captureObject);
                EditorUtility.ClearProgressBar();
            }
        }

        private static void EnsureRenderPipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(PipelinePath);
            if (!pipeline)
            {
                pipeline = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            var settings = pipeline.currentPlatformRenderPipelineSettings;
            settings.supportedLitShaderMode = RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly;
            settings.msaaSampleCount = MSAASamples.None;
            settings.supportSSR = true;
            settings.supportSSAO = true;
            settings.supportVolumetrics = true;
            settings.supportMotionVectors = true;
            settings.supportRayTracing = false;
            settings.supportVFXRayTracing = false;
            settings.supportWater = false;
            settings.supportVolumetricClouds = false;
            settings.hdShadowInitParams.maxDirectionalShadowMapResolution = 4096;
            settings.hdShadowInitParams.directionalShadowFilteringQuality = HDShadowFilteringQuality.Medium;
            pipeline.currentPlatformRenderPipelineSettings = settings;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureCamera(Camera camera)
        {
            var data = GetOrAdd<HDAdditionalCameraData>(camera.gameObject);
            data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            data.volumeLayerMask = ~0;
            data.volumeAnchorOverride = camera.transform;
            data.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.SMAAQuality = HDAdditionalCameraData.SMAAQualityLevel.High;
            data.customRenderingSettings = true;
            foreach (var field in new[] {
                FrameSettingsField.LitShaderMode, FrameSettingsField.ShadowMaps,
                FrameSettingsField.ContactShadows, FrameSettingsField.SSR, FrameSettingsField.SSAO,
                FrameSettingsField.AtmosphericScattering, FrameSettingsField.Volumetrics,
                FrameSettingsField.Postprocess, FrameSettingsField.ExposureControl,
                FrameSettingsField.Bloom, FrameSettingsField.ColorGrading, FrameSettingsField.Tonemapping
            })
            {
                data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
                data.renderingPathCustomFrameSettings.SetEnabled(field, true);
            }
        }

        private static GameObject PrepareColabPrefab(string name)
        {
            const string folder = Root + "/Prefabs";
            EnsureFolder(folder);
            string path = Root + "/Art/ColabA100/" + name + "_a100.glb";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!source) throw new FileNotFoundException("Missing Colab model", path);

            var instance = Object.Instantiate(source);
            try
            {
                instance.name = source.name;
                SanctuaryWorldBuilder.UpgradeModelMaterials(instance, path);
                return PrefabUtility.SaveAsPrefabAsset(instance, folder + "/" + name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static Material EnsureSimpleMat(
            string name, Shader shader, Color color, bool additive, Texture2D tex, bool opaque = false)
        {
            string path = Materials + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_BaseMap") && tex != null) mat.SetTexture("_BaseMap", tex);
            if (opaque)
            {
                mat.SetFloat("_Smoothness", 0.22f);
                HDMaterial.ValidateMaterial(mat);
            }
            else
            {
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.renderQueue = additive ? 3050 : 3000;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite[] LoadSpriteBatch(string folder, string[] fileNames)
        {
            var sprites = new Sprite[fileNames.Length];
            for (int i = 0; i < fileNames.Length; i++)
            {
                string path = folder + "/" + fileNames[i];
                if (!File.Exists(path)) continue;
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return sprites;
        }

        private static Sprite ImportSprite(string path, int maxSize)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                if (importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    importer.maxTextureSize != maxSize ||
                    importer.mipmapEnabled ||
                    !importer.alphaIsTransparency)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.maxTextureSize = maxSize;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.sRGBTexture = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

            if (sprite == null)
            {
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is Sprite importedSprite)
                        return importedSprite;
                }

                Debug.LogWarning("Sprite unavailable. Check the WebP importer for " + path);
            }

            return sprite;
        }

        private static Shader RequireShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName) ??
                            Shader.Find("CoastalSanctuary/" + shaderName) ??
                            Shader.Find("Coastal Sanctuary/" + shaderName);

            if (shader != null)
                return shader;

            foreach (string guid in AssetDatabase.FindAssets(shaderName + " t:Shader"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                shader = AssetDatabase.LoadAssetAtPath<Shader>(path);

                if (shader != null &&
                    (string.Equals(Path.GetFileNameWithoutExtension(path), shaderName,
                         StringComparison.OrdinalIgnoreCase) ||
                     shader.name.EndsWith("/" + shaderName, StringComparison.Ordinal)))
                    return shader;
            }

            throw new InvalidOperationException("Required shader unavailable: " + shaderName);
        }

        private static Material EnsureMaterial(string path, Shader shader)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader)
                {
                    name = Path.GetFileNameWithoutExtension(path)
                };

                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        private static GameObject LoadModel(string fileName)
        {
            string[] folders =
            {
                Root + "/Art/Characters/",
                Root + "/Art/Heroes/",
                Root + "/Art/Models/",
                Root + "/Art/Weapons/",
                Root + "/Models/",
                Root + "/Characters/"
            };

            foreach (string folder in folders)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(
                    folder + fileName);

                if (asset != null)
                    return asset;
            }

            string name = Path.GetFileNameWithoutExtension(fileName);
            string[] guids = AssetDatabase.FindAssets(name, new[] { "Assets" });

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                if (!string.Equals(Path.GetFileName(path), fileName,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (asset != null)
                    return asset;
            }

            return null;
        }

        private static GameObject InstantiateModel(GameObject source, Transform parent)
        {
            GameObject instance = PrefabUtility.IsPartOfPrefabAsset(source)
                ? PrefabUtility.InstantiatePrefab(source, parent) as GameObject
                : Object.Instantiate(source, parent, false);

            if (instance == null)
                throw new InvalidOperationException("Could not instantiate " + source.name);

            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            return instance;
        }

        private static GameObject CreateStandIn(int index, Transform parent, Shader shader)
        {
            var hero = new GameObject(HeroNames[index] + " [PENDING_UNIVRM_IMPORT]");
            hero.transform.SetParent(parent, false);

            Material cloth = StandInMaterial(HeroNames[index] + "Cloth",
                shader, HeroColors[index]);

            Material skin = StandInMaterial("Skin", shader,
                new Color(0.94f, 0.74f, 0.61f));

            Material hair = StandInMaterial(HeroNames[index] + "Hair", shader,
                Color.Lerp(HeroColors[index], new Color(0.12f, 0.09f, 0.13f), 0.68f));

            Material trim = StandInMaterial("Trim", shader,
                new Color(0.85f, 0.66f, 0.32f));

            Material boots = StandInMaterial("Boots", shader,
                new Color(0.14f, 0.11f, 0.15f));

            Transform t = hero.transform;

            Part(t, "Tunic", PrimitiveType.Capsule, cloth,
                new Vector3(0f, 1.04f, 0f), new Vector3(0.43f, 0.34f, 0.30f));

            Part(t, "Cloak", PrimitiveType.Capsule, cloth,
                new Vector3(0f, 0.94f, -0.15f), new Vector3(0.54f, 0.47f, 0.19f),
                new Vector3(12f, 0f, 0f));

            Part(t, "Mantle", PrimitiveType.Sphere, cloth,
                new Vector3(0f, 1.29f, -0.035f), new Vector3(0.59f, 0.20f, 0.35f));

            Part(t, "Sash", PrimitiveType.Sphere, trim,
                new Vector3(0f, 0.94f, 0f), new Vector3(0.44f, 0.10f, 0.32f));

            Part(t, "Neck", PrimitiveType.Capsule, skin,
                new Vector3(0f, 1.39f, 0f), new Vector3(0.15f, 0.10f, 0.15f));

            Part(t, "Head", PrimitiveType.Sphere, skin,
                new Vector3(0f, 1.565f, 0.015f), new Vector3(0.32f, 0.39f, 0.31f));

            Part(t, "Hair", PrimitiveType.Sphere, hair,
                new Vector3(0f, 1.65f, -0.025f), new Vector3(0.36f, 0.29f, 0.35f));

            Part(t, "BackHair", PrimitiveType.Capsule, hair,
                new Vector3(0f, 1.44f, -0.125f), new Vector3(0.34f, 0.24f, 0.17f));

            Part(t, "Brooch", PrimitiveType.Sphere, trim,
                new Vector3(0f, 1.27f, 0.155f), Vector3.one * 0.075f);

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "_L" : "_R";

                Part(t, "Sleeve" + suffix, PrimitiveType.Capsule, cloth,
                    new Vector3(side * 0.275f, 1.115f, 0f),
                    new Vector3(0.145f, 0.205f, 0.145f),
                    new Vector3(0f, 0f, side * 11f));

                Part(t, "Hand" + suffix, PrimitiveType.Sphere, skin,
                    new Vector3(side * 0.32f, 0.887f, 0.025f),
                    new Vector3(0.11f, 0.15f, 0.115f));

                Part(t, "Leg" + suffix, PrimitiveType.Capsule, boots,
                    new Vector3(side * 0.115f, 0.49f, 0f),
                    new Vector3(0.185f, 0.37f, 0.19f));

                Part(t, "Boot" + suffix, PrimitiveType.Capsule, boots,
                    new Vector3(side * 0.115f, 0.125f, 0.035f),
                    new Vector3(0.19f, 0.125f, 0.255f));

                Part(t, "Fringe" + suffix, PrimitiveType.Capsule, hair,
                    new Vector3(side * 0.14f, 1.56f, 0.075f),
                    new Vector3(0.075f, 0.125f, 0.085f),
                    new Vector3(0f, 0f, side * 9f));

                Part(t, "Eye" + suffix, PrimitiveType.Sphere, boots,
                    new Vector3(side * 0.063f, 1.575f, 0.156f),
                    new Vector3(0.027f, 0.042f, 0.018f));
            }

            return hero;
        }

        private static Material StandInMaterial(string name, Shader shader, Color color)
        {
            Material material = EnsureMaterial(
                Materials + "/Pending_" + name + ".mat", shader);

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Part(Transform parent, string name, PrimitiveType type,
            Material material, Vector3 position, Vector3 scale, Vector3 angles = default)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(angles);

            if (part.TryGetComponent<Collider>(out var collider))
                Object.DestroyImmediate(collider);

            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Camera CreateMainCamera(Transform player)
        {
            Camera camera = Camera.main;

            if (camera == null)
                camera = new GameObject("Main Camera").AddComponent<Camera>();

            camera.gameObject.tag = "MainCamera";
            camera.enabled = true;
            camera.fieldOfView = 52f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 1000f;
            camera.allowHDR = true;
            camera.allowMSAA = false;

            camera.transform.position = player.position -
                player.forward * 4.8f + Vector3.up * 2.4f;

            camera.transform.LookAt(player.position + Vector3.up * 1.25f);

            if (Object.FindFirstObjectByType<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();

            ConfigureCamera(camera);
            return camera;
        }

        private static void Capture(Camera camera, string fileName,
            Vector3 position, Vector3 target, float fieldOfView)
        {
            camera.transform.SetPositionAndRotation(
                position, Quaternion.LookRotation(target - position, Vector3.up));

            camera.fieldOfView = fieldOfView;

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture buffer = null;
            Texture2D image = null;

            try
            {
                buffer = RenderTexture.GetTemporary(
                    ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB, 1);

                camera.targetTexture = buffer;
                // WHY: Initialize HDRP and exposure before the reflected view, then resolve the final image.
                camera.Render();
                foreach (var mirror in Object.FindObjectsByType<PlanarMirrorReflection>(FindObjectsSortMode.None))
                    mirror.RenderOnce(camera);

                camera.Render();

                RenderTexture.active = buffer;

                image = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };

                image.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0, false);
                image.Apply(false, false);

                File.WriteAllBytes(Path.Combine(ShotDirectory, fileName),
                    image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;

                if (image != null)
                    Object.DestroyImmediate(image);

                if (buffer != null)
                    RenderTexture.ReleaseTemporary(buffer);
            }
        }

        private static Texture2D ImportSkillTexture(string name, bool repeatU = false, bool repeatV = false)
        {
            string path = Root + "/Art/VFX/vfx_" + name + "_2k.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new FileNotFoundException("Missing skill texture.", path);

            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapModeU = repeatU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.wrapModeV = repeatV ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void PrepareSkillVfx() => CreateSkillVfx(null);

        private static void CreateSkillVfx(GenshinCombatController combat)
        {
            EnsureFolder(SkillMaterials);
            Shader shader = RequireShader("CoastalSanctuary/SkillVFX");
            Material Save(string name, Texture2D texture, int mask, Vector4 scroll = default, float tiles = 1f)
            {
                if (!texture) throw new InvalidOperationException("Missing texture for " + name);
                var mat = EnsureMaterial(SkillMaterials + "/SkillVfx_" + name + ".mat", shader);
                mat.SetTexture("_MainTex", texture);
                mat.SetTextureScale("_MainTex", new Vector2(tiles, 1f));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetColor("_RimColor", new Color(2.2f, 1.7f, .65f));
                mat.SetVector("_ScrollSpeed", scroll);
                mat.SetFloat("_SoftMask", mask);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(mask == 3 ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                return mat;
            }

            var ribbon = ImportSkillTexture("slash_ribbon", true);
            var shield = ImportSkillTexture("aegis_hex");
            var vortex = ImportSkillTexture("vortex_curtain", true, true);
            var burst = ImportSkillTexture("impact_burst");
            var mandala = ImportSkillTexture("burst_mandala");
            var ring = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/VFX/vfx_shockwave_ring.png");
            var ribbonMat = Save("RibbonAdd", ribbon, 1, new Vector4(-.32f, 0f, 0f, 0f));
            var shieldMat = Save("ShieldDome", shield, 3);
            var vortexMat = Save("VortexAdd", vortex, 1, new Vector4(-.32f, -.26f, .13f, -.15f), 4f);
            var burstMat = Save("BurstAdd", burst, 2);
            var mandalaMat = Save("MandalaAdd", mandala, 2);
            var ringMat = Save("RingAdd", ring, 2);
            if (!combat) return;

            combat.VfxSlashRibbon = ribbon;
            combat.VfxAegisHex = shield;
            combat.VfxVortexCurtain = vortex;
            combat.VfxImpactBurst = burst;
            combat.VfxBurstMandala = mandala;
            combat.SkillVfxRibbonAdd = ribbonMat;
            combat.SkillVfxShieldDome = shieldMat;
            combat.SkillVfxVortexAdd = vortexMat;
            combat.SkillVfxBurstAdd = burstMat;
            combat.SkillVfxMandalaAdd = mandalaMat;
            combat.SkillVfxRingAdd = ringMat;
        }

        private static Sprite ImportChromeSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(assetPath))
                return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = importer.textureType != TextureImporterType.Sprite
                    || importer.spriteImportMode != SpriteImportMode.Single
                    || !importer.alphaIsTransparency
                    || importer.mipmapEnabled
                    || importer.spriteBorder != border;
                if (dirty)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.spriteBorder = border;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static GameObject CreateVerificationRain(
            Vector3 origin, out Material material)
        {
            material = null;

            Shader shader = RequireShader("CoastalSanctuary/Particles");

            if (shader == null)
                return null;

            var rain = new GameObject("VerificationRain")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            try
            {
                rain.transform.position = origin + Vector3.up * 10.5f;
                rain.transform.rotation = Quaternion.Euler(79f, 16f, 0f);

                var particles = rain.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                particles.useAutoRandomSeed = false;
                particles.randomSeed = 217u;

                var main = particles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = 1.0f;
                main.startSpeed = 14.5f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
                main.maxParticles = 4500;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new Color(0.76f, 0.86f, 0.98f, 0.34f);

                var emission = particles.emission;
                emission.rateOverTime = 3600f;

                var shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(24f, 24f, 1f);

                material = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    renderQueue = (int)RenderQueue.Transparent
                };
                if (material.HasProperty("_SoftStreak"))
                    material.SetFloat("_SoftStreak", 1f);
                if (material.HasProperty("_BaseMap"))
                    material.SetTexture("_BaseMap", Texture2D.whiteTexture);

                material.SetOverrideTag("RenderType", "Transparent");

                var renderer = rain.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.026f;
                renderer.lengthScale = 3.8f;
                renderer.maxParticleSize = 0.042f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                particles.Simulate(1.2f, true, true, true);
                particles.Pause(true);

                return rain;
            }
            catch
            {
                Object.DestroyImmediate(rain);
                throw;
            }
        }

        private static Transform FindLandmark(Scene scene, params string[] names)
        {
            var transforms = new List<Transform>();

            foreach (GameObject root in scene.GetRootGameObjects())
                transforms.AddRange(root.GetComponentsInChildren<Transform>(true));

            Transform best = null;
            int bestScore = int.MaxValue;

            for (int i = 0; i < names.Length; i++)
            {
                string key = NormalizeName(names[i]);

                foreach (Transform candidate in transforms)
                {
                    string value = NormalizeName(candidate.name);
                    int score = value == key ? i :
                        value.Contains(key) ? 100 + i : int.MaxValue;

                    if (score >= bestScore)
                        continue;

                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
        }

        private static string NormalizeName(string value)
        {
            return value.Replace(" ", "").Replace("_", "").Replace("-", "")
                .ToLowerInvariant();
        }

        private static Vector3 LandmarkPosition(
            Scene scene, Vector3 fallback, params string[] names)
        {
            Transform landmark = FindLandmark(scene, names);

            if (landmark != null)
                return landmark.position;

            Debug.LogWarning("Using fallback camera framing for " + names[0]);
            return fallback;
        }

        private static bool TryGetVisualBounds(GameObject model, out Bounds bounds)
        {
            bounds = default;
            bool found = false;

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer)
                    continue;

                if (!renderer.enabled || renderer.bounds.size.sqrMagnitude < 0.0001f)
                    continue;

                if (!found)
                    bounds = renderer.bounds;
                else
                    bounds.Encapsulate(renderer.bounds);

                found = true;
            }

            return found;
        }

        private static Light FindSun()
        {
            if (RenderSettings.sun != null)
                return RenderSettings.sun;

            foreach (Light light in Object.FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                    return light;
            }

            return null;
        }

        private static void SetSun(Light sun, Vector3 angles, Color color, float intensity)
        {
            if (sun == null)
                return;

            sun.transform.rotation = Quaternion.Euler(angles);
            sun.color = color;
            sun.intensity = intensity * 1000f;
        }

        private static void RegisterBuildScene()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(entry => entry.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            int separator = path.LastIndexOf('/');

            if (separator < 0)
                throw new DirectoryNotFoundException(path);

            string parent = path.Substring(0, separator);
            EnsureFolder(parent);

            if (string.IsNullOrEmpty(
                    AssetDatabase.CreateFolder(parent, path.Substring(separator + 1))))
                throw new IOException("Could not create " + path);
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            return target.TryGetComponent<T>(out var component)
                ? component
                : target.AddComponent<T>();
        }

        private static bool CanReplaceScene()
        {
            if (!Application.isBatchMode)
                return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException(
                        "Cannot replace an unsaved scene in batch mode.");
            }

            return true;
        }

        [MenuItem("Coastal Sanctuary/3. Build Playtest Player")]
        public static void BuildPlaytestPlayer()
        {
            var dependencies = new HashSet<string>(AssetDatabase.GetDependencies(ScenePath));
            foreach (string name in new[] { "RibbonAdd", "ShieldDome", "VortexAdd", "BurstAdd", "MandalaAdd", "RingAdd" })
            {
                string path = SkillMaterials + "/SkillVfx_" + name + ".mat";
                if (!dependencies.Contains(path))
                    throw new InvalidOperationException("Rebuild the sanctuary scene to include " + path);
            }
            const string outDir = "Builds/Playtest";
            Directory.CreateDirectory(outDir);

            // WHY: HDRP 17 rejects OpenGLCore on Linux standalone builds; enforce Vulkan explicitly.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "CoastalSanctuary.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Playtest build failed: " + report.summary.result);

            Debug.Log("Built playtest player at " + options.locationPathName);
        }

        private static void ShowProgress(string message, float progress)
        {
            if (!Application.isBatchMode)
                EditorUtility.DisplayProgressBar("Coastal Sanctuary", message, progress);
        }
    }
}
#endif
