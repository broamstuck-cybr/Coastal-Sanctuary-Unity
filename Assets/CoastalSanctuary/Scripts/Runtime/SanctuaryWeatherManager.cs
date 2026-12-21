using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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

        [Header("Afterlight — Time and Weather")]
        [Range(0f, 24f)] public float TimeOfDay = 17.5f;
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
        public Color LanternColor = new Color(1f, .57f, .22f);
        public Material ParticleMaterialTemplate;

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
        private float[] lanternStrength;
        private Material[] runtimeWater;
        private Material runtimeSky;
        private Material previousSky;
        private VolumeProfile runtimeProfile;
        private Bloom bloom;
        private ColorAdjustments grading;
        private Tonemapping tonemapping;
        private Transform effectsRoot;
        private ParticleSystem rain, snow, petals, fireflies;
        private ParticleSystem[] falls;
        private Material softMaterial, petalMaterial;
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
                lanternStrength[i] = l ? Mathf.Max(1.6f, l.intensity) : 0f;
            }
        }

        private void PrepareRuntimeMaterials()
        {
            previousSky = RenderSettings.skybox;
            if (SkyMaterial)
            {
                runtimeSky = new Material(SkyMaterial)
                {
                    name = "Afterlight • Runtime Sky",
                    hideFlags = HideFlags.DontSave
                };
                RenderSettings.skybox = runtimeSky;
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
            if (!profile.TryGet(out bloom))
                bloom = profile.Add<Bloom>(true);
            if (!profile.TryGet(out grading))
                grading = profile.Add<ColorAdjustments>(true);
            if (!profile.TryGet(out tonemapping))
                tonemapping = profile.Add<Tonemapping>(true);

            bloom.active = true;
            grading.active = true;
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);
            bloom.highQualityFiltering.Override(true);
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

        private void ApplyEnvironment()
        {
            float hour = displayedHour;
            float phase = (hour - 6f) * Mathf.PI / 12f;
            float altitude = Mathf.Sin(phase);
            float day = Smooth(-.17f, .29f, altitude);
            float night = 1f - Smooth(-.23f, .08f, altitude);
            float twilight = 1f - Smooth(.03f, .53f, Mathf.Abs(altitude));
            float evening = Smooth(11f, 16f, hour);
            float clouds = Mathf.Clamp01(current.cloud * .79f);

            Daylight = day;
            NightAmount = night;

            Color dusk = Color.Lerp(
                new Color(1f, .72f, .47f),
                new Color(1f, .51f, .235f), evening);

            Color sunColor = Color.Lerp(
                new Color(1f, .94f, .82f), dusk, twilight);
            sunColor = Color.Lerp(sunColor, new Color(.76f, .84f, 1f),
                clouds * .55f);
            sunColor = Color.Lerp(sunColor,
                new Color(.39f, .57f, 1f), night);

            Color sky = Color.Lerp(
                new Color(.043f, .073f, .18f),
                new Color(.40f, .68f, .91f), day);
            sky = Color.Lerp(sky, new Color(.39f, .42f, .73f),
                twilight * .54f);
            sky = Color.Lerp(sky,
                new Color(.43f, .51f, .62f) * (.42f + day * .58f),
                clouds * .84f);

            Color horizon = Color.Lerp(
                new Color(.095f, .15f, .285f),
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

            Vector3 sunDirection = Vector3.up;
            if (SunLight)
            {
                float pitch = 4.5f + Mathf.Abs(altitude) * 61f;
                // WHY: Match the authored sunset on the spire side at 16:48.
                float yaw = 124f - hour * 15f;
                SunLight.type = LightType.Directional;
                SunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                SunLight.color = Color.Lerp(sunColor, Color.white, lightning);
                SunLight.intensity =
                    Mathf.Lerp(.32f, 2.48f, day) *
                    current.sun * (1f - twilight * .14f) + lightning * 3.8f;
                SunLight.shadowStrength = Mathf.Lerp(.58f, .88f, day)
                                          * (1f - clouds * .22f);
                RenderSettings.sun = SunLight;
                sunDirection = -SunLight.transform.forward;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity =
                (.0042f + current.mist * .0037f + night * .0015f)
                * FogMultiplier;
            RenderSettings.fogColor = Color.Lerp(
                horizon, sky, .48f + clouds * .22f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor =
                sky * (.72f + current.glow * .14f);
            RenderSettings.ambientEquatorColor =
                Color.Lerp(horizon, sky, .36f) * .62f;
            RenderSettings.ambientGroundColor =
                Color.Lerp(new Color(.032f, .042f, .092f),
                    new Color(.12f, .13f, .20f), day);
            RenderSettings.reflectionIntensity =
                .52f + day * .39f + current.wet * .16f;

            Material skyMat = runtimeSky ? runtimeSky : SkyMaterial;
            if (skyMat)
            {
                if (RenderSettings.skybox != skyMat)
                    RenderSettings.skybox = skyMat;

                if (skyMat.HasProperty(SkyTint))
                    skyMat.SetColor(SkyTint,
                        Color.Lerp(new Color(.31f, .37f, .53f),
                            sky, .63f));

                if (skyMat.HasProperty(Ground))
                    skyMat.SetColor(Ground, horizon * .68f);

                if (skyMat.HasProperty(Exposure))
                    skyMat.SetFloat(Exposure,
                        Mathf.Lerp(.26f, 1.08f, day) *
                        (1f - clouds * .23f) + lightning * .55f);

                if (skyMat.HasProperty(Atmosphere))
                    skyMat.SetFloat(Atmosphere,
                        .83f + twilight * .41f + clouds * .39f);

                if (skyMat.HasProperty("_SunDir"))
                    skyMat.SetVector("_SunDir", new Vector4(sunDirection.x, sunDirection.y, sunDirection.z, 0f));
                if (skyMat.HasProperty("_Day"))
                    skyMat.SetFloat("_Day", day);
                if (skyMat.HasProperty("_Night"))
                    skyMat.SetFloat("_Night", night);
                if (skyMat.HasProperty("_Dusk"))
                    skyMat.SetFloat("_Dusk", twilight);
                if (skyMat.HasProperty("_CloudCover"))
                    skyMat.SetFloat("_CloudCover", Mathf.Clamp(current.cloud * 0.9f + 0.18f, 0.25f, 1.25f));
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

            float lanternAmount = Mathf.Clamp01(
                .1f + night * .95f + twilight * .79f +
                current.cloud * .12f + current.glow * .20f);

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
                bloom.threshold.Override(.98f);
                bloom.scatter.Override(.62f);
                bloom.intensity.Override(
                    .30f + twilight * .15f + night * .18f +
                    current.glow * .21f);
                bloom.tint.Override(Color.Lerp(
                    new Color(1f, .92f, .82f), new Color(1f, .82f, .64f), twilight * .55f));
            }

            if (grading != null)
            {
                grading.postExposure.Override(
                    .08f - night * .14f - current.storm * .16f);
                grading.contrast.Override(12f + twilight * 3f - clouds * 3f);
                grading.saturation.Override(
                    9f + current.warmth * 7f - clouds * 6f);
                grading.colorFilter.Override(Color.Lerp(
                    Color.white, temperature, thermal * .16f));
            }

            Shader.SetGlobalFloat("_SanctuaryWetness", current.wet);
            Shader.SetGlobalFloat("_SanctuaryWind", current.wind);
            Shader.SetGlobalFloat("_SanctuarySnow", current.snow);
            Shader.SetGlobalFloat("_SanctuaryNight", night);
            Shader.SetGlobalFloat("_SanctuaryCloud", clouds);
        }

        private Material MakeParticleMaterial(bool leaf)
        {
            Shader shader = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!ParticleMaterialTemplate && !shader) return null;

            Material mat = ParticleMaterialTemplate
                ? new Material(ParticleMaterialTemplate)
                : new Material(shader);

            mat.name = leaf ? "Afterlight • Petal Silk" : "Afterlight • Soft Spray";
            mat.hideFlags = HideFlags.DontSave;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            if (mat.HasProperty(BaseColor)) mat.SetColor(BaseColor, Color.white);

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
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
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

            rain = MakeSystem("01 • Rain Streaks", effectsRoot,
                Vector3.up * 9f, new Vector3(24f, 3f, 24f),
                1300, 1.15f, .035f,
                new Color(.69f, .85f, 1f, .58f), softMaterial);
            var rainRenderer = rain.GetComponent<ParticleSystemRenderer>();
            rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            rainRenderer.lengthScale = 2.8f;
            rainRenderer.velocityScale = .045f;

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

            fireflies = MakeSystem("04 • Starlight Fireflies", effectsRoot,
                Vector3.up * .65f, new Vector3(24f, 5f, 24f),
                230, 6f, .115f, new Color(1f, .86f, .42f, .95f), softMaterial);
            Turbulence(fireflies, .37f, .48f);
            Velocity(fireflies, .06f, .14f, .03f);

            int count = WaterfallAnchors == null ? 0 : WaterfallAnchors.Length;
            falls = new ParticleSystem[count * 2];
            for (int i = 0; i < count; i++)
            {
                if (!WaterfallAnchors[i]) continue;
                Transform anchor = WaterfallAnchors[i];

                ParticleSystem curtain = MakeSystem(
                    "Waterfall • Silk Cascade", anchor, Vector3.zero,
                    new Vector3(1.65f, .09f, .18f),
                    185, .94f, .135f,
                    new Color(.61f, .90f, 1f, .72f), softMaterial);
                Velocity(curtain, 0f, -3.75f, -.25f);
                var cr = curtain.GetComponent<ParticleSystemRenderer>();
                cr.renderMode = ParticleSystemRenderMode.Stretch;
                cr.velocityScale = .22f;
                cr.lengthScale = 2.8f;
                Rate(curtain, 165f);

                ParticleSystem spray = MakeSystem(
                    "Waterfall • Pearl Mist", anchor,
                    new Vector3(0f, -3.08f, -.32f),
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
            Rate(rain, current.rain * 920f * density);
            Rate(snow, current.snow * 87f * density);
            Rate(petals, current.petals * 38f * density);
            Rate(fireflies, (NightAmount * 15f + current.glow * 19f) * density);

            Velocity(rain, wind * 2.2f, -14f - current.storm * 4f, wind * .43f);
            Velocity(snow, wind * .76f, -1.24f, wind * .28f);
            Velocity(petals, wind * 1.15f, -.83f, wind * .41f);
        }

        private void OnDestroy()
        {
            if (runtimeSky && RenderSettings.skybox == runtimeSky)
                RenderSettings.skybox = previousSky;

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
