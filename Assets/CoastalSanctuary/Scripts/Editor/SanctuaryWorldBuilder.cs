using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CoastalSanctuary.Runtime;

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

        private const string WorldFolder = "Assets/CoastalSanctuary/Art/Environment/OriginalWorld";
        private const string LightFolder = "Assets/CoastalSanctuary/Art/Environment/Lighting";
        private const string MaterialsPath = "Assets/CoastalSanctuary/Materials";
        private const string GeneratedPath = "Assets/CoastalSanctuary/Art/Generated";
        private const string WorldShaderName = "CoastalSanctuary/SanctuaryWorldLit";
        private const string GlassShaderName = "CoastalSanctuary/SanctuaryWorldGlass";

        [Serializable]
        private class Vec3Json
        {
            public float x, y, z;
            public Vector3 ToUnity(float zFlip) => new Vector3(x, y, z * zFlip);
        }

        [Serializable]
        private class LampJson
        {
            public float x, y, z, r, g, b, intensity, range;
        }

        [Serializable]
        private class IslandJson
        {
            public float x, z, y, radius;
        }

        [Serializable]
        private class ColliderJson
        {
            public float[] center;
            public float[] size;
            public float rotY;
            public float rise;
            public bool isBlock;
        }

        [Serializable]
        private class WaypointJson
        {
            public string id, label;
            public float x, y, z;
        }

        [Serializable]
        private class LandmarksJson
        {
            public Vec3Json plaza, cafe, winterGarden, rift, spire, forge, pergola;
            public Vec3Json lanternQuay, astralCrown;
            public Vec3Json starfallAqueduct, toriiShrine, jadeTerraces, harborLighthouse;
        }

        [Serializable]
        private class WorldMetaJson
        {
            public int version;
            public float waterline;
            public Vec3Json heroSpawn;
            public LampJson[] lamps;
            public IslandJson[] islands;
            public ColliderJson[] colliders;
            public WaypointJson[] waypoints;
            public LandmarksJson landmarks;
        }

        [Serializable]
        private class FoliageInstanceJson
        {
            public float[] p;
            public float[] r;
            public float[] s;
            public float[] c;
            public int a;
        }

        [Serializable]
        private class FoliageListWrapper
        {
            public FoliageInstanceJson[] items;
        }

        public static WorldRefs BuildSanctuaryWorld(Material waterMat, Shader charShader)
        {
            EnsureFolder(MaterialsPath);
            EnsureFolder(GeneratedPath);

            Shader worldShader = Shader.Find(WorldShaderName);
            if (worldShader == null)
                throw new InvalidOperationException("Missing shader: " + WorldShaderName);

            Shader glassShader = Shader.Find(GlassShaderName);
            if (glassShader == null)
                glassShader = worldShader;

            Texture2D directAtlas = ConfigureRawAtlas(LightFolder + "/direct_raw.png");
            Texture2D indirectAtlas = ConfigureRawAtlas(LightFolder + "/indirect_raw.png");

            WorldMetaJson meta = LoadWorldMeta();
            // WHY: UniVRM/UniGLTF imports glTF right-handed +Z as Unity -Z (reverseAxis = Axes.Z).
            const float zFlip = -1f;

            Material[] worldMats = CreateWorldMaterials(worldShader, glassShader, directAtlas, indirectAtlas, zFlip);

            var rootGo = new GameObject("CoastalSanctuaryWorld");
            Transform root = rootGo.transform;

            var districtsRoot = new GameObject("OriginalAndExpandedDistricts").transform;
            districtsRoot.SetParent(root, false);

            string[] glbPaths = Directory.GetFiles(WorldFolder, "*.glb");
            Array.Sort(glbPaths, StringComparer.OrdinalIgnoreCase);

            GameObject foliageUnitPrefab = null;
            foreach (string fsPath in glbPaths)
            {
                string fileName = Path.GetFileName(fsPath);
                string assetPath = WorldFolder + "/" + fileName;
                if (string.Equals(fileName, "FoliageUnit.glb", StringComparison.OrdinalIgnoreCase))
                {
                    foliageUnitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    continue;
                }

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (asset == null)
                {
                    Debug.LogWarning("Could not load district GLB: " + assetPath);
                    continue;
                }

                var instance = PrefabUtility.InstantiatePrefab(asset, districtsRoot) as GameObject;
                if (instance == null)
                    continue;

                string baseName = Path.GetFileNameWithoutExtension(fileName);
                instance.name = baseName;
                bool isExpansionOrOffshore = baseName.StartsWith("Expansion_") || baseName.StartsWith("Offshore_");
                bool isHorizon = baseName.StartsWith("Expansion_HorizonPeaks");
                bool isWalkableDistrict = !isHorizon && !baseName.Contains("sea_stacks") && !baseName.Contains("kinetic");

                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = renderer.sharedMaterials;
                    int primaryKind = 0;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string mName = mats[i] != null ? mats[i].name : "";
                        int kind = ResolveMaterialKind(mName, renderer.name);
                        if (i == 0) primaryKind = kind;
                        mats[i] = worldMats[kind];
                    }
                    renderer.sharedMaterials = mats;
                    renderer.shadowCastingMode = primaryKind == 3 || primaryKind == 4 || isHorizon
                        ? ShadowCastingMode.Off
                        : ShadowCastingMode.On;
                    renderer.receiveShadows = primaryKind != 3;

                    // Add mesh colliders for walkable surfaces so stairways, bridges, plaza & expansion islands support movement cleanly.
                    if (isWalkableDistrict && (primaryKind == 0 || primaryKind == 2 || primaryKind == 6))
                    {
                        var mf = renderer.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                        {
                            var mc = renderer.gameObject.GetComponent<MeshCollider>();
                            if (mc == null) mc = renderer.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                        }
                    }

                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }

            // Build exact original + expansion foliage from JSON into batched sector meshes (100% original silhouette).
            BuildFoliageSectors(root, foliageUnitPrefab, worldMats[5], zFlip);

            // Build ocean, plaza mirror basin, and Jade Terrace turquoise pools using CoastalAfterlightWater.
            var waterGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterGo.name = "Open Ocean";
            waterGo.transform.SetParent(root, false);
            waterGo.transform.position = new Vector3(0f, meta.waterline, 0f);
            waterGo.transform.localScale = new Vector3(260f, 1f, 260f);
            UnityEngine.Object.DestroyImmediate(waterGo.GetComponent<Collider>());
            waterGo.GetComponent<Renderer>().sharedMaterial = waterMat;

            var plazaPool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plazaPool.name = "Plaza Mirror Pool";
            plazaPool.transform.SetParent(root, false);
            plazaPool.transform.position = new Vector3(0f, -0.008f, 0f);
            plazaPool.transform.localScale = new Vector3(15.6f, 0.006f, 15.6f);
            UnityEngine.Object.DestroyImmediate(plazaPool.GetComponent<Collider>());
            plazaPool.GetComponent<Renderer>().sharedMaterial = waterMat;

            // Invisible solid ground safety discs under every original & expansion island so heroes never fall through seams.
            var floorsRoot = new GameObject("IslandGroundColliders").transform;
            floorsRoot.SetParent(root, false);
            if (meta.islands != null)
            {
                Mesh cylMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                for (int i = 0; i < meta.islands.Length; i++)
                {
                    var isl = meta.islands[i];
                    var go = new GameObject($"GroundDisc_{i}");
                    go.transform.SetParent(floorsRoot, false);
                    go.transform.position = new Vector3(isl.x, isl.y - 0.15f, isl.z * zFlip);
                    go.transform.localScale = new Vector3(isl.radius * 2f, 0.15f, isl.radius * 2f);
                    var flat = go.AddComponent<MeshCollider>();
                    flat.sharedMesh = cylMesh;
                    flat.convex = true;
                }
            }

            // Invisible physics barrier boxes from exported colliders (only blocking walls; walkable surfaces use real MeshColliders).
            var barriersRoot = new GameObject("SanctuaryBarriers").transform;
            barriersRoot.SetParent(root, false);
            if (meta.colliders != null)
            {
                foreach (ColliderJson c in meta.colliders)
                {
                    if (!c.isBlock || c.center == null || c.size == null) continue;
                    var go = new GameObject("WallCollider");
                    go.transform.SetParent(barriersRoot, false);
                    go.transform.position = new Vector3(c.center[0], c.center[1] + c.size[1] * 0.5f, c.center[2] * zFlip);
                    go.transform.rotation = Quaternion.Euler(0f, -c.rotY * Mathf.Rad2Deg, 0f);
                    var bc = go.AddComponent<BoxCollider>();
                    bc.size = new Vector3(Mathf.Max(0.15f, c.size[0]), Mathf.Max(0.4f, c.size[1]), Mathf.Max(0.15f, c.size[2]));
                }
            }

            // Build Dusk Afterlight directional sun (matching 16:30 golden-twilight angle in atmosphere.ts).
            Light sun = BuildSun(root);

            // Build curated realtime landmark PointLights (baked GI atlas already handles all 89 core lamps in shader!).
            Light[] activeLanterns = BuildLandmarkLights(root, meta, zFlip);

            // Post-processing volume matching Afterlight ACES + gentle Bloom.
            Volume volume = BuildVolume(root);

            // Named landmark transforms & sit anchors.
            var markers = new GameObject("Landmarks").transform;
            markers.SetParent(root, false);
            Transform plazaMarker = MakeMarker(markers, "PlazaFountain", meta.landmarks.plaza.ToUnity(zFlip));
            Transform cafeMarker = MakeMarker(markers, "CafePergola", meta.landmarks.cafe.ToUnity(zFlip));
            Transform gardenMarker = MakeMarker(markers, "WinterGarden", meta.landmarks.winterGarden.ToUnity(zFlip));
            Transform riftMarker = MakeMarker(markers, "RiftBossArena", meta.landmarks.rift.ToUnity(zFlip));
            Transform spireMarker = MakeMarker(markers, "ObservatorySpire", meta.landmarks.spire.ToUnity(zFlip));
            Transform forgeMarker = MakeMarker(markers, "ArtisanForge", meta.landmarks.forge.ToUnity(zFlip));
            Transform pergolaMarker = MakeMarker(markers, "HarborPergola", meta.landmarks.pergola.ToUnity(zFlip));
            Transform quayMarker = MakeMarker(markers, "LanternQuay", meta.landmarks.lanternQuay.ToUnity(zFlip));
            Transform bossMarker = MakeMarker(markers, "OffshoreBossArena", meta.landmarks.astralCrown.ToUnity(zFlip));
            Transform aqMarker = MakeMarker(markers, "StarfallAqueduct", meta.landmarks.starfallAqueduct.ToUnity(zFlip));
            Transform shrineMarker = MakeMarker(markers, "ToriiShrine", meta.landmarks.toriiShrine.ToUnity(zFlip));
            Transform jadeMarker = MakeMarker(markers, "JadeTerraces", meta.landmarks.jadeTerraces.ToUnity(zFlip));
            Transform lightMarker = MakeMarker(markers, "HarborLighthouse", meta.landmarks.harborLighthouse.ToUnity(zFlip));

            // Hero spawn on the original south plaza promenade facing the Mirror Pool & Rift Portal.
            Vector3 spawnPos = meta.heroSpawn.ToUnity(zFlip);
            var heroSpawn = new GameObject("HeroSpawn").transform;
            heroSpawn.SetParent(root, false);
            heroSpawn.position = spawnPos;
            heroSpawn.rotation = Quaternion.LookRotation((plazaMarker.position - spawnPos).normalized, Vector3.up);

            // Showcase pedestal high away from hub sightlines for character inspector camera.
            Transform showcase = BuildShowcasePedestal(root, charShader);

            // Sit anchors at pergola, café & shrine overlook.
            var sitAnchors = new[]
            {
                MakeMarker(markers, "Sit_Pergola", new Vector3(16.03f, 0.085f, -13.866f)),
                MakeMarker(markers, "Sit_Cafe", cafeMarker.position + new Vector3(-2.5f, 0.1f, -2.0f)),
                MakeMarker(markers, "Sit_ToriiShrine", shrineMarker.position + new Vector3(9.5f, 3.2f, 11.5f)),
            };

            // Attach SanctuaryWeatherManager with all 10 Afterlight presets + landmark teleport list.
            var weatherGo = new GameObject("SanctuaryWeatherManager");
            weatherGo.transform.SetParent(root, false);
            var weather = weatherGo.AddComponent<SanctuaryWeatherManager>();
            weather.SunLight = sun;
            weather.GlobalVolume = volume;
            weather.WaterMaterials = new[] { waterMat };
            weather.Lanterns = activeLanterns;
            weather.LandmarkAnchors = new[]
            {
                plazaMarker, cafeMarker, gardenMarker, riftMarker, spireMarker,
                forgeMarker, pergolaMarker, aqMarker, shrineMarker, jadeMarker,
                lightMarker, quayMarker, bossMarker
            };
            weather.TimeOfDay = 16.5f;
            weather.WeatherIndex = 1; // After rain — signature Afterlight wet dusk glow!

            return new WorldRefs
            {
                Root = rootGo,
                SunLight = sun,
                GlobalVolume = volume,
                WeatherManager = weather,
                HeroSpawn = heroSpawn,
                ShowcasePedestal = showcase,
                SitAnchors = sitAnchors,
                WaterMaterial = waterMat,
            };
        }

        private static Texture2D ConfigureRawAtlas(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.sRGBTexture) { importer.sRGBTexture = false; dirty = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material[] CreateWorldMaterials(
            Shader worldShader, Shader glassShader,
            Texture2D directAtlas, Texture2D indirectAtlas, float zFlip)
        {
            string[] names =
            {
                "World_Stone_0", "World_Bronze_1", "World_Wood_2", "World_Light_3",
                "World_Glass_4", "World_Green_5", "World_Tiles_6", "World_Rock_7"
            };
            var mats = new Material[8];
            for (int k = 0; k < 8; k++)
            {
                string matPath = MaterialsPath + "/" + names[k] + ".mat";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                bool isGlass = k == 4;
                if (m == null)
                {
                    m = new Material(isGlass ? glassShader : worldShader) { name = names[k] };
                    AssetDatabase.CreateAsset(m, matPath);
                }
                else
                {
                    m.shader = isGlass ? glassShader : worldShader;
                }

                if (isGlass)
                {
                    m.SetColor("_BaseColor", new Color(0.72f, 0.90f, 0.98f, 0.42f));
                    m.SetColor("_RimColor", new Color(0.95f, 0.84f, 0.68f, 1f));
                }
                else
                {
                    m.SetFloat("_MatKind", k);
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_DirectAtlas", directAtlas);
                    m.SetTexture("_IndirectAtlas", indirectAtlas);
                    m.SetFloat("_HasGI", 1f);
                    m.SetFloat("_ZFlip", zFlip);
                    m.SetFloat("_Wetness", k == 6 ? 0.62f : 0.0f);
                    m.SetFloat("_LampPower", 1.55f);
                    m.SetFloat("_BounceGain", 1.48f);
                    m.SetFloat("_WindStrength", k == 5 ? 0.45f : 0.0f);
                    m.SetFloat("_Cull", k == 5 ? 0f : 2f);
                }
                EditorUtility.SetDirty(m);
                mats[k] = m;
            }
            AssetDatabase.SaveAssets();
            return mats;
        }

        private static int ResolveMaterialKind(string matName, string rendererName)
        {
            string s = (matName + " " + rendererName).ToLowerInvariant();
            if (s.Contains("bronze") || s.Contains("_1")) return 1;
            if (s.Contains("wood") || s.Contains("_2")) return 2;
            if (s.Contains("light") || s.Contains("_3")) return 3;
            if (s.Contains("glass") || s.Contains("_4")) return 4;
            if (s.Contains("green") || s.Contains("_5")) return 5;
            if (s.Contains("tiles") || s.Contains("_6")) return 6;
            if (s.Contains("rock") || s.Contains("_7")) return 7;
            return 0;
        }

        private static void BuildFoliageSectors(
            Transform parent, GameObject foliageUnitPrefab, Material foliageMat, float zFlip)
        {
            string jsonPath = WorldFolder + "/sanctuary_foliage_instances.json";
            if (!File.Exists(jsonPath) || foliageUnitPrefab == null)
            {
                Debug.LogWarning("Foliage unit or instances JSON missing.");
                return;
            }

            MeshFilter unitFilter = foliageUnitPrefab.GetComponentInChildren<MeshFilter>(true);
            if (unitFilter == null || unitFilter.sharedMesh == null)
                return;

            Mesh unitMesh = unitFilter.sharedMesh;
            Vector3[] srcPos = unitMesh.vertices;
            Vector3[] srcNorm = unitMesh.normals;
            Color[] srcCol = unitMesh.colors;
            int[] srcIdx = unitMesh.triangles;
            bool hasCol = srcCol != null && srcCol.Length == srcPos.Length;

            string raw = File.ReadAllText(jsonPath);
            FoliageListWrapper wrapper = JsonUtility.FromJson<FoliageListWrapper>("{\"items\":" + raw + "}");
            if (wrapper == null || wrapper.items == null || wrapper.items.Length == 0)
                return;

            var foliageRoot = new GameObject("SanctuaryFoliage").transform;
            foliageRoot.SetParent(parent, false);

            // Split into spatial chunks of ~320 clusters each (~56k tris) to stay under UInt16/reasonable mesh sizes.
            const int maxPerMesh = 320;
            var chunks = new Dictionary<string, List<FoliageInstanceJson>>();
            foreach (var inst in wrapper.items)
            {
                if (inst.p == null || inst.p.Length < 3) continue;
                int gx = Mathf.FloorToInt(inst.p[0] / 28f);
                int gz = Mathf.FloorToInt((inst.p[2] * zFlip) / 28f);
                string key = $"{gx}_{gz}";
                if (!chunks.TryGetValue(key, out var list))
                {
                    list = new List<FoliageInstanceJson>();
                    chunks[key] = list;
                }
                list.Add(inst);
            }

            int sectorIdx = 0;
            foreach (var kv in chunks)
            {
                var all = kv.Value;
                for (int offset = 0; offset < all.Count; offset += maxPerMesh)
                {
                    int take = Mathf.Min(maxPerMesh, all.Count - offset);
                    int vTotal = take * srcPos.Length;
                    int iTotal = take * srcIdx.Length;
                    var verts = new Vector3[vTotal];
                    var norms = new Vector3[vTotal];
                    var cols = new Color[vTotal];
                    var uv1s = new Vector2[vTotal];
                    var tris = new int[iTotal];

                    for (int n = 0; n < take; n++)
                    {
                        var it = all[offset + n];
                        Vector3 pos = new Vector3(it.p[0], it.p[1], it.p[2] * zFlip);
                        // Convert right-handed quaternion to Z-flipped left-handed Unity quaternion.
                        Quaternion rot = new Quaternion(-it.r[0], -it.r[1], it.r[2], it.r[3]);
                        Vector3 scl = new Vector3(it.s[0], it.s[1], it.s[2]);
                        Color tint = new Color(it.c[0], it.c[1], it.c[2], 1f);
                        Matrix4x4 m = Matrix4x4.TRS(pos, rot, scl);

                        int vBase = n * srcPos.Length;
                        for (int vi = 0; vi < srcPos.Length; vi++)
                        {
                            verts[vBase + vi] = m.MultiplyPoint3x4(srcPos[vi]);
                            Vector3 nn = m.MultiplyVector(srcNorm[vi]);
                            norms[vBase + vi] = nn.sqrMagnitude > 0.0001f ? nn.normalized : Vector3.up;
                            Color baseC = hasCol ? srcCol[vi] : Color.white;
                            cols[vBase + vi] = new Color(baseC.r * tint.r, baseC.g * tint.g, baseC.b * tint.b, 1f);
                            uv1s[vBase + vi] = new Vector2(-1f, -1f);
                        }
                        int iBase = n * srcIdx.Length;
                        for (int ti = 0; ti < srcIdx.Length; ti++)
                            tris[iBase + ti] = vBase + srcIdx[ti];
                    }

                    var mesh = new Mesh { name = $"FoliageSector_{sectorIdx}" };
                    if (vTotal > 65535) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.vertices = verts;
                    mesh.normals = norms;
                    mesh.colors = cols;
                    mesh.uv2 = uv1s;
                    mesh.triangles = tris;
                    mesh.RecalculateBounds();

                    string meshPath = $"{GeneratedPath}/FoliageSector_{sectorIdx}.asset";
                    AssetDatabase.CreateAsset(mesh, meshPath);

                    var go = new GameObject($"FoliageSector_{sectorIdx}");
                    go.transform.SetParent(foliageRoot, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = foliageMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    sectorIdx++;
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static Light BuildSun(Transform root)
        {
            var go = new GameObject("Afterlight Sun");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(43f, 25f, 25f);
            go.transform.rotation = Quaternion.Euler(26f, -124f, 0f);
            var sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.80f, 0.60f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.80f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.25f;

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.58f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.49f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.58f, 0.52f, 0.62f);
            RenderSettings.fogDensity = 0.0042f;
            return sun;
        }

        private static Light[] BuildLandmarkLights(Transform root, WorldMetaJson meta, float zFlip)
        {
            var lightsRoot = new GameObject("LandmarkLights").transform;
            lightsRoot.SetParent(root, false);
            var list = new List<Light>();

            void Add(string name, Vector3 pos, Color color, float intensity, float range)
            {
                var go = new GameObject(name);
                go.transform.SetParent(lightsRoot, false);
                go.transform.position = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = color;
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.None;
                list.Add(l);
            }

            // Key signature pools from atmosphere.ts matching web 1:1.
            Add("RiftCyan", new Vector3(0f, 8f, -22f * zFlip), new Color(0.10f, 0.86f, 1.0f), 14f, 16f);
            Add("ForgeFire", new Vector3(-16.7f, 2.3f, 11.5f * zFlip), new Color(1.0f, 0.50f, 0.22f), 12f, 14f);
            Add("PergolaWarm", new Vector3(12.8f, 3.0f, 12.2f * zFlip), new Color(1.0f, 0.68f, 0.40f), 10f, 14f);
            Add("CafeWarm", new Vector3(19.5f, 2.8f, 1.2f * zFlip), new Color(1.0f, 0.62f, 0.30f), 12f, 14f);
            Add("WinterGarden", new Vector3(-19.5f, 3.2f, 0.7f * zFlip), new Color(0.45f, 0.88f, 1.0f), 8f, 14f);

            // Expansion district signature lights (limit total for crisp URP forward performance).
            if (meta.lamps != null)
            {
                int added = 0;
                for (int i = meta.lamps.Length - 1; i >= 0 && added < 16; i--)
                {
                    var lp = meta.lamps[i];
                    if (lp.intensity < 4.5f) continue;
                    float cappedIntensity = Mathf.Min(lp.intensity * 0.72f, 5.8f);
                    Add($"ExpLight_{added}", new Vector3(lp.x, lp.y + (lp.intensity >= 12f ? 1.5f : 0f), lp.z * zFlip),
                        new Color(lp.r, lp.g, lp.b), cappedIntensity, Mathf.Min(lp.range, 22f));
                    added++;
                }
            }
            return list.ToArray();
        }

        private static Volume BuildVolume(Transform root)
        {
            const string path = MaterialsPath + "/SanctuaryAtmosphere.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.18f);
            bloom.intensity.Override(0.32f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet<ColorAdjustments>(out var color)) color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.08f);
            color.contrast.Override(8f);
            color.saturation.Override(12f);

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.42f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Global Volume");
            go.transform.SetParent(root, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            return vol;
        }

        private static Transform BuildShowcasePedestal(Transform root, Shader charShader)
        {
            var go = new GameObject("ShowcasePedestal");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 140f, -260f);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "ObsidianDisc";
            disc.transform.SetParent(go.transform, false);
            disc.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            disc.transform.localScale = new Vector3(4.2f, 0.25f, 4.2f);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "/Obsidian.mat");
            if (mat != null) disc.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static Transform MakeMarker(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static WorldMetaJson LoadWorldMeta()
        {
            string metaPath = WorldFolder + "/sanctuary_world_meta.json";
            if (!File.Exists(metaPath))
                throw new FileNotFoundException("Missing exported world metadata.", metaPath);
            return JsonUtility.FromJson<WorldMetaJson>(File.ReadAllText(metaPath));
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int sep = path.LastIndexOf('/');
            if (sep <= 0) return;
            EnsureFolder(path.Substring(0, sep));
            AssetDatabase.CreateFolder(path.Substring(0, sep), path.Substring(sep + 1));
        }
    }
}
