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

        private const string MaterialsPath = "Assets/CoastalSanctuary/Materials";
        private const string MeshPath = "Assets/CoastalSanctuary/Art/Generated";
        private const string CoastalPath = "Assets/CoastalSanctuary/Art/Environment/coastal.glb";
        private const float Tau = Mathf.PI * 2f;

        public static WorldRefs BuildSanctuaryWorld(Material waterMat, Shader charShader)
        {
            var builder = new Builder();
            return builder.Build(waterMat, charShader);
        }

        private sealed class Builder
        {
            private readonly List<Light> lanterns = new List<Light>();
            private readonly List<Transform> seats = new List<Transform>();
            private readonly System.Random random = new System.Random(63731);

            private Transform root;
            private Shader lit;
            private Material limestone, slate, brass, wood, cherry, crimson;
            private Material sapphire, amber, water, glass, foam, mist, obsidian;

            private float Range(float min, float max)
            {
                return Mathf.Lerp(min, max, (float)random.NextDouble());
            }

            private static Vector3 V(float x, float y, float z)
            {
                return new Vector3(x, y, z);
            }

            private static Vector3 Radial(float degrees, float radius, float y = 0f)
            {
                float a = degrees * Mathf.Deg2Rad;
                return V(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
            }

            public WorldRefs Build(Material waterMat, Shader charShader)
            {
                lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null)
                    throw new InvalidOperationException("Universal Render Pipeline/Lit is required.");

                EnsureFolder(MaterialsPath);
                EnsureFolder(MeshPath);
                CreatePalette(waterMat);

                root = Group("Coastal Sanctuary", null, Vector3.zero);
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Coastal Sanctuary");

                Transform architecture = Group("Sanctuary Architecture", root, Vector3.zero);
                BuildPlaza(architecture);
                BuildRift(architecture);
                BuildCafe(architecture);
                BuildForge(architecture);
                BuildGardens(architecture);
                BuildCoast();
                ImportCoast();

                Transform showcase = BuildShowcase();
                Transform spawn = Group("HeroSpawn", root, V(0, 0.08f, -11.2f));
                Light sun = BuildSun();
                Volume volume = BuildVolume();

                var manager = root.gameObject.AddComponent<SanctuaryWeatherManager>();
                manager.SunLight = sun;
                manager.GlobalVolume = volume;
                manager.WaterMaterials = new[] { water };
                manager.Lanterns = lanterns.ToArray();
                manager.Landmarks = CreateLandmarks();
                manager.TimeOfDay = 16f;
                manager.WeatherIndex = 0;

                EditorUtility.SetDirty(manager);
                AssetDatabase.SaveAssets();

                return new WorldRefs
                {
                    Root = root.gameObject,
                    SunLight = sun,
                    GlobalVolume = volume,
                    WeatherManager = manager,
                    HeroSpawn = spawn,
                    ShowcasePedestal = showcase,
                    SitAnchors = seats.ToArray(),
                    WaterMaterial = water
                };
            }

            private static void EnsureFolder(string path)
            {
                string current = "Assets";
                string[] parts = path.Split('/');
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = current + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next))
                        AssetDatabase.CreateFolder(current, parts[i]);
                    current = next;
                }
            }

            private void CreatePalette(Material suppliedWater)
            {
                limestone = Surface("Limestone", new Color32(226, 207, 174, 255), 0f, .34f, .105f);
                slate = Surface("WetSlate", new Color32(65, 91, 113, 255), .08f, .72f, .13f);
                brass = Surface("BrushedBrass", new Color32(210, 159, 80, 255), .88f, .67f, .09f);
                wood = Surface("WarmWood", new Color32(133, 75, 43, 255), 0f, .38f, .18f);
                cherry = Surface("CherryBlossom", new Color32(250, 166, 182, 255), 0f, .22f, .13f);
                crimson = Surface("AutumnCrimson", new Color32(185, 47, 38, 255), 0f, .24f, .16f);
                sapphire = Surface("SapphireEmissive", new Color32(30, 171, 216, 255), .22f, .84f, .07f);
                amber = Surface("LanternAmber", new Color32(255, 174, 76, 255), .05f, .55f, .04f);
                obsidian = Surface("Obsidian", new Color32(25, 33, 49, 255), .28f, .82f, .07f);
                mist = Surface("CoastalMist", new Color32(128, 159, 179, 255), 0f, .18f, .06f);
                foam = Surface("SeaFoam", new Color32(203, 243, 246, 255), 0f, .65f, .08f);
                glass = Transparent("TrellisGlass", new Color(.46f, .77f, .85f, .29f));
                water = suppliedWater != null
                    ? suppliedWater
                    : Transparent("SapphireWater", new Color(.025f, .37f, .62f, .72f));

                Emission(sapphire, new Color(.025f, .68f, 1f) * 2.8f);
                Emission(amber, new Color(1f, .36f, .055f) * 3.5f);
                Emission(foam, new Color(.3f, .64f, .74f) * .45f);
            }

            private Material Surface(string name, Color tint, float metal, float smooth, float grain)
            {
                const int size = 256;
                string texturePath = $"{MaterialsPath}/{name}.png";
                if (!File.Exists(texturePath))
                {
                    var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    var pixels = new Color32[size * size];
                    var noise = new System.Random(1931 + name.Length * 191);
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size;
                        float v = y / (float)size;
                        float fine = (float)noise.NextDouble() * 2f - 1f;
                        float pattern = Mathf.Sin(Tau * (u * 7f + v * 3f)) *
                                        Mathf.Cos(Tau * (v * 11f - u * 2f));
                        if (name == "BrushedBrass")
                            pattern = Mathf.Sin(Tau * v * 93f) * .8f + fine * .2f;
                        else if (name == "WarmWood")
                            pattern = Mathf.Sin(Tau * (v * 19f + .32f * Mathf.Sin(Tau * u * 3f)));
                        else if (name == "Limestone" || name == "WetSlate")
                            pattern += .45f * Mathf.Sin(Tau * (u * 13f + v * 8f) + pattern * 3f);

                        float value = .91f + grain * (.52f * fine + .48f * pattern);
                        pixels[y * size + x] = new Color(value, value, value, 1f);
                    }

                    texture.SetPixels32(pixels);
                    texture.Apply();
                    File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(texture);
                    AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);

                    if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
                    {
                        importer.wrapMode = TextureWrapMode.Repeat;
                        importer.filterMode = FilterMode.Trilinear;
                        importer.anisoLevel = 8;
                        importer.mipmapEnabled = true;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.SaveAndReimport();
                    }
                }

                Material mat = GetMaterial(name);
                mat.SetColor("_BaseColor", tint);
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                mat.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Smoothness", smooth);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            private Material GetMaterial(string name)
            {
                string path = $"{MaterialsPath}/{name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null) return mat;
                mat = new Material(lit) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(mat, path);
                return mat;
            }

            private Material Transparent(string name, Color tint)
            {
                Material mat = GetMaterial(name);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", (float)CullMode.Off);
                mat.SetFloat("_Smoothness", .94f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(mat);
                return mat;
            }

            private static void Emission(Material mat, Color color)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(mat);
            }

            private static Transform Group(string name, Transform parent, Vector3 position)
            {
                Transform t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.localPosition = position;
                return t;
            }

            private static Transform Shape(PrimitiveType type, string name, Transform parent,
                Vector3 position, Vector3 scale, Material material, bool solid = false)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = name;
                Transform t = go.transform;
                t.SetParent(parent, false);
                t.localPosition = position;
                t.localScale = scale;
                Renderer renderer = go.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                if (material.renderQueue >= 3000)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                Collider collider = go.GetComponent<Collider>();
                if (!solid && collider != null)
                    UnityEngine.Object.DestroyImmediate(collider);
                return t;
            }

            private static Transform Box(string name, Transform parent, Vector3 p, Vector3 size,
                Material mat, bool solid = false)
            {
                return Shape(PrimitiveType.Cube, name, parent, p, size, mat, solid);
            }

            private static Transform Disc(string name, Transform parent, Vector3 p, float radius,
                float height, Material mat, bool solid = false)
            {
                Transform t = Shape(PrimitiveType.Cylinder, name, parent, p,
                    V(radius * 2f, height * .5f, radius * 2f), mat);
                if (solid)
                {
                    MeshCollider collider = t.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                }
                return t;
            }

            private static Transform Orb(string name, Transform parent, Vector3 p, Vector3 size, Material mat)
            {
                return Shape(PrimitiveType.Sphere, name, parent, p, size, mat);
            }

            private static Transform Rod(string name, Transform parent, Vector3 a, Vector3 b,
                float radius, Material mat)
            {
                Vector3 delta = b - a;
                Transform t = Disc(name, parent, (a + b) * .5f, radius, delta.magnitude, mat);
                t.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                return t;
            }

            private static Transform Barrier(string name, Transform parent, Vector3 p, Vector3 size)
            {
                Transform t = Group(name, parent, p);
                t.gameObject.AddComponent<BoxCollider>().size = size;
                return t;
            }

            private static Transform Ring(string name, Transform parent, Vector3 p, float inner,
                float outer, float height, Material mat, bool solid = false,
                float start = 0f, float sweep = 360f, int segments = 96)
            {
                string key = FormattableString.Invariant(
                    $"Ring_{inner:F4}_{outer:F4}_{height:F4}_{start:F3}_{sweep:F3}_{segments}");
                string path = $"{MeshPath}/{key}.asset";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    var vertices = new List<Vector3>();
                    var uv = new List<Vector2>();
                    var triangles = new List<int>();

                    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                    {
                        int n = vertices.Count;
                        vertices.AddRange(new[] { a, b, c, d });
                        float w = Vector3.Distance(a, b);
                        float h = Vector3.Distance(a, d);
                        uv.AddRange(new[] { Vector2.zero, new Vector2(w, 0),
                            new Vector2(w, h), new Vector2(0, h) });
                        triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                    }

                    Vector3 down = Vector3.down * height;
                    for (int i = 0; i < segments; i++)
                    {
                        float a = start + sweep * i / segments;
                        float b = start + sweep * (i + 1) / segments;
                        Vector3 ia = Radial(a, inner, height * .5f);
                        Vector3 ib = Radial(b, inner, height * .5f);
                        Vector3 oa = Radial(a, outer, height * .5f);
                        Vector3 ob = Radial(b, outer, height * .5f);
                        Quad(ia, oa, ob, ib);
                        Quad(ib + down, ob + down, oa + down, ia + down);
                        Quad(oa, oa + down, ob + down, ob);
                        Quad(ib, ib + down, ia + down, ia);
                        if (sweep < 359.999f && i == 0)
                            Quad(ia, ia + down, oa + down, oa);
                        if (sweep < 359.999f && i == segments - 1)
                            Quad(ob, ob + down, ib + down, ib);
                    }

                    mesh = new Mesh { name = key };
                    mesh.SetVertices(vertices);
                    mesh.SetUVs(0, uv);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, path);
                }

                Transform t = Group(name, parent, p);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (solid) t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                return t;
            }

            private static Transform Arch(string name, Transform parent, Vector3 p,
                float radius, float thickness, Material mat, float sweep = 180f)
            {
                Transform t = Ring(name, parent, p, radius - thickness, radius,
                    thickness * 1.2f, mat, false, -sweep * .5f, sweep, 64);
                t.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                return t;
            }

            private Light Lamp(string name, Transform parent, Vector3 p, Color color,
                float intensity, float range, bool weather = true)
            {
                Light light = Group(name, parent, p).gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = color;
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
                if (weather) lanterns.Add(light);
                return light;
            }

            private void Lantern(Transform parent, Vector3 p)
            {
                Transform t = Group("Brass Lantern", parent, p);
                Disc("Crown", t, V(0, .21f, 0), .19f, .065f, brass);
                Disc("Foot", t, V(0, -.21f, 0), .17f, .055f, brass);
                Orb("Amber Glass", t, Vector3.zero, V(.29f, .44f, .29f), amber);
                for (int i = 0; i < 4; i++)
                    Disc("Filigree", t, Radial(i * 90, .145f), .012f, .4f, brass);
                Lamp("Warm Lantern Light", t, V(0, -.08f, 0), new Color(1f, .56f, .24f), 2.4f, 5f);
            }

            private void BuildPlaza(Transform parent)
            {
                Transform t = Group("Moonwater Plaza", parent, Vector3.zero);
                Disc("Submerged Foundation", t, V(0, -1.84f, 0), 14.15f, 2.6f, slate);
                Ring("Limestone Terrace", t, V(0, -.27f, 0), 7.6f, 14.5f, .54f, limestone, true);
                Disc("Basin Floor", t, V(0, -.48f, 0), 7.61f, .12f, slate, true);
                Disc("Sapphire Mirror", t, V(0, -.055f, 0), 7.6f, .03f, water);
                Ring("Basin Brass Lip", t, V(0, .004f, 0), 7.6f, 7.72f, .012f, brass);
                Ring("Inner Mosaic", t, V(0, .003f, 0), 8.04f, 8.15f, .009f, slate);
                Ring("Promenade Inlay", t, V(0, .003f, 0), 13.23f, 13.31f, .009f, brass);
                Ring("Ocean Cornice", t, V(0, -.35f, 0), 14.37f, 14.67f, .17f, brass);

                for (int i = -5; i <= 5; i++)
                {
                    float x = Mathf.Sin(i * .75f) * .32f;
                    Vector3 p = V(x, -.15f, i * 1.39f);
                    Disc("Crossing Stone", t, p, .87f, .34f, limestone, true);
                    Ring("Stone Border", t, p + Vector3.up * .173f, .73f, .78f, .007f, brass);
                }

                for (int i = 0; i < 48; i++)
                {
                    float a = i * 7.5f;
                    if (Mathf.Abs(Mathf.DeltaAngle(a, 0)) < 25f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 180)) < 12f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 80)) < 16f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 260)) < 16f) continue;

                    Vector3 p = Radial(a, 14.05f);
                    Disc("Carved Foot", t, p + Vector3.up * .105f, .24f, .21f, slate);
                    Disc("Baluster", t, p + Vector3.up * .51f, .125f, .73f, limestone);
                    Orb("Carved Capital", t, p + Vector3.up * .88f, V(.38f, .24f, .38f), limestone);
                    Disc("Brass Collar", t, p + Vector3.up * .98f, .2f, .065f, brass);
                    Vector3 q = Radial(a + 7.5f, 14.05f);
                    Rod("Coping Rail", t, p + Vector3.up, q + Vector3.up, .09f, brass);
                    Transform wall = Barrier("Balustrade Collision", t,
                        (p + q) * .5f + Vector3.up * .5f, V(1.86f, 1f, .25f));
                    wall.localRotation = Quaternion.Euler(0, a + 3.75f, 0);
                }
            }

            private void BuildRift(Transform parent)
            {
                Transform t = Group("North Rift Staircase", parent, Vector3.zero);
                const float rise = 3.2f, run = 7.7f, start = 7.8f;
                const int count = 22;
                for (int i = 0; i < count; i++)
                {
                    float h = rise * (i + 1) / count;
                    float z = start + run * (i + .5f) / count;
                    Box("Hewn Stair", t, V(0, h * .5f, z), V(5.6f, h, run / count + .015f), limestone);
                    Box("Brass Nosing", t, V(0, h - .025f, z - run / count * .5f),
                        V(5.61f, .045f, .045f), brass);
                }

                float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                Quaternion slope = Quaternion.Euler(-angle, 0, 0);
                Vector3 midpoint = V(0, rise * .5f, start + run * .5f);
                Transform ramp = Barrier("Smooth Stair Ramp", t,
                    midpoint - slope * Vector3.up * .12f,
                    V(5.6f, .24f, Mathf.Sqrt(run * run + rise * rise)));
                ramp.localRotation = slope;

                Disc("Upper Sanctuary", t, V(0, 2.89f, 17.55f), 5.25f, .62f, limestone);
                Box("Upper Landing Collision", t, V(0, 3.04f, 18.96f), V(7.4f, .32f, 6.92f), limestone, true);
                Ring("Upper Terrace Inlay", t, V(0, 3.208f, 17.55f), 4.7f, 4.83f, .016f, brass);
                Box("Rift Arrival", t, V(0, 3.1f, 14.99f), V(3.2f, .2f, 1.02f), limestone, true);

                foreach (int side in new[] { -1, 1 })
                {
                    for (int i = 0; i <= 7; i++)
                    {
                        Vector3 p = V(side * 2.72f, rise * i / 7f, start + run * i / 7f);
                        Rod("Rail Standard", t, p, p + Vector3.up * 1.02f, .054f, brass);
                        Orb("Rail Finial", t, p + Vector3.up * 1.03f, Vector3.one * .16f, brass);
                    }
                    Rod("Sweeping Handrail", t, V(side * 2.72f, 1.03f, start),
                        V(side * 2.72f, 4.23f, start + run), .078f, brass);

                    Transform guard = Barrier("Waterfall Barrier", t,
                        midpoint + V(side * 2.91f, .68f, 0), V(.24f, 1.55f, 8.55f));
                    guard.localRotation = slope;

                    for (int j = 0; j < 4; j++)
                    {
                        float z = 14.8f - j * 1.75f;
                        float y = 3.16f - j * .8f;
                        Vector3 p = V(side * 3.88f, y, z);
                        Box("Cascade Shelf", t, p - V(0, .52f, 0), V(1.74f, .96f, 1.85f), slate);
                        Box("Flowing Sapphire", t, p, V(1.56f, .065f, 1.86f), water);
                        Box("Falling Water", t, p - V(0, .4f, .91f), V(1.55f, .86f, .09f), water);
                        for (int k = 0; k < 7; k++)
                            Orb("Cascade Foam", t, p + V(Range(-.7f, .7f), -.76f, -1f),
                                V(Range(.24f, .55f), Range(.1f, .22f), .36f), foam);
                    }

                    Disc("Foam Pool", t, V(side * 3.88f, .025f, 8.18f), 1.29f, .05f, water);
                    Lamp("Cascade Glow", t, V(side * 3.8f, 1.15f, 9f),
                        new Color(.1f, .67f, 1f), 2.8f, 5f, false);
                }

                Transform portal = Group("Rift Astrolabe", t, V(0, 5.8f, 17.5f));
                Arch("Outer Astrolabe", portal, Vector3.zero, 2.61f, .19f, brass, 360f);
                Arch("Inner Astrolabe", portal, V(0, 0, -.12f), 2.31f, .09f, brass, 360f);
                Arch("Cyan Aperture", portal, V(0, 0, -.18f), 2.16f, .075f, sapphire, 360f);
                Orb("Rift Core", portal, V(0, 0, .05f), V(4.13f, 4.13f, .17f), sapphire);

                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f;
                    Vector3 p = Quaternion.Euler(0, 0, a) * Vector3.up * 2.46f;
                    Transform tick = Box("Zodiac Mark", portal, p - Vector3.forward * .17f,
                        V(.055f, i % 3 == 0 ? .33f : .17f, .08f), brass);
                    tick.localRotation = Quaternion.Euler(0, 0, a);
                }

                for (int arm = 0; arm < 3; arm++)
                {
                    Vector3 previous = V(0, 0, -.23f);
                    for (int j = 1; j <= 22; j++)
                    {
                        float a = arm * 120f + j * 13f;
                        Vector3 next = Quaternion.Euler(0, 0, a) * Vector3.up * (j * .089f);
                        next.z = -.23f;
                        Rod("Spiral Filament", portal, previous, next, .026f, foam);
                        previous = next;
                    }
                }
                Lamp("Rift Radiance", portal, V(0, 0, -1f), new Color(.08f, .7f, 1f), 6f, 8f, false);
            }

            private void BuildCafe(Transform parent)
            {
                Transform t = Group("East Cliffside Café", parent, V(11.5f, 0, 2.5f));
                Disc("Café Foundation", t, V(0, -.25f, 0), 3.77f, .5f, limestone, true);
                Ring("Café Floor Inlay", t, V(0, .006f, 0), 3.36f, 3.46f, .012f, brass);

                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f + 30f;
                    Vector3 p = Radial(a, 3.08f);
                    Vector3 q = Radial(a + 60f, 3.08f);
                    Disc("Column Plinth", t, p + Vector3.up * .14f, .32f, .28f, slate);
                    Disc("Fluted Column", t, p + Vector3.up * 1.65f, .18f, 2.9f, limestone, true);
                    Disc("Column Capital", t, p + Vector3.up * 3.1f, .31f, .2f, brass);
                    Transform arch = Arch("Limestone Arcade", t,
                        (p + q) * .5f + Vector3.up * 2.42f, 1.54f, .15f, limestone);
                    arch.localRotation = Quaternion.LookRotation(
                        Vector3.Cross((q - p).normalized, Vector3.up)) * Quaternion.Euler(-90f, 0, 0);
                    Rod("Eave Beam", t, p + Vector3.up * 4f, q + Vector3.up * 4f, .115f, wood);
                    Rod("Suspension", t, p * .78f + Vector3.up * 3.95f,
                        p * .78f + Vector3.up * 3.24f, .018f, brass);
                    Lantern(t, p * .78f + Vector3.up * 3.02f);
                }

                Disc("Glass Trellis Roof", t, V(0, 4.04f, 0), 3.48f, .075f, glass);
                Ring("Brass Roof Edge", t, V(0, 4.08f, 0), 3.37f, 3.53f, .15f, brass);
                for (int i = -4; i <= 4; i++)
                {
                    float x = i * .71f;
                    float half = Mathf.Sqrt(3.4f * 3.4f - x * x);
                    Rod("Timber Rafter", t, V(x, 4.13f, -half), V(x, 4.13f, half), .075f, wood);
                }

                for (int i = 0; i < 3; i++)
                {
                    float a = 30f + i * 105f;
                    Transform bench = Group("SitBench", t, Radial(a, 2.12f));
                    bench.localRotation = Quaternion.Euler(0, a + 180f, 0);
                    for (int j = -1; j <= 1; j++)
                        Box("Seat Slat", bench, V(0, .46f, j * .18f), V(1.72f, .105f, .165f), wood);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Disc("Turned Leg", bench, V(s * .65f, .22f, 0), .085f, .44f, wood);
                        Rod("Back Support", bench, V(s * .67f, .35f, -.22f),
                            V(s * .67f, 1.05f, -.31f), .045f, brass);
                    }
                    for (int j = 0; j < 2; j++)
                        Box("Curved Backrest", bench, V(0, .77f + j * .19f, -.28f),
                            V(1.65f, .15f, .085f), wood).localRotation = Quaternion.Euler(-8f, 0, 0);
                    Barrier("Seat Collision", bench, V(0, .25f, 0), V(1.7f, .5f, .53f));
                    seats.Add(Group("SitAnchor", bench, V(0, .52f, .04f)));
                }

                Transform pergola = Group("Garden Pergola", parent, V(8.5f, 0, 8.5f));
                Disc("Pergola Terrace", pergola, V(0, -.16f, 0), 2.6f, .32f, limestone, true);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Radial(45f + i * 90f, 2.1f);
                    Disc("Pergola Post", pergola, p + Vector3.up * 1.45f, .11f, 2.9f, wood);
                    Rod("Pergola Beam", pergola, p + Vector3.up * 2.9f,
                        Radial(135f + i * 90f, 2.1f, 2.9f), .09f, wood);
                }
            }

            private void BuildForge(Transform parent)
            {
                Transform t = Group("West Forge Pavilion", parent, V(-11.5f, 0, -2f));
                Disc("Pavilion Platform", t, V(0, -.24f, 0), 3.64f, .48f, slate, true);
                Ring("Pavilion Mosaic", t, V(0, .008f, 0), 2.78f, 3.24f, .016f, brass);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = Radial(i * 45f, 3.03f);
                    Disc("Stone Pillar", t, p + Vector3.up * 1.68f, .19f, 3.36f, limestone, true);
                    Disc("Pillar Base", t, p + Vector3.up * .17f, .32f, .34f, brass);
                    Rod("Roof Rib", t, p + Vector3.up * 3.4f, V(0, 4.46f, 0), .105f, brass);
                }
                Ring("Pavilion Eaves", t, V(0, 3.41f, 0), 2.84f, 3.53f, .21f, slate);
                Orb("Vaulted Roof", t, V(0, 3.51f, 0), V(6.75f, 1.52f, 6.75f), slate);
                Disc("Roof Finial", t, V(0, 4.42f, 0), .13f, .58f, brass);

                Transform lotus = Group("Lotus Monument", t, V(-1.45f, 0, -.62f));
                Disc("Lotus Plinth", lotus, V(0, .31f, 0), .74f, .62f, limestone, true);
                for (int i = 0; i < 10; i++)
                {
                    Transform petal = Orb("Lotus Petal", lotus, Radial(i * 36f, .34f, .91f),
                        V(.31f, .79f, .24f), i % 2 == 0 ? brass : sapphire);
                    petal.localRotation = Quaternion.Euler(0, i * 36f, 0) * Quaternion.Euler(34f, 0, 0);
                }
                Orb("Lotus Heart", lotus, V(0, 1.09f, 0), Vector3.one * .46f, sapphire);

                Transform forge = Group("Ember Forge", parent, V(-10.5f, 0, 5.5f));
                Disc("Smithing Dais", forge, V(0, -.15f, 0), 2.61f, .3f, slate, true);
                Transform anvil = Group("Brassbound Anvil", forge, V(-1.02f, 0, .5f));
                Disc("Anvil Foot", anvil, V(0, .13f, 0), .67f, .26f, obsidian, true);
                Disc("Anvil Waist", anvil, V(0, .5f, 0), .34f, .58f, slate);
                Box("Forging Face", anvil, V(0, .85f, 0), V(1.39f, .24f, .64f), obsidian, true);
                Orb("Anvil Horn", anvil, V(.68f, .86f, 0), V(.78f, .22f, .42f), brass);
                Ring("Brazier", forge, V(-1.05f, .37f, -.87f), .43f, .58f, .74f, brass);
                Disc("Molten Embers", forge, V(-1.05f, .72f, -.87f), .45f, .09f, amber);
                Lamp("Ember Light", forge, V(-1.05f, 1.15f, -.87f), new Color(1f, .27f, .045f), 5f, 6f);

                Transform spire = Group("Observatory Spire", parent, V(-9.5f, 0, 12f));
                Disc("Observatory Base", spire, V(0, -.54f, 0), 3.65f, 6.08f, slate, true);
                Disc("Observation Deck", spire, V(0, 2.33f, 0), 3.86f, .34f, limestone, true);
                Ring("Observatory Trim", spire, V(0, 2.51f, 0), 3.48f, 3.67f, .02f, brass);
                Transform tower = Group("Astronomer's Tower", spire, V(-1.1f, 2.5f, 1.7f));
                for (int i = 0; i < 6; i++)
                {
                    float r = 1.58f - i * .17f;
                    Disc("Tower Tier", tower, V(0, i * 1.5f + .75f, 0), r, 1.5f, limestone);
                    Disc("Tower Cornice", tower, V(0, (i + 1) * 1.5f, 0), r + .13f, .17f, brass);
                }
                Orb("Celestial Dome", tower, V(0, 9.06f, 0), V(2.05f, 1.72f, 2.05f), slate);
                Rod("Celestial Needle", tower, V(0, 9.3f, 0), V(0, 12.45f, 0), .063f, brass);
                Arch("Celestial Dial", tower, V(0, 10.55f, 0), .88f, .065f, brass, 360f);
            }

            private static Mesh BuildRidgedPeakMesh(int seed)
            {
                string key = $"RidgedPeakV2_{seed}";
                string path = $"{MeshPath}/{key}.asset";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh != null)
                    return mesh;

                const int radialSegs = 20;
                const int rings = 8;
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                float p1 = seed * 1.73f;
                float p2 = seed * 3.19f;

                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    float y = Mathf.Lerp(-0.35f, 1.0f, t);
                    float baseRadius = Mathf.Pow(1f - t * 0.86f, 0.72f) * 0.96f;
                    if (r == 0) baseRadius = 1.25f;
                    float leanX = Mathf.Sin(t * 2.0f + p1) * 0.12f * t;
                    float leanZ = Mathf.Cos(t * 1.8f + p2) * 0.10f * t;

                    for (int s = 0; s <= radialSegs; s++)
                    {
                        float ang = (s / (float)radialSegs) * Tau;
                        float ridge =
                            0.78f
                            + 0.18f * Mathf.Sin(ang * 2f + p1 + t * 1.1f)
                            + 0.14f * Mathf.Cos(ang * 4f + p2 - t * 1.6f)
                            + 0.08f * Mathf.Sin(ang * 6f + seed * 0.9f + t * 2.4f);
                        float rad = baseRadius * Mathf.Max(0.38f, ridge);
                        if (r == rings) rad *= 0.65f;

                        float crestWave = r == rings
                            ? -0.08f + 0.12f * Mathf.Cos(ang * 2f + p1)
                            : Mathf.Sin(ang * 3f + p2) * 0.04f * (1f - t);

                        vertices.Add(new Vector3(
                            Mathf.Cos(ang) * rad + leanX,
                            y + crestWave,
                            Mathf.Sin(ang) * rad + leanZ));
                        uv.Add(new Vector2(s / (float)radialSegs, t));
                    }
                }

                int stride = radialSegs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < radialSegs; s++)
                    {
                        int a = r * stride + s;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                        triangles.Add(b); triangles.Add(c); triangles.Add(d);
                    }
                }

                int topCenter = vertices.Count;
                vertices.Add(new Vector3(0f, 0.96f, 0f));
                uv.Add(new Vector2(0.5f, 1f));
                int lastRing = rings * stride;
                for (int s = 0; s < radialSegs; s++)
                {
                    triangles.Add(lastRing + s);
                    triangles.Add(topCenter);
                    triangles.Add(lastRing + s + 1);
                }

                mesh = new Mesh { name = key };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            private static Mesh BuildFoliageClusterMesh(int seed)
            {
                string key = $"FoliageCluster_{seed}";
                string path = $"{MeshPath}/{key}.asset";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh != null)
                    return mesh;

                const int latSegs = 8;
                const int lonSegs = 12;
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                float p1 = seed * 2.13f;
                float p2 = seed * 4.07f;

                for (int lat = 0; lat <= latSegs; lat++)
                {
                    float v = lat / (float)latSegs;
                    float phi = v * Mathf.PI;
                    float sinP = Mathf.Sin(phi);
                    float cosP = Mathf.Cos(phi);

                    for (int lon = 0; lon <= lonSegs; lon++)
                    {
                        float u = lon / (float)lonSegs;
                        float theta = u * Tau;
                        float nx = sinP * Mathf.Cos(theta);
                        float ny = cosP;
                        float nz = sinP * Mathf.Sin(theta);

                        float lobe =
                            0.84f
                            + 0.16f * Mathf.Sin(theta * 3f + phi * 2f + p1)
                            + 0.12f * Mathf.Cos(theta * 4f - phi * 3f + p2)
                            + 0.08f * Mathf.Sin(phi * 5f + p1 * 0.5f);
                        float flattenY = ny < 0f ? 0.68f : 0.92f;

                        vertices.Add(new Vector3(nx * lobe * 0.55f, ny * lobe * flattenY * 0.52f, nz * lobe * 0.55f));
                        uv.Add(new Vector2(u, v));
                    }
                }

                int stride = lonSegs + 1;
                for (int lat = 0; lat < latSegs; lat++)
                {
                    for (int lon = 0; lon < lonSegs; lon++)
                    {
                        int a = lat * stride + lon;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
                }

                mesh = new Mesh { name = key };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            private static Transform MeshNode(string name, Transform parent, Vector3 p,
                Vector3 scale, Mesh mesh, Material mat)
            {
                Transform t = Group(name, parent, p);
                t.localScale = scale;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                return t;
            }

            private void BuildGardens(Transform parent)
            {
                Transform garden = Group("Seasonal Gardens", parent, Vector3.zero);
                Mesh[] clusters =
                {
                    BuildFoliageClusterMesh(0),
                    BuildFoliageClusterMesh(1),
                    BuildFoliageClusterMesh(2)
                };
                for (int i = 0; i < 15; i++)
                {
                    float a = 25f + i * 22f;
                    if (Mathf.Abs(Mathf.DeltaAngle(a, 80f)) < 22f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 260f)) < 24f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 13f ||
                        Mathf.Abs(Mathf.DeltaAngle(a, 320f)) < 15f) continue;

                    Vector3 p = Radial(a, Range(12.15f, 13.42f));
                    Transform tree = Group("Sculpted Garden Tree", garden, p);
                    tree.localRotation = Quaternion.Euler(0, Range(0, 360), 0);
                    float h = Range(3.3f, 4.85f);
                    Material leaves = i % 2 == 0 ? cherry : crimson;
                    Vector3 bend = V(Range(-.53f, .53f), h * .57f, .19f);
                    Vector3 crown = V(.26f, h, -.16f);
                    Rod("Curved Trunk", tree, V(0, -.1f, 0), bend, .22f, wood);
                    Rod("Upper Trunk", tree, bend, crown, .145f, wood);
                    Disc("Root Collar", tree, V(0, .12f, 0), .35f, .24f, wood);
                    Barrier("Trunk Collision", tree, V(0, 1f, 0), V(.44f, 2f, .44f));

                    for (int j = 0; j < 7; j++)
                    {
                        Vector3 branch = crown + Radial(j * 51.43f, Range(.64f, 1.64f), Range(-.65f, .51f));
                        Rod("Branch", tree, bend, branch, Range(.045f, .085f), wood);
                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 offset = V(Range(-.52f, .52f), Range(-.28f, .46f), Range(-.52f, .52f));
                            Mesh clusterMesh = clusters[(i + j + k) % clusters.Length];
                            Transform puff = MeshNode("Blossom Cluster", tree, branch + offset,
                                V(Range(.72f, 1.45f), Range(.48f, .95f), Range(.72f, 1.45f)),
                                clusterMesh, leaves);
                            puff.localRotation = Quaternion.Euler(Range(-14f, 14f), Range(0f, 360f), Range(-14f, 14f));
                        }
                    }
                    for (int j = 0; j < 12; j++)
                    {
                        Vector3 leaf = Radial(Range(0, 360), Range(.45f, 2.1f), .024f);
                        Orb("Fallen Petal", tree, leaf, V(.11f, .024f, .17f), leaves);
                    }
                }
            }

            private void BuildCoast()
            {
                Transform t = Group("Sapphire Coast", root, Vector3.zero);
                Shape(PrimitiveType.Plane, "Open Ocean", t, V(0, -2.6f, 0), V(140, 1, 140), water);
                for (int i = 0; i < 40; i++)
                {
                    float a = i * 9f;
                    float h = Range(2.9f, 5.3f);
                    Vector3 p = Radial(a, Range(13.4f, 15.1f), -h * .5f - .38f);
                    Transform rock = Orb("Coastal Outcrop", t, p,
                        V(Range(3.25f, 5.4f), h, Range(3.4f, 5.8f)), slate);
                    rock.localRotation = Quaternion.Euler(Range(-12, 12), a, Range(-16, 16));
                }

                Mesh[] peaks =
                {
                    BuildRidgedPeakMesh(0),
                    BuildRidgedPeakMesh(1),
                    BuildRidgedPeakMesh(2),
                    BuildRidgedPeakMesh(3)
                };
                for (int i = 0; i < 20; i++)
                {
                    float a = i * 18f + Range(-5f, 5f);
                    float distance = Range(92f, 168f);
                    float h = Range(18f, 36f);
                    float width = Range(38f, 68f);
                    Transform peak = Group("Misty Headland", t, Radial(a, distance, -6.5f));
                    Transform mainRock = MeshNode("Primary Peak", peak, Vector3.zero,
                        V(width, h, width * Range(.68f, 1.15f)), peaks[i % peaks.Length], mist);
                    mainRock.localRotation = Quaternion.Euler(Range(-3f, 3f), a + Range(-35f, 35f), Range(-3f, 3f));

                    if (i % 2 == 0)
                    {
                        float shoulderW = width * Range(.58f, .86f);
                        float shoulderH = h * Range(.52f, .78f);
                        Transform shoulder = MeshNode("Shoulder Ridge", peak,
                            V(Range(-width * .42f, width * .42f), -0.5f, Range(-width * .30f, width * .30f)),
                            V(shoulderW, shoulderH, shoulderW * Range(.75f, 1.2f)),
                            peaks[(i + 1) % peaks.Length], mist);
                        shoulder.localRotation = Quaternion.Euler(Range(-4f, 4f), a + Range(-70f, 70f), Range(-4f, 4f));
                    }
                }
            }

            private Transform BuildShowcase()
            {
                Transform t = Group("ShowcasePedestal", root, V(0, 20, -40));
                Disc("Obsidian Studio Disc", t, V(0, -.24f, 0), 4.4f, .48f, obsidian, true);
                Ring("Sapphire Halo", t, V(0, .012f, 0), 2.66f, 2.75f, .024f, sapphire);
                Ring("Brass Perimeter", t, V(0, .01f, 0), 4.1f, 4.26f, .02f, brass);
                Arch("Studio Astrolabe", t, V(0, 1.28f, 2.4f), 3.04f, .14f, brass, 252f);
                Arch("Studio Inner Halo", t, V(0, 1.28f, 2.37f), 2.76f, .046f, sapphire, 244f);
                Orb("Obsidian Backdrop", t, V(0, 2.4f, 4.32f), V(13f, 10f, .45f), obsidian);
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 p = V(s * 2.54f, 0, 1.45f);
                    Disc("Studio Lamp Stand", t, p + Vector3.up * .87f, .064f, 1.74f, brass);
                    Orb("Studio Lamp Globe", t, p + Vector3.up * 1.87f, Vector3.one * .32f, amber);
                    Lamp("Warm Rim Light", t, p + Vector3.up * 2.14f,
                        new Color(1f, .65f, .37f), 5.5f, 7f, false);
                }
                Lamp("Studio Key", t, V(-1.65f, 3.4f, -2.6f),
                    new Color(1f, .89f, .77f), 6.2f, 8f, false);
                Lamp("Studio Fill", t, V(2.2f, 2.2f, -1.6f),
                    new Color(.37f, .73f, 1f), 3.5f, 6f, false);
                return t;
            }

            private void ImportCoast()
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(CoastalPath);
                if (asset == null) return;

                var instance = PrefabUtility.InstantiatePrefab(asset, root) as GameObject;
                if (instance == null) return;

                instance.name = "Distant Coastal Formation";
                Transform t = instance.transform;
                t.localPosition = Vector3.zero;
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                    return;
                }

                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                float extent = Mathf.Max(bounds.size.x, bounds.size.z);
                if (extent > .001f) t.localScale *= 32f / extent;

                bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                t.position += V(42f - bounds.center.x, -3.15f - bounds.min.y, 34f - bounds.center.z);
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }

            private Light BuildSun()
            {
                Transform t = Group("Autumn Sun", root, V(0, 24f, 0));
                t.localRotation = Quaternion.Euler(38f, -34f, 0);
                Light sun = t.gameObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, .866f, .704f);
                sun.intensity = 1.65f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .82f;
                sun.shadowBias = .035f;
                sun.shadowNormalBias = .25f;
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.53f, .68f, .84f);
                RenderSettings.ambientEquatorColor = new Color(.59f, .59f, .58f);
                RenderSettings.ambientGroundColor = new Color(.28f, .25f, .29f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(.65f, .78f, .87f);
                RenderSettings.fogDensity = .0095f;
                return sun;
            }

            private Volume BuildVolume()
            {
                const string path = MaterialsPath + "/SanctuaryAtmosphere.asset";
                VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    profile.name = "Sanctuary Atmosphere";
                    AssetDatabase.CreateAsset(profile, path);

                    Bloom bloom = profile.Add<Bloom>(false);
                    bloom.intensity.Override(.42f);
                    bloom.threshold.Override(1.08f);
                    bloom.scatter.Override(.64f);
                    AssetDatabase.AddObjectToAsset(bloom, profile);

                    Tonemapping tone = profile.Add<Tonemapping>(false);
                    tone.mode.Override(TonemappingMode.ACES);
                    AssetDatabase.AddObjectToAsset(tone, profile);

                    ColorAdjustments color = profile.Add<ColorAdjustments>(false);
                    color.postExposure.Override(.12f);
                    color.contrast.Override(8f);
                    color.saturation.Override(9f);
                    AssetDatabase.AddObjectToAsset(color, profile);

                    Vignette vignette = profile.Add<Vignette>(false);
                    vignette.intensity.Override(.15f);
                    vignette.smoothness.Override(.38f);
                    AssetDatabase.AddObjectToAsset(vignette, profile);
                    EditorUtility.SetDirty(profile);
                }

                Volume volume = Group("Global Atmosphere", root, Vector3.zero)
                    .gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 0f;
                volume.weight = 1f;
                volume.sharedProfile = profile;
                return volume;
            }

            private static SanctuaryLandmark[] CreateLandmarks()
            {
                return new[]
                {
                    new SanctuaryLandmark(0, "plaza", "Moonwater Plaza", "Quảng trường Nguyệt Thủy",
                        V(0, 0, -2.5f), 0f),
                    new SanctuaryLandmark(1, "rift", "Rift Gate", "Cổng Khe Nứt",
                        V(0, 3.2f, 14.5f), 0f),
                    new SanctuaryLandmark(2, "spire", "Observatory Spire", "Tháp Quan Tinh",
                        V(-9.5f, 2.5f, 12f), 325f),
                    new SanctuaryLandmark(3, "garden", "Autumn Garden", "Vườn Thu",
                        V(10.5f, 0, -7.5f), 315f),
                    new SanctuaryLandmark(4, "pavilion", "Lotus Pavilion", "Lầu Hoa Sen",
                        V(-11.5f, 0, -2f), 245f),
                    new SanctuaryLandmark(5, "forge", "Ember Forge", "Lò Rèn Hồng",
                        V(-10.5f, 0, 5.5f), 295f),
                    new SanctuaryLandmark(6, "cafe", "Cliffside Café", "Quán Cà Phê Ven Vách Đá",
                        V(11.5f, 0, 2.5f), 90f),
                    new SanctuaryLandmark(7, "pergola", "Blossom Pergola", "Giàn Hoa Anh Đào",
                        V(8.5f, 0, 8.5f), 45f)
                };
            }
        }
    }
}
