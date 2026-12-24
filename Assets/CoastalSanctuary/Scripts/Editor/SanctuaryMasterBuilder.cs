#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private const string RosterPath = Root + "/Art/Characters/HSR/roster_manifest.json";
        private const string HeroAssets = Root + "/Prefabs/HSR";

        [Serializable]
        private struct Roster
        {
            public string defaultHero;
            public int count;
            public HeroEntry[] heroes;
        }

        [Serializable]
        private struct HeroEntry
        {
            public string id, name, file, portrait;
            public int tris;
            public float height;
            public bool hasStandby;
        }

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
                var roster = JsonUtility.FromJson<Roster>(File.ReadAllText(RosterPath));
                if (roster.count != SanctuaryGameState.HeroCount || roster.heroes?.Length != roster.count ||
                    roster.defaultHero != "jingliu" || roster.heroes[0].id != roster.defaultHero ||
                    roster.heroes.Select(h => h.id).Distinct().Count() != roster.count)
                    throw new InvalidDataException("Invalid character roster in " + RosterPath);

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
                var heroController = HumanoidAnimationControllerBuilder.BuildOrLoad();
                var starblade = PrepareColabPrefab("legendary_starblade", "_a100");
                BuildRoster(roster, combat, ui, heroController, starblade);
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
                combat.SitAnchors = world.SitAnchors;
                combat.BossDirector = boss;
                combat.WeatherManager = world.WeatherManager;

                boss.PlayerTransform = player.transform;
                boss.CombatController = combat;

                var bossSO = new SerializedObject(boss);
                bossSO.FindProperty("boss2204Model").objectReferenceValue = PrepareColabPrefab("AbyssalSovereign_2204");
                bossSO.FindProperty("eliteSentinelModel").objectReferenceValue = PrepareColabPrefab("CoastalSentinel_V23");
                bossSO.ApplyModifiedPropertiesWithoutUndo();

                ui.LoadingArtwork = loading;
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
                ui.PotionElixirIcon = ImportChromeSprite(UI + "/Icons/potion_elixir_rpg.png", Vector4.zero);
                ui.UiBtnGold = ImportChromeSprite(chromeDir + "/ui_btn_gold.png", Vector4.zero);
                ui.UiHpFrame = ImportChromeSprite(chromeDir + "/ui_hp_frame.png", new Vector4(54, 14, 54, 14));
                ui.UiHpFillJade = ImportChromeSprite(chromeDir + "/ui_hp_fill_jade.png", Vector4.zero);
                ui.UiBossHpFrame = ImportChromeSprite(chromeDir + "/ui_boss_hp_frame.png", Vector4.zero);
                ui.UiBossFillCrimson = ImportChromeSprite(chromeDir + "/ui_boss_fill_crimson.png", Vector4.zero);
                ui.UiModalFrame = ImportChromeSprite(chromeDir + "/ui_modal_frame.png", new Vector4(96, 96, 96, 96));
                ui.UiTabActive = ImportChromeSprite(chromeDir + "/ui_tab_active.png", Vector4.zero);
                ui.UiCardFrame = ImportChromeSprite(chromeDir + "/ui_card_frame.png", new Vector4(56, 52, 56, 52));
                ui.UiDividerGold = ImportChromeSprite(chromeDir + "/ui_divider_gold.png", Vector4.zero);
                ui.UiMinimapRing = ImportChromeSprite(chromeDir + "/ui_minimap_ring.png", Vector4.zero);
                ui.UiKeycap = ImportChromeSprite(chromeDir + "/ui_keycap.png", Vector4.zero);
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
                living.TreasureChestModel = PrepareColabPrefab("sanctuary_treasure_chest", "_a100");
                living.StarbladeModel = starblade;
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

                GameObject hero = combat != null &&
                    combat.HeroModels != null &&
                    combat.HeroModels.Length > 0
                    ? combat.HeroModels[0]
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

                if (hero != null && hero.TryGetComponent<HeroVisualUpgrader>(out var visual))
                    visual.ApplyGracefulIdleFallback();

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

        private static GameObject PrepareColabPrefab(string name, string suffix = "")
        {
            const string folder = Root + "/Prefabs";
            EnsureFolder(folder);
            string path = Root + "/Art/ColabA100/" + name + suffix + ".glb";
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

                Debug.LogWarning("Sprite unavailable at " + path);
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

        private static void BuildRoster(Roster roster, GenshinCombatController combat, GenshinUIManager ui,
            RuntimeAnimatorController controller, GameObject starblade)
        {
            EnsureFolder(HeroAssets);
            combat.HeroModels = new GameObject[roster.count];
            combat.WeaponModels = new GameObject[roster.count];
            combat.HeroNames = new string[roster.count];
            ui.HeroNames = new string[roster.count];
            ui.HeroPortraits = new Sprite[roster.count];

            for (int i = 0; i < roster.count; i++)
            {
                HeroEntry entry = roster.heroes[i];
                ShowProgress("Preparing " + entry.name, 0.42f + 0.39f * i / roster.count);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(entry.file);
                var portrait = ImportSprite(entry.portrait, 512);
                if (!source || !portrait || string.IsNullOrWhiteSpace(entry.name))
                    throw new InvalidDataException($"Incomplete roster entry {i} ({entry.id}).");

                // WHY: Build at the origin so the spawn yaw never contaminates the rest pose.
                var model = Object.Instantiate(source, Vector3.zero, Quaternion.identity);
                model.name = entry.id;
                model.SetActive(true);
                if (entry.id == "topaz" && !model.GetComponentInChildren<SkinnedMeshRenderer>())
                {
                    var donor = Array.Find(roster.heroes, h => h.id == "guinaifen");
                    TopazSkinBinding.Apply(model, AssetDatabase.LoadAssetAtPath<GameObject>(donor.file), HeroAssets);
                }

                // WHY: UniGLTF adds a legacy Animation that would also drive the skeleton.
                foreach (var legacy in model.GetComponentsInChildren<Animation>(true))
                    Object.DestroyImmediate(legacy);
                var avatar = CreateStarRailAvatar(model.transform, entry.id);
                GroundHero(model);
                var animator = GetOrAdd<Animator>(model);
                animator.avatar = avatar;
                animator.runtimeAnimatorController = HeroController(entry, controller);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                GetOrAdd<HeroSecondaryMotion>(model);
                var visual = GetOrAdd<HeroVisualUpgrader>(model);
                visual.HeroName = entry.name;
                visual.UpgradeMaterials(Materials + "/Heroes/HSR/" + entry.id);

                var weapon = new GameObject("Starblade");
                var blade = Object.Instantiate(starblade, weapon.transform, false);
                if (!TryGetVisualBounds(blade, out var bounds) || bounds.size.y < 0.001f)
                    throw new InvalidDataException("Missing Starblade blade geometry.");
                float scale = 1.18f / bounds.size.y;
                blade.transform.localScale *= scale;
                // WHY: The handle occupies 10–25% of the mesh height, measured from the pommel.
                blade.transform.localPosition = -scale * new Vector3(bounds.center.x,
                    bounds.min.y + bounds.size.y * 0.175f, bounds.center.z);
                if (!visual.BindWeaponSocket(weapon))
                    throw new InvalidDataException("Missing right-hand grip on " + entry.id);

                model.transform.SetParent(combat.transform, false);
                model.SetActive(i == 0);
                combat.HeroModels[i] = model;
                combat.WeaponModels[i] = weapon;
                combat.HeroNames[i] = ui.HeroNames[i] = entry.name;
                ui.HeroPortraits[i] = portrait;
            }
        }

        private static RuntimeAnimatorController HeroController(HeroEntry entry, RuntimeAnimatorController controller)
        {
            // WHY: Generic and legacy Standby tracks cannot drive Humanoid muscles. Keep shared idle in that case.
            var standby = AssetDatabase.LoadAllAssetsAtPath(entry.file).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.Contains("Standby", StringComparison.OrdinalIgnoreCase)
                    && !c.name.StartsWith("__preview__", StringComparison.Ordinal) && c.isHumanMotion && !c.legacy);
            if (!standby) return controller;

            var idle = controller.animationClips.First(c => c.name is "Genshin_Idle_Loop" or "Idle_Loop" or "Idle");
            var overrides = new AnimatorOverrideController(controller) { name = entry.id + "_Standby" };
            overrides[idle] = standby;
            AssetDatabase.CreateAsset(overrides, HeroAssets + "/" + overrides.name + ".overrideController");
            return overrides;
        }

        private static Avatar CreateStarRailAvatar(Transform root, string heroId)
        {
            var rig = root.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            var bones = new List<(Transform bone, HumanBodyBones id)>();
            void Map(string name, HumanBodyBones id, bool optional = false)
            {
                if (rig.TryGetValue(name, out var bone)) bones.Add((bone, id));
                else if (!optional) throw new InvalidDataException($"{heroId} is missing {name}.");
            }

            Map("Root_M", HumanBodyBones.Hips);
            Map("Spine1_M", HumanBodyBones.Spine);
            Map("Spine2_M", HumanBodyBones.Chest);
            Map("Chest_M", HumanBodyBones.UpperChest, true);
            Map("Neck_M", HumanBodyBones.Neck);
            Map("Head_M", HumanBodyBones.Head);
            foreach (bool left in new[] { true, false })
            {
                string side = left ? "_L" : "_R";
                Map("Scapula" + side, left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
                Map("Shoulder" + side, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Map("Elbow" + side, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Map("Wrist" + side, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Map("Hip" + side, left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                Map("Knee" + side, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Map("Ankle" + side, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                Map("Toes" + side, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes, true);
                string[] segments = { "Proximal", "Intermediate", "Distal" };
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
                {
                    string prefix = (left ? "Left" : "Right") + (finger == "Pinky" ? "Little" : finger);
                    for (int i = 0; i < segments.Length; i++)
                        Map($"{finger}Finger{i + 1}{side}", Enum.Parse<HumanBodyBones>(prefix + segments[i]), true);
                }
            }

            // WHY: Tingyun omits Main and places Root_M directly under the scaled model node.
            if (rig["Hip_R"].position.x < rig["Hip_L"].position.x)
                rig["Root_M"].parent.Rotate(Vector3.up, 180f, Space.World);

            // WHY: The imported arms rest at about 45 degrees. Humanoid interprets its reference pose as a T.
            foreach (string side in new[] { "_L", "_R" })
            {
                Vector3 axis = side == "_L" ? Vector3.left : Vector3.right;
                Transform shoulder = rig["Shoulder" + side], elbow = rig["Elbow" + side];
                shoulder.rotation = Quaternion.FromToRotation(elbow.position - shoulder.position, axis) * shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(rig["Wrist" + side].position - elbow.position, axis) * elbow.rotation;
            }

            for (int attempt = 0; attempt < 3; attempt++)
            {
                Avatar avatar = null;
                try
                {
                    avatar = UniHumanoid.HumanoidLoader.BuildHumanAvatarFromMap(root, bones);
                }
                catch (ArgumentException) when (attempt < 2)
                {
                    // WHY: Some malformed optional chains throw before Unity returns an invalid Avatar.
                }
                if (avatar && avatar.isValid && avatar.isHuman)
                {
                    avatar.name = heroId + "_Avatar";
                    AssetDatabase.CreateAsset(avatar, HeroAssets + "/" + avatar.name + ".asset");
                    return avatar;
                }
                if (avatar) Object.DestroyImmediate(avatar);
                if (attempt == 2) break;
                if (attempt == 0)
                    bones.RemoveAll(pair => pair.id >= HumanBodyBones.LeftThumbProximal && pair.id <= HumanBodyBones.RightLittleDistal);
                else
                    bones.RemoveAll(pair => pair.id is HumanBodyBones.UpperChest or HumanBodyBones.LeftToes or HumanBodyBones.RightToes);
            }
            throw new InvalidDataException("Invalid Humanoid skeleton for " + heroId);
        }

        private static void GroundHero(GameObject model)
        {
            float floor = float.PositiveInfinity, foot = float.PositiveInfinity;
            foreach (var bone in model.GetComponentsInChildren<Transform>())
                if (bone.name is "Ankle_L" or "Ankle_R" or "Toes_L" or "Toes_R")
                    foot = Mathf.Min(foot, bone.position.y);

            // WHY: Imported skinned bounds include animation padding. Sample the actual soles in world space.
            var mesh = new Mesh();
            try
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.name.Contains("Icosphere", StringComparison.OrdinalIgnoreCase)) continue;
                    if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        skin.BakeMesh(mesh, false);
                        foreach (var v in mesh.vertices)
                            floor = Mathf.Min(floor, skin.transform.TransformPoint(v).y);
                    }
                    else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                        floor = Mathf.Min(floor, renderer.bounds.min.y);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
            if (!float.IsFinite(floor) || floor > foot || floor < foot - 0.15f) floor = foot;
            if (!float.IsFinite(floor)) throw new InvalidDataException("Missing feet on " + model.name);
            model.transform.localPosition = Vector3.down * floor;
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
