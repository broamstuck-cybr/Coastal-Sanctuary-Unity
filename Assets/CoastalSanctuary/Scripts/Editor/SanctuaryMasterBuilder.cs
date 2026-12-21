#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        private const string Scenes = Root + "/Scenes";
        private const string UI = Root + "/Art/UI";
        private const string ScenePath = Scenes + "/CoastalSanctuary.unity";
        private const string PipelinePath = Settings + "/CoastalURPAsset.asset";
        private const string RendererPath = Settings + "/CoastalRenderer.asset";
        private const string WaterPath = Materials + "/CoastalAfterlightWater.mat";

        private const string ShotDirectory =
            "/home/broamstuck/.gemini/antigravity/brain/" +
            "0d1543e8-a9e2-4ce9-9792-eeaa106f2f25/shots-unity/";

        private const int ShotWidth = 1280;
        private const int ShotHeight = 720;
        private const int RoxieIndex = 2;

        private static readonly string[] HeroNames =
        {
            "Traveler", "Yuna", "Roxie", "Mira", "Orla", "Lyra"
        };

        private static readonly string[] HeroFiles =
        {
            "Traveler.vrm", "Yuna.vrm", "Roxie.glb",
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

                Sprite loading = ImportSprite(UI + "/loading-sanctuary.jpg", 2048);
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

                var world = SanctuaryWorldBuilder.BuildSanctuaryWorld(
                    waterMaterial, characterShader);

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

                ShowProgress("Building hero animation controller", 0.38f);
                RuntimeAnimatorController heroController =
                    HeroAnimationRetargeter.BuildOrLoadController();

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
                        anim.runtimeAnimatorController = heroController;
                        anim.applyRootMotion = false;
                    }

                    var visual = GetOrAdd<HeroVisualUpgrader>(hero);
                    visual.HeroName = HeroNames[i];
                    visual.IsGoddess = i == RoxieIndex;
                    visual.UpgradeMaterials(Materials + "/Heroes/" + HeroNames[i]);

                    GetOrAdd<HeroSecondaryMotion>(hero);

                    if (i == RoxieIndex && astrolabe != null)
                    {
                        GameObject weapon = InstantiateModel(astrolabe, hero.transform);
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
                string bossGlbPath = Root + "/Art/ColabA100/boss_2204_a100.glb";
                if (File.Exists(bossGlbPath))
                {
                    AssetDatabase.ImportAsset(bossGlbPath, ImportAssetOptions.ForceSynchronousImport);
                    GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bossGlbPath);
                    SerializedProperty bossModelProp = bossSO.FindProperty("boss2204Model");
                    if (bossPrefab != null && bossModelProp != null)
                        bossModelProp.objectReferenceValue = bossPrefab;
                }
                string eliteGlbPath = Root + "/Art/ColabA100/elite_rift_sentinel_a100.glb";
                if (File.Exists(eliteGlbPath))
                {
                    AssetDatabase.ImportAsset(eliteGlbPath, ImportAssetOptions.ForceSynchronousImport);
                    GameObject elitePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(eliteGlbPath);
                    SerializedProperty eliteModelProp = bossSO.FindProperty("eliteSentinelModel");
                    if (elitePrefab != null && eliteModelProp != null)
                        eliteModelProp.objectReferenceValue = elitePrefab;
                }
                bossSO.ApplyModifiedPropertiesWithoutUndo();

                ui.LoadingArtwork = loading;
                ui.HeroPortraits = portraits;
                string headingFontPath = UI + "/Fonts/NotoSerif-Bold.ttf";
                if (File.Exists(headingFontPath))
                {
                    AssetDatabase.ImportAsset(headingFontPath, ImportAssetOptions.ForceSynchronousImport);
                    ui.HeadingFont = AssetDatabase.LoadAssetAtPath<Font>(headingFontPath);
                }
                string bodyFontPath = UI + "/Fonts/NotoSans-Medium.ttf";
                if (File.Exists(bodyFontPath))
                {
                    AssetDatabase.ImportAsset(bodyFontPath, ImportAssetOptions.ForceSynchronousImport);
                    ui.BodyFont = AssetDatabase.LoadAssetAtPath<Font>(bodyFontPath);
                }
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
                Shader unlitS = Shader.Find("Universal Render Pipeline/Unlit");
                Shader partS = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlitS;
                Shader litS = Shader.Find("Universal Render Pipeline/Lit") ?? unlitS;
                if (partS != null)
                {
                    var gm = EnsureSimpleMat("LivingGlowGold", partS, new Color(1f, 0.78f, 0.34f, 0.72f), true, softDot);
                    var sm = EnsureSimpleMat("LivingGlowSapphire", partS, new Color(0.28f, 0.78f, 1f, 0.62f), true, softDot);
                    var pm = EnsureSimpleMat("LivingPetalSoft", partS, new Color(1f, 0.94f, 0.97f, 0.81f), false, softDot);
                    living.GlowGoldTemplate = gm;
                    living.GlowSapphireTemplate = sm;
                    living.PetalTemplate = pm;
                }
                if (litS != null)
                {
                    living.GullBodyTemplate = EnsureSimpleMat("LivingGullBody", litS, new Color(0.95f, 0.96f, 0.98f, 1f), false, null, true);
                    living.GullTipTemplate = EnsureSimpleMat("LivingGullTip", litS, new Color(0.18f, 0.22f, 0.29f, 1f), false, null, true);
                }
                living.CafeNpcModel = heroes.Length > 4 ? heroes[4] : null;
                living.ForgeNpcModel = heroes.Length > 0 ? heroes[0] : null;
                string chestGlb = Root + "/Art/ColabA100/sanctuary_treasure_chest_a100.glb";
                if (File.Exists(chestGlb))
                {
                    AssetDatabase.ImportAsset(chestGlb, ImportAssetOptions.ForceSynchronousImport);
                    living.TreasureChestModel = AssetDatabase.LoadAssetAtPath<GameObject>(chestGlb);
                }
                string bladeGlb = Root + "/Art/ColabA100/legendary_starblade_a100.glb";
                if (File.Exists(bladeGlb))
                {
                    AssetDatabase.ImportAsset(bladeGlb, ImportAssetOptions.ForceSynchronousImport);
                    living.StarbladeModel = AssetDatabase.LoadAssetAtPath<GameObject>(bladeGlb);
                }
                ui.Combat = combat;
                ui.CameraRig = rig;
                ui.Weather = world.WeatherManager;
                ui.Boss = boss;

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

            bool oldFog = RenderSettings.fog;
            Color oldFogColor = RenderSettings.fogColor;
            float oldFogDensity = RenderSettings.fogDensity;
            FogMode oldFogMode = RenderSettings.fogMode;
            float oldAmbientIntensity = RenderSettings.ambientIntensity;

            try
            {
                Camera camera = captureObject.AddComponent<Camera>();
                camera.CopyFrom(mainCamera);
                camera.enabled = false;
                camera.targetTexture = null;
                camera.aspect = (float)ShotWidth / ShotHeight;
                camera.nearClipPlane = 0.04f;
                camera.farClipPlane = Mathf.Max(1000f, camera.farClipPlane);
                camera.allowHDR = true;
                camera.allowMSAA = true;
                camera.useOcclusionCulling = false;

                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderType = CameraRenderType.Base;
                cameraData.renderPostProcessing = true;
                cameraData.renderShadows = true;
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;

                if (mainCamera.TryGetComponent<UniversalAdditionalCameraData>(out var mainData))
                {
                    cameraData.volumeLayerMask = mainData.volumeLayerMask;
                    cameraData.requiresColorOption = mainData.requiresColorOption;
                    cameraData.requiresDepthOption = mainData.requiresDepthOption;
                }

                cameraData.volumeTrigger = camera.transform;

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

                SetSun(sun, new Vector3(15f, -128f, 0f),
                    new Color(1f, 0.71f, 0.42f), 2.50f);

                if (roxie != null && roxie.TryGetComponent<HeroVisualUpgrader>(out var roxieUp))
                    roxieUp.ApplyGracefulIdleFallback();

                var mirrors = Object.FindObjectsByType<PlanarMirrorReflection>(FindObjectsSortMode.None);

                ShowProgress("Capturing Afterlight plaza with real planar mirror", 0.16f);

                Vector3 plazaCam = new Vector3(0f, 3.8f, -13.6f);
                camera.transform.SetPositionAndRotation(plazaCam,
                    Quaternion.LookRotation(new Vector3(0f, 4.8f, 22f) - plazaCam, Vector3.up));
                camera.fieldOfView = 50f;
                foreach (var m in mirrors) m.RenderOnce(camera);
                Capture(camera, "01-afterlight-plaza-mirror.png",
                    plazaCam, new Vector3(0f, 4.8f, 22f), 50f);

                ShowProgress("Capturing Afterlight café with 2K PBR detail", 0.34f);

                Vector3 cafeCam = cafe + new Vector3(-11.2f, 2.7f, -10.2f);
                camera.transform.SetPositionAndRotation(cafeCam,
                    Quaternion.LookRotation((cafe + new Vector3(0f, 2.3f, 0f)) - cafeCam, Vector3.up));
                foreach (var m in mirrors) m.RenderOnce(camera);
                Capture(camera, "02-afterlight-cafe-pbr.png",
                    cafeCam, cafe + new Vector3(0f, 2.3f, 0f), 50f);

                ShowProgress("Capturing Unity Terrain mountains & archipelago", 0.52f);

                Vector3 terrainCam = new Vector3(68f, 44f, -86f);
                camera.transform.SetPositionAndRotation(terrainCam,
                    Quaternion.LookRotation(new Vector3(-8f, 8f, 28f) - terrainCam, Vector3.up));
                camera.fieldOfView = 54f;
                foreach (var m in mirrors) m.RenderOnce(camera);
                Capture(camera, "03-unity-terrain-mountains.png",
                    terrainCam, new Vector3(-8f, 8f, 28f), 54f);

                ShowProgress("Capturing Winter Garden glasshouse", 0.68f);

                Capture(camera, "10-afterlight-winter-garden.png",
                    garden + new Vector3(11.5f, 3.6f, -8.5f),
                    garden + new Vector3(0f, 2.4f, 0f), 54f);

                ShowProgress("Capturing Afterlight rain", 0.86f);

                SetSun(sun, new Vector3(14f, -110f, 0f),
                    new Color(0.58f, 0.70f, 0.92f), 0.78f);

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.24f, 0.31f, 0.42f);
                RenderSettings.fogDensity = 0.0085f;
                RenderSettings.ambientIntensity = oldAmbientIntensity * 0.75f;

                Vector3 rainCamera = new Vector3(6.2f, 2.9f, -11.2f);
                camera.transform.SetPositionAndRotation(rainCamera,
                    Quaternion.LookRotation(new Vector3(0f, 3.5f, 18f) - rainCamera, Vector3.up));
                foreach (var m in mirrors) m.RenderOnce(camera);

                rain = CreateVerificationRain(
                    Vector3.Lerp(rainCamera, plaza, 0.45f), out rainMaterial);

                Capture(camera, "09-afterlight-rain-wet.png",
                    rainCamera, new Vector3(0f, 3.5f, 18f), 49f);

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

                RenderSettings.fog = oldFog;
                RenderSettings.fogColor = oldFogColor;
                RenderSettings.fogDensity = oldFogDensity;
                RenderSettings.fogMode = oldFogMode;
                RenderSettings.ambientIntensity = oldAmbientIntensity;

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
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                PipelinePath);

            if (pipeline == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
                    RendererPath);

                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    renderer.name = "CoastalRenderer";
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                    EditorUtility.SetDirty(renderer);
                    AssetDatabase.SaveAssets();
                }

                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.name = "CoastalURPAsset";
                pipeline.supportsHDR = true;
                pipeline.renderScale = 1f;
                pipeline.msaaSampleCount = 4;
                pipeline.supportsCameraDepthTexture = true;
                pipeline.supportsCameraOpaqueTexture = true;
                pipeline.shadowDistance = 100f;
                pipeline.shadowCascadeCount = 4;

                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                EditorUtility.SetDirty(pipeline);
                AssetDatabase.SaveAssets();
            }

            pipeline.shadowCascadeCount = 4;
            EditorUtility.SetDirty(pipeline);

            var activeRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (activeRenderer != null)
            {
                EnsureSSAO(activeRenderer);
            }

            if (GraphicsSettings.defaultRenderPipeline != pipeline)
                GraphicsSettings.defaultRenderPipeline = pipeline;

            if (QualitySettings.renderPipeline != pipeline)
                QualitySettings.renderPipeline = pipeline;
        }

        private static void EnsureSSAO(UniversalRendererData renderer)
        {
            ScriptableRendererFeature feature = null;
            bool isNew = false;
            foreach (var f in renderer.rendererFeatures)
            {
                if (f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    feature = f;
                    break;
                }
            }
            if (feature == null)
            {
                var ssaoType = typeof(UniversalRendererData).Assembly.GetType(
                    "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (ssaoType == null) return;
                feature = ScriptableObject.CreateInstance(ssaoType) as ScriptableRendererFeature;
                if (feature == null) return;
                feature.name = "ScreenSpaceAmbientOcclusion";
                isNew = true;
            }
            var so = new SerializedObject(feature);
            var settingsProp = so.FindProperty("m_Settings");
            if (settingsProp != null)
            {
                var intensity = settingsProp.FindPropertyRelative("Intensity");
                if (intensity != null) intensity.floatValue = 0.68f;
                var radius = settingsProp.FindPropertyRelative("Radius");
                if (radius != null) radius.floatValue = 0.42f;
                var direct = settingsProp.FindPropertyRelative("DirectLightingStrength");
                if (direct != null) direct.floatValue = 0.32f;
                var down = settingsProp.FindPropertyRelative("Downsample");
                if (down != null) down.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(feature);
            if (isNew)
            {
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
            }
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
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
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }
            else
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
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
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                sprites[i] = ImportSprite(path, 256);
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
            camera.allowMSAA = true;

            camera.transform.position = player.position -
                player.forward * 4.8f + Vector3.up * 2.4f;

            camera.transform.LookAt(player.position + Vector3.up * 1.25f);

            if (Object.FindFirstObjectByType<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();

            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;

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

        private static GameObject CreateVerificationRain(
            Vector3 origin, out Material material)
        {
            material = null;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (shader == null)
                return null;

            var rain = new GameObject("VerificationRain")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            try
            {
                rain.transform.position = origin + Vector3.up * 10f;
                rain.transform.rotation = Quaternion.Euler(82f, 14f, 0f);

                var particles = rain.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                particles.useAutoRandomSeed = false;
                particles.randomSeed = 217u;

                var main = particles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = 1.1f;
                main.startSpeed = 13f;
                main.startSize = 0.008f;
                main.maxParticles = 4000;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new Color(0.75f, 0.85f, 1f, 0.28f);

                var emission = particles.emission;
                emission.rateOverTime = 2800f;

                var shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(22f, 22f, 1f);

                material = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    renderQueue = (int)RenderQueue.Transparent
                };

                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");

                var renderer = rain.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.022f;
                renderer.lengthScale = 1.6f;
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
            sun.intensity = intensity;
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
            const string outDir = "/tmp/coastal-playtest";
            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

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
