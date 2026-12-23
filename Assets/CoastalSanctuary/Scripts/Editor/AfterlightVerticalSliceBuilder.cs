using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using CoastalSanctuary.Runtime;

namespace CoastalSanctuary.Editor
{
    /// <summary>
    /// Builds the v16 Afterlight ('Piscine des Ormes' inspired) Grand Coastal Sanctuary:
    ///   - Complete French Art-Deco vaulted bronze-and-glass skylight hall + 3-spout fountain + warm East Café arcade + 48x44m terrace
    ///   - Wide 260m panoramic coastal bay (cliff headlands, stone viaducts, layered Mediterranean mountain amphitheater)
    ///   - Populated outer landmarks (NW Observatory spire, North Rift gate, East coastal town/gardens, harbor quay & astral crown)
    ///   - Balanced golden-hour HDRP lighting (zero whiteout, cool cobalt shadows vs warm 2700K lanterns, subtle diagonal sun shafts)
    ///   - Crystal-clear pool PlanarMirrorReflection + OnEnable HDRP PlanarReflectionProbe + Medium SSR (zero 4fps stutter!)
    /// </summary>
    public static class AfterlightVerticalSliceBuilder
    {
        private const string Base = "Assets/CoastalSanctuary/Art/AfterlightSlice";
        private const string MatDir = "Assets/CoastalSanctuary/Materials/AfterlightSlice";
        private const string HallPath = Base + "/Architecture/AfterlightSanctuaryHall.glb";
        private const string BayPath = Base + "/Architecture/AfterlightCoastalBay.glb";
        private const string HdriPath = Base + "/HDRI/belfast_sunset_puresky_2k.exr";
        private const string TexDir = Base + "/Textures";
        private const string ModelsDir = Base + "/Models";
        private const string OldPhModelsDir = "Assets/CoastalSanctuary/Art/PolyHaven/Models";
        private const string OrigWorldDir = "Assets/CoastalSanctuary/Art/Environment/OriginalWorld";
        private const string ColabDir = "Assets/CoastalSanctuary/Art/ColabA100";
        private const string VolumeProfilePath = "Assets/CoastalSanctuary/Settings/AfterlightSliceVolume.asset";

        public static SanctuaryWorldBuilder.WorldRefs Build(Material waterMaterial)
        {
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var rootGo = new GameObject("AfterlightSanctuarySlice");
            var root = rootGo.transform;

            // 1. Import HDRI & Cohesive Architectural PBR Materials
            var hdri = ImportHdri(HdriPath);
            var matLimestone = MakeArchLitMat("AL_Limestone", "marble_01", new Color(0.95f, 0.90f, 0.82f), 0f, 0.36f, 1.0f);
            var matSlate = MakeArchLitMat("AL_SlatePaving", "patterned_slate_tiles", new Color(1.12f, 1.18f, 1.28f), 0f, 0.70f, 1.25f, 0.16f, 0.88f);
            var matPoolTile = MakeArchLitMat("AL_PoolTile", "blue_floor_tiles_01", new Color(0.70f, 0.94f, 1.0f), 0f, 0.78f, 1.0f);
            var matPlaster = MakeArchLitMat("AL_WeatheredPlaster", "grey_plaster_02", new Color(0.96f, 0.93f, 0.88f), 0f, 0.24f, 0.90f);
            var matCliff = MakeArchLitMat("AL_CoastalCliff", "grey_plaster_02", new Color(0.56f, 0.49f, 0.42f), 0f, 0.16f, 1.45f);
            var matMountain = MakeSimpleHdrpMat("AL_DistantMountain", new Color(0.28f, 0.34f, 0.44f), 0f, 0.08f);
            var matWalnut = MakeSimpleHdrpMat("AL_WalnutWood", new Color(0.30f, 0.18f, 0.10f), 0f, 0.52f);
            var matBronze = MakeSimpleHdrpMat("AL_AgedBronze", new Color(0.18f, 0.14f, 0.10f), 0.88f, 0.60f);

            var matWarmAmber = MakeSimpleHdrpMat("AL_WarmAmber", new Color(1.0f, 0.74f, 0.40f), 0f, 0.28f);
            matWarmAmber.EnableKeyword("_EMISSIVE_COLOR_MAP");
            if (matWarmAmber.HasProperty("_EmissiveColor"))
                matWarmAmber.SetColor("_EmissiveColor", new Color(1.0f, 0.66f, 0.28f) * 1.55f);
            if (matWarmAmber.HasProperty("_UseEmissiveIntensity"))
                matWarmAmber.SetFloat("_UseEmissiveIntensity", 1f);
            if (matWarmAmber.HasProperty("_EmissiveIntensity"))
                matWarmAmber.SetFloat("_EmissiveIntensity", 1.55f);
            HDMaterial.ValidateMaterial(matWarmAmber);
            EditorUtility.SetDirty(matWarmAmber);

            var glassShader = Shader.Find("CoastalSanctuary/SanctuaryWorldGlass") ?? Shader.Find("HDRP/Lit");
            var matGlass = EnsureMat("AL_ClearGlass", glassShader);
            if (matGlass.HasProperty("_BaseColor"))
                matGlass.SetColor("_BaseColor", new Color(0.76f, 0.90f, 0.96f, 0.08f));
            if (matGlass.HasProperty("_RimColor"))
                matGlass.SetColor("_RimColor", new Color(1.0f, 0.86f, 0.68f, 1.0f));
            EditorUtility.SetDirty(matGlass);

            // 2. Instantiate Grand Afterlight Hall (watertight barrel vault, café arcade, 48x44m terrace)
            EnableLightmapUVs(HallPath);
            var hallAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HallPath);
            if (!hallAsset)
                throw new FileNotFoundException("Missing AfterlightSanctuaryHall.glb", HallPath);

            var hall = (GameObject)PrefabUtility.InstantiatePrefab(hallAsset, root);
            hall.name = "AfterlightSanctuaryHall";
            hall.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            foreach (var r in hall.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool isGlass = n.Contains("Glass");
                if (n.Contains("Limestone")) r.sharedMaterial = matLimestone;
                else if (n.Contains("SlatePaving")) r.sharedMaterial = matSlate;
                else if (n.Contains("PoolTile")) r.sharedMaterial = matPoolTile;
                else if (n.Contains("WeatheredPlaster")) r.sharedMaterial = matPlaster;
                else if (n.Contains("AgedBronze")) r.sharedMaterial = matBronze;
                else if (n.Contains("WarmAmber")) r.sharedMaterial = matWarmAmber;
                else if (n.Contains("WalnutWood")) r.sharedMaterial = matWalnut;
                else if (isGlass) r.sharedMaterial = matGlass;

                r.shadowCastingMode = isGlass || n.Contains("WarmAmber") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = !isGlass && !n.Contains("WarmAmber");

                if (!isGlass)
                {
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                        StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
                    var mc = r.gameObject.GetComponent<MeshCollider>();
                    if (!mc) mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.convex = false;
                }
            }

            // 3. Instantiate Wide 260m Mediterranean Coastal Bay + GROUNDED Landmarks (NW Observatory, N Lighthouse, E Villas & Campanile!)
            var bayAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BayPath);
            if (bayAsset)
            {
                var bay = (GameObject)PrefabUtility.InstantiatePrefab(bayAsset, root);
                bay.name = "AfterlightCoastalBay";
                bay.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var r in bay.GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.name;
                    if (rn.Contains("Cliff")) r.sharedMaterial = matCliff;
                    else if (rn.Contains("Mountain")) r.sharedMaterial = matMountain;
                    else if (rn.Contains("Limestone") || rn.Contains("Viaduct")) r.sharedMaterial = matLimestone;
                    else if (rn.Contains("Plaster")) r.sharedMaterial = matPlaster;
                    else if (rn.Contains("AgedBronze")) r.sharedMaterial = matBronze;
                    else if (rn.Contains("WarmAmber")) r.sharedMaterial = matWarmAmber;
                    r.shadowCastingMode = rn.Contains("WarmAmber") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = !rn.Contains("WarmAmber");
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ReflectionProbeStatic);
                }
            }

            // 5. Sunken Reflecting Pool Water (real PlanarMirrorReflection + translucent turquoise tile basin)
            var poolGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            poolGo.name = "AfterlightReflectingPool";
            poolGo.transform.SetParent(root, false);
            poolGo.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            poolGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            poolGo.transform.localScale = new Vector3(13.6f, 9.6f, 1f);
            UnityEngine.Object.DestroyImmediate(poolGo.GetComponent<Collider>());

            var poolShader = Shader.Find("CoastalSanctuary/MirrorPool") ?? Shader.Find("HDRP/Lit");
            var poolMat = EnsureMat("AL_ReflectingPool", poolShader);
            if (poolMat.HasProperty("_ShallowColor"))
                poolMat.SetColor("_ShallowColor", new Color(0.09f, 0.48f, 0.54f, 1f));
            if (poolMat.HasProperty("_DeepColor"))
                poolMat.SetColor("_DeepColor", new Color(0.02f, 0.14f, 0.25f, 1f));
            if (poolMat.HasProperty("_PoolHorizonTint"))
                poolMat.SetColor("_PoolHorizonTint", new Color(1.0f, 0.72f, 0.44f, 1f));
            if (poolMat.HasProperty("_Distortion"))
                poolMat.SetFloat("_Distortion", 0.010f);
            var coastNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CoastalSanctuary/Art/Environment/PBR/coastal_cliff_normal.png");
            if (coastNorm && poolMat.HasProperty("_CoastNormal"))
                poolMat.SetTexture("_CoastNormal", coastNorm);
            EditorUtility.SetDirty(poolMat);

            var poolMr = poolGo.GetComponent<MeshRenderer>();
            poolMr.sharedMaterial = poolMat;
            poolMr.shadowCastingMode = ShadowCastingMode.Off;
            poolMr.receiveShadows = false;
            var mirror = poolGo.AddComponent<PlanarMirrorReflection>();
            mirror.TargetRenderer = poolMr;
            mirror.TextureResolution = 768;

            // 6. Wide Open Coastal Sea Horizon (320m+ radius)
            var oceanGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            oceanGo.name = "AfterlightCoastalSea";
            oceanGo.transform.SetParent(root, false);
            oceanGo.transform.localPosition = new Vector3(0f, -1.65f, 0f);
            oceanGo.transform.localScale = new Vector3(110f, 1f, 110f);
            UnityEngine.Object.DestroyImmediate(oceanGo.GetComponent<Collider>());
            var oceanMr = oceanGo.GetComponent<MeshRenderer>();
            oceanMr.sharedMaterial = waterMaterial;
            oceanMr.shadowCastingMode = ShadowCastingMode.Off;
            oceanMr.receiveShadows = false;

            // 7. Rich Foreground Props, Café Life, Planters, Pines & Warm Brass Lanterns (zero empty spaces!)
            var propsRoot = new GameObject("PolyHavenProps").transform;
            propsRoot.SetParent(root, false);

            // East Café Arcade & South Terrace seating
            PlaceProp(propsRoot, ModelsDir + "/al_outdoor_table_chair_set_01.glb", "CafeSet_1", new Vector3(9.4f, 0f, 4.4f), 0.78f, -18f);
            PlaceProp(propsRoot, ModelsDir + "/al_outdoor_table_chair_set_01.glb", "CafeSet_2", new Vector3(9.4f, 0f, -4.4f), 0.78f, 14f);
            PlaceProp(propsRoot, ModelsDir + "/al_outdoor_table_chair_set_01.glb", "TerraceCafe_1", new Vector3(17.5f, -0.18f, 6.2f), 0.78f, -24f);
            PlaceProp(propsRoot, ModelsDir + "/al_outdoor_table_chair_set_01.glb", "TerraceCafe_2", new Vector3(17.5f, -0.18f, -2.8f), 0.78f, 32f);
            PlaceProp(propsRoot, OldPhModelsDir + "/ph_cafe_table.glb", "CafeTable_Main", new Vector3(8.9f, 0f, 0.2f), 0.75f, 0f);
            PlaceProp(propsRoot, OldPhModelsDir + "/ph_cafe_chair.glb", "CafeChair_A", new Vector3(8.0f, 0f, 0.4f), 0.90f, 86f);
            PlaceProp(propsRoot, OldPhModelsDir + "/ph_cafe_chair.glb", "CafeChair_B", new Vector3(9.8f, 0f, -0.1f), 0.90f, -92f);
            PlaceProp(propsRoot, ModelsDir + "/al_standing_chalkboard_01.glb", "CafeMenuBoard_1", new Vector3(8.5f, 0f, -7.2f), 1.32f, -35f);
            PlaceProp(propsRoot, ModelsDir + "/al_standing_chalkboard_01.glb", "CafeMenuBoard_2", new Vector3(16.0f, -0.18f, 13.5f), 1.32f, 25f);

            // Colonnade & Terrace benches
            PlaceProp(propsRoot, ModelsDir + "/al_painted_wooden_bench.glb", "ColonnadeBench_W1", new Vector3(-9.5f, 0f, -2.8f), 0.88f, 90f);
            PlaceProp(propsRoot, ModelsDir + "/al_painted_wooden_bench.glb", "ColonnadeBench_W2", new Vector3(-9.5f, 0f, 3.2f), 0.88f, 90f);
            PlaceProp(propsRoot, ModelsDir + "/al_painted_wooden_bench.glb", "TerraceBench_W", new Vector3(-17.8f, -0.18f, 0.0f), 0.88f, -90f);
            PlaceProp(propsRoot, ModelsDir + "/al_painted_wooden_bench.glb", "TerraceBench_N", new Vector3(-4.2f, -0.18f, -16.8f), 0.88f, 0f);

            // Lush botanicals seated on raised carved limestone planters + café corners
            Vector3[] planterSpots =
            {
                new Vector3(-10.2f, 0.74f, 9.0f),
                new Vector3(8.2f, 0.74f, 9.0f),
                new Vector3(-10.2f, 0.74f, -8.8f),
                new Vector3(8.2f, 0.74f, -8.8f),
                new Vector3(-16.8f, 0.74f, 16.5f),
                new Vector3(16.8f, 0.74f, 16.5f),
                new Vector3(-18.5f, 0.74f, -4.0f),
                new Vector3(18.5f, 0.74f, -4.0f),
            };
            for (int i = 0; i < planterSpots.Length; i++)
            {
                bool useFern = (i % 2 == 0);
                PlaceProp(propsRoot,
                    useFern ? ModelsDir + "/al_fern_02.glb" : OldPhModelsDir + "/ph_potted_plant.glb",
                    "PlanterFlora_" + i, planterSpots[i], useFern ? 0.96f : 1.55f, i * 42f);
            }
            PlaceProp(propsRoot, ModelsDir + "/al_fern_02.glb", "Fern_PoolSE", new Vector3(8.4f, 0f, 6.2f), 0.85f, -45f);
            PlaceProp(propsRoot, ModelsDir + "/al_fern_02.glb", "Fern_PoolSW", new Vector3(-8.4f, 0f, 6.2f), 0.85f, 35f);
            PlaceProp(propsRoot, OldPhModelsDir + "/ph_potted_plant.glb", "Planter_ArcadeN", new Vector3(10.8f, 0f, -7.8f), 1.48f, 35f);
            PlaceProp(propsRoot, OldPhModelsDir + "/ph_potted_plant.glb", "Planter_ArcadeS", new Vector3(10.8f, 0f, 7.6f), 1.45f, -18f);

            // Showcase sculptures & sanctuary props on clean exterior plinths
            PlaceProp(propsRoot, ColabDir + "/harbor_angel_statue_a100.glb", "HarborStatue_N", new Vector3(-16.8f, -0.18f, -15.5f), 3.4f, 135f);
            PlaceProp(propsRoot, ColabDir + "/sanctuary_treasure_chest_a100.glb", "SanctuaryChest_W", new Vector3(-17.8f, -0.18f, 8.2f), 0.92f, 90f);
            PlaceProp(propsRoot, ColabDir + "/coastal_stone_lantern_a100.glb", "StoneLantern_SE", new Vector3(6.5f, -0.18f, 17.5f), 1.8f, 0f);
            PlaceProp(propsRoot, ColabDir + "/coastal_stone_lantern_a100.glb", "StoneLantern_SW", new Vector3(-6.5f, -0.18f, 17.5f), 1.8f, 0f);
            PlaceProp(propsRoot, ColabDir + "/coastal_stone_lantern_a100.glb", "StoneLantern_NE", new Vector3(15.0f, -0.18f, -18.5f), 1.8f, 0f);
            PlaceProp(propsRoot, ColabDir + "/coastal_stone_lantern_a100.glb", "StoneLantern_NW", new Vector3(-15.0f, -0.18f, -18.5f), 1.8f, 0f);

            // 16 Coastal Mediterranean Pines across the surrounding cliff headlands (strictly outside hall!)
            Vector3[] firSpots =
            {
                new Vector3(-42f, 4.9f, -44f), new Vector3(-64f, 5.2f, -48f), new Vector3(-52f, 5.0f, -68f),
                new Vector3(-68f, 4.6f, -64f), new Vector3(-38f, 4.2f, -60f),
                new Vector3(-6f, 2.8f, -72f),  new Vector3(18f, 2.6f, -74f),  new Vector3(10f, 2.9f, -90f),
                new Vector3(48f, 2.1f, -24f),  new Vector3(54f, 2.2f, 4f),    new Vector3(68f, 2.1f, -2f),
                new Vector3(74f, 2.0f, -26f),  new Vector3(62f, 6.2f, -48f),  new Vector3(84f, 6.2f, -52f),
                new Vector3(-60f, 3.6f, 8f),   new Vector3(-72f, 3.6f, -6f),
            };
            for (int i = 0; i < firSpots.Length; i++)
                PlaceProp(propsRoot, OldPhModelsDir + "/ph_coastal_fir.glb", "CoastFir_" + i, firSpots[i], 8.2f + (i % 4) * 1.4f, i * 47f);

            // 12 Glowing Brass Lanterns (warm 2700K amber pools against cool cobalt twilight shadows!)
            Vector3[] lanternPositions =
            {
                new Vector3(9.4f, 3.15f, -5.6f), new Vector3(9.4f, 3.15f, 0.0f), new Vector3(9.4f, 3.15f, 5.6f),
                new Vector3(-11.2f, 3.25f, -5.6f), new Vector3(-11.2f, 3.25f, 0.0f), new Vector3(-11.2f, 3.25f, 5.6f),
                new Vector3(-5.6f, 3.45f, -9.8f), new Vector3(5.6f, 3.45f, -9.8f),
                new Vector3(-15.0f, 1.95f, 22.8f), new Vector3(15.0f, 1.95f, 22.8f),
                new Vector3(-15.0f, 1.95f, -19.2f), new Vector3(15.0f, 1.95f, -19.2f),
            };
            var lanternLights = new List<Light>();
            for (int i = 0; i < lanternPositions.Length; i++)
            {
                Vector3 lp = lanternPositions[i];
                PlaceProp(propsRoot, ModelsDir + "/al_Lantern_01.glb", "BrassLantern_" + i, lp - Vector3.up * 0.42f, 0.56f, i * 35f);
                var lightGo = new GameObject("LanternLight_" + i);
                lightGo.transform.SetParent(root, false);
                lightGo.transform.position = lp - Vector3.up * 0.08f;
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.68f, 0.32f);
                l.range = i < 3 ? 12.5f : 9.5f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                var hd = lightGo.AddComponent<HDAdditionalLightData>();
                l.lightUnit = LightUnit.Lumen;
                l.intensity = LightUnitUtils.LumenToCandela(i < 3 ? 1650f : 950f, LightUnitUtils.SphereSolidAngle);
                hd.affectsVolumetric = false;
                lanternLights.Add(l);
            }

            // Warm subtle bounce inside East Café arcade + cool cobalt sky bounce in hall shadows
            AddBounceLight(root, "CafeAlcoveBounceLight", new Vector3(9.8f, 2.8f, 0f), new Color(1.0f, 0.68f, 0.34f), 16f, 3400f);
            AddBounceLight(root, "SkyCourtyardBounceFill", new Vector3(-2.0f, 7.6f, 0f), new Color(0.42f, 0.58f, 0.86f), 34f, 4000f);

            // 8. Golden-Hour Afterlight Directional Sun (diagonal mullions -> crisp sunbars across wet slate & pool!)
            var sunGo = new GameObject("Afterlight Golden Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(19f, 122f, 0f);
            var sunHd = sunGo.AddHDLight(LightType.Directional);
            var sun = sunGo.GetComponent<Light>();
            sun.lightUnit = LightUnit.Lux;
            sun.color = new Color(1.0f, 0.76f, 0.48f);
            sun.intensity = 25000f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.94f;
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.2f;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sunHd.SetShadowResolutionOverride(true);
            sunHd.SetShadowResolution(2048);
            sunHd.useContactShadow.useOverride = true;
            sunHd.useContactShadow.@override = true;
            sunHd.affectsVolumetric = true;
            sunHd.volumetricDimmer = 1.35f;
            RenderSettings.sun = sun;

            // 9. Global HDRP Volume — Balanced Afterlight Golden-Hour vs Cool Cobalt Contrast (ZERO whiteout!)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            profile.components.Clear();

            var env = profile.Add<VisualEnvironment>(true);
            env.skyType.Override((int)SkyType.HDRI);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);

            var hdriSky = profile.Add<HDRISky>(true);
            if (hdri) hdriSky.hdriSky.Override(hdri);
            hdriSky.rotation.Override(138f);
            hdriSky.exposure.Override(0.72f);
            hdriSky.enableBackplate.Override(false);

            var exposure = profile.Add<Exposure>(true);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(11.40f);

            var fog = profile.Add<Fog>(true);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.colorMode.Override(FogColorMode.SkyColor);
            fog.meanFreePath.Override(340f);
            fog.baseHeight.Override(-1f);
            fog.maximumHeight.Override(58f);
            fog.anisotropy.Override(0.78f);
            fog.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);

            var ssr = profile.Add<ScreenSpaceReflection>(true);
            ssr.enabled.Override(true);
            ssr.tracing.Override(RayCastingMode.RayMarching);
            ssr.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);

            var ao = profile.Add<ScreenSpaceAmbientOcclusion>(true);
            ao.rayTracing.Override(false);
            ao.intensity.Override(1.25f);
            ao.directLightingStrength.Override(0.40f);
            ao.radius.Override(0.52f);
            ao.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);

            var contact = profile.Add<ContactShadows>(true);
            contact.enable.Override(true);
            contact.length.Override(0.16f);
            contact.opacity.Override(0.78f);
            contact.maxDistance.Override(32f);
            contact.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.22f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(1.0f, 0.87f, 0.70f));
            bloom.quality.Override((int)ScalableSettingLevelParameter.Level.Low);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.38f, 0.50f, 0.76f));
            split.highlights.Override(new Color(1.0f, 0.89f, 0.72f));
            split.balance.Override(-10f);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.10f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.20f);
            vignette.smoothness.Override(0.50f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.0f);
            color.contrast.Override(16f);
            color.saturation.Override(12f);

            EditorUtility.SetDirty(profile);
            var volGo = new GameObject("Afterlight Global Volume");
            volGo.transform.SetParent(root, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;

            // Subtle crisp diagonal sun shafts (meanFreePath=105f prevents whiteout wash!)
            var shaftFogGo = new GameObject("HallSunShaftVolumetricFog");
            shaftFogGo.transform.SetParent(root, false);
            shaftFogGo.transform.position = new Vector3(-2.0f, 4.6f, 0f);
            var localFog = shaftFogGo.AddComponent<LocalVolumetricFog>();
            localFog.parameters.size = new Vector3(26f, 9.6f, 22f);
            localFog.parameters.meanFreePath = 105f;
            localFog.parameters.albedo = new Color(1.0f, 0.89f, 0.74f);
            localFog.parameters.positiveFade = new Vector3(0.28f, 0.25f, 0.28f);
            localFog.parameters.negativeFade = new Vector3(0.28f, 0.25f, 0.28f);

            // LightProbeGroup for crisp dynamic lighting on Roxie_AAA & Boss 2204
            var lpgGo = new GameObject("HallLightProbes");
            lpgGo.transform.SetParent(root, false);
            var lpg = lpgGo.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            for (int ix = -2; ix <= 2; ix++)
                for (int iy = 0; iy < 3; iy++)
                    for (int iz = -2; iz <= 2; iz++)
                        positions.Add(new Vector3(ix * 5.2f, 0.45f + iy * 2.2f, iz * 4.5f));
            lpg.probePositions = positions.ToArray();

            // Box-Projected HDR ReflectionProbe inside the hall (bakes once OnEnable — zero 4fps lag!)
            var probeGo = new GameObject("HallHDRReflectionProbe");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.position = new Vector3(0f, 3.8f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.resolution = 256;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = new Vector3(32f, 14f, 28f);
            var hdProbe = probeGo.AddComponent<HDAdditionalReflectionData>();
            hdProbe.mode = ProbeSettings.Mode.Realtime;
            hdProbe.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            hdProbe.influenceVolume.boxSize = probe.size;

            // Dedicated HDRP PlanarReflectionProbe on the reflecting pool surface (bakes once OnEnable — crisp reflections, zero 4fps lag!)
            var planarGo = new GameObject("PoolPlanarReflection");
            planarGo.transform.SetParent(root, false);
            planarGo.transform.position = new Vector3(0f, -0.18f, 0f);
            var planarProbe = planarGo.AddComponent<PlanarReflectionProbe>();
            planarProbe.mode = ProbeSettings.Mode.Realtime;
            planarProbe.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            planarProbe.influenceVolume.boxSize = new Vector3(18f, 8f, 14f);
            planarProbe.settingsRaw.cameraSettings.bufferClearing.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;

            // 10. Hero Spawn, Showcase Pedestal, Sit Anchors & WeatherManager
            var spawn = new GameObject("HeroSpawn").transform;
            spawn.SetParent(root, false);
            spawn.position = new Vector3(-2.1f, 0.02f, 6.8f);
            spawn.rotation = Quaternion.Euler(0f, 180f, 0f);

            var pedestal = new GameObject("ShowcasePedestal").transform;
            pedestal.SetParent(root, false);
            pedestal.position = new Vector3(0f, 0f, -6.2f);

            var sit = new GameObject("SitAnchor_Colonnade").transform;
            sit.SetParent(root, false);
            sit.position = new Vector3(-9.1f, 0f, -2.8f);
            sit.rotation = Quaternion.Euler(0f, 90f, 0f);

            var weatherGo = new GameObject("SanctuaryWeather");
            weatherGo.transform.SetParent(root, false);
            var weather = weatherGo.AddComponent<SanctuaryWeatherManager>();
            weather.SunLight = sun;
            weather.GlobalVolume = vol;
            weather.WaterMaterials = new[] { waterMaterial };
            weather.Lanterns = lanternLights.ToArray();
            weather.Landmarks = new[]
            {
                new SanctuaryLandmark(0, "pool", "Reflecting Pool", "Hồ Gương", new Vector3(0f, 0.05f, 6.4f), 180f),
                new SanctuaryLandmark(1, "cafe", "Coastal Café", "Quán Café", new Vector3(7.4f, 0.05f, 0.0f), -90f),
                new SanctuaryLandmark(2, "colonnade", "Arched Colonnade", "Hành Lang Vòm", new Vector3(-9.2f, 0.05f, 0.0f), 90f),
                new SanctuaryLandmark(3, "terrace", "Sea Terrace", "Sân Hiền Biển", new Vector3(0f, 0.05f, 16.5f), 180f),
            };

            return new SanctuaryWorldBuilder.WorldRefs
            {
                Root = rootGo,
                HeroSpawn = spawn,
                ShowcasePedestal = pedestal,
                SitAnchors = new[] { sit },
                WeatherManager = weather,
                SunLight = sun,
                GlobalVolume = vol,
                WaterMaterial = waterMaterial
            };
        }

        private static void AddBounceLight(Transform parent, string name, Vector3 pos, Color color, float range, float lumens)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            var hd = go.AddComponent<HDAdditionalLightData>();
            l.lightUnit = LightUnit.Lumen;
            l.intensity = LightUnitUtils.LumenToCandela(lumens, LightUnitUtils.SphereSolidAngle);
            hd.affectsVolumetric = false;
        }

        private static void PlaceLandmarkGroup(Transform parent, string groupName, Vector3 targetPos, float yaw, float scale,
            string[] fileNames, Material matStone, Material matPlaster, Material matBronze, Material matGlow)
        {
            var group = new GameObject(groupName).transform;
            group.SetParent(parent, false);
            var loaded = new List<GameObject>();
            var hasBounds = false;
            var combined = new Bounds();

            foreach (var file in fileNames)
            {
                string path = $"{OrigWorldDir}/{file}";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, group);
                go.name = Path.GetFileNameWithoutExtension(file);
                SanctuaryWorldBuilder.UpgradeModelMaterials(go, path);

                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.name.ToLowerInvariant();
                    if (rn.Contains("glow") || rn.Contains("window") || rn.Contains("lantern") || rn.Contains("lamp") || rn.Contains("vortex"))
                        r.sharedMaterial = matGlow;
                    else if (rn.Contains("brass") || rn.Contains("bronze") || rn.Contains("iron") || rn.Contains("metal") || rn.Contains("hoop"))
                        r.sharedMaterial = matBronze;
                    else if (rn.Contains("plaster") || rn.Contains("wall"))
                        r.sharedMaterial = matPlaster;
                    else
                        r.sharedMaterial = matStone;

                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ReflectionProbeStatic);

                    if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                    else combined.Encapsulate(r.bounds);
                }
                loaded.Add(go);
            }
            if (!hasBounds) return;
            group.localScale = Vector3.one * scale;
            group.rotation = Quaternion.Euler(0f, yaw, 0f);
            // Recenter group cleanly onto targetPos so landmarks sit flush on their Blender headland pads!
            var postBounds = new Bounds();
            bool init = false;
            foreach (var r in group.GetComponentsInChildren<Renderer>(true))
            {
                if (!init) { postBounds = r.bounds; init = true; }
                else postBounds.Encapsulate(r.bounds);
            }
            if (init)
                group.position += new Vector3(targetPos.x - postBounds.center.x, targetPos.y - postBounds.min.y, targetPos.z - postBounds.center.z);
        }

        private static void EnableLightmapUVs(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp != null && !imp.generateSecondaryUV)
            {
                imp.generateSecondaryUV = true;
                imp.secondaryUVAngleDistortion = 8f;
                imp.secondaryUVAreaDistortion = 15f;
                imp.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
                imp.secondaryUVPackMargin = 8f;
                imp.SaveAndReimport();
            }
        }

        private static Cubemap ImportHdri(string path)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && (ti.textureShape != TextureImporterShape.TextureCube || ti.mipmapEnabled))
            {
                ti.textureType = TextureImporterType.Default;
                ti.textureShape = TextureImporterShape.TextureCube;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        private static Material MakeArchLitMat(string matName, string texPrefix, Color tint, float metallic,
            float smoothness, float normalScale, float remapMin = 0.0f, float remapMax = -1f)
        {
            var mat = EnsureMat(matName, Shader.Find("HDRP/Lit"));
            var albedo = ImportTex($"{TexDir}/{texPrefix}_albedo.jpg", true);
            var normal = ImportTex($"{TexDir}/{texPrefix}_normal.jpg", false, isNormal: true);
            var mask = ImportTex($"{TexDir}/{texPrefix}_mask.png", false);

            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseColorMap", albedo);
            mat.SetTexture("_NormalMap", normal);
            mat.SetFloat("_NormalScale", normalScale);
            mat.SetTexture("_MaskMap", mask);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SmoothnessRemapMin", remapMin);
            mat.SetFloat("_SmoothnessRemapMax", remapMax >= 0f ? remapMax : Mathf.Clamp01(smoothness + 0.25f));
            mat.SetFloat("_UseMaskMap", mask ? 1f : 0f);
            HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeSimpleHdrpMat(string matName, Color tint, float metallic, float smoothness)
        {
            var mat = EnsureMat(matName, Shader.Find("HDRP/Lit"));
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D ImportTex(string path, bool srgb, bool isNormal = false)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                bool dirty = ti.sRGBTexture != srgb
                    || (isNormal && ti.textureType != TextureImporterType.NormalMap)
                    || ti.wrapMode != TextureWrapMode.Repeat;
                if (dirty)
                {
                    ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = srgb;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.maxTextureSize = 1024;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material EnsureMat(string name, Shader shader)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader && mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void PlaceProp(Transform parent, string glbPath, string name, Vector3 pos, float desiredHeight, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (!asset)
            {
                Debug.LogWarning("[AfterlightSlice] Optional prop missing: " + glbPath);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SanctuaryWorldBuilder.UpgradeModelMaterials(go, glbPath);

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > 0.001f)
                    go.transform.localScale *= desiredHeight / b.size.y;

                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);

                bool brighten = glbPath.Contains("fern") || glbPath.Contains("chalkboard") || glbPath.Contains("outdoor_table") || glbPath.Contains("bench");
                foreach (var r in renderers)
                {
                    bool glass = r.sharedMaterial && r.sharedMaterial.shader.name == "CoastalSanctuary/LanternGlass";
                    r.shadowCastingMode = glass ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = !glass;
                    if (brighten)
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            if (!m) continue;
                            if (m.HasProperty("_BaseColor"))
                            {
                                Color c = m.GetColor("_BaseColor");
                                m.SetColor("_BaseColor", new Color(Mathf.Clamp(c.r * 1.38f, 0.32f, 1f), Mathf.Clamp(c.g * 1.38f, 0.32f, 1f), Mathf.Clamp(c.b * 1.30f, 0.28f, 1f), c.a));
                            }
                            if (m.HasProperty("_Metallic") && (glbPath.Contains("fern") || glbPath.Contains("bench")))
                                m.SetFloat("_Metallic", 0f);
                            if (glbPath.Contains("fern") || glbPath.Contains("chalkboard"))
                                m.SetTexture("_MaskMap", null);
                            EditorUtility.SetDirty(m);
                        }
                    }
                }
            }
        }
    }
}
