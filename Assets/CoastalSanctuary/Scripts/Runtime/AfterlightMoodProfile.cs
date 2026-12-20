using System;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    public enum WeatherPresetId
    {
        DuskHarbor,
        SapphireTwilight,
        GoldenDawn,
        StarlightMist,
        ClearNoon,
        AmberRain,
        MoonlitTide,
        Cloudbreak,
        LanternEvening,
        StormFront
    }

    [Serializable]
    public struct MoodSettings
    {
        public WeatherPresetId id;
        public string labelVi;
        [Range(0f, 24f)] public float hour;
        public Color sunColor;
        public float sunIntensity;
        public Color fogColor;
        public float fogDensity;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public float bloomIntensity;
    }

    /// <summary>
    /// Stores the 10 Afterlight-inspired Coastal Sanctuary lighting & weather moods.
    /// </summary>
    [CreateAssetMenu(fileName = "AfterlightMoodProfile", menuName = "Coastal Sanctuary/Afterlight Mood Profile")]
    public class AfterlightMoodProfile : ScriptableObject
    {
        public MoodSettings[] presets =
        {
            new MoodSettings
            {
                id = WeatherPresetId.DuskHarbor,
                labelVi = "Hoàng hôn bến cảng",
                hour = 17.5f,
                sunColor = new Color(1.0f, 0.72f, 0.48f),
                sunIntensity = 2.6f,
                fogColor = new Color(0.24f, 0.28f, 0.38f),
                fogDensity = 0.0085f,
                ambientSky = new Color(0.32f, 0.38f, 0.56f),
                ambientEquator = new Color(0.45f, 0.36f, 0.34f),
                ambientGround = new Color(0.14f, 0.16f, 0.22f),
                bloomIntensity = 0.35f
            },
            new MoodSettings
            {
                id = WeatherPresetId.SapphireTwilight,
                labelVi = "Chạng vạng xanh ngọc",
                hour = 19.0f,
                sunColor = new Color(0.55f, 0.70f, 1.0f),
                sunIntensity = 1.4f,
                fogColor = new Color(0.09f, 0.14f, 0.26f),
                fogDensity = 0.011f,
                ambientSky = new Color(0.14f, 0.22f, 0.42f),
                ambientEquator = new Color(0.18f, 0.24f, 0.38f),
                ambientGround = new Color(0.07f, 0.09f, 0.15f),
                bloomIntensity = 0.45f
            },
            new MoodSettings
            {
                id = WeatherPresetId.GoldenDawn,
                labelVi = "Bình minh vàng",
                hour = 6.5f,
                sunColor = new Color(1.0f, 0.84f, 0.62f),
                sunIntensity = 2.4f,
                fogColor = new Color(0.62f, 0.58f, 0.56f),
                fogDensity = 0.007f,
                ambientSky = new Color(0.56f, 0.64f, 0.78f),
                ambientEquator = new Color(0.66f, 0.58f, 0.48f),
                ambientGround = new Color(0.24f, 0.22f, 0.22f),
                bloomIntensity = 0.30f
            },
            new MoodSettings
            {
                id = WeatherPresetId.StarlightMist,
                labelVi = "Sương ánh sao",
                hour = 22.0f,
                sunColor = new Color(0.68f, 0.80f, 1.0f),
                sunIntensity = 0.9f,
                fogColor = new Color(0.07f, 0.10f, 0.18f),
                fogDensity = 0.014f,
                ambientSky = new Color(0.10f, 0.15f, 0.28f),
                ambientEquator = new Color(0.12f, 0.18f, 0.28f),
                ambientGround = new Color(0.05f, 0.07f, 0.12f),
                bloomIntensity = 0.50f
            }
        };

        public void ApplyToScene(WeatherPresetId id, Light sunLight)
        {
            foreach (var mood in presets)
            {
                if (mood.id != id) continue;
                if (sunLight != null)
                {
                    sunLight.color = mood.sunColor;
                    sunLight.intensity = mood.sunIntensity;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = mood.fogColor;
                RenderSettings.fogDensity = mood.fogDensity;
                RenderSettings.ambientSkyColor = mood.ambientSky;
                RenderSettings.ambientEquatorColor = mood.ambientEquator;
                RenderSettings.ambientGroundColor = mood.ambientGround;
                return;
            }
        }
    }
}
