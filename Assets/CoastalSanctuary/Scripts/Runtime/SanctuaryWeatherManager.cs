using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CoastalSanctuary.Runtime
{
    [Serializable]
    public struct SanctuaryLandmark
    {
        public string id;
        public string labelEn;
        public string labelVi;
        public int index;
        public Vector3 position;
        public float yaw;

        public SanctuaryLandmark(
            int index, string id, string english, string vietnamese,
            Vector3 position, float yaw)
        {
            this.index = index;
            this.id = id;
            labelEn = english;
            labelVi = vietnamese;
            this.position = position;
            this.yaw = yaw;
        }
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-80)]
    public sealed class SanctuaryWeatherManager : MonoBehaviour
    {
        [Serializable]
        public struct WeatherPreset
        {
            public float wet, mist, cloud, sun, rain, storm;
            public float snow, petals, wind, warmth, glow;

            public WeatherPreset(
                float wet, float mist, float cloud, float sun,
                float rain, float storm, float snow, float petals,
                float wind, float warmth, float glow)
            {
                this.wet = wet;
                this.mist = mist;
                this.cloud = cloud;
                this.sun = sun;
                this.rain = rain;
                this.storm = storm;
                this.snow = snow;
                this.petals = petals;
                this.wind = wind;
                this.warmth = warmth;
                this.glow = glow;
            }

            public static WeatherPreset Lerp(
                WeatherPreset a, WeatherPreset b, float t)
            {
                return new WeatherPreset(
                    Mathf.Lerp(a.wet, b.wet, t),
                    Mathf.Lerp(a.mist, b.mist, t),
                    Mathf.Lerp(a.cloud, b.cloud, t),
                    Mathf.Lerp(a.sun, b.sun, t),
                    Mathf.Lerp(a.rain, b.rain, t),
                    Mathf.Lerp(a.storm, b.storm, t),
                    Mathf.Lerp(a.snow, b.snow, t),
                    Mathf.Lerp(a.petals, b.petals, t),
                    Mathf.Lerp(a.wind, b.wind, t),
                    Mathf.Lerp(a.warmth, b.warmth, t),
                    Mathf.Lerp(a.glow, b.glow, t));
            }
        }

        private static readonly WeatherPreset[] Presets =
        {
            new WeatherPreset(1f,   1f,    .48f, 1f,    0f,   0f, 0f, .35f, .70f,  .08f, .15f),
            new WeatherPreset(0f,   .55f,  .18f, 1.15f, 0f,   0f, 0f, .20f, .55f,  .15f, 0f),
            new WeatherPreset(.88f, 1.28f, .76f, .74f,  .28f, 0f, 0f, .10f, .60f, -.08f, .05f),
            new WeatherPreset(1f,   1.35f, .92f, .62f,  .64f, 0f, 0f, 0f,   1.15f,-.15f, 0f),
            new WeatherPreset(1f,   1.76f, 1.26f,.32f,  1f,   1f, 0f, 0f,   1.75f,-.28f, 0f),
            new WeatherPreset(.71f, 1.78f, .84f, .66f,  0f,   0f, 0f, .15f, .45f, -.12f, .20f),
            new WeatherPreset(.45f, .96f,  .56f, 1.08f, 0f,   0f, 0f, .55f, .65f,  .68f, .35f),
            new WeatherPreset(.32f, .52f,  .12f, .92f,  0f,   0f, 0f, .20f, .40f, -.18f, .85f),
            new WeatherPreset(.18f, .82f,  .36f, 1.05f, 0f,   0f, 0f, 1f,   1.45f, .35f, .25f),
            new WeatherPreset(.62f, 1.38f, .86f, .78f,  0f,   0f, 1f, 0f,   .75f, -.52f, .30f)
        };

        public const float BakedSunHour = 16.5f;
        public const float PlazaHour = BakedSunHour;
        public const float FixedExposure = 10.05f;

        [Header("Afterlight — Time and Weather")]
        [Range(0f, 24f)] public float TimeOfDay = PlazaHour;
        [Tooltip("Sunset offset in degrees. Zero restores the original Web azimuth.")]
        [Range(-12f, 12f)] public float SunsetAzimuthOffset = 7.5f;
        [Range(0, 9)] public int WeatherIndex;
        public string[] WeatherNames =
        {
            "After rain", "Clear", "Drizzle", "Rain", "Storm",
            "Sea mist", "Amber afterglow", "Starlight",
            "Blossom wind", "Coastal snow"
        };

        public bool AutoCycleTime;
        [Min(1f)] public float DayLengthMinutes = 36f;
        [Min(.05f)] public float WeatherBlendSeconds = 3.8f;

        [Header("World References")]
        public Light SunLight;
        public Volume GlobalVolume;
        public Transform FollowTarget;
        public Material SkyMaterial;
        public Material[] WaterMaterials = Array.Empty<Material>();
        public Renderer[] WaterRenderers = Array.Empty<Renderer>();
        public Light[] Lanterns = Array.Empty<Light>();
        public Transform[] WaterfallAnchors = Array.Empty<Transform>();
        public SanctuaryLandmark[] Landmarks = Array.Empty<SanctuaryLandmark>();
        public Transform[] LandmarkAnchors = Array.Empty<Transform>();

        [Header("Atmosphere")]
        [Range(0f, 2f)] public float ParticleDensity = 1f;
        [Range(0f, 2f)] public float FogMultiplier = 1f;
        public Color LanternColor = new Color32(255, 190, 107, 255);
        public Material ParticleMaterialTemplate;
        public Material SunshaftMaterial;

        public string CurrentWeatherName
        {
            get
            {
                int i = Mathf.Clamp(WeatherIndex, 0, 9);
                return WeatherNames != null && i < WeatherNames.Length
                    ? WeatherNames[i] : string.Empty;
            }
        }

        public WeatherPreset CurrentWeather => current;
        public float Daylight { get; private set; }
        public float NightAmount { get; private set; }

        private WeatherPreset current;
        private float displayedHour;
        [SerializeField, HideInInspector] private float[] lanternStrength;
        private Material[] runtimeWater;
        private Material runtimeSky;
        private VolumeProfile runtimeProfile;
        private Bloom bloom;
        private ColorAdjustments grading;
        private Fog fog;
        private Transform effectsRoot;
        private ParticleSystem rain, snow, petals, fireflies;
        private ParticleSystem[] falls;
        private Material softMaterial, petalMaterial, rainMaterial, fireflyMaterial;
        private Material runtimeShaft;
        private Transform shaft;
        private Vector3 shaftSource;
        private Color shaftTint;
        private Texture2D softTexture, petalTexture;
        private float lightning;
        private float nextLightning;
        private float targetSearchTime;
        private Camera cachedCamera;
        private bool initialized;

        private static readonly int SunDir = Shader.PropertyToID("_SunDir");
        private static readonly int SkyReflect = Shader.PropertyToID("_SkyReflectColor");
        private static readonly int Horizon = Shader.PropertyToID("_HorizonColor");
        private static readonly int Wetness = Shader.PropertyToID("_Wetness");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int SkyTint = Shader.PropertyToID("_SkyTint");
        private static readonly int Ground = Shader.PropertyToID("_GroundColor");
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");
        private static readonly int Atmosphere = Shader.PropertyToID("_AtmosphereThickness");

        private void OnValidate()
        {
            TimeOfDay = Mathf.Clamp(TimeOfDay, 0f, 24f);
            WeatherIndex = Mathf.Clamp(WeatherIndex, 0, 9);
            DayLengthMinutes = Mathf.Max(1f, DayLengthMinutes);
            WeatherBlendSeconds = Mathf.Max(.05f, WeatherBlendSeconds);
        }

        public void SetTime(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return;
            TimeOfDay = Mathf.Repeat(hour, 24f);
            displayedHour = TimeOfDay;
            if (initialized) ApplyEnvironment();
        }

        public void SetWeather(int index)
        {
            WeatherIndex = Mathf.Clamp(index, 0, Presets.Length - 1);
            if (!Application.isPlaying) ApplyPreview();
        }

        public void SetWeatherByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || WeatherNames == null) return;
            string requested = name.Trim();
            for (int i = 0; i < Mathf.Min(10, WeatherNames.Length); i++)
            {
                if (string.Equals(WeatherNames[i], requested,
                    StringComparison.OrdinalIgnoreCase))
                {
                    SetWeather(i);
                    return;
                }
            }
        }

        public bool TryGetLandmark(string id, out SanctuaryLandmark landmark)
        {
            if (Landmarks != null)
            {
                for (int i = 0; i < Landmarks.Length; i++)
                {
                    if (string.Equals(Landmarks[i].id, id,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        landmark = Landmarks[i];
                        return true;
                    }
                }
            }
            landmark = default;
            return false;
        }

        private void Awake()
        {
            WeatherIndex = Mathf.Clamp(WeatherIndex, 0, 9);
            current = Presets[WeatherIndex];
            displayedHour = TimeOfDay;
            if (!SunLight) SunLight = RenderSettings.sun;
            if (!SunLight)
                SunLight = UnityEngine.Object.FindFirstObjectByType<Light>();

            if (!GlobalVolume)
                GlobalVolume = UnityEngine.Object.FindFirstObjectByType<Volume>();

            CaptureLanterns();
            PrepareRuntimeMaterials();
            PrepareVolume(true);
            CreateSunshaft();
            CreateEffects();
            nextLightning = Time.time + 6f;
            initialized = true;
            ApplyEnvironment();
            UpdateEffects();
        }

        public void ApplyPreview()
        {
            if (Application.isPlaying && initialized)
            {
                ApplyEnvironment();
                return;
            }

            WeatherIndex = Mathf.Clamp(WeatherIndex, 0, 9);
            current = Presets[WeatherIndex];
            displayedHour = TimeOfDay;
            CaptureLanterns();
            PrepareVolume(false);
            ApplyEnvironment();
        }

        private void CaptureLanterns()
        {
            int count = Lanterns == null ? 0 : Lanterns.Length;
            if (lanternStrength != null && lanternStrength.Length == count) return;
            lanternStrength = new float[count];
            for (int i = 0; i < count; i++)
            {
                Light l = Lanterns[i];
                lanternStrength[i] = l ? l.intensity : 0f;
            }
        }

        private void PrepareRuntimeMaterials()
        {
            if (SkyMaterial)
            {
                runtimeSky = new Material(SkyMaterial)
                {
                    name = "Afterlight • Runtime Sky",
                    hideFlags = HideFlags.DontSave
                };
            }

            int count = WaterMaterials == null ? 0 : WaterMaterials.Length;
            runtimeWater = new Material[count];
            for (int i = 0; i < count; i++)
            {
                if (!WaterMaterials[i]) continue;
                runtimeWater[i] = new Material(WaterMaterials[i])
                {
                    name = WaterMaterials[i].name + " • Runtime",
                    hideFlags = HideFlags.DontSave
                };
            }

            if (WaterRenderers == null) return;
            foreach (Renderer r in WaterRenderers)
            {
                if (!r) continue;
                Material[] slots = r.sharedMaterials;
                bool changed = false;
                for (int s = 0; s < slots.Length; s++)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (slots[s] != WaterMaterials[i] || !runtimeWater[i])
                            continue;
                        slots[s] = runtimeWater[i];
                        changed = true;
                        break;
                    }
                }
                if (changed) r.sharedMaterials = slots;
            }
        }

        private void PrepareVolume(bool runtime)
        {
            if (!GlobalVolume) return;
            GlobalVolume.isGlobal = true;
            GlobalVolume.weight = 1f;

            VolumeProfile profile;
            if (runtime)
            {
                profile = GlobalVolume.profile;
                runtimeProfile = profile;
            }
            else
            {
                profile = GlobalVolume.sharedProfile;
            }

            if (!profile) return;
            profile.TryGet(out bloom);
            profile.TryGet(out grading);
            profile.TryGet(out fog);
            if (runtime)
            {
                // WHY: Four shadow cascades already share a 4096 atlas. Limit the 4K fog and bloom buffers on integrated GPUs.
                bool limited = SystemInfo.graphicsMemorySize < 6144 ||
                    SystemInfo.graphicsDeviceVendor.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
                int quality = (int)(limited ? ScalableSettingLevelParameter.Level.Medium : ScalableSettingLevelParameter.Level.High);
                if (fog != null)
                {
                    fog.quality.Override(quality);
                    fog.enableVolumetricFog.Override(true);
                    fog.depthExtent.Override(84f);
                    fog.sliceDistributionUniformity.Override(.59f);
                }
                if (bloom != null) bloom.quality.Override(quality);
                if (profile.TryGet(out SplitToning split))
                {
                    split.shadows.Override(new Color32(111, 125, 151, 255));
                    split.highlights.Override(new Color32(149, 133, 114, 255));
                    split.balance.Override(-6f);
                }
            }
            if (runtimeSky && profile.TryGet(out AfterlightSky sky))
                sky.skyMaterial.Override(runtimeSky);
        }

        private void Update()
        {
            if (!initialized) return;
            float dt = Time.deltaTime;

            if (AutoCycleTime)
                TimeOfDay = Mathf.Repeat(
                    TimeOfDay + dt * 24f / (DayLengthMinutes * 60f), 24f);

            WeatherIndex = Mathf.Clamp(WeatherIndex, 0, 9);
            float blend = 1f - Mathf.Exp(-4f * dt / WeatherBlendSeconds);
            current = WeatherPreset.Lerp(current, Presets[WeatherIndex], blend);

            float delta = Mathf.DeltaAngle(displayedHour * 15f, TimeOfDay * 15f);
            displayedHour = Mathf.Repeat(
                displayedHour + delta / 15f * (1f - Mathf.Exp(-8f * dt)), 24f);

            if (current.storm > .45f && Time.time >= nextLightning)
            {
                lightning = UnityEngine.Random.Range(.55f, 1f) * current.storm;
                nextLightning = Time.time + UnityEngine.Random.Range(5f, 13f);
            }

            lightning = Mathf.MoveTowards(lightning, 0f, dt * 4.5f);
            ApplyEnvironment();
            UpdateEffects();
        }

        private void LateUpdate()
        {
            if (!effectsRoot) return;
            Transform target = FollowTarget;
            if (!target)
            {
                if (!cachedCamera && Time.unscaledTime >= targetSearchTime)
                {
                    cachedCamera = Camera.main;
                    targetSearchTime = Time.unscaledTime + 1f;
                }

                if (cachedCamera) target = cachedCamera.transform;
            }

            if (target) effectsRoot.position = target.position;
        }

        private static float Smooth(float low, float high, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low, high, value));
        }

        private static float LanternSchedule(float hour)
        {
            if (hour < 5f) return Mathf.Lerp(1.22f, 1f, Smooth(0f, 5f, hour));
            if (hour < 7f) return Mathf.Lerp(1f, .25f, Smooth(5f, 7f, hour));
            if (hour < 12f) return Mathf.Lerp(.25f, .045f, Smooth(7f, 12f, hour));
            if (hour < 16.5f) return Mathf.Lerp(.045f, .2f, Smooth(12f, 16.5f, hour));
            if (hour < 18.5f) return Mathf.Lerp(.2f, 1f, Smooth(16.5f, 18.5f, hour));
            return Mathf.Lerp(1f, 1.22f, Smooth(18.5f, 20f, hour));
        }

        private void ApplyEnvironment()
        {
            float hour = displayedHour;
            const float radians = Mathf.PI / 12f;
            float phase = (hour - 12f) * radians;
            float altitude = Mathf.Cos(phase);
            float east = Mathf.Sin(phase) / Mathf.Sin(6.5f * radians);
            float sunset = Mathf.Cos(6.5f * radians);
            float gold = Mathf.Cos(4.5f * radians);
            float day = Smooth(sunset, gold, altitude);
            float night = Smooth(.05f, .66f, -altitude);
            float midday = Smooth(gold, 1f, altitude);
            float twilight = (1f - Smooth(.03f, .59f, altitude)) * (1f - night);
            float evening = Smooth(11f, 16f, hour);
            float clouds = Mathf.Clamp01(current.cloud * .79f);

            Daylight = day;
            NightAmount = night;

            Color moon = new Color(.51f, .66f, 1f);
            Color warmLight = Color.Lerp(new Color(1f, .81f, .76f),
                new Color32(255, 204, 146, 255), evening);
            Color sunColor = Color.Lerp(warmLight,
                new Color(1f, .97f, .92f), midday);
            sunColor = Color.Lerp(sunColor, moon, night);
            sunColor = Color.Lerp(sunColor, new Color(.86f, .90f, 1f),
                Smooth(.55f, 1.2f, current.cloud) * .55f);

            Color sky = Color.Lerp(
                new Color(.088f, .135f, .275f),
                new Color(.40f, .68f, .91f), day);
            sky = Color.Lerp(sky, new Color(.39f, .42f, .73f),
                twilight * .54f);
            sky = Color.Lerp(sky,
                new Color(.43f, .51f, .62f) * (.48f + day * .52f),
                clouds * .84f);

            Color horizon = Color.Lerp(
                new Color(.155f, .225f, .395f),
                new Color(.77f, .865f, .925f), day);
            horizon = Color.Lerp(horizon,
                Color.Lerp(new Color(1f, .79f, .61f),
                    new Color(1f, .61f, .40f), evening),
                twilight * (1f - night * .68f) * (1f - clouds * .55f));

            Color temperature = current.warmth >= 0f
                ? new Color(1f, .64f, .34f)
                : new Color(.38f, .63f, 1f);

            float thermal = Mathf.Abs(current.warmth);
            horizon = Color.Lerp(horizon, temperature, thermal * .32f);
            sky = Color.Lerp(sky, temperature, thermal * .13f);
            sunColor = Color.Lerp(sunColor, temperature, thermal * .35f);

            // WHY: sky-clock.ts uses north = -Z, reversed once by the UniGLTF importer.
            // WHY: Preserve the baked 16:30 direction while letting the solar disk cross the horizon.
            float solarHeight = .343f + .29f * (altitude - sunset) + .51f * midday
                - .49f * (1f - Smooth(-.26f, gold, altitude));
            Vector3 solar = new Vector3(.76f * east, solarHeight, 1f);
            // WHY: From (-5.2, 2, -10.4) the spire blocks 35.31 degrees up to its eastern edge at 41.6.
            float matchingSun = 1f - Smooth(.08f, 2.53f, Mathf.Abs(hour - BakedSunHour));
            solar = Quaternion.AngleAxis(SunsetAzimuthOffset * matchingSun, Vector3.up) * solar;
            Vector3 lunar = new Vector3(-.91f * east, .18f - .58f * altitude, 1f);
            Vector3 sunDirection = Vector3.Lerp(solar, lunar, night);
            sunDirection.y = Mathf.Max(.075f, sunDirection.y);
            sunDirection.Normalize();
            float golden = (1f - midday * .57f) * day * Smooth(.38f, 1.04f, current.sun);
            if (shaft)
            {
                float power = matchingSun * golden * (1f - Smooth(.34f, .78f, clouds))
                    * Mathf.Clamp01(FogMultiplier) * (1f - lightning);
                shaft.gameObject.SetActive(power > .002f);
                shaft.SetPositionAndRotation(shaftSource - sunDirection * 13f,
                    Quaternion.FromToRotation(Vector3.up, sunDirection));
                runtimeShaft.SetColor("_Color", new Color(shaftTint.r, shaftTint.g,
                    shaftTint.b, shaftTint.a * power));
            }
            float keyPower = (1.62f + 1.32f * day + .45f * midday - .48f * night) * current.sun
                * (1.08f + .35f * day + golden * (1.12f + .81f * day)) + lightning * 1.2f;
            if (SunLight)
            {
                SunLight.transform.rotation = Quaternion.LookRotation(-sunDirection, Vector3.up);
                SunLight.color = Color.Lerp(sunColor, Color.white, lightning);
                SunLight.useColorTemperature = false;
                SunLight.intensity = keyPower * (1.2f * Mathf.Pow(2f, FixedExposure));
                SunLight.shadowStrength = Mathf.Lerp(.72f, .98f, day) * (1f - clouds * .10f);
                RenderSettings.sun = SunLight;
            }

            if (fog != null)
            {
                // WHY: HDRP stores the reciprocal of extinction in metres.
                float density = (.45f + current.mist * .55f + night * .18f) * FogMultiplier;
                fog.enabled.Override(density > 0f);
                fog.colorMode.Override(FogColorMode.SkyColor);
                fog.anisotropy.Override(Mathf.Lerp(.38f, .58f, golden));
                fog.meanFreePath.Override(Mathf.Lerp(365f, 292f, matchingSun) / Mathf.Max(.001f, density));
                fog.albedo.Override(Color.Lerp(new Color(.96f, .93f, .9f),
                    new Color(.69f, .80f, .99f), Mathf.Max(clouds, night)));
            }

            Material skyMat = runtimeSky ? runtimeSky : SkyMaterial;
            if (skyMat)
            {
                if (skyMat.HasProperty(SkyTint))
                    skyMat.SetColor(SkyTint,
                        Color.Lerp(new Color(.31f, .37f, .53f),
                            sky, .63f));

                if (skyMat.HasProperty(Ground))
                    skyMat.SetColor(Ground, horizon * .68f);

                if (skyMat.HasProperty(Exposure))
                    skyMat.SetFloat(Exposure,
                        Mathf.Lerp(.50f, 0.98f, day) *
                        (1f - clouds * .16f) + lightning * .55f);

                if (skyMat.HasProperty(Atmosphere))
                    skyMat.SetFloat(Atmosphere,
                        .83f + twilight * .41f + clouds * .39f);

                if (skyMat.HasProperty("_MoonDir"))
                    skyMat.SetVector("_MoonDir", lunar.normalized);
                if (skyMat.HasProperty(SunDir))
                    skyMat.SetVector(SunDir, solar.normalized);
                if (skyMat.HasProperty("_Day"))
                    skyMat.SetFloat("_Day", day);
                if (skyMat.HasProperty("_Night"))
                    skyMat.SetFloat("_Night", night);
                if (skyMat.HasProperty("_Dusk"))
                    skyMat.SetFloat("_Dusk", twilight);
                if (skyMat.HasProperty("_CloudCover"))
                    skyMat.SetFloat("_CloudCover", current.cloud);
            }

            Material[] waters = runtimeWater ?? WaterMaterials;
            if (waters != null)
            {
                foreach (Material mat in waters)
                {
                    if (!mat) continue;
                    if (mat.HasProperty(SunDir))
                        mat.SetVector(SunDir, new Vector4(
                            sunDirection.x, sunDirection.y, sunDirection.z, 0f));
                    if (mat.HasProperty(SkyReflect))
                        mat.SetColor(SkyReflect, sky);
                    if (mat.HasProperty(Horizon))
                        mat.SetColor(Horizon, horizon);
                    if (mat.HasProperty(Wetness))
                        mat.SetFloat(Wetness, current.wet);
                    if (!mat.HasProperty(SkyReflect) && mat.HasProperty(BaseColor))
                    {
                        Color waterColor = Color.Lerp(
                            new Color(.018f, .095f, .20f, .84f),
                            new Color(.055f, .395f, .54f, .76f), day);
                        mat.SetColor(BaseColor, waterColor);
                    }
                }
            }

            float lanternAmount = LanternSchedule(hour) + .14f * matchingSun * golden;
            Shader.SetGlobalFloat("_SanctuarySolarBounce", .45f * matchingSun * Mathf.Clamp01(1f - lightning));
            Shader.SetGlobalFloat("_SanctuaryLampPower", lanternAmount);
            // WHY: Surface ripples need a stronger response at drizzle intensity than falling rain.
            float rippleStrength = current.rain * (1f + .75f * (1f - current.rain));
            Shader.SetGlobalFloat("_SanctuaryRain", rippleStrength);

            if (Lanterns != null && lanternStrength != null)
            {
                for (int i = 0; i < Mathf.Min(
                    Lanterns.Length, lanternStrength.Length); i++)
                {
                    Light l = Lanterns[i];
                    if (!l) continue;
                    float flicker = Application.isPlaying
                        ? .97f + .05f * Mathf.PerlinNoise(i * 3.2f, Time.time * 2f)
                        : 1f;
                    l.intensity = lanternStrength[i] * lanternAmount * flicker;
                    l.color = LanternColor;
                }
            }

            if (bloom != null)
            {
                bloom.threshold.Override(.94f);
                bloom.scatter.Override(.48f);
                bloom.intensity.Override(
                    .17f + twilight * .045f + night * .045f +
                    current.glow * .08f);
                bloom.tint.Override(Color.Lerp(
                    new Color(1f, .90f, .76f), new Color(1f, .80f, .60f), twilight * .55f));
            }

            if (grading != null)
            {
                grading.postExposure.Override(
                    .02f - night * .10f + night * rippleStrength * .21f - current.storm * .14f);
                grading.contrast.Override(5f + twilight * 3f - clouds * 3f + rippleStrength * 4f);
                grading.saturation.Override(
                    4f + current.warmth * 6f - clouds * 5f);
                grading.colorFilter.Override(Color.Lerp(
                    Color.white, temperature, thermal * .12f));
            }

            Shader.SetGlobalFloat("_SanctuaryWetness", Mathf.Lerp(current.wet, 1f, rippleStrength));
            Shader.SetGlobalFloat("_SanctuaryWind", current.wind);
            Shader.SetGlobalFloat("_SanctuarySnow", current.snow);
            Shader.SetGlobalFloat("_SanctuaryNight", night);
            Shader.SetGlobalFloat("_SanctuaryCloud", clouds);
        }

        private void CreateSunshaft()
        {
            if (!TryGetLandmark("ObservatorySpire", out var tower) ||
                !TryGetLandmark("CafePergola", out var cafe)) return;
            Shader shader = SunshaftMaterial ? SunshaftMaterial.shader : Shader.Find("CoastalSanctuary/GodRay");
            if (!shader || !shader.isSupported) return;
            runtimeShaft = SunshaftMaterial ? new Material(SunshaftMaterial) : new Material(shader);
            runtimeShaft.hideFlags = HideFlags.DontSave;
            shaftTint = runtimeShaft.GetColor("_Color");
            shaftSource = Vector3.Lerp(cafe.position, tower.position, .5f);
            GameObject volume = GameObject.CreatePrimitive(PrimitiveType.Cube);
            volume.name = "Afterlight • Observatory Sunbeam";
            var box = volume.GetComponent<BoxCollider>();
            box.enabled = false;
            Destroy(box);
            shaft = volume.transform;
            shaft.SetParent(transform, false);
            shaft.localScale = new Vector3(7f, 26f, 7f);
            var renderer = volume.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = runtimeShaft;
        }

        private Material MakeParticleMaterial(bool leaf)
        {
            Shader shader = Shader.Find("CoastalSanctuary/Particles");
            if (!shader) return null;
            Material mat = ParticleMaterialTemplate && ParticleMaterialTemplate.shader == shader
                ? new Material(ParticleMaterialTemplate)
                : new Material(shader);

            mat.name = leaf ? "Afterlight • Petal Silk" : "Afterlight • Soft Spray";
            mat.hideFlags = HideFlags.DontSave;
            mat.SetColor(BaseColor, Color.white);

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = mat.name + " Mask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size * 2f - 1f;
                    float v = (y + .5f) / size * 2f - 1f;
                    float alpha;
                    if (leaf)
                    {
                        float width = .58f * Mathf.Sqrt(
                            Mathf.Clamp01(1f - v * v)) * (1f + v * .23f);
                        float edge = width - Mathf.Abs(u + .12f * v * v);
                        alpha = Smooth(-.055f, .17f, edge) * Smooth(0f, .21f, 1f - Mathf.Abs(v));
                        alpha *= 1f - Smooth(.58f, .85f,
                            v - Mathf.Abs(u) * .85f);
                    }
                    else
                    {
                        float r = Mathf.Sqrt(u * u + v * v);
                        alpha = 1f - Smooth(.08f, 1f, r);
                    }

                    pixels[y * size + x] = leaf
                        ? new Color(1f, .89f + .10f * v, .94f + .05f * v, alpha)
                        : new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            mat.SetTexture("_BaseMap", tex);
            if (leaf) petalTexture = tex;
            else softTexture = tex;
            return mat;
        }

        private ParticleSystem MakeSystem(
            string systemName, Transform parent, Vector3 offset,
            Vector3 bounds, int limit, float life, float size,
            Color color, Material material)
        {
            GameObject go = new GameObject(systemName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = limit;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .78f, life);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * .65f, size);
            main.startColor = color;
            main.cullingMode = ParticleSystemCullingMode.Automatic;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = bounds;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = .2f;

            var lifetime = ps.colorOverLifetime;
            lifetime.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, .12f),
                    new GradientAlphaKey(.94f, .73f),
                    new GradientAlphaKey(0f, 1f)
                });
            lifetime.color = gradient;
            ps.Play();
            return ps;
        }

        private static void Velocity(
            ParticleSystem ps, float x, float y, float z)
        {
            if (!ps) return;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = x;
            velocity.y = y;
            velocity.z = z;
        }

        private static void Turbulence(
            ParticleSystem ps, float strength, float frequency)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = .28f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.octaveCount = 1;
        }

        private static void Rate(ParticleSystem ps, float value)
        {
            if (!ps) return;
            var emission = ps.emission;
            emission.rateOverTime = Mathf.Max(0f, value);
        }

        private void CreateEffects()
        {
            softMaterial = MakeParticleMaterial(false);
            petalMaterial = MakeParticleMaterial(true);
            if (!softMaterial || !petalMaterial) return;

            effectsRoot = new GameObject("Afterlight • Local Atmosphere").transform;
            effectsRoot.SetParent(transform, false);
            if (FollowTarget) effectsRoot.position = FollowTarget.position;
            else if (Camera.main) effectsRoot.position = Camera.main.transform.position;

            rainMaterial = new Material(softMaterial) { hideFlags = HideFlags.DontSave };
            rainMaterial.SetFloat("_SoftStreak", 1f);
            rainMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            rain = MakeSystem("01 • Rain Streaks", effectsRoot,
                Vector3.up * 10f, new Vector3(26f, 4f, 26f),
                2400, 1.0f, .013f,
                new Color(.74f, .86f, 1f, .40f), rainMaterial);
            var rainRenderer = rain.GetComponent<ParticleSystemRenderer>();
            rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            rainRenderer.lengthScale = 3.6f;
            rainRenderer.velocityScale = .019f;
            rainRenderer.maxParticleSize = .045f;

            snow = MakeSystem("02 • Coastal Snowfall", effectsRoot,
                Vector3.up * 7f, new Vector3(23f, 6f, 23f),
                850, 9f, .105f, new Color(.88f, .96f, 1f, .9f), softMaterial);
            Turbulence(snow, .48f, .26f);

            petals = MakeSystem("03 • Blush Cherry Blossoms", effectsRoot,
                Vector3.up * 5f, new Vector3(24f, 8f, 24f),
                360, 8f, .115f, Color.white, petalMaterial);
            var petalMain = petals.main;
            petalMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, .78f, .86f, .66f),
                new Color(1f, .94f, .97f, .82f));
            petalMain.startRotation =
                new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var spin = petals.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-2.6f, 2.6f);
            Turbulence(petals, .76f, .31f);

            fireflyMaterial = new Material(softMaterial) { hideFlags = HideFlags.DontSave };
            fireflyMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            fireflyMaterial.SetColor(BaseColor, new Color(2.8f, 1.65f, .38f, .85f));
            fireflies = MakeSystem("04 • Starlight Fireflies", effectsRoot,
                Vector3.zero, new Vector3(21f, 2.4f, 21f),
                180, 7f, .092f, Color.white, fireflyMaterial);
            fireflies.GetComponent<ParticleSystemRenderer>().maxParticleSize = .012f;
            var pulse = fireflies.sizeOverLifetime;
            pulse.enabled = true;
            pulse.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, .2f), new Keyframe(.24f, 1f), new Keyframe(.45f, .35f),
                new Keyframe(.71f, .95f), new Keyframe(1f, .2f)));
            Turbulence(fireflies, .22f, .36f);
            Velocity(fireflies, .06f, .09f, .03f);

            int count = WaterfallAnchors == null ? 0 : WaterfallAnchors.Length;
            falls = new ParticleSystem[count * 2];
            for (int i = 0; i < count; i++)
            {
                if (!WaterfallAnchors[i]) continue;
                Transform anchor = WaterfallAnchors[i];

                ParticleSystem curtain = MakeSystem(
                    "Waterfall • Silk Cascade", anchor, new Vector3(0f, -1.07f, -3.26f),
                    new Vector3(1.65f, .09f, .18f),
                    85, .58f, .092f,
                    new Color(.61f, .90f, 1f, .72f), softMaterial);
                Velocity(curtain, 0f, -6.4f, -1.15f);
                var cr = curtain.GetComponent<ParticleSystemRenderer>();
                cr.renderMode = ParticleSystemRenderMode.Stretch;
                cr.velocityScale = .22f;
                cr.lengthScale = 2.8f;
                Rate(curtain, 85f);

                ParticleSystem spray = MakeSystem(
                    "Waterfall • Pearl Mist", anchor,
                    new Vector3(0f, -4.69f, -3.98f),
                    new Vector3(1.95f, .13f, .65f),
                    105, .96f, .34f,
                    new Color(.79f, .95f, 1f, .55f), softMaterial);
                Velocity(spray, 0f, .56f, -.24f);
                Turbulence(spray, .55f, .48f);
                Rate(spray, 72f);
                falls[i * 2] = curtain;
                falls[i * 2 + 1] = spray;
            }
        }

        private void UpdateEffects()
        {
            if (!rain) return;

            float wind = current.wind;
            float density = ParticleDensity;
            Rate(rain, current.rain * 1800f * density);
            Rate(snow, current.snow * 87f * density);
            Rate(petals, current.petals * 38f * density);
            Vector3 center = effectsRoot.position;
            float hub = 1f - Smooth(22f, 35f, new Vector2(center.x, center.z).magnitude);
            float dusk = (1f - Daylight) * (1f - current.rain) * (1f - current.snow);
            fireflies.transform.position = new Vector3(center.x, 1.6f, center.z);
            Rate(fireflies, hub * dusk * (14f + current.glow * 9f) * density);

            Velocity(rain, wind * 2.2f, -14f - current.storm * 4f, wind * .43f);
            Velocity(snow, wind * .76f, -1.24f, wind * .28f);
            Velocity(petals, wind * 1.15f, -.83f, wind * .41f);
        }

        private void OnDestroy()
        {
            if (runtimeWater != null)
            {
                if (WaterRenderers != null && WaterMaterials != null)
                {
                    foreach (Renderer r in WaterRenderers)
                    {
                        if (!r) continue;
                        Material[] slots = r.sharedMaterials;
                        for (int s = 0; s < slots.Length; s++)
                            for (int i = 0; i < runtimeWater.Length; i++)
                                if (runtimeWater[i] && slots[s] == runtimeWater[i])
                                    slots[s] = WaterMaterials[i];
                        r.sharedMaterials = slots;
                    }
                }

                foreach (Material mat in runtimeWater)
                    if (mat) Destroy(mat);
            }

            if (falls != null)
                foreach (ParticleSystem ps in falls)
                    if (ps) Destroy(ps.gameObject);

            if (effectsRoot) Destroy(effectsRoot.gameObject);
            if (shaft) Destroy(shaft.gameObject);
            if (runtimeShaft) Destroy(runtimeShaft);
            if (fireflyMaterial) Destroy(fireflyMaterial);
            if (rainMaterial) Destroy(rainMaterial);
            if (runtimeSky) Destroy(runtimeSky);
            if (softMaterial) Destroy(softMaterial);
            if (petalMaterial) Destroy(petalMaterial);
            if (softTexture) Destroy(softTexture);
            if (petalTexture) Destroy(petalTexture);

            if (runtimeProfile && GlobalVolume &&
                GlobalVolume.HasInstantiatedProfile())
            {
                GlobalVolume.profile = null;
                Destroy(runtimeProfile);
            }
        }
    }
}
