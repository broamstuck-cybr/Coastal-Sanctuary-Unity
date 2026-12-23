using System;
using System.Collections.Generic;
using System.IO;
using CoastalSanctuary.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace CoastalSanctuary.Editor
{
    public static class SanctuaryWorldBuilder
    {
        public struct WorldRefs
        {
            public GameObject Root;
            public Light SunLight;
            public Volume GlobalVolume;
            public SanctuaryWeatherManager WeatherManager;
            public Transform HeroSpawn;
            public Transform ShowcasePedestal;
            public Transform[] SitAnchors;
            public Material WaterMaterial;
        }

        private const string BasePath = "Assets/CoastalSanctuary";
        private const string EnvironmentPath = BasePath + "/Art/Environment";
        private const string WorldPath = EnvironmentPath + "/OriginalWorld";
        private const string PbrPath = EnvironmentPath + "/PBR";
        private const string LightingPath = EnvironmentPath + "/Lighting";
        private const string GeneratedPath = BasePath + "/Art/Generated";
        private const string MaterialsPath = BasePath + "/Materials";
        private const string ScanPath = BasePath + "/Art/PolyHaven";
        private const string ColabPath = BasePath + "/Art/ColabA100";
        private const string TerrainPath = GeneratedPath + "/CoastalTerrainData.asset";

        private const string WorldShader = "CoastalSanctuary/SanctuaryWorldLit";
        private const string GlassShader = "CoastalSanctuary/SanctuaryWorldGlass";
        private const string MirrorShader = "CoastalSanctuary/MirrorPool";
        private const string TerrainShader = "HDRP/TerrainLit";

        private const float zFlip = -1f;
        private const float HubRadius = 36f;
        private const float TerrainExtent = 256f;
        private const float TerrainBase = -6f;
        private const float TerrainHeight = 84f;
        private const int HeightResolution = 513;
        private const int PaintResolution = 512;

        private static readonly Vector3 TerrainOrigin =
            new Vector3(-256f, -6f, -256f);

        private static readonly Vector3 TerrainSize =
            new Vector3(512f, 84f, 512f);

        [Serializable]
        private sealed class Vec3Json
        {
            public float x, y, z;

            public Vector3 ToUnity()
            {
                return new Vector3(x, y, z * zFlip);
            }
        }

        [Serializable]
        private sealed class IslandJson
        {
            public float x, y, z, radius;
        }

        [Serializable]
        private sealed class ColliderJson
        {
            public float[] center;
            public float[] size;
            public float rotY;
            public bool isBlock;
        }

        [Serializable]
        private sealed class LandmarksJson
        {
            public Vec3Json plaza;
            public Vec3Json cafe;
            public Vec3Json winterGarden;
            public Vec3Json rift;
            public Vec3Json spire;
            public Vec3Json forge;
            public Vec3Json pergola;
            public Vec3Json lanternQuay;
            public Vec3Json astralCrown;
        }

        [Serializable]
        private sealed class WorldMetaJson
        {
            public float waterline;
            public Vec3Json heroSpawn;
            public Vec3Json[] lamps;
            public IslandJson[] islands;
            public ColliderJson[] colliders;
            public LandmarksJson landmarks;
        }

        [Serializable]
        private sealed class FoliageJson
        {
            public float[] p;
            public float[] r;
            public float[] s;
            public float[] c;
        }

        [Serializable]
        private sealed class FoliageWrapper
        {
            public FoliageJson[] items;
        }

        private sealed class Scan
        {
            public readonly Texture2D Albedo, Normal, Mask;

            public Scan(string name)
            {
                const string folder = ScanPath + "/Textures";
                Albedo = ImportTexture(folder, name + "_albedo", true);
                Normal = ImportTexture(folder, name + "_normal", false, true);
                Mask = ImportTexture(folder, name + "_mask", false);
            }

            public void Bind(Material material, string prefix)
            {
                material.SetTexture(prefix + "Albedo", Albedo);
                material.SetTexture(prefix + "Normal", Normal);
                material.SetTexture(prefix + "Mask", Mask);
            }
        }

        private sealed class SurfaceTextures
        {
            public readonly Scan Paving = new Scan("slate_paving");
            public readonly Scan Stone = new Scan("coastal_stone");
            public readonly Scan Cedar = new Scan("cedar_wood");
            public readonly Scan Bark = new Scan("tree_bark");
            public readonly Scan Rock = new Scan("cliff_rock");
            public readonly Scan Moss = new Scan("cliff_moss");
            public Texture2D CoastAlbedo;
            public Texture2D CoastNormal;
            public Texture2D DetailStone;
            public Texture2D DetailWood;
            public Texture2D DetailAlloy;
            public Texture2D DetailSalt;
            public Texture2D DirectAtlas;
            public Texture2D IndirectAtlas;
            public Texture2D SandAlbedo;
            public Texture2D SandNormal;
            public Texture2D GrassAlbedo;
            public Texture2D GrassNormal;
            public Texture2D TerrainMatteMask;
            public Texture2D TerrainWetSandMask;
            public Texture2D LeafAtlas;
            public Texture2D SoftDot;
        }

        private readonly struct FoliagePlacement
        {
            public readonly Matrix4x4 Matrix;
            public readonly Color Tint;

            public FoliagePlacement(
                Vector3 position, Quaternion rotation, Vector3 scale, Color tint)
            {
                Matrix = Matrix4x4.TRS(position, rotation, scale);
                Tint = tint;
            }
        }

        private sealed class WaterRefs
        {
            public Material[] Materials;
            public Renderer[] Renderers;
            public Transform[] WaterfallAnchors;
        }

        private sealed class TerrainRefs
        {
            public Terrain Terrain;
            public Vector3 East;
            public Vector3 West;
            public Vector3 North;
        }

        public static WorldRefs BuildSanctuaryWorld(
            Material waterMat, Shader charShader)
        {
            if (waterMat == null)
                throw new ArgumentNullException(nameof(waterMat));

            EnsureFolder(MaterialsPath);
            EnsureFolder(GeneratedPath);

            WorldMetaJson meta = LoadMetadata();
            SurfaceTextures textures = LoadTextures();

            Shader worldShader = RequireShader(WorldShader);
            Shader glassShader = RequireShader(GlassShader);
            Shader mirrorShader = RequireShader(MirrorShader);
            Shader terrainShader = RequireShader(TerrainShader);

            Material[] materials = CreateWorldMaterials(
                worldShader, glassShader, textures);

            GameObject foliagePrefab = RequireAsset<GameObject>(
                WorldPath + "/FoliageUnit.glb");

            MeshFilter foliageFilter =
                foliagePrefab.GetComponentInChildren<MeshFilter>(true);

            if (foliageFilter == null || foliageFilter.sharedMesh == null)
                throw new InvalidDataException("FoliageUnit.glb has no mesh.");

            GameObject rootObject = new GameObject("CoastalSanctuaryWorld");
            Transform root = rootObject.transform;

            try
            {
                var afterlight = CreateAfterlightMaterials();
                BuildOriginalDistricts(root, materials, afterlight["Mat_AL_AntiqueBrass"]);
                BuildAfterlightArchitecture(root, afterlight);
                BuildIslandColliders(root, meta);
                BuildOffshoreArenas(root, meta, materials);

                TerrainRefs landscape = BuildTerrain(
                    root, terrainShader, textures);

                BuildFoliage(
                    root, materials[5], landscape, textures.Bark);

                BuildRiftVortex(root, meta);

                BuildScannedProps(root);

                BuildOptionalOverlooks(root, landscape);

                BuildShorelineDetails(root, landscape, meta.waterline);

                WaterRefs water = BuildWater(
                    root, waterMat, mirrorShader, textures, meta.waterline);

                Light sun = BuildSun(root);
                Light[] lights = BuildLandmarkLights(root, meta);

                Material skyMat = MaterialAsset("CoastalAfterlightSky", RequireShader("CoastalSanctuary/AfterlightSky"));
                Volume volume = BuildVolume(root, skyMat);

                Transform markers = Node(root, "Landmarks");

                Transform plaza = Node(
                    markers, "PlazaFountain", meta.landmarks.plaza.ToUnity());

                Transform garden = Node(
                    markers, "WinterGarden",
                    meta.landmarks.winterGarden.ToUnity());

                Transform cafe = Node(
                    markers, "CafePergola", meta.landmarks.cafe.ToUnity());

                Transform rift = Node(
                    markers, "RiftBossArena", meta.landmarks.rift.ToUnity());

                Transform offshore = Node(
                    markers, "OffshoreBossArena",
                    meta.landmarks.astralCrown.ToUnity());

                Transform quay = Node(
                    markers, "LanternQuay",
                    meta.landmarks.lanternQuay.ToUnity());

                Transform east = Node(
                    markers, "EastOverlook", landscape.East);

                Transform west = Node(
                    markers, "WestOverlook", landscape.West);

                Transform north = Node(
                    markers, "NorthRidge", landscape.North);

                Transform spire = Node(
                    markers, "ObservatorySpire", meta.landmarks.spire.ToUnity());

                Transform forge = Node(
                    markers, "ArtisanForge", meta.landmarks.forge.ToUnity());

                Transform pergola = Node(
                    markers, "HarborPergola", meta.landmarks.pergola.ToUnity());

                FaceHub(east);
                FaceHub(west);
                FaceHub(north);
                FaceHub(quay);
                FaceHub(offshore);
                FaceHub(cafe);
                FaceHub(garden);
                FaceHub(rift);

                Transform heroSpawn = Node(
                    root, "HeroSpawn", meta.heroSpawn.ToUnity());

                FaceTarget(heroSpawn, plaza.position);

                Transform showcase = BuildShowcase(root);

                Transform seats = Node(root, "SitAnchors");

                Transform[] sitAnchors =
                {
                    Node(seats, "Sit_Pergola",
                        new Vector3(16.03f, 0.085f, -13.866f)),
                    Node(seats, "Sit_Cafe",
                        cafe.position + new Vector3(-2.5f, 0.1f, -2f)),
                    Node(seats, "Sit_EastOverlook",
                        Ground(landscape.Terrain,
                            landscape.East.x - 2.4f,
                            landscape.East.z - 1.8f) + Vector3.up * 0.08f),
                    Node(seats, "Sit_WestOverlook",
                        Ground(landscape.Terrain,
                            landscape.West.x + 2.4f,
                            landscape.West.z - 1.8f) + Vector3.up * 0.08f)
                };

                foreach (Transform seat in sitAnchors)
                    FaceHub(seat);

                Transform[] anchors =
                {
                    plaza, garden, cafe, rift, offshore, quay, east, west,
                    north, spire, forge, pergola
                };

                string[] english =
                {
                    "Plaza Fountain", "Winter Garden", "Café Pergola",
                    SanctuaryGameState.CombatLandmarkName(rift.name, false),
                    SanctuaryGameState.CombatLandmarkName(offshore.name, false),
                    SanctuaryGameState.CombatLandmarkName(quay.name, false),
                    "East Overlook", "West Overlook", "North Ridge",
                    "Observatory Spire", "Artisan Forge", "Harbor Pergola"
                };

                string[] vietnamese =
                {
                    "Đài phun nước", "Vườn mùa đông", "Quán cà phê",
                    SanctuaryGameState.CombatLandmarkName(rift.name, true),
                    SanctuaryGameState.CombatLandmarkName(offshore.name, true),
                    SanctuaryGameState.CombatLandmarkName(quay.name, true),
                    "Đồi phía Đông", "Đồi phía Tây",
                    "Sống núi phía Bắc", "Tháp quan sát",
                    "Lò rèn nghệ nhân", "Nhà nghỉ ven cảng"
                };

                var landmarks = new SanctuaryLandmark[anchors.Length];

                for (int i = 0; i < anchors.Length; i++)
                {
                    Transform anchor = anchors[i];

                    landmarks[i] = new SanctuaryLandmark(
                        i, anchor.name, english[i], vietnamese[i],
                        anchor.position, anchor.eulerAngles.y);
                }

                SanctuaryWeatherManager weather =
                    Node(root, "SanctuaryWeatherManager")
                        .gameObject.AddComponent<SanctuaryWeatherManager>();

                weather.SunLight = sun;
                weather.GlobalVolume = volume;
                weather.SkyMaterial = skyMat;
                weather.SunshaftMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "/AfterlightGodRay.mat");
                weather.ParticleMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "/LivingPetalSoft.mat");
                weather.WaterMaterials = water.Materials;
                weather.WaterRenderers = water.Renderers;
                weather.WaterfallAnchors = water.WaterfallAnchors;
                weather.LandmarkAnchors = anchors;
                weather.Landmarks = landmarks;
                weather.Lanterns = lights;
                weather.LanternColor = Hex("#FFBE6B");
                weather.TimeOfDay = SanctuaryWeatherManager.PlazaHour;
                weather.WeatherIndex = 0;
                weather.AutoCycleTime = false;

                weather.ApplyPreview();
                EditorUtility.SetDirty(skyMat);
                foreach (Material waterMaterial in water.Materials)
                    EditorUtility.SetDirty(waterMaterial);
                EditorUtility.SetDirty(weather);
                AssetDatabase.SaveAssets();

                return new WorldRefs
                {
                    Root = rootObject,
                    SunLight = sun,
                    GlobalVolume = volume,
                    WeatherManager = weather,
                    HeroSpawn = heroSpawn,
                    ShowcasePedestal = showcase,
                    SitAnchors = sitAnchors,
                    WaterMaterial = waterMat
                };
            }
            catch
            {
                Object.DestroyImmediate(rootObject);
                throw;
            }
        }

        private static WorldMetaJson LoadMetadata()
        {
            string path = WorldPath + "/sanctuary_world_meta.json";

            if (!File.Exists(path))
                throw new FileNotFoundException("Missing world metadata.", path);

            WorldMetaJson meta =
                JsonUtility.FromJson<WorldMetaJson>(File.ReadAllText(path));

            if (meta == null || meta.heroSpawn == null ||
                meta.landmarks == null || meta.islands == null ||
                meta.colliders == null)
            {
                throw new InvalidDataException("Incomplete world metadata.");
            }

            LandmarksJson lm = meta.landmarks;

            if (lm.plaza == null || lm.cafe == null ||
                lm.winterGarden == null || lm.rift == null ||
                lm.astralCrown == null || lm.lanternQuay == null ||
                lm.spire == null || lm.forge == null || lm.pergola == null)
            {
                throw new InvalidDataException("Missing sanctuary landmarks.");
            }

            return meta;
        }

        private static SurfaceTextures LoadTextures()
        {
            return new SurfaceTextures
            {
                CoastAlbedo = ImportTexture(PbrPath, "coast_2k_albedo", true),
                CoastNormal = ImportTexture(PbrPath, "coast_2k_normal", false, true),
                DetailStone = ImportTexture(PbrPath, "detail_stone", false),
                DetailWood = ImportTexture(PbrPath, "detail_wood", false),
                DetailAlloy = ImportTexture(PbrPath, "detail_alloy", false),
                DetailSalt = ImportTexture(PbrPath, "detail_salt", false),
                DirectAtlas = ImportTexture(
                    LightingPath, "direct_raw", false, false, true),
                IndirectAtlas = ImportTexture(
                    LightingPath, "indirect_raw", false, false, true),
                SandAlbedo = ImportTexture(
                    PbrPath, "terrain_wet_sand_albedo", true),
                SandNormal = ImportTexture(
                    PbrPath, "terrain_wet_sand_normal", false, true),
                GrassAlbedo = ImportTexture(
                    PbrPath, "terrain_moss_grass_albedo", true),
                GrassNormal = ImportTexture(
                    PbrPath, "terrain_moss_grass_normal", false, true),
                TerrainMatteMask = ImportTexture(
                    PbrPath, "terrain_matte_mask", false),
                TerrainWetSandMask = ImportTexture(
                    PbrPath, "terrain_wetsand_mask", false),
                LeafAtlas = ImportTexture(
                    PbrPath, "leaf_spray_atlas", true, false, false, true),
                SoftDot = ImportTexture(
                    PbrPath, "soft_particle_dot", true, false, false, true)
            };
        }

        private static Texture2D ImportTexture(
            string folder, string name, bool srgb,
            bool normal = false, bool atlas = false, bool keepAlpha = false)
        {
            string path = folder + "/" + (Path.HasExtension(name) ? name : name + ".png");

            if (!File.Exists(path))
                throw new FileNotFoundException("Missing surface texture.", path);

            if (AssetImporter.GetAtPath(path) == null)
                AssetDatabase.ImportAsset(
                    path, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(path)
                as TextureImporter;

            if (importer == null)
                throw new InvalidDataException("Invalid texture importer: " + path);

            TextureImporterType type = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;

            TextureWrapMode wrap = (atlas || keepAlpha)
                ? TextureWrapMode.Clamp
                : TextureWrapMode.Repeat;

            FilterMode filter = atlas
                ? FilterMode.Bilinear
                : FilterMode.Trilinear;

            TextureImporterCompression compression = atlas
                ? TextureImporterCompression.Uncompressed
                : TextureImporterCompression.CompressedHQ;

            int anisotropy = atlas ? 1 : 8;

            bool preserveAlpha = atlas || keepAlpha || path.EndsWith("_mask.png", StringComparison.Ordinal);
            bool forceNoAlpha = srgb && !normal && !atlas && !keepAlpha;
            bool dirty =
                importer.textureType != type ||
                importer.sRGBTexture != srgb ||
                importer.mipmapEnabled != !atlas ||
                importer.wrapModeU != wrap ||
                importer.wrapModeV != wrap ||
                importer.filterMode != filter ||
                importer.anisoLevel != anisotropy ||
                importer.textureCompression != compression ||
                importer.npotScale != TextureImporterNPOTScale.None ||
                importer.maxTextureSize < 2048 ||
                importer.alphaIsTransparency != keepAlpha ||
                (preserveAlpha && importer.alphaSource != TextureImporterAlphaSource.FromInput) ||
                (forceNoAlpha && importer.alphaSource != TextureImporterAlphaSource.None) ||
                (normal && importer.convertToNormalmap) ||
                (atlas && importer.crunchedCompression);

            if (dirty)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.mipmapEnabled = !atlas;
                importer.wrapMode = wrap;
                importer.filterMode = filter;
                importer.anisoLevel = anisotropy;
                importer.textureCompression = compression;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = Mathf.Max(2048, importer.maxTextureSize);
                importer.alphaIsTransparency = keepAlpha;

                if (preserveAlpha)
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                else if (forceNoAlpha)
                    importer.alphaSource = TextureImporterAlphaSource.None;

                if (normal)
                    importer.convertToNormalmap = false;

                if (atlas)
                    importer.crunchedCompression = false;

                importer.SaveAndReimport();
            }

            return RequireAsset<Texture2D>(path);
        }

        private static Material[] CreateWorldMaterials(
            Shader world, Shader glass, SurfaceTextures textures)
        {
            var result = new Material[8];

            for (int i = 0; i < result.Length; i++)
            {
                Material material = MaterialAsset(
                    "World_Stone_" + i, i == 4 ? glass : world);

                if (i == 4)
                {
                    material.SetColor(
                        "_BaseColor", new Color(0.76f, 0.90f, 0.97f, 0.11f));

                    material.SetColor(
                        "_RimColor", new Color(0.95f, 0.84f, 0.68f, 1f));
                }
                else
                {
                    material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_MatKind", i);
                    material.SetFloat("_ZFlip", zFlip);
                    material.SetFloat("_HasGI", 1f);
                    material.SetFloat("_LampPower", 1f);
                    material.SetFloat("_BounceGain", 1.48f);
                    material.SetFloat("_Wetness", i == 6 ? 1f : 0.12f);
                    material.SetFloat("_WindStrength", i == 5 ? 0.55f : 0f);
                    material.SetFloat("_Cull", i == 5 ? 0f : 2f);

                    material.SetTexture("_DirectAtlas", textures.DirectAtlas);
                    material.SetTexture("_IndirectAtlas", textures.IndirectAtlas);

                    material.SetTexture("_CoastAlbedo", textures.CoastAlbedo);
                    material.SetTexture("_CoastNormal", textures.CoastNormal);
                    material.SetTexture("_DetailStone", textures.DetailStone);
                    material.SetTexture("_DetailWood", textures.DetailWood);
                    material.SetTexture("_DetailAlloy", textures.DetailAlloy);
                    material.SetTexture("_DetailSalt", textures.DetailSalt);
                    if (i == 5) material.SetTexture("_LeafAtlas", textures.LeafAtlas);
                    if (i == 0) textures.Stone.Bind(material, "_Scan");
                    if (i == 2)
                    {
                        textures.Cedar.Bind(material, "_Scan");
                        textures.Bark.Bind(material, "_Bark");
                    }
                    if (i == 6) textures.Paving.Bind(material, "_Scan");
                    if (i == 7)
                    {
                        textures.Rock.Bind(material, "_Scan");
                        textures.Moss.Bind(material, "_Moss");
                    }
                }

                EditorUtility.SetDirty(material);
                result[i] = material;
            }

            return result;
        }

        private static void BuildOriginalDistricts(
            Transform root, Material[] materials, Material cage)
        {
            Transform districts = Node(root, "OriginalSanctuary");
            Material amber = LanternGlass("LanternAmber");

            string[] files = Directory.GetFiles(
                WorldPath, "*.glb", SearchOption.TopDirectoryOnly);

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            int districtCount = 0;

            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);

                if (!name.StartsWith("Core_", StringComparison.OrdinalIgnoreCase) &&
                    !name.StartsWith("Offshore_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string path = WorldPath + "/" + Path.GetFileName(file);
                GameObject asset = RequireAsset<GameObject>(path);

                GameObject instance = InstantiateModel(asset, districts);
                instance.name = name;

                foreach (Renderer renderer in
                         instance.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] slots = renderer.sharedMaterials;
                    bool walkable = false;
                    bool castsShadows = false;
                    bool receivesShadows = false;

                    for (int i = 0; i < slots.Length; i++)
                    {
                        int kind = ResolveKind(
                            slots[i] != null ? slots[i].name : string.Empty,
                            renderer.name);

                        slots[i] = materials[kind];
                        walkable |= kind == 0 || kind == 2 || kind == 6;
                        castsShadows |= kind != 3 && kind != 4;
                        receivesShadows |= kind != 3;
                    }

                    renderer.sharedMaterials = slots;
                    if (slots.Length == 1 && slots[0] == materials[3] &&
                        (name == "Core_plaza_3" || name == "Core_pergola" || name.StartsWith("Core_streets_", StringComparison.Ordinal)))
                        BindBatchedLanterns(renderer, amber, name, true);
                    if (name == "Core_plaza_1" && slots.Length == 1 && slots[0] == materials[1])
                    {
                        // WHY: Only the lantern hardware rises above the railings in this bronze batch.
                        Mesh mesh = CopyLanternMesh(renderer, name + "_Cages");
                        Vector3[] vertices = mesh.vertices;
                        SplitLanternMaterial(renderer, mesh, cage,
                            (a, b, c) => (vertices[a].y + vertices[b].y + vertices[c].y) / 3f > 2.7f);
                    }
                    renderer.shadowCastingMode = castsShadows
                        ? ShadowCastingMode.On
                        : ShadowCastingMode.Off;

                    renderer.receiveShadows = receivesShadows;

                    if (walkable &&
                        renderer.TryGetComponent(out MeshFilter filter) &&
                        filter.sharedMesh != null &&
                        filter.sharedMesh.vertexCount >= 3)
                    {
                        if (!renderer.TryGetComponent(out MeshCollider collider))
                            collider = renderer.gameObject.AddComponent<MeshCollider>();

                        collider.convex = false;
                        collider.sharedMesh = filter.sharedMesh;

                        RecordPrefabChanges(collider);
                    }

                    RecordPrefabChanges(renderer);
                }

                RecordPrefabChanges(instance);
                districtCount++;
            }

            if (districtCount == 0)
                throw new InvalidDataException("No original districts were found.");
        }

        private static void BuildAfterlightArchitecture(Transform root, Dictionary<string, Material> materials)
        {
            foreach (string file in new[] { "CoastalCafe_Afterlight.glb", "CoastalPlazaDetails_Afterlight.glb" })
            {
                var asset = RequireAsset<GameObject>(EnvironmentPath + "/" + file);
                var instance = InstantiateModel(asset, root);
                instance.name = Path.GetFileNameWithoutExtension(file);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;
                RecordPrefabChanges(instance.transform);
                RecordPrefabChanges(instance);

                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    bool walkable = slots.Length > 0;
                    bool glass = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string name = slots[i] ? slots[i].name : string.Empty;
                        if (!materials.TryGetValue(name, out Material material))
                            throw new InvalidDataException($"Unknown material '{name}' in {file} on {renderer.name}");

                        slots[i] = material;
                        glass |= name == "Mat_AL_WindowGlass" || name == "Mat_AL_LanternGlass";
                        // WHY: The exporter batches by material. Only the café has walnut floors and limestone steps.
                        walkable &= name == "Mat_AL_WetGranite" ||
                            (file == "CoastalCafe_Afterlight.glb" &&
                             (name == "Mat_AL_DarkWalnut" || name == "Mat_AL_LimestoneMoss"));
                    }
                    renderer.sharedMaterials = slots;
                    if (slots.Length == 1 && slots[0] == materials["Mat_AL_LanternGlass"])
                        BindBatchedLanterns(renderer, slots[0], instance.name);
                    renderer.shadowCastingMode = glass ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    RecordPrefabChanges(renderer);

                    if (walkable && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
                    {
                        if (!renderer.TryGetComponent(out MeshCollider collider))
                            collider = renderer.gameObject.AddComponent<MeshCollider>();
                        collider.convex = false;
                        collider.sharedMesh = filter.sharedMesh;
                        RecordPrefabChanges(collider);
                    }
                }
            }
        }

        private static Material LanternGlass(string name, Vector4 pane = default)
        {
            Material glass = MaterialAsset(name, RequireShader("CoastalSanctuary/LanternGlass"));
            glass.renderQueue = -1;
            glass.SetColor("_CoreTint", Hex("#FFF6D6"));
            glass.SetColor("_HoneyTint", Hex("#F29A38"));
            glass.SetColor("_BronzeTint", Hex("#5A270B"));
            glass.SetColor("_SkyTint", Hex("#A1C9FF"));
            glass.SetFloat("_Intensity", 3400f);
            glass.SetFloat("_Flicker", .045f);
            glass.SetFloat("_Frost", .085f);
            glass.SetVector("_Pane", pane);
            return glass;
        }

        private static Mesh CopyLanternMesh(Renderer renderer, string name)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = MeshAsset(name);
            EditorUtility.CopySerialized(filter.sharedMesh, mesh);
            mesh.name = name;
            filter.sharedMesh = mesh;
            EditorUtility.SetDirty(mesh);
            RecordPrefabChanges(filter);
            return mesh;
        }

        private static void SplitLanternMaterial(Renderer renderer, Mesh mesh, Material lantern,
            Func<int, int, int, bool> belongsToLantern)
        {
            int[] indices = mesh.triangles;
            var selected = new List<int>();
            var trim = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var target = belongsToLantern(a, b, c) ? selected : trim;
                target.Add(a);
                target.Add(b);
                target.Add(c);
            }

            if (trim.Count == 0) renderer.sharedMaterial = lantern;
            else if (selected.Count > 0)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(trim, 0);
                mesh.SetTriangles(selected, 1);
                renderer.sharedMaterials = new[] { renderer.sharedMaterial, lantern };
            }
        }

        private static void BindBatchedLanterns(Renderer renderer, Material glass, string name, bool mixed = false)
        {
            // WHY: The GLBs batch by material with planar UVs. Weld cap seams to find one axis per lantern.
            Mesh mesh = CopyLanternMesh(renderer, name + "_Lanterns");
            Vector3[] points = mesh.vertices;
            int[] indices = mesh.triangles;
            var parent = new Dictionary<Vector3, Vector3>();
            foreach (Vector3 p in points) parent[p] = p;

            Vector3 Root(Vector3 p)
            {
                while (!parent[p].Equals(p)) p = parent[p];
                return p;
            }

            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 root = Root(points[indices[i]]);
                parent[Root(points[indices[i + 1]])] = root;
                parent[Root(points[indices[i + 2]])] = root;
            }

            var bounds = new Dictionary<Vector3, Bounds>();
            foreach (Vector3 point in points)
            {
                Vector3 root = Root(point);
                if (!bounds.TryGetValue(root, out Bounds box)) box = new Bounds(point, Vector3.zero);
                box.Encapsulate(point);
                bounds[root] = box;
            }

            var panes = new Vector4[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Bounds box = bounds[Root(points[i])];
                // WHY: Plaza light meshes also include flat floor inlays and signs below the hanging bulbs.
                if (mixed && box.center.y < 2f) continue;
                panes[i] = new Vector4(box.center.x, box.center.y, box.center.z, -box.extents.y);
            }

            mesh.SetUVs(2, panes);
            if (mixed)
                SplitLanternMaterial(renderer, mesh, glass, (a, b, c) => panes[a].w < 0f);
        }

        private static void OxidizedMetal(Material material)
        {
            // WHY: HDRP mask maps override the scalar controls unless the remap bounds agree.
            material.SetFloat("_Metallic", .88f);
            material.SetFloat("_Smoothness", .54f);
            material.SetFloat("_MetallicRemapMin", .88f);
            material.SetFloat("_MetallicRemapMax", .88f);
            material.SetFloat("_SmoothnessRemapMin", .54f);
            material.SetFloat("_SmoothnessRemapMax", .54f);
        }

        private static Dictionary<string, Material> CreateAfterlightMaterials()
        {
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            var lit = RequireShader("HDRP/Lit");

            Material Surface(string name, Color tint, float metallic, float smoothness, bool doubleSided = false)
            {
                var mat = MaterialAsset(name, lit);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_DoubleSidedEnable", doubleSided ? 1f : 0f);
                materials.Add(name, mat);
                return mat;
            }

            void Mapped(string name, string stem, float normalScale,
                string folder = BasePath + "/Art/AfterlightPBR")
            {
                var mat = Surface(name, Color.white, 0f, .4f);
                mat.SetTexture("_BaseColorMap", ImportTexture(folder, stem + "_albedo.jpg", true));
                mat.SetTexture("_NormalMap", ImportTexture(folder, stem + "_normal.jpg", false, normal: true));
                mat.SetTexture("_MaskMap", ImportTexture(folder, stem + "_mask.png", false));
                if (File.Exists(folder + "/" + stem + "_roughness.jpg"))
                    ImportTexture(folder, stem + "_roughness.jpg", false);
                mat.SetFloat("_NormalScale", normalScale);
                // WHY: The granite mask already encodes glossy slabs and matte seams in alpha.
                mat.SetFloat("_SmoothnessRemapMin", 0f);
                mat.SetFloat("_SmoothnessRemapMax", 1f);
            }

            Mapped("Mat_AL_DarkWalnut", "al_walnut", .9f);
            Mapped("Mat_AL_LimestoneMoss", "al_limestone_moss", 1.05f);
            Mapped("Mat_AL_SlateRoof", "al_slate_roof", .9f);
            Mapped("Mat_AL_WetGranite", "al_wet_granite", .72f);
            Mapped("Mat_AL_WarmPlaster", "al_plaster_warm", .7f);
            Mapped("Mat_AL_WroughtIron", "al_wrought_iron", .75f);
            Mapped("Mat_AL_InteriorMarble", "marble_01", .6f, BasePath + "/Art/AfterlightSlice/Textures");
            OxidizedMetal(materials["Mat_AL_WroughtIron"]);
            Surface("Mat_AL_AntiqueBrass", Hex("#765133"), .88f, .54f);
            Surface("Mat_AL_WarmCanvas", Hex("#E0CFAD"), 0f, .16f);
            Surface("Mat_AL_FoliageVine", Hex("#3F6536"), 0f, .23f, true);
            Surface("Mat_AL_BlossomPetal", Hex("#F1A9B8"), 0f, .27f, true);

            var window = Surface("Mat_AL_WindowGlass", new Color(.12f, .18f, .24f, .24f), 0f, .89f);
            window.SetFloat("_BlendMode", 0f);
            window.SetFloat("_TransparentZWrite", 0f);
            window.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            HDMaterial.SetSurfaceType(window, true);
            HDMaterial.SetRenderingPass(window, HDMaterial.RenderingPass.Default);

            foreach (var mat in materials.Values)
            {
                HDMaterial.ValidateMaterial(mat);
                EditorUtility.SetDirty(mat);
            }
            materials.Add("Mat_AL_LanternGlass", LanternGlass("Mat_AL_LanternGlass"));
            return materials;
        }

        private static int ResolveKind(string materialName, string rendererName)
        {
            int kind = ParseKind(materialName);

            if (kind >= 0)
                return kind;

            kind = ParseKind(rendererName);

            if (kind >= 0)
                return kind;

            throw new InvalidDataException(
                "Unrecognized sanctuary material '" + materialName +
                "' on renderer '" + rendererName + "'.");
        }

        private static int ParseKind(string name)
        {
            if (string.IsNullOrEmpty(name))
                return -1;

            string s = name.ToLowerInvariant();

            if (s.Contains("bronze")) return 1;
            if (s.Contains("wood")) return 2;
            if (s.Contains("light")) return 3;
            if (s.Contains("glass")) return 4;
            if (s.Contains("green")) return 5;
            if (s.Contains("tiles")) return 6;
            if (s.Contains("rock")) return 7;
            if (s.Contains("stone")) return 0;

            int separator = s.LastIndexOf('_');

            if (separator >= 0 && separator == s.Length - 2 &&
                s[separator + 1] >= '0' && s[separator + 1] <= '7')
            {
                return s[separator + 1] - '0';
            }

            return -1;
        }

        private static void BuildOffshoreArenas(Transform root, WorldMetaJson meta, Material[] materials)
        {
            Mesh deck = MeshAsset("OffshoreInlaidStone");
            OffshoreArena.Sculpt(deck);
            EditorUtility.SetDirty(deck);
            Material[] surface = { materials[0], materials[1], materials[3] };
            Vector3 crown = meta.landmarks.astralCrown.ToUnity();
            Vector3 quay = meta.landmarks.lanternQuay.ToUnity();
            OffshoreArena.Build(root, OffshoreArena.Crown, crown, deck, surface);
            OffshoreArena.Build(root, OffshoreArena.Quay, quay, deck, surface);
            BuildSeaBridge(root, "AstralCrownBridge", crown, meta.waterline, surface);
            BuildSeaBridge(root, "LanternQuayBridge", quay, meta.waterline, surface);
            foreach (Transform district in root.Find("OriginalSanctuary"))
                if (district.name.StartsWith("Offshore_", StringComparison.Ordinal))
                    RecordPrefabChanges(district);
        }

        private static void BuildSeaBridge(Transform root, string name, Vector3 arena,
            float waterline, Material[] surface)
        {
            const int stone = 0, bronze = 1, glow = 2;
            const int bays = 8, spans = bays * 6;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new[] { new List<int>(), new List<int>(), new List<int>() };
            Color slate = new Color(.43f, .51f, .57f);
            Color gold = new Color(.86f, .49f, .15f);
            Color amber = Hex("#FFBE6B");
            Vector3 up = Vector3.up;

            // WHY: Leave the promenade's curved rail intact and clear the pergola before turning.
            Vector3 start = new Vector3(Mathf.Sign(arena.x) * 6.35f, .025f, -13.38f);
            Vector3 end = arena + new Vector3(0f, OffshoreArena.DeckHeight + .012f, 13.8f);
            Vector3 Path(float t)
            {
                Vector3 p = Vector3.Lerp(start, end, t);
                p.x = Mathf.SmoothStep(start.x, end.x, Mathf.InverseLerp(.12f, .97f, t));
                p.y += 3.15f * Mathf.Sin(t * Mathf.PI);
                return p;
            }

            // WHY: Sample by travelled distance so the paired lanterns keep the same spacing through bends.
            var distance = new float[spans * 4 + 1];
            for (int j = 1; j < distance.Length; j++)
            {
                float step = 1f / (distance.Length - 1);
                distance[j] = distance[j - 1] + Vector3.Distance(Path((j - 1) * step), Path(j * step));
            }
            var centers = new Vector3[spans + 1];
            var across = new Vector3[spans + 1];
            var width = new float[spans + 1];
            int sample = 1;
            for (int i = 0; i <= spans; i++)
            {
                float d = distance[distance.Length - 1] * (i / (float)spans);
                while (sample < distance.Length - 1 && distance[sample] < d) sample++;
                float t = (sample - 1 + Mathf.InverseLerp(distance[sample - 1], distance[sample], d))
                          / (distance.Length - 1);
                centers[i] = Path(t);
                across[i] = Vector3.Cross(Path(t + .001f) - Path(t - .001f), up).normalized;
                width[i] = Mathf.SmoothStep(1.66f, 2.4f, Mathf.InverseLerp(.12f, .28f, t));
            }

            void Quad(int slot, Color tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int v = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int k = 0; k < 4; k++) colors.Add(tint);
                List<int> tris = indices[slot];
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
            }

            void Band(Vector3 p, float bottom, float lowerRadius, float top, float upperRadius,
                int slot, Color tint)
            {
                Vector3 a = Vector3.forward;
                for (int k = 1; k <= 10; k++)
                {
                    Vector3 b = Quaternion.AngleAxis(36f * k, up) * Vector3.forward;
                    Quad(slot, tint, p + up * bottom + a * lowerRadius, p + up * bottom + b * lowerRadius,
                        p + up * top + b * upperRadius, p + up * top + a * upperRadius);
                    a = b;
                }
            }

            for (int i = 0; i < spans; i++)
            {
                Vector3 Point(int row, float x, float y) => centers[row] + across[row] * x + up * y;

                void Beam(int slot, Color tint, float x0, float x1, float w0, float w1,
                    float y0, float y1, float depth)
                {
                    Vector3 a = Point(i, x0 - w0, y0), b = Point(i, x0 + w0, y0);
                    Vector3 c = Point(i + 1, x1 + w1, y1), d = Point(i + 1, x1 - w1, y1);
                    Vector3 h = depth * up;
                    Quad(slot, tint, a, b, c, d);
                    Quad(slot, tint, a - h, a, d, d - h);
                    Quad(slot, tint, b, b - h, c - h, c);
                    Quad(slot, tint, b - h, a - h, d - h, c - h);
                    if (i == 0) Quad(slot, tint, a, a - h, b - h, b);
                    if (i == spans - 1) Quad(slot, tint, d, c, c - h, d - h);
                }

                Beam(stone, slate * (i % 2 == 0 ? 1f : .94f), 0, 0, width[i], width[i + 1], 0, 0, .58f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (width[i] - .18f), next = side * (width[i + 1] - .18f);
                    Beam(stone, slate * .7f, x, next, .19f, .19f, .16f, .16f, .29f);
                    Beam(bronze, gold, x - side * .31f, next - side * .31f, .043f, .043f, .008f, .008f, .02f);
                    Beam(bronze, gold, x, next, .07f, .07f, 1.02f, 1.02f, .11f);
                    Beam(bronze, gold, x, next, .04f, .04f, .34f, .34f, .08f);
                    float rise = i % 2 == 0 ? .32f : .97f;
                    Beam(bronze, gold, x, next, .032f, .032f, rise, 1.29f - rise, .074f);
                }
            }

            for (int i = 0; i <= spans; i += 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = centers[i] + across[i] * (side * (width[i] - .18f));
                    Band(p, .14f, .15f, .32f, .085f, bronze, gold);
                    Band(p, .32f, .085f, .93f, .085f, bronze, gold);
                    Band(p, .93f, .085f, 1.065f, .14f, bronze, gold);
                    Band(p, 1.065f, .14f, 1.08f, .01f, bronze, gold);
                    if (i % 6 != 0) continue;
                    if (i > 0 && i < spans)
                    {
                        Vector3 pier = centers[i] + across[i] * (side * Mathf.Max(1.02f, width[i] - 1f));
                        Band(pier, waterline - 2f - pier.y, .86f, -1.26f, .68f, stone, slate * .68f);
                        Band(pier, -1.26f, .68f, -.67f, .99f, stone, slate);
                        Band(pier, -.67f, .99f, -.31f, .99f, bronze, gold);
                    }
                    Band(p, 1.06f, .14f, 1.19f, .25f, bronze, gold);
                    Band(p, 1.19f, .21f, 1.45f, .27f, glow, amber);
                    Band(p, 1.45f, .27f, 1.72f, .21f, glow, amber);
                    Band(p, 1.72f, .21f, 1.74f, .33f, bronze, gold);
                    Band(p, 1.74f, .33f, 1.9f, .075f, bronze, gold);
                    Band(p, 1.9f, .075f, 2.04f, .01f, bronze, gold);
                }
            }

            Mesh mesh = MeshAsset(name);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            MeshRenderer bridge = RenderMesh(root, name, mesh, surface[0]);
            bridge.sharedMaterials = surface;
            bridge.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildIslandColliders(
            Transform root, WorldMetaJson meta)
        {
            Transform floors = Node(root, "IslandGroundColliders");
            Transform barriers = Node(root, "SanctuaryBarriers");

            Mesh disc = CreateRoundMesh(
                "IslandSafetyDisc", 48, 0.5f, 0.5f, 1f);

            for (int i = 0; i < meta.islands.Length; i++)
            {
                IslandJson island = meta.islands[i];

                if (island == null || island.radius <= 0f ||
                    Mathf.Sqrt(island.x * island.x + island.z * island.z)
                    >= HubRadius)
                {
                    continue;
                }

                Transform ground = Node(
                    floors, "GroundDisc_" + i,
                    new Vector3(island.x, island.y - 0.16f, island.z * zFlip));

                ground.localScale = new Vector3(
                    island.radius * 2f, 0.20f, island.radius * 2f);

                MeshCollider collider =
                    ground.gameObject.AddComponent<MeshCollider>();

                collider.sharedMesh = disc;
                collider.convex = true;
            }

            for (int i = 0; i < meta.colliders.Length; i++)
            {
                ColliderJson wall = meta.colliders[i];

                if (wall == null || !wall.isBlock ||
                    wall.center == null || wall.center.Length < 3 ||
                    wall.size == null || wall.size.Length < 3)
                {
                    continue;
                }

                Vector3 size = new Vector3(
                    Mathf.Max(0.01f, wall.size[0]),
                    Mathf.Max(0.01f, wall.size[1]),
                    Mathf.Max(0.01f, wall.size[2]));

                Transform barrier = Node(
                    barriers, "Wall_" + i,
                    new Vector3(
                        wall.center[0],
                        wall.center[1] + size.y * 0.5f,
                        wall.center[2] * zFlip));

                barrier.localRotation = Quaternion.Euler(
                    0f, -wall.rotY * Mathf.Rad2Deg, 0f);

                barrier.gameObject.AddComponent<BoxCollider>().size = size;
            }
        }

        private static TerrainRefs BuildTerrain(
            Transform root, Shader shader, SurfaceTextures textures)
        {
            TerrainData data =
                AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath);

            if (data == null)
            {
                data = new TerrainData { name = "CoastalTerrainData" };
                AssetDatabase.CreateAsset(data, TerrainPath);
            }

            if (data.heightmapResolution != HeightResolution)
                data.heightmapResolution = HeightResolution;

            data.size = TerrainSize;

            if (data.alphamapResolution != PaintResolution)
                data.alphamapResolution = PaintResolution;

            data.baseMapResolution = 1024;

            float[,] heights = new float[HeightResolution, HeightResolution];

            for (int z = 0; z < HeightResolution; z++)
            {
                float wz = z - TerrainExtent;

                for (int x = 0; x < HeightResolution; x++)
                {
                    float wx = x - TerrainExtent;
                    float y = SculptHeight(wx, wz);

                    heights[z, x] = Mathf.Clamp01(
                        (y - TerrainBase) / TerrainHeight);
                }
            }

            data.SetHeights(0, 0, heights);

            data.terrainLayers = new[]
            {
                TerrainLayerAsset(
                    "CoastalWetSand", textures.SandAlbedo,
                    textures.SandNormal, textures.TerrainWetSandMask,
                    14f, 0.28f, 0.56f),

                TerrainLayerAsset(
                    "CoastalMossGrass", textures.GrassAlbedo,
                    textures.GrassNormal, textures.TerrainMatteMask,
                    16f, 0.04f, 0.72f),

                ScanLayer("CoastalCliffs", textures.Rock, 6.2f, 0.85f),
                ScanLayer("CoastalAlpineStone", textures.Stone, 7.8f, 0.65f),
                ScanLayer("CoastalLichen", textures.Moss, 4.7f, 0.7f),
                ScanLayer("LookoutPaving", textures.Paving, 2.6f, 0.8f),
                ScanLayer("LookoutDeck", textures.Cedar, 2.4f, 0.48f),
                ScanLayer("GroveMulch", textures.Bark, 1.6f, 0.5f)
            };

            Material terrainMaterial = MaterialAsset("CoastalTerrainLit", shader);
            terrainMaterial.enableInstancing = true;
            terrainMaterial.SetFloat("_EnableHeightBlend", 0f);
            terrainMaterial.SetFloat("_EnableInstancedPerPixelNormal", 1f);
            HDMaterial.ValidateMaterial(terrainMaterial);
            terrainMaterial.EnableKeyword("_TERRAIN_8_LAYERS");
            terrainMaterial.EnableKeyword("_NORMALMAP");
            terrainMaterial.EnableKeyword("_MASKMAP");

            EditorUtility.SetDirty(terrainMaterial);
            EditorUtility.SetDirty(data);

            GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "CoastalArchipelagoTerrain";
            terrainObject.transform.SetParent(root, false);
            terrainObject.transform.localPosition = TerrainOrigin;

            Terrain terrain = terrainObject.GetComponent<Terrain>();
            terrain.materialTemplate = terrainMaterial;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 1.8f;
            terrain.basemapDistance = 380f;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            terrain.allowAutoConnect = false;
            terrain.drawHeightmap = true;

            TerrainCollider terrainCollider =
                terrainObject.GetComponent<TerrainCollider>();

            if (terrainCollider == null)
                terrainCollider = terrainObject.AddComponent<TerrainCollider>();

            terrainCollider.terrainData = data;

            var landscape = new TerrainRefs
            {
                Terrain = terrain,
                East = FindOverlook(terrain, new Vector2(92f, 13f), 15f),
                West = FindOverlook(terrain, new Vector2(-96f, 18f), 18f),
                North = FindOverlook(terrain, new Vector2(5f, 145f), 46f)
            };
            PaintTerrain(data, landscape);
            terrain.Flush();
            return landscape;
        }

        private static float SculptHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);

            float leftArena = Mathf.Sqrt(
                (x + 24f) * (x + 24f) + (z + 68f) * (z + 68f));

            float rightArena = Mathf.Sqrt(
                (x - 24f) * (x - 24f) + (z + 68f) * (z + 68f));

            float arenaDistance = Mathf.Min(leftArena, rightArena);

            if (r <= 39f || arenaDistance <= 26f || r >= 238f)
                return -4.5f;

            float warpX = Fbm(x * 0.0102f + 31.7f, z * 0.0102f + 77.4f, 4);
            float warpZ = Fbm(x * 0.0102f + 91.2f, z * 0.0102f + 18.5f, 4);

            float u = x + warpX * 19f;
            float v = z + warpZ * 19f;

            float warpedRadius = Mathf.Sqrt(u * u + v * v);

            float broad = Fbm(u * 0.011f + 107.1f, v * 0.011f + 51.6f, 5);
            float rolling = Fbm(u * 0.027f + 42.3f, v * 0.027f + 86.2f, 4);
            float fine = Fbm(u * 0.073f + 14.8f, v * 0.073f + 43.9f, 3);
            float ridge = Ridged(u * 0.015f + 62.4f, v * 0.015f + 39.6f);

            float northDirection = Smooth(-0.06f, 0.80f, v / Mathf.Max(1f, warpedRadius));
            float eastDirection = Smooth(-25f, 25f, u);

            float shoreline =
                56f + 13f * broad + 6.5f * rolling +
                5f * Mathf.Sin(Mathf.Atan2(v, u) * 5f + 0.7f);

            float coast = Smooth(shoreline - 8f, shoreline + 28f, warpedRadius);

            float northArc =
                147f + 15f * Mathf.Sin(u * 0.025f) + 12f * broad;

            float northMass = Bell(
                v - northArc + u * u * 0.00145f, 49f);

            float eastMass = Bell(
                u - 125f - 13f * Mathf.Sin(v * 0.035f), 56f);

            float westMass = Bell(
                u + 132f - 14f * Mathf.Sin(v * 0.031f), 51f);

            float valley = Bell(
                v - 8f - 19f * Mathf.Sin(u * 0.036f), 17f);

            float alpine = Mathf.Clamp(
                33f + 25f * ridge + 12f * broad + 5f * rolling,
                32f, 68f);

            float sakura = Mathf.Clamp(
                19f + 12f * broad + 8f * ridge + 3f * rolling,
                12f, 34f);

            float highland = Mathf.Clamp(
                24f + 21f * ridge + 11f * broad + 4f * rolling,
                18f, 48f);

            highland *= 1f - 0.56f * valley;

            float eastHeight = sakura * (0.30f + 0.70f * eastMass);
            float westHeight = highland * (0.28f + 0.72f * westMass);

            float sideHeight = Mathf.Lerp(westHeight, eastHeight, eastDirection);

            float mountain = Mathf.Lerp(
                sideHeight,
                Mathf.Max(sideHeight, alpine * (0.24f + 0.76f * northMass)),
                northDirection);

            float southernOpening =
                Smooth(20f, 105f, -v) *
                (1f - Smooth(35f, 122f, Mathf.Abs(u)));

            float headlandNoise = Fbm(
                u * 0.022f + 171.3f, v * 0.022f + 33.8f, 4);

            float headlands = Smooth(-0.32f, 0.22f,
                headlandNoise + 0.30f * ridge);

            float southernLand = Mathf.Lerp(
                1f, 0.08f + 0.92f * headlands, southernOpening);

            float outer = 1f - Smooth(
                182f + 13f * broad, 224f + 8f * rolling, warpedRadius);

            float coves =
                1f - 0.72f *
                Smooth(0.08f, 0.52f, -rolling - broad * 0.42f) *
                (1f - Smooth(75f, 126f, warpedRadius));

            float land = coast * outer * southernLand * coves;

            float surface = -4.5f + land *
                (mountain + 4.5f + rolling * 2.2f + fine * 1.15f);

            float shoreBand = Mathf.Exp(
                -Mathf.Abs(surface - 0.3f) * 0.50f);

            surface += shoreBand * fine * 0.37f;

            float eastTerrace = Bell(u - 92f, 25f) * Bell(v - 13f, 36f);
            float westTerrace = Bell(u + 96f, 27f) * Bell(v - 18f, 34f);

            surface = Mathf.Lerp(
                surface, 13.6f + broad * 4f + rolling * 1.2f,
                eastTerrace * 0.75f);

            surface = Mathf.Lerp(
                surface, 16.5f + broad * 4.5f + rolling * 1.35f,
                westTerrace * 0.76f);

            float protection =
                Smooth(39f, 55f, r) *
                Smooth(26f, 43f, arenaDistance) *
                (1f - Smooth(218f, 238f, r));

            return Mathf.Clamp(
                Mathf.Lerp(-4.5f, surface, protection), -4.5f, 68f);
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float value = 0f;
            float weight = 0f;
            float amplitude = 1f;

            for (int i = 0; i < octaves; i++)
            {
                value += (Mathf.PerlinNoise(x, z) * 2f - 1f) * amplitude;
                weight += amplitude;

                float nextX = (x * 0.80f - z * 0.60f) * 2.03f + 17.1f;
                z = (x * 0.60f + z * 0.80f) * 2.03f + 31.7f;
                x = nextX;
                amplitude *= 0.51f;
            }

            return value / weight;
        }

        private static float Ridged(float x, float z)
        {
            float value = 0f;
            float amplitude = 1f;
            float total = 0f;
            float feedback = 1f;

            for (int i = 0; i < 5; i++)
            {
                float noise = Mathf.PerlinNoise(x, z) * 2f - 1f;
                float signal = 1f - Mathf.Abs(noise);
                signal *= signal;
                signal *= feedback;

                feedback = Mathf.Clamp01(signal * 1.85f);
                value += signal * amplitude;
                total += amplitude;

                float nextX = (x * 0.84f - z * 0.5426f) * 2.12f + 19.7f;
                z = (x * 0.5426f + z * 0.84f) * 2.12f + 47.3f;
                x = nextX;
                amplitude *= 0.49f;
            }

            return Mathf.Clamp01(value / total);
        }

        private static float Bell(float distance, float width)
        {
            float t = distance / width;
            return Mathf.Exp(-t * t);
        }

        private static float Smooth(float minimum, float maximum, float value)
        {
            float t = Mathf.InverseLerp(minimum, maximum, value);
            return t * t * (3f - 2f * t);
        }

        private static TerrainLayer ScanLayer(
            string name, Scan scan, float size, float strength)
        {
            TerrainLayer layer = TerrainLayerAsset(
                name, scan.Albedo, scan.Normal, scan.Mask, size, 0.2f, strength);
            layer.maskMapRemapMin = new Vector4(0f, 0.08f, 0f, 0f);
            layer.maskMapRemapMax = new Vector4(0f, 1f, 1f, 0.62f);
            return layer;
        }

        private static TerrainLayer TerrainLayerAsset(
            string name, Texture2D albedo, Texture2D normal, Texture2D mask,
            float tileSize, float smoothness, float strength)
        {
            string path = MaterialsPath + "/" + name + ".terrainlayer";

            TerrainLayer layer =
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);

            if (layer == null)
            {
                layer = new TerrainLayer { name = name };
                AssetDatabase.CreateAsset(layer, path);
            }

            layer.diffuseTexture = albedo;
            layer.normalMapTexture = normal;
            layer.maskMapTexture = mask;
            layer.tileSize = new Vector2(tileSize, tileSize);
            layer.tileOffset = Vector2.zero;
            layer.normalScale = strength;
            layer.metallic = 0f;
            layer.smoothness = smoothness;
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = name == "CoastalAlpineStone"
                ? new Vector4(1.18f, 1.24f, 1.38f, 1f)
                : (name == "CoastalCliffs" || name == "CoastalLichen" || name == "CoastalMossGrass")
                    ? new Vector4(1.35f, 1.38f, 1.42f, 1f)
                    : Vector4.one;

            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void PaintTerrain(TerrainData data, TerrainRefs landscape)
        {
            int resolution = data.alphamapResolution;
            float[,,] weights = new float[resolution, resolution, data.terrainLayers.Length];

            float Terrace(Vector3 center, float x, float z)
            {
                float edge = Mathf.Max(Mathf.Abs(x - center.x), Mathf.Abs(z - center.z));
                return 1f - Smooth(3f, 4.25f, edge);
            }

            for (int z = 0; z < resolution; z++)
            {
                float v = (z + 0.5f) / resolution;

                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;
                    float y = data.GetInterpolatedHeight(u, v) + TerrainBase;
                    float slope = data.GetSteepness(u, v);

                    float noise = Mathf.PerlinNoise(
                        u * 31.7f + 13.5f, v * 31.7f + 77.1f) - 0.5f;

                    float shore = 1f - Smooth(
                        0.65f, 2.95f, y + noise * 0.65f);

                    float cliff = Smooth(
                        24f, 28f, slope + noise * 2.2f);

                    float alpine = Smooth(
                        34f, 43f, y + noise * 3.2f);

                    float low = 1f - alpine;
                    float sand = shore * low * (1f - cliff * 0.84f);
                    float grass = (1f - shore) * (1f - cliff) * low;
                    float rock = cliff * low * (1f - shore * 0.16f);

                    float wx = u * TerrainSize.x + TerrainOrigin.x;
                    float wz = v * TerrainSize.z + TerrainOrigin.z;
                    float level = 1f - Smooth(5f, 14f, slope);
                    float paving = level * Terrace(landscape.East, wx, wz);
                    float deck = level * Terrace(landscape.West, wx, wz);
                    float moss = rock * (1f - Smooth(8f, 29f, y)) * Smooth(-0.32f, 0.27f, noise);
                    float mulch = grass * Smooth(60f, 70f, Mathf.Abs(wx)) *
                        (1f - Smooth(18f, 23f, y)) * Smooth(0.08f, 0.34f, noise) * 0.42f;
                    float scale = (1f - paving - deck) / Mathf.Max(0.00001f, sand + grass + rock + alpine);
                    weights[z, x, 0] = sand * scale;
                    weights[z, x, 1] = (grass - mulch) * scale;
                    weights[z, x, 2] = (rock - moss) * scale;
                    weights[z, x, 3] = alpine * scale;
                    weights[z, x, 4] = moss * scale;
                    weights[z, x, 5] = paving;
                    weights[z, x, 6] = deck;
                    weights[z, x, 7] = mulch * scale;
                }
            }

            data.SetAlphamaps(0, 0, weights);
        }

        private static Vector3 Ground(Terrain terrain, float x, float z)
        {
            Vector3 origin = terrain.transform.position;
            TerrainData data = terrain.terrainData;

            float u = Mathf.Clamp01((x - origin.x) / data.size.x);
            float v = Mathf.Clamp01((z - origin.z) / data.size.z);

            return new Vector3(
                x, origin.y + data.GetInterpolatedHeight(u, v), z);
        }

        private static float Slope(Terrain terrain, float x, float z)
        {
            Vector3 origin = terrain.transform.position;
            TerrainData data = terrain.terrainData;

            return data.GetSteepness(
                Mathf.Clamp01((x - origin.x) / data.size.x),
                Mathf.Clamp01((z - origin.z) / data.size.z));
        }

        private static Vector3 FindOverlook(
            Terrain terrain, Vector2 target, float targetHeight)
        {
            Vector3 best = Ground(terrain, target.x, target.y);
            float bestScore = float.PositiveInfinity;

            for (int dz = -32; dz <= 32; dz++)
            {
                for (int dx = -32; dx <= 32; dx++)
                {
                    float x = target.x + dx;
                    float z = target.y + dz;
                    Vector3 point = Ground(terrain, x, z);

                    if (point.y < 3f)
                        continue;

                    float slope = Slope(terrain, x, z);

                    float score =
                        slope * 2.2f +
                        Mathf.Abs(point.y - targetHeight) * 0.85f +
                        Mathf.Sqrt(dx * dx + dz * dz) * 0.35f;

                    if (score >= bestScore)
                        continue;

                    bestScore = score;
                    best = point;
                }
            }

            return best;
        }

        private static void BuildFoliage(
            Transform root, Material material, TerrainRefs landscape, Scan barkScan)
        {
            string path = WorldPath + "/sanctuary_foliage_instances.json";

            if (!File.Exists(path))
                throw new FileNotFoundException("Missing original foliage.", path);

            string raw = File.ReadAllText(path);

            FoliageWrapper wrapper =
                JsonUtility.FromJson<FoliageWrapper>("{\"items\":" + raw + "}");

            if (wrapper == null || wrapper.items == null)
                throw new InvalidDataException("Invalid foliage instance data.");

            var hub = new SortedDictionary<string, List<FoliagePlacement>>(
                StringComparer.Ordinal);

            foreach (FoliageJson item in wrapper.items)
            {
                if (item == null || item.p == null || item.p.Length < 3 ||
                    item.r == null || item.r.Length < 4 ||
                    item.s == null || item.s.Length < 3 ||
                    item.c == null || item.c.Length < 3)
                {
                    continue;
                }

                float x = item.p[0];
                float z = item.p[2] * zFlip;

                if (Mathf.Sqrt(x * x + z * z) >= HubRadius)
                    continue;

                Vector3 position = new Vector3(x, item.p[1], z);

                Quaternion rotation = new Quaternion(
                    -item.r[0], -item.r[1], item.r[2], item.r[3]).normalized;

                Vector3 scale = new Vector3(item.s[0], item.s[1], item.s[2]);

                if (Mathf.Abs(scale.x * scale.y * scale.z) < 0.0000001f)
                    continue;

                Color tint = new Color(
                    item.c[0], item.c[1], item.c[2], 1f);

                AddPlacement(hub, position, rotation, scale, tint);
            }

            if (hub.Count == 0)
                throw new InvalidDataException("No original hub foliage survived.");

            Transform foliage = Node(root, "SanctuaryFoliage");
            Transform original = Node(foliage, "OriginalHubFoliage");

            Matrix4x4 unitMatrix = Matrix4x4.identity;
            Mesh leafSprayMesh = BuildLeafSprayMesh("BotanicalLeafSprayUnit");

            BuildSectors(
                original, "HubFoliage", leafSprayMesh,
                unitMatrix, material, hub);

            var crowns = new SortedDictionary<string, List<FoliagePlacement>>(
                StringComparer.Ordinal);

            var trunks = new SortedDictionary<string, List<FoliagePlacement>>(
                StringComparer.Ordinal);

            ScatterGroves(landscape, crowns, trunks);

            Transform groveRoot = Node(foliage, "CoastalGroves");

            BuildSectors(
                groveRoot, "CoastalCrowns", leafSprayMesh,
                unitMatrix, material, crowns);

            Mesh barkMesh = CreateRoundMesh(
                "TaperedCoastalBark", 9, 0.5f, 0.235f, 1f);

            Material bark = MaterialAsset(
                "CoastalDarkBark",
                RequireShader("HDRP/Lit"));

            bark.SetColor("_BaseColor", Color.white);
            bark.SetTexture("_BaseColorMap", barkScan.Albedo);
            bark.SetTexture("_NormalMap", barkScan.Normal);
            bark.SetTexture("_MaskMap", barkScan.Mask);
            bark.SetFloat("_SmoothnessRemapMax", 0.48f);
            bark.SetFloat("_Smoothness", 0.18f);
            bark.SetFloat("_Metallic", 0f);
            bark.enableInstancing = true;
            HDMaterial.ValidateMaterial(bark);
            EditorUtility.SetDirty(bark);

            BuildSectors(
                groveRoot, "CoastalTrunks", barkMesh,
                Matrix4x4.identity, bark, trunks);
        }

        private static void ScatterGroves(
            TerrainRefs landscape,
            SortedDictionary<string, List<FoliagePlacement>> crowns,
            SortedDictionary<string, List<FoliagePlacement>> trunks)
        {
            var random = new System.Random(683117);
            var occupied = new List<Vector2>(256);

            float RandomRange(float minimum, float maximum)
            {
                return Mathf.Lerp(
                    minimum, maximum, (float)random.NextDouble());
            }

            for (int side = -1; side <= 1; side += 2)
            {
                int clusters = 0;

                for (int attempt = 0; attempt < 180 && clusters < 14; attempt++)
                {
                    float cx = side * RandomRange(64f, 157f);
                    float cz = RandomRange(-65f, 94f);

                    Vector3 center = Ground(landscape.Terrain, cx, cz);

                    if (center.y < 3f || center.y > 22f ||
                        Slope(landscape.Terrain, cx, cz) >= 22f)
                    {
                        continue;
                    }

                    int trees = random.Next(4, 10);
                    int placed = 0;

                    for (int i = 0; i < trees * 3 && placed < trees; i++)
                    {
                        float angle = RandomRange(0f, Mathf.PI * 2f);
                        float radius = Mathf.Sqrt(RandomRange(0f, 1f)) * 11f;

                        float x = cx + Mathf.Cos(angle) * radius;
                        float z = cz + Mathf.Sin(angle) * radius;

                        Vector3 ground = Ground(landscape.Terrain, x, z);

                        if (ground.y < 3f || ground.y > 22f ||
                            Slope(landscape.Terrain, x, z) >= 22f)
                        {
                            continue;
                        }

                        Vector2 point = new Vector2(x, z);

                        if ((point - new Vector2(
                                landscape.East.x, landscape.East.z)).sqrMagnitude < 100f ||
                            (point - new Vector2(
                                landscape.West.x, landscape.West.z)).sqrMagnitude < 100f)
                        {
                            continue;
                        }

                        bool blocked = false;

                        foreach (Vector2 other in occupied)
                        {
                            if ((point - other).sqrMagnitude < 9.6f)
                            {
                                blocked = true;
                                break;
                            }
                        }

                        if (blocked)
                            continue;

                        occupied.Add(point);

                        float height = RandomRange(2.6f, 5.5f);
                        float diameter = RandomRange(0.24f, 0.48f);

                        Quaternion lean = Quaternion.Euler(
                            RandomRange(-5f, 5f),
                            RandomRange(0f, 360f),
                            RandomRange(-6f, 6f));

                        Vector3 basePoint = ground - Vector3.up * 0.25f;
                        Vector3 axis = lean * Vector3.up;

                        AddPlacement(
                            trunks,
                            basePoint + axis * (height * 0.5f),
                            lean,
                            new Vector3(diameter, height, diameter),
                            Color.white);

                        Vector3 crownCenter = basePoint + axis * height;

                        bool sakura = side > 0 && random.NextDouble() < 0.58;

                        Color tint = sakura
                            ? Color.Lerp(
                                new Color(0.64f, 0.25f, 0.32f),
                                new Color(0.96f, 0.58f, 0.59f),
                                RandomRange(0f, 1f))
                            : Color.Lerp(
                                new Color(0.075f, 0.145f, 0.065f),
                                new Color(0.28f, 0.38f, 0.12f),
                                RandomRange(0f, 1f));

                        int lobes = random.Next(3, 6);
                        float crownRadius = RandomRange(1.15f, 2.05f);

                        for (int lobe = 0; lobe < lobes; lobe++)
                        {
                            float a = lobe * 2f * Mathf.PI / lobes +
                                      RandomRange(-0.38f, 0.38f);

                            float offset = lobe == 0
                                ? 0f
                                : crownRadius * RandomRange(0.42f, 0.88f);

                            Vector3 position = crownCenter + new Vector3(
                                Mathf.Cos(a) * offset,
                                lobe == 0
                                    ? crownRadius * 0.39f
                                    : RandomRange(-0.48f, 0.25f),
                                Mathf.Sin(a) * offset);

                            Vector3 scale = new Vector3(
                                crownRadius * RandomRange(0.74f, 1.13f),
                                crownRadius * RandomRange(0.58f, 0.91f),
                                crownRadius * RandomRange(0.77f, 1.16f));

                            Color variation = tint * RandomRange(0.87f, 1.10f);
                            variation.a = 1f;

                            AddPlacement(
                                crowns, position,
                                Quaternion.Euler(
                                    RandomRange(-12f, 12f),
                                    RandomRange(0f, 360f),
                                    RandomRange(-12f, 12f)),
                                scale, variation);
                        }

                        placed++;
                    }

                    if (placed > 0)
                        clusters++;
                }
            }
        }

        private static void AddPlacement(
            SortedDictionary<string, List<FoliagePlacement>> sectors,
            Vector3 position, Quaternion rotation, Vector3 scale, Color tint)
        {
            int x = Mathf.FloorToInt(position.x / 28f);
            int z = Mathf.FloorToInt(position.z / 28f);
            string key = x + "_" + z;

            if (!sectors.TryGetValue(key, out List<FoliagePlacement> list))
            {
                list = new List<FoliagePlacement>();
                sectors.Add(key, list);
            }

            list.Add(new FoliagePlacement(position, rotation, scale, tint));
        }

        // Crossed curved multi-spray botanical leaf card cluster (ported from tidelights sprays.ts)
        private static Mesh BuildLeafSprayMesh(string name)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int sprayCount = 6;
            for (int i = 0; i < sprayCount; i++)
            {
                float a = i * 2.399963f;
                float y = 0.85f - 1.55f * (i + 0.5f) / sprayCount;
                float r = Mathf.Sqrt(Mathf.Max(0.01f, 1f - y * y));
                Vector3 axis = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r).normalized;
                Vector3 sideDir = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                sideDir = Quaternion.AngleAxis(45f * Mathf.Cos(i * 3.94f), axis) * sideDir;
                Vector3 upNorm = Vector3.Cross(sideDir, axis).normalized;

                int q = i % 4;
                float u0 = (q % 2) * 0.5f;
                float v0 = (q / 2) * 0.5f;

                float reach = 0.98f + 0.14f * Mathf.Sin(i * 5.12f);
                float span = 0.68f + 0.12f * Mathf.Cos(i * 6.83f);

                int baseIdx = verts.Count;
                Vector3 p0 = -sideDir * (span * 0.65f);
                Vector3 p1 =  sideDir * (span * 0.65f);
                Vector3 p2 = axis * (reach * 0.52f) - sideDir * span + upNorm * 0.18f;
                Vector3 p3 = axis * (reach * 0.52f) + sideDir * span + upNorm * 0.18f;
                Vector3 p4 = axis * reach - sideDir * (span * 0.82f) - Vector3.up * 0.14f;
                Vector3 p5 = axis * reach + sideDir * (span * 0.82f) - Vector3.up * 0.14f;

                verts.Add(p0); verts.Add(p1); verts.Add(p2);
                verts.Add(p3); verts.Add(p4); verts.Add(p5);

                norms.Add((p0 + Vector3.up * 0.35f).normalized);
                norms.Add((p1 + Vector3.up * 0.35f).normalized);
                norms.Add((p2 + Vector3.up * 0.45f).normalized);
                norms.Add((p3 + Vector3.up * 0.45f).normalized);
                norms.Add((p4 + Vector3.up * 0.55f).normalized);
                norms.Add((p5 + Vector3.up * 0.55f).normalized);

                Color baseCol = new Color(0.76f, 0.74f, 0.78f, 1f);
                Color midCol  = new Color(0.95f, 0.93f, 0.94f, 1f);
                Color tipCol  = new Color(1.12f, 1.06f, 0.98f, 1f);
                cols.Add(baseCol); cols.Add(baseCol);
                cols.Add(midCol);  cols.Add(midCol);
                cols.Add(tipCol);  cols.Add(tipCol);

                uvs.Add(new Vector2(u0 + 0.01f, v0 + 0.01f));
                uvs.Add(new Vector2(u0 + 0.49f, v0 + 0.01f));
                uvs.Add(new Vector2(u0 + 0.01f, v0 + 0.25f));
                uvs.Add(new Vector2(u0 + 0.49f, v0 + 0.25f));
                uvs.Add(new Vector2(u0 + 0.01f, v0 + 0.49f));
                uvs.Add(new Vector2(u0 + 0.49f, v0 + 0.49f));

                tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 1); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                tris.Add(baseIdx + 2); tris.Add(baseIdx + 4); tris.Add(baseIdx + 3);
                tris.Add(baseIdx + 3); tris.Add(baseIdx + 4); tris.Add(baseIdx + 5);
            }

            Mesh m = MeshAsset(name);
            m.Clear();
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetColors(cols);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void BuildSectors(
            Transform parent, string prefix, Mesh source,
            Matrix4x4 sourceMatrix, Material material,
            SortedDictionary<string, List<FoliagePlacement>> sectors)
        {
            if (sectors.Count == 0)
                return;

            Vector3[] positions = source.vertices;
            Vector3[] normals = source.normals;
            Color[] colors = source.colors;
            Vector2[] uv = source.uv;
            int[] indices = source.triangles;

            if (positions.Length == 0 || indices.Length == 0)
                throw new InvalidDataException("Empty source mesh: " + source.name);

            bool hasNormals = normals.Length == positions.Length;
            bool hasColors = colors.Length == positions.Length;
            bool hasUV = uv.Length == positions.Length;

            int batchSize = Mathf.Max(
                1, Mathf.Min(320, 65534 / positions.Length));

            foreach (KeyValuePair<string, List<FoliagePlacement>> sector in sectors)
            {
                List<FoliagePlacement> items = sector.Value;

                for (int offset = 0; offset < items.Count; offset += batchSize)
                {
                    int count = Mathf.Min(batchSize, items.Count - offset);
                    int vertexCount = count * positions.Length;

                    var vertices = new Vector3[vertexCount];
                    var outputNormals = new Vector3[vertexCount];
                    var outputColors = new Color32[vertexCount];
                    var outputUV = new Vector2[vertexCount];
                    var outputUV2 = new Vector2[vertexCount];
                    var triangles = new int[count * indices.Length];

                    for (int i = 0; i < count; i++)
                    {
                        FoliagePlacement placement = items[offset + i];
                        Matrix4x4 matrix = placement.Matrix * sourceMatrix;
                        Matrix4x4 normalMatrix = matrix.inverse.transpose;

                        int vertexOffset = i * positions.Length;
                        int triangleOffset = i * indices.Length;

                        for (int j = 0; j < positions.Length; j++)
                        {
                            int target = vertexOffset + j;

                            vertices[target] =
                                matrix.MultiplyPoint3x4(positions[j]);

                            outputNormals[target] = hasNormals
                                ? normalMatrix.MultiplyVector(normals[j]).normalized
                                : Vector3.up;

                            Color baseColor = hasColors ? colors[j] : Color.white;
                            outputColors[target] = baseColor * placement.Tint;

                            outputUV[target] = hasUV ? uv[j] : Vector2.zero;
                            outputUV2[target] = new Vector2(-1f, -1f);
                        }

                        bool reverse = matrix.determinant < 0f;

                        for (int j = 0; j < indices.Length; j += 3)
                        {
                            triangles[triangleOffset + j] =
                                vertexOffset + indices[j];

                            triangles[triangleOffset + j + 1] =
                                vertexOffset + indices[j + (reverse ? 2 : 1)];

                            triangles[triangleOffset + j + 2] =
                                vertexOffset + indices[j + (reverse ? 1 : 2)];
                        }
                    }

                    string name = prefix + "_" + sector.Key + "_" +
                                  (offset / batchSize);

                    Mesh mesh = MeshAsset(name);
                    mesh.indexFormat = vertexCount > 65535
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16;

                    mesh.vertices = vertices;
                    mesh.normals = outputNormals;
                    mesh.colors32 = outputColors;
                    mesh.uv = outputUV;
                    mesh.uv2 = outputUV2;
                    mesh.triangles = triangles;

                    if (!hasNormals)
                        mesh.RecalculateNormals();
                    if (hasUV && material.HasProperty("_NormalMap"))
                        mesh.RecalculateTangents();

                    mesh.RecalculateBounds();

                    Bounds bounds = mesh.bounds;
                    bounds.Expand(1.2f);
                    mesh.bounds = bounds;

                    EditorUtility.SetDirty(mesh);

                    MeshRenderer renderer =
                        RenderMesh(parent, name, mesh, material);

                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                }
            }
        }

        private static void BuildOptionalOverlooks(
            Transform root, TerrainRefs landscape)
        {
            string toriiPath = ColabPath + "/coastal_torii_a100.glb";
            string pinePath = ColabPath + "/coastal_pine_a100.glb";
            string lanternPath = ColabPath + "/coastal_stone_lantern_a100.glb";
            string statuePath = ColabPath + "/harbor_angel_statue_a100.glb";

            if (!File.Exists(toriiPath) && !File.Exists(pinePath) &&
                !File.Exists(lanternPath) && !File.Exists(statuePath))
                return;

            Transform parent = Node(root, "CoastalOverlookAssets");

            if (File.Exists(toriiPath))
            {
                PlaceOptionalModel(
                    parent, landscape.Terrain, toriiPath,
                    "EastOverlookTorii",
                    landscape.East + new Vector3(3.5f, 0f, 1.5f),
                    6.8f);
            }

            if (File.Exists(pinePath))
            {
                PlaceOptionalModel(
                    parent, landscape.Terrain, pinePath,
                    "WestOverlookPine",
                    landscape.West + new Vector3(-3.5f, 0f, 1.5f),
                    7.2f);
            }

            if (File.Exists(statuePath))
            {
                PlaceOptionalOnGround(
                    parent, statuePath, "HarborAngelStatue",
                    new Vector3(-13.8f, 0.0f, 10.5f), 4.6f, 132f);
            }

            if (File.Exists(lanternPath))
            {
                Vector3[] spots =
                {
                    new Vector3(-7.6f, 0.0f, 3.8f),
                    new Vector3(7.6f, 0.0f, 3.8f),
                    new Vector3(-9.2f, 0.0f, -6.4f),
                    new Vector3(9.8f, 0.0f, -5.8f)
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    PlaceOptionalOnGround(
                        parent, lanternPath, "StoneLantern_" + i,
                        spots[i], 2.05f, i * 90f);
                }
            }
        }

        private static void BuildScannedProps(Transform root)
        {
            const string models = ScanPath + "/Models/";
            Transform cafe = Node(root, "CafeTerrace");
            Vector3 table = new Vector3(16.5f, -0.043f, -3.8f);
            PlaceOptionalOnGround(cafe, models + "ph_cafe_table.glb", "CedarTable",
                table, 0.735f, -8f);
            PlaceOptionalOnGround(cafe, models + "ph_cafe_chair.glb", "SeawardChair",
                table + new Vector3(-0.42f, 0f, -0.79f), 1.08f, 176f);
            PlaceOptionalOnGround(cafe, models + "ph_cafe_chair.glb", "HarborChair",
                table + new Vector3(0.45f, 0f, 0.78f), 1.08f, 6f);
            PlaceOptionalOnGround(cafe, models + "ph_potted_plant.glb", "TerraceFern",
                table + new Vector3(-1.55f, 0f, -0.17f), 1.35f, 42f);

            // Warm under-pergola practical fill so Poly Haven cedar table/chairs glow softly like Afterlight
            var cafeFillGo = new GameObject("CafeTerraceWarmFill");
            cafeFillGo.transform.SetParent(cafe, false);
            cafeFillGo.transform.position = table + new Vector3(-0.35f, 2.25f, 0.2f);
            var cafeLight = cafeFillGo.AddComponent<Light>();
            cafeLight.type = LightType.Point;
            cafeLight.color = new Color(1.0f, 0.76f, 0.49f);
            cafeLight.range = 8.5f;
            cafeLight.shadows = LightShadows.None;
            var hdCafe = cafeFillGo.AddComponent<HDAdditionalLightData>();
            cafeLight.lightUnit = LightUnit.Candela;
            cafeLight.intensity = 950f;
            hdCafe.volumetricDimmer = 0.15f;

            Transform garden = Node(root, "WinterGardenRockery");
            PlaceOptionalOnGround(garden, models + "ph_coastal_rocks.glb", "GardenOutcrop",
                new Vector3(-15.48f, -0.135f, -3.86f), 0.32f, -9f);
            PlaceOptionalOnGround(garden, models + "ph_coastal_fir.glb", "FirSaplings",
                new Vector3(-15.66f, -0.06f, -3.98f), 1.64f, 68f);
        }

        internal static void UpgradeModelMaterials(GameObject instance, string glbPath)
        {
            Shader lit = RequireShader("HDRP/Lit");
            string stem = Path.GetFileNameWithoutExtension(glbPath);
            var converted = new Dictionary<Material, Material>();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material source = slots[i];
                    if (source == null)
                        throw new InvalidDataException($"Missing material in {glbPath} on {renderer.name}");
                    if (!converted.TryGetValue(source, out Material target))
                    {
                        bool lantern = stem == "al_Lantern_01";
                        if (lantern && source.name == "Lantern_01_glass")
                        {
                            Bounds box = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
                            Vector4 pane = new Vector4(box.center.x, box.center.y, box.center.z, box.extents.y);
                            slots[i] = LanternGlass(stem + "_1", pane);
                            converted.Add(source, slots[i]);
                            continue;
                        }
                        bool sapphire = source.name.Contains("SapphireRune") || source.name.Contains("SapphireCore");
                        string suffix = lantern ? "_0" : sapphire ? "_SapphireCore" : "_" + converted.Count;
                        target = MaterialAsset(stem + suffix, lit);
                        converted.Add(source, target);
                        // WHY: UniGLTF imports Standard or URP slots depending on which renderer was active at import.
                        string colorMap = source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        string tint = source.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                        Texture baseTex = source.HasProperty(colorMap) ? source.GetTexture(colorMap) : null;
                        target.SetTexture("_BaseColorMap", baseTex);
                        Color baseTint = source.HasProperty(tint) ? source.GetColor(tint) : Color.white;
                        // WHY: Poly Haven furniture/foliage GLBs often pack very dark linear wood/leaf values that black-out under HDRP shadows.
                        bool isCafeWood = stem.Contains("ph_cafe_table") || stem.Contains("ph_cafe_chair");
                        bool isFoliage = stem.Contains("ph_potted_plant") || stem.Contains("ph_coastal_fir");
                        bool isCloak = source.name.IndexOf("Cloak", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (isCafeWood)
                        {
                            baseTint = new Color(
                                Mathf.Clamp(baseTint.r * 2.35f, 0.48f, 1.0f),
                                Mathf.Clamp(baseTint.g * 2.05f, 0.36f, 0.92f),
                                Mathf.Clamp(baseTint.b * 1.75f, 0.25f, 0.80f), 1f);
                        }
                        else if (isFoliage)
                        {
                            baseTint = new Color(
                                Mathf.Clamp(baseTint.r * 2.4f, 0.36f, 1.0f),
                                Mathf.Clamp(baseTint.g * 2.4f, 0.38f, 1.0f),
                                Mathf.Clamp(baseTint.b * 2.2f, 0.28f, 0.95f), 1f);
                        }
                        target.SetColor("_BaseColor", baseTint);
                        target.SetFloat("_DoubleSidedEnable", 1f);
                        target.SetFloat("_AlphaCutoffEnable", isCloak ? 0f : (source.IsKeywordEnabled("_ALPHATEST_ON") ? 1f : 0f));
                        target.SetFloat("_AlphaCutoff", source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f);
                        target.SetFloat("_Metallic", isCafeWood || isFoliage || isCloak ? 0f : (source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f));
                        string smooth = source.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness";
                        target.SetFloat("_Smoothness", isCloak ? 0.16f : (isCafeWood ? 0.32f : (isFoliage ? 0.22f : (source.HasProperty(smooth) ? source.GetFloat(smooth) : 0.3f))));
                        Texture normTex = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap")
                            : (source.HasProperty("_NormalMap") ? source.GetTexture("_NormalMap") : null);
                        target.SetTexture("_NormalMap", normTex);
                        target.SetFloat("_NormalScale", isCloak ? 0.35f : (source.HasProperty("_BumpScale") ? source.GetFloat("_BumpScale") : 1f));
                        // WHY: UniGLTF repacks glTF ORM to metallic R, occlusion G and smoothness A.
                        target.SetTexture("_MaskMap", (isCafeWood || isFoliage || isCloak) ? null : (source.HasProperty("_MetallicGlossMap") ? source.GetTexture("_MetallicGlossMap") : null));
                        Texture emission = source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null;
                        target.SetTexture("_EmissiveColorMap", emission);
                        Color glow = source.HasProperty("_EmissionColor") ? source.GetColor("_EmissionColor").linear : Color.black;
                        if (sapphire)
                        {
                            // WHY: The rune texture already carries the blue hue. Tint only the untextured fallback.
                            glow = emission ? Color.white : new Color(.06f, .51f, .96f);
                        }
                        if (lantern)
                        {
                            target.SetColor("_BaseColor", Hex("#765133"));
                            OxidizedMetal(target);
                        }
                        HDMaterial.SetEmissiveColor(target, glow * (sapphire ? 1700f : 1000f));
                        HDMaterial.ValidateMaterial(target);
                        EditorUtility.SetDirty(target);
                    }
                    slots[i] = target;
                }

                renderer.sharedMaterials = slots;
                RecordPrefabChanges(renderer);
            }
        }

        private static void PlaceOptionalOnGround(
            Transform parent, string path, string name,
            Vector3 target, float desiredHeight, float yaw)
        {
            GameObject asset = RequireAsset<GameObject>(path);
            GameObject instance = InstantiateModel(asset, parent);
            instance.name = name;
            instance.transform.position = target;
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            UpgradeModelMaterials(instance, path);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidDataException("No geometry in " + path);

            Bounds bounds = RendererBounds(renderers);
            if (bounds.size.y > 0.0001f)
                instance.transform.localScale *= desiredHeight / bounds.size.y;

            bounds = RendererBounds(renderers);
            instance.transform.position += new Vector3(
                target.x - bounds.center.x,
                target.y - bounds.min.y - 0.004f,
                target.z - bounds.center.z);

            RecordPrefabChanges(instance.transform);
            RecordPrefabChanges(instance);
        }

        private static void BuildShorelineDetails(
            Transform root, TerrainRefs landscape, float waterline)
        {
            Transform parent = Node(root, "ShorelineBoulders");
            for (int i = 0; i < 20; i++)
            {
                float angle = (i / 20f) * Mathf.PI * 2f + 0.14f;
                float radius = 56f + ((i * 17) % 36);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                Vector3 point = Ground(landscape.Terrain, x, z);
                if (point.y < waterline - 0.35f || point.y > waterline + 1.35f)
                    continue;

                point.y -= 0.24f;
                PlaceOptionalOnGround(parent, ScanPath + "/Models/ph_coastal_rocks.glb",
                    "ShoreBoulder_" + i, point, 0.72f + 0.13f * (i % 4), (i * 47) % 360);
            }
        }

        private static void BuildRiftVortex(Transform root, WorldMetaJson meta)
        {
            Shader vortexShader = RequireShader("CoastalSanctuary/RiftVortex");
            Material mat = MaterialAsset("RiftVortexPortal", vortexShader);
            const string portalTexPath = "Assets/CoastalSanctuary/Art/VFX/rift_portal_core_2k.png";
            const string frameTexPath = "Assets/CoastalSanctuary/Art/VFX/rift_gate_frame_2k.png";
            Texture2D portalTex = ImportRgbTexture(portalTexPath, 1024);
            Texture2D frameTex = ImportRgbaCutoutTexture(frameTexPath, 1024);
            if (portalTex) mat.SetTexture("_PortalTex", portalTex);
            else Debug.LogError("[BuildRiftVortex] Failed to load _PortalTex from " + portalTexPath);
            mat.SetFloat("_Intensity", 1.35f);
            mat.SetFloat("_Speed", 0.20f);
            mat.SetColor("_RimTint", new Color(0.98f, 0.80f, 0.46f, 1f));
            mat.SetColor("_CoreTint", new Color(0.18f, 0.78f, 1.0f, 1f));
            EditorUtility.SetDirty(mat);

            // Build subdivided circular disc mesh (radius 4.12m) matching tidelights atmosphere.ts
            int rings = 20, segs = 72;
            float radius = 4.12f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            verts.Add(Vector3.zero);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int ri = 1; ri <= rings; ri++)
            {
                float rf = (float)ri / rings;
                for (int si = 0; si < segs; si++)
                {
                    float a = (float)si / segs * Mathf.PI * 2f;
                    float cx = Mathf.Cos(a) * rf;
                    float cy = Mathf.Sin(a) * rf;
                    verts.Add(new Vector3(cx * radius, cy * radius, 0f));
                    uvs.Add(new Vector2(cx * 0.5f + 0.5f, cy * 0.5f + 0.5f));
                }
            }
            for (int si = 0; si < segs; si++)
            {
                int next = (si + 1) % segs;
                tris.Add(0); tris.Add(1 + si); tris.Add(1 + next);
            }
            for (int ri = 1; ri < rings; ri++)
            {
                int baseA = 1 + (ri - 1) * segs;
                int baseB = 1 + ri * segs;
                for (int si = 0; si < segs; si++)
                {
                    int next = (si + 1) % segs;
                    tris.Add(baseA + si); tris.Add(baseB + si); tris.Add(baseB + next);
                    tris.Add(baseA + si); tris.Add(baseB + next); tris.Add(baseA + next);
                }
            }
            Mesh mesh = MeshAsset("RiftVortexDisc");
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Vector3 riftCenter = meta.landmarks.rift.ToUnity();
            // Core_rift ring center sits at y=11.0 above ground directly centered at rift.x, rift.z
            var go = new GameObject("RiftPortalVortex");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(riftCenter.x, 11.0f, riftCenter.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Load & place monumental Google Flow + Blender 3D Astral Rift Gate right around the portal!
            const string gatePath = "Assets/CoastalSanctuary/Art/Environment/CoastalRiftGate_Flow.glb";
            if (File.Exists(gatePath))
            {
                AssetDatabase.ImportAsset(gatePath, ImportAssetOptions.ForceSynchronousImport);
                var gateAsset = AssetDatabase.LoadAssetAtPath<GameObject>(gatePath);
                if (gateAsset != null)
                {
                    var gateGo = (GameObject)PrefabUtility.InstantiatePrefab(gateAsset, root);
                    gateGo.name = "CoastalRiftGate_Flow";
                    gateGo.transform.position = new Vector3(riftCenter.x, 11.0f, riftCenter.z);
                    gateGo.transform.rotation = Quaternion.identity;
                    gateGo.AddComponent<RiftGateAnimator>();
                    // Assign explicit saved HDRP/Lit materials (UniGLTF imports Built-in Standard, invisible in HDRP!)
                    Shader hdrpLit = RequireShader("HDRP/Lit");
                    Material stoneMat = MakeHdrpMat("RiftGate_Limestone", hdrpLit, new Color(0.78f, 0.73f, 0.64f), 0.04f, 0.36f, null, 0f, false);
                    Material bronzeMat = MakeHdrpMat("RiftGate_Bronze", hdrpLit, new Color(0.78f, 0.56f, 0.24f), 0.90f, 0.72f, null, 0f, false);
                    Material goldMat = MakeHdrpMat("RiftGate_Gold", hdrpLit, new Color(0.95f, 0.78f, 0.36f), 0.94f, 0.78f, null, 0f, false);
                    Material sapphireMat = MakeHdrpMat("RiftGate_Sapphire", hdrpLit, new Color(0.14f, 0.58f, 1.0f), 0.15f, 0.88f, new Color(0.22f, 0.78f, 1.0f), 3.4f, false);
                    Material reliefMat = MakeHdrpMat("RiftGate_FlowRelief2K", hdrpLit, Color.white, 0.22f, 0.52f, Color.white, 0.24f, true);
                    if (frameTex)
                    {
                        reliefMat.SetTexture("_BaseColorMap", frameTex);
                        reliefMat.SetTexture("_EmissiveColorMap", frameTex);
                        reliefMat.SetColor("_EmissiveColor", Color.white * 0.24f);
                        EditorUtility.SetDirty(reliefMat);
                    }
                    else Debug.LogError("[BuildRiftVortex] Failed to load frameTex from " + frameTexPath);

                    foreach (var r in gateGo.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            string mn = mats[m] ? mats[m].name : r.name;
                            if (mn.Contains("Relief") || r.name.Contains("FlowFacade")) mats[m] = reliefMat;
                            else if (mn.Contains("Sapphire") || r.name.Contains("Sapphire") || r.name.Contains("SunCrest")) mats[m] = sapphireMat;
                            else if (mn.Contains("Gold")) mats[m] = goldMat;
                            else if (mn.Contains("Bronze") || r.name.Contains("Bronze") || r.name.Contains("AstrolabeRing")) mats[m] = bronzeMat;
                            else mats[m] = stoneMat;
                        }
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.On;
                        r.receiveShadows = true;
                    }
                    Debug.Log($"[BuildRiftVortex] Wired CoastalRiftGate_Flow HDRP materials (portalTex={(portalTex!=null)}, frameTex={(frameTex!=null)})");
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static Texture2D ImportRgbTexture(string path, int maxSize)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = maxSize;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D ImportRgbaCutoutTexture(string path, int maxSize)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = maxSize;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeHdrpMat(
            string matName, Shader shader, Color baseCol, float metallic, float smoothness,
            Color? emissive, float emissiveIntensity, bool cutoutDoubleSided)
        {
            Material m = MaterialAsset(matName, shader);
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emissive.HasValue && emissiveIntensity > 0f)
            {
                m.SetColor("_EmissiveColor", emissive.Value * emissiveIntensity);
                m.SetFloat("_EmissiveIntensity", emissiveIntensity);
                m.EnableKeyword("_EMISSIVE_COLOR_MAP");
            }
            else
            {
                m.SetColor("_EmissiveColor", Color.black);
                m.DisableKeyword("_EMISSIVE_COLOR_MAP");
            }
            if (cutoutDoubleSided)
            {
                m.SetFloat("_AlphaCutoffEnable", 1f);
                m.SetFloat("_AlphaCutoff", 0.45f);
                m.SetFloat("_DoubleSidedEnable", 1f);
                m.SetFloat("_CullMode", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_DOUBLESIDED_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void PlaceOptionalModel(
            Transform parent, Terrain terrain, string path,
            string name, Vector3 target, float desiredHeight)
        {
            Vector3 ground = Ground(terrain, target.x, target.z);
            float yaw = Mathf.Atan2(-ground.x, -ground.z) * Mathf.Rad2Deg;
            PlaceOptionalOnGround(parent, path, name, ground - Vector3.up * 0.04f, desiredHeight, yaw);
        }

        private static Bounds RendererBounds(Renderer[] renderers)
        {
            Bounds bounds = renderers[0].bounds;

            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return bounds;
        }

        private static WaterRefs BuildWater(
            Transform root, Material oceanMaterial, Shader shader,
            SurfaceTextures textures, float waterline)
        {
            Transform waterRoot = Node(root, "SanctuaryWater");

            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Open Ocean";
            ocean.transform.SetParent(waterRoot, false);
            ocean.transform.localPosition = new Vector3(0f, waterline, 0f);
            ocean.transform.localScale = new Vector3(260f, 1f, 260f);

            Object.DestroyImmediate(ocean.GetComponent<Collider>());

            Renderer oceanRenderer = ocean.GetComponent<Renderer>();
            oceanRenderer.sharedMaterial = oceanMaterial;
            oceanRenderer.shadowCastingMode = ShadowCastingMode.Off;
            oceanRenderer.receiveShadows = false;

            Material poolMaterial = MaterialAsset("PlazaMirrorPool", shader);
            poolMaterial.SetFloat("_Mode", 0f);
            poolMaterial.SetTexture("_CoastNormal", textures.CoastNormal);
            poolMaterial.SetTexture("_DirectAtlas", textures.DirectAtlas);
            poolMaterial.SetFloat("_Distortion", 0.010f);
            poolMaterial.SetFloat("_WaveSpeed", 0.42f);
            poolMaterial.SetColor(
                "_ShallowColor", new Color(0.065f, 0.285f, 0.31f));
            poolMaterial.SetColor(
                "_DeepColor", new Color(0.014f, 0.072f, 0.128f));

            EditorUtility.SetDirty(poolMaterial);

            Mesh disc = CreateMirrorDisc();

            MeshRenderer poolRenderer = RenderMesh(
                waterRoot, "Plaza Mirror Pool", disc, poolMaterial);

            poolRenderer.transform.localPosition = new Vector3(0f, 0.018f, 0f);
            poolRenderer.transform.localScale = new Vector3(16.5f, 1f, 16.5f);
            poolRenderer.shadowCastingMode = ShadowCastingMode.Off;
            poolRenderer.receiveShadows = false;

            PlanarMirrorReflection reflection =
                poolRenderer.gameObject.AddComponent<PlanarMirrorReflection>();

            reflection.TargetRenderer = poolRenderer;
            reflection.TextureResolution = 720;
            reflection.ClipPlaneOffset = 0.04f;

            Material cascadeMaterial = MaterialAsset(
                "TwinRiftWaterfalls", shader);

            cascadeMaterial.SetFloat("_Mode", 1f);
            cascadeMaterial.SetTexture("_CoastNormal", textures.CoastNormal);
            cascadeMaterial.SetFloat("_WaveSpeed", 1f);
            cascadeMaterial.SetFloat("_Distortion", 0.026f);
            cascadeMaterial.SetColor(
                "_ShallowColor", new Color(0.16f, 0.52f, 0.57f));
            cascadeMaterial.SetColor(
                "_DeepColor", new Color(0.025f, 0.16f, 0.24f));

            EditorUtility.SetDirty(cascadeMaterial);

            Mesh waterfall = CreateWaterfallMesh();

            var falls = new Renderer[2];
            var anchors = new Transform[2];

            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;

                MeshRenderer renderer = RenderMesh(
                    waterRoot,
                    side < 0 ? "RiftWaterfallWest" : "RiftWaterfallEast",
                    waterfall, cascadeMaterial);

                renderer.transform.localPosition =
                    new Vector3(side * 7.2f, 0.19f, 19.87f);

                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                falls[i] = renderer;

                anchors[i] = Node(
                    renderer.transform, "WaterfallMist",
                    new Vector3(0f, 4.77f, 3.58f));
            }

            return new WaterRefs
            {
                Materials = new[]
                {
                    oceanMaterial, poolMaterial, cascadeMaterial
                },
                Renderers = new[]
                {
                    oceanRenderer, poolRenderer, falls[0], falls[1]
                },
                WaterfallAnchors = anchors
            };
        }

        private static Mesh CreateMirrorDisc()
        {
            const int segments = 128;

            var vertices = new Vector3[segments + 1];
            var normals = new Vector3[segments + 1];
            var uv = new Vector2[segments + 1];
            var triangles = new int[segments * 3];

            vertices[0] = Vector3.zero;
            normals[0] = Vector3.up;
            uv[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float x = Mathf.Cos(angle) * 0.5f;
                float z = Mathf.Sin(angle) * 0.5f;

                vertices[i + 1] = new Vector3(x, 0f, z);
                normals[i + 1] = Vector3.up;
                uv[i + 1] = new Vector2(x + 0.5f, z + 0.5f);

                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % segments + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            Mesh mesh = MeshAsset("PlazaMirrorSurface");
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh CreateWaterfallMesh()
        {
            const int columns = 32;
            const int rows = 48;
            const float height = 4.77f;

            int stride = columns + 1;
            int count = stride * (rows + 1);

            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            var triangles = new int[columns * rows * 6];

            int index = 0;

            for (int y = 0; y <= rows; y++)
            {
                float v = y / (float)rows;
                // WHY: Sample in flight time so the bend at the rock lip has enough geometry.
                float age = (1f - v) * (Mathf.Sqrt(1.69f + 93.59f) - 1.3f) / 9.81f;
                float descent = Mathf.Clamp01((1.3f + 4.905f * age) * age / height);
                float impact = Mathf.Pow(descent, 6f);
                float radius = 1.29f - .15f * Mathf.Sin(descent * Mathf.PI) + .17f * impact;
                float centerZ = 3.58f * Mathf.Exp(-age * 4.9f) - .19f * descent;

                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns;
                    float lateral = u * 2f - 1f;
                    float px = lateral * radius;
                    float py = height * (1f - descent);
                    float pz = centerZ - (.165f + .31f * impact) * Mathf.Sqrt(1f - lateral * lateral);

                    int vertex = y * stride + x;

                    vertices[vertex] = new Vector3(px, py, pz);
                    uv[vertex] = new Vector2(u, 1f - descent);

                    if (x == columns || y == rows)
                        continue;

                    int a = vertex;
                    int b = vertex + 1;
                    int c = vertex + stride;
                    int d = c + 1;

                    triangles[index++] = a;
                    triangles[index++] = c;
                    triangles[index++] = b;

                    triangles[index++] = b;
                    triangles[index++] = c;
                    triangles[index++] = d;
                }
            }

            Mesh mesh = MeshAsset("CurvedRiftCascade");
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh CreateRoundMesh(
            string name, int segments,
            float bottomRadius, float topRadius, float height)
        {
            var vertices = new List<Vector3>(segments * 4 + 6);
            var normals = new List<Vector3>(segments * 4 + 6);
            var uv = new List<Vector2>(segments * 4 + 6);
            var triangles = new List<int>(segments * 12);

            float half = height * 0.5f;
            float slope = (bottomRadius - topRadius) / height;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float x = Mathf.Cos(a);
                float z = Mathf.Sin(a);

                Vector3 normal = new Vector3(x, slope, z).normalized;

                vertices.Add(new Vector3(x * bottomRadius, -half, z * bottomRadius));
                vertices.Add(new Vector3(x * topRadius, half, z * topRadius));

                normals.Add(normal);
                normals.Add(normal);
                uv.Add(new Vector2(u, 0f));
                uv.Add(new Vector2(u, 1f));

                if (i == segments)
                    continue;

                int b = i * 2;

                triangles.Add(b);
                triangles.Add(b + 1);
                triangles.Add(b + 2);

                triangles.Add(b + 2);
                triangles.Add(b + 1);
                triangles.Add(b + 3);
            }

            for (int cap = 0; cap < 2; cap++)
            {
                bool top = cap == 1;
                float y = top ? half : -half;
                float radius = top ? topRadius : bottomRadius;
                Vector3 normal = top ? Vector3.up : Vector3.down;

                int center = vertices.Count;

                vertices.Add(new Vector3(0f, y, 0f));
                normals.Add(normal);
                uv.Add(new Vector2(0.5f, 0.5f));

                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(a);
                    float z = Mathf.Sin(a);

                    vertices.Add(new Vector3(x * radius, y, z * radius));
                    normals.Add(normal);
                    uv.Add(new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f));
                }

                for (int i = 0; i < segments; i++)
                {
                    int a = center + 1 + i;
                    int b = center + 1 + (i + 1) % segments;

                    triangles.Add(center);
                    triangles.Add(top ? b : a);
                    triangles.Add(top ? a : b);
                }
            }

            Mesh mesh = MeshAsset(name);
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Light BuildSun(Transform root)
        {
            Transform transform = Node(
                root, "Afterlight Sun", new Vector3(43f, 25f, 25f));

            HDAdditionalLightData additional = transform.gameObject.AddHDLight(LightType.Directional);
            Light sun = transform.GetComponent<Light>();
            sun.lightUnit = LightUnit.Lux;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.90f;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.25f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;

            additional.SetShadowResolutionOverride(true);
            additional.SetShadowResolution(2048);
            additional.useContactShadow.useOverride = true;
            additional.useContactShadow.@override = true;
            additional.affectsVolumetric = true;
            additional.volumetricDimmer = 0.55f;
            RenderSettings.sun = sun;
            return sun;
        }

        private static Light[] BuildLandmarkLights(
            Transform root, WorldMetaJson meta)
        {
            Transform parent = Node(root, "LandmarkLights");

            Light Point(
                string name, Vector3 position,
                Color color, float intensity, float range)
            {
                GameObject lamp = Node(parent, name, position).gameObject;
                HDAdditionalLightData data = lamp.AddHDLight(LightType.Point);
                data.affectsVolumetric = false;
                Light light = lamp.GetComponent<Light>();
                light.lightUnit = LightUnit.Candela;
                light.useColorTemperature = false;
                light.color = color;
                light.intensity = Mathf.Clamp(intensity, 0f, 12f) * 960f;
                light.range = range;
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.renderMode = LightRenderMode.Auto;

                return light;
            }

            Point("RiftCyan", new Vector3(0f, 8f, 22f),
                new Color(0.10f, 0.86f, 1f), 11.6f, 16f);
            Point("WinterGarden", new Vector3(-19.5f, 3.2f, -0.7f),
                new Color(0.45f, 0.88f, 1f), 7.8f, 14f);
            Point("OffshoreBossLight", meta.landmarks.astralCrown.ToUnity() + Vector3.up * 6.5f,
                new Color(0.19f, 0.73f, 1f), 11.8f, 21f);

            var amber = Hex("#FFBE6B");
            var lanterns = new List<Light>
            {
                Point("ForgeFire", meta.landmarks.forge.ToUnity() + Vector3.up * 2.3f, amber, 11.5f, 14f),
                Point("PergolaWarm", meta.landmarks.pergola.ToUnity() + Vector3.up * 3f, amber, 9.4f, 14f),
                Point("CafeEspressoBar", new Vector3(22.2f, 2.48f, 2.68f), amber, 4.6f, 4.4f),
                Point("CafeTables", new Vector3(20.65f, 2.48f, -1.65f), amber, 3.7f, 4.2f),
                Point("CafeUpperBar", new Vector3(22.2f, 5.98f, 2.68f), amber, 3.8f, 4.4f),
                Point("CafeUpperWindows", new Vector3(20.65f, 5.98f, -1.65f), amber, 3.1f, 4.2f)
            };

            // WHY: The atlas contains the lamp pools. Only nearby sources need punctual highlights.
            if (meta.lamps != null)
            {
                foreach (Vec3Json lamp in meta.lamps)
                {
                    if (lamp == null) continue;
                    Vector3 pos = lamp.ToUnity();
                    bool plaza = Mathf.Abs(new Vector2(pos.x, pos.z).magnitude - 11.73f) < 0.18f && pos.y < 3.3f;
                    bool cafe = pos.x > 14f && pos.x < 16f && Mathf.Abs(Mathf.Abs(pos.z) - 3f) < 0.22f;
                    if (!plaza && !cafe) continue;
                    lanterns.Add(Point("AmberPost_" + lanterns.Count, pos, amber, plaza ? 5.4f : 7.6f, 8.6f));
                }
            }
            return lanterns.ToArray();
        }

        private static Volume BuildVolume(Transform root, Material skyMat)
        {
            const string path = MaterialsPath + "/SanctuaryAtmosphere.asset";

            VolumeProfile profile =
                AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);

            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "SanctuaryAtmosphere";
                AssetDatabase.CreateAsset(profile, path);
            }

            profile.components.RemoveAll(component => component == null);
            foreach (VolumeComponent component in profile.components.ToArray())
            {
                if (component.GetType().Namespace != "UnityEngine.Rendering.Universal")
                    continue;
                profile.components.Remove(component);
                if (AssetDatabase.GetAssetPath(component) == path)
                    Object.DestroyImmediate(component, true);
            }

            VisualEnvironment environment = VolumeComponentAsset<VisualEnvironment>(profile);
            environment.skyType.Override(AfterlightSky.Id);
            VolumeComponentAsset<AfterlightSky>(profile).skyMaterial.Override(skyMat);

            Exposure exposure = VolumeComponentAsset<Exposure>(profile);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(SanctuaryWeatherManager.FixedExposure);

            Fog fog = VolumeComponentAsset<Fog>(profile);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.colorMode.Override(FogColorMode.SkyColor);
            fog.anisotropy.Override(0.55f);
            fog.meanFreePath.Override(260f);
            fog.baseHeight.Override(0f);
            fog.maximumHeight.Override(92f);
            fog.depthExtent.Override(110f);
            fog.albedo.Override(new Color(0.86f, 0.89f, 0.95f));
            fog.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            HDShadowSettings shadows = VolumeComponentAsset<HDShadowSettings>(profile);
            shadows.maxShadowDistance.Override(85f);
            shadows.cascadeShadowSplitCount.Override(4);
            ContactShadows contact = VolumeComponentAsset<ContactShadows>(profile);
            contact.enable.Override(true);
            contact.length.Override(0.13f);
            contact.opacity.Override(0.46f);
            contact.maxDistance.Override(25f);
            contact.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            ScreenSpaceReflection reflections = VolumeComponentAsset<ScreenSpaceReflection>(profile);
            reflections.enabled.Override(true);
            reflections.tracing.Override(RayCastingMode.RayMarching);
            reflections.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            ScreenSpaceAmbientOcclusion ao = VolumeComponentAsset<ScreenSpaceAmbientOcclusion>(profile);
            ao.rayTracing.Override(false);
            ao.intensity.Override(0.82f);
            ao.directLightingStrength.Override(0.34f);
            ao.radius.Override(0.55f);
            ao.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            Tonemapping tone = VolumeComponentAsset<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            Bloom bloom = VolumeComponentAsset<Bloom>(profile);
            bloom.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            SplitToning split = VolumeComponentAsset<SplitToning>(profile);
            split.shadows.Override(Hex("#79808B"));
            split.highlights.Override(Hex("#8F8579"));
            split.balance.Override(-8f);

            Vignette vignette = VolumeComponentAsset<Vignette>(profile);
            vignette.intensity.Override(0.12f);
            vignette.smoothness.Override(0.46f);

            VolumeComponentAsset<ColorAdjustments>(profile);

            foreach (VolumeComponent component in profile.components)
                EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);

            Volume volume = Node(root, "Global Volume")
                .gameObject.AddComponent<Volume>();

            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.sharedProfile = profile;

            return volume;
        }

        private static T VolumeComponentAsset<T>(VolumeProfile profile)
            where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out T component))
                component = profile.Add<T>(false);

            component.active = true;

            if (!AssetDatabase.Contains(component))
            {
                component.name = typeof(T).Name;
                component.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            return component;
        }

        private static Transform BuildShowcase(Transform root)
        {
            Transform showcase = Node(
                root, "ShowcasePedestal", new Vector3(0f, 180f, -320f));

            Material obsidian = MaterialAsset("Obsidian", RequireShader("HDRP/Lit"));
            obsidian.SetColor("_BaseColor", new Color(0.035f, 0.047f, 0.068f));
            obsidian.SetFloat("_Metallic", 0.38f);
            obsidian.SetFloat("_Smoothness", 0.71f);
            HDMaterial.ValidateMaterial(obsidian);
            EditorUtility.SetDirty(obsidian);

            Mesh platform = CreateRoundMesh(
                "ShowcaseObsidianPlatform", 96, 2.14f, 2.04f, 0.24f);

            MeshRenderer renderer = RenderMesh(
                showcase, "ObsidianPlatform", platform, obsidian);

            renderer.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            renderer.shadowCastingMode = ShadowCastingMode.On;

            return showcase;
        }

        private static MeshRenderer RenderMesh(
            Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = Node(parent, name).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            return renderer;
        }

        private static Mesh MeshAsset(string name)
        {
            string path = GeneratedPath + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                mesh.Clear(false);
                mesh.name = name;
            }

            return mesh;
        }

        private static Material MaterialAsset(string name, Shader shader)
        {
            string path = MaterialsPath + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                material.renderQueue = -1;
            }

            material.name = name;
            EditorUtility.SetDirty(material);

            return material;
        }

        private static GameObject InstantiateModel(
            GameObject asset, Transform parent)
        {
            GameObject instance;

            if (PrefabUtility.IsPartOfPrefabAsset(asset))
            {
                instance = PrefabUtility.InstantiatePrefab(
                    asset, parent) as GameObject;
            }
            else
            {
                instance = Object.Instantiate(asset, parent, false);
            }

            if (instance == null)
                throw new InvalidOperationException(
                    "Unable to instantiate " + AssetDatabase.GetAssetPath(asset));

            instance.SetActive(true);
            return instance;
        }

        private static void RecordPrefabChanges(Object target)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(target))
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static Transform Node(
            Transform parent, string name, Vector3 position = default)
        {
            Transform transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            return transform;
        }

        private static void FaceHub(Transform transform)
        {
            FaceTarget(transform, Vector3.zero);
        }

        private static void FaceTarget(Transform transform, Vector3 target)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.00001f)
                transform.rotation = Quaternion.LookRotation(
                    direction.normalized, Vector3.up);
        }

        private static Color Hex(string value)
        {
            if (!ColorUtility.TryParseHtmlString(value, out Color color))
                throw new ArgumentException("Invalid color: " + value);

            return color;
        }

        private static Shader RequireShader(string name)
        {
            Shader shader = Shader.Find(name);

            if (shader == null)
                throw new InvalidOperationException("Missing shader: " + name);

            if (!shader.isSupported)
                throw new InvalidOperationException("Unsupported shader: " + name);

            return shader;
        }

        private static T RequireAsset<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);

            if (asset == null && File.Exists(path))
            {
                AssetDatabase.ImportAsset(
                    path, ImportAssetOptions.ForceSynchronousImport);

                asset = AssetDatabase.LoadAssetAtPath<T>(path);
            }

            if (asset == null)
                throw new FileNotFoundException(
                    "Missing or incompatible " + typeof(T).Name + " asset.", path);

            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            int separator = path.LastIndexOf('/');

            if (separator <= 0)
                throw new ArgumentException("Invalid asset folder: " + path);

            string parent = path.Substring(0, separator);
            string name = path.Substring(separator + 1);

            EnsureFolder(parent);

            string guid = AssetDatabase.CreateFolder(parent, name);

            if (string.IsNullOrEmpty(guid) ||
                !AssetDatabase.IsValidFolder(path))
            {
                throw new IOException("Cannot create asset folder: " + path);
            }
        }
    }
}
