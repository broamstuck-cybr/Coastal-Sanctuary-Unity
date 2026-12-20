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

                    var visual = GetOrAdd<HeroVisualUpgrader>(hero);
                    visual.HeroName = HeroNames[i];
                    visual.IsGoddess = i == RoxieIndex;
                    visual.UpgradeMaterials(Materials + "/Heroes/" + HeroNames[i]);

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
                            weapon.transform.localPosition = new Vector3(0.02f, 0.04f, -0.05f);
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

                rig.GameplayTarget = player.transform;
                rig.ShowcaseTarget = world.ShowcasePedestal;
                rig.FreeLookEnabled = true;
                rig.ReducedMotion = false;

                combat.CameraRig = rig;
                combat.HeroContainer = player.transform;
                combat.ShowcasePedestal = world.ShowcasePedestal;
                combat.HeroModels = heroes;
                combat.WeaponModels = weapons;
                combat.SitAnchors = world.SitAnchors;
                combat.BossDirector = boss;
                combat.WeatherManager = world.WeatherManager;

                boss.PlayerTransform = player.transform;
                boss.CombatController = combat;

                ui.LoadingArtwork = loading;
                ui.HeroPortraits = portraits;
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
                    scene, origin + new Vector3(12f, 0f, 6f),
                    "CafePergola", "CaféPergola", "Pergola", "Cafe", "Café");

                Vector3 arena = LandmarkPosition(
                    scene, origin + new Vector3(-24f, 0f, 32f),
                    "RiftBossArena", "BossArena", "RiftArena", "RiftPortal", "Rift");

                SetSun(sun, new Vector3(15f, -48f, 0f),
                    new Color(1f, 0.67f, 0.43f), 1.35f);

                ShowProgress("Capturing sanctuary overview", 0.08f);

                Capture(camera, "01-overview-dusk.png",
                    plaza + new Vector3(26f, 21f, -34f),
                    plaza + Vector3.up * 2.3f, 49f);

                ShowProgress("Capturing Roxie", 0.24f);

                Vector3 faceForward = player != null ? player.forward : Vector3.forward;
                Vector3 faceCenter = origin + Vector3.up * 1.56f;
                Bounds heroBounds = new Bounds(origin + Vector3.up * 0.9f, new Vector3(0.8f, 1.8f, 0.8f));

                if (roxie != null)
                {
                    bool hasBody = false;
                    Renderer faceRenderer = null;
                    Renderer hairRenderer = null;

                    foreach (SkinnedMeshRenderer smr in roxie.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (!smr.enabled || smr.bounds.size.sqrMagnitude < 0.0001f)
                            continue;

                        if (!hasBody)
                        {
                            heroBounds = smr.bounds;
                            hasBody = true;
                        }
                        else
                        {
                            heroBounds.Encapsulate(smr.bounds);
                        }

                        string lowerName = smr.name.ToLowerInvariant();
                        if (faceRenderer == null && lowerName.Contains("face"))
                            faceRenderer = smr;
                        if (hairRenderer == null && lowerName.Contains("hair"))
                            hairRenderer = smr;
                    }

                    if (faceRenderer != null)
                        faceCenter = faceRenderer.bounds.center;
                    else
                        faceCenter = new Vector3(heroBounds.center.x, heroBounds.max.y - 0.22f, heroBounds.center.z);

                    if (faceRenderer != null && hairRenderer != null)
                    {
                        Vector3 projected = Vector3.ProjectOnPlane(
                            faceRenderer.bounds.center - hairRenderer.bounds.center, Vector3.up);
                        if (projected.sqrMagnitude > 0.0001f)
                            faceForward = projected.normalized;
                    }
                }

                Vector3 faceRight = Vector3.Cross(Vector3.up, faceForward).normalized;
                Vector3 closeupFocus = new Vector3(faceCenter.x, faceCenter.y - 0.14f, faceCenter.z);

                Capture(camera, "02-roxie-closeup.png",
                    closeupFocus + faceForward * 1.35f + faceRight * 0.16f + Vector3.up * 0.04f,
                    closeupFocus, 34f);

                Vector3 fullBodyFocus = heroBounds.center + Vector3.up * 0.05f;
                Capture(camera, "07-roxie-fullbody.png",
                    fullBodyFocus + faceForward * 2.9f + faceRight * 0.35f + Vector3.up * 0.18f,
                    fullBodyFocus, 40f);

                ShowProgress("Capturing the plaza", 0.40f);

                Capture(camera, "03-plaza-fountain.png",
                    plaza + new Vector3(-5.2f, 3.4f, -8.2f),
                    plaza + Vector3.up * 1.15f, 48f);

                ShowProgress("Capturing the café", 0.56f);

                Capture(camera, "04-cafe-pergola.png",
                    cafe + new Vector3(7.4f, 3.1f, -8.2f),
                    cafe + Vector3.up * 1.45f, 45f);

                ShowProgress("Capturing the rift arena", 0.72f);

                Capture(camera, "05-rift-boss-arena.png",
                    arena + new Vector3(-13f, 8.5f, -17f),
                    arena + Vector3.up * 2.1f, 52f);

                ShowProgress("Capturing Afterlight rain", 0.88f);

                SetSun(sun, new Vector3(9f, -65f, 0f),
                    new Color(0.55f, 0.67f, 0.88f), 0.65f);

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.25f, 0.32f, 0.42f);
                RenderSettings.fogDensity = 0.021f;
                RenderSettings.ambientIntensity = oldAmbientIntensity * 0.72f;

                Vector3 rainCamera = plaza + new Vector3(5.8f, 2.8f, -9.5f);

                rain = CreateVerificationRain(
                    Vector3.Lerp(rainCamera, plaza, 0.5f), out rainMaterial);

                Capture(camera, "06-afterlight-rain.png",
                    rainCamera, plaza + Vector3.up * 1.5f, 47f);

                Debug.Log("Saved six verification shots to " + ShotDirectory);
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

                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                EditorUtility.SetDirty(pipeline);
                AssetDatabase.SaveAssets();
            }

            if (GraphicsSettings.defaultRenderPipeline != pipeline)
                GraphicsSettings.defaultRenderPipeline = pipeline;

            if (QualitySettings.renderPipeline != pipeline)
                QualitySettings.renderPipeline = pipeline;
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

        private static void ShowProgress(string message, float progress)
        {
            if (!Application.isBatchMode)
                EditorUtility.DisplayProgressBar("Coastal Sanctuary", message, progress);
        }
    }
}
#endif
