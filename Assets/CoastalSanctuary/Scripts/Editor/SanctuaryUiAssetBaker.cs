using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.TextCore.LowLevel;
using CoastalSanctuary.Runtime;

namespace CoastalSanctuary.Editor
{
    public static class SanctuaryUiAssetBaker
    {
        public const string FontsDir = "Assets/CoastalSanctuary/Art/UI/Fonts";
        public const string HeadingSdfPath = FontsDir + "/CoastalHeading_SDF.asset";
        public const string BodySdfPath = FontsDir + "/CoastalBody_SDF.asset";
        public const string MinimapDir = "Assets/CoastalSanctuary/Art/UI/Minimap";
        public const string MinimapPath = MinimapDir + "/sanctuary_minimap_topdown.png";
        private const int MinimapSize = 2048;
        public static readonly Vector2 MinimapCenter = new Vector2(0f, -18f);
        public const float MinimapHalfExtent = 72f;

        private const string VietnameseLower =
            "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ";
        private const string VietnameseMarks = "\u0300\u0301\u0303\u0309\u0323\u0302\u0306\u031B";
        private const string ExtraSymbols = "·—–…×÷±°•";

        public static void BakeAndWireFonts(GenshinUIManager ui)
        {
            if (ui == null) return;

            string headingTtf = FontsDir + "/BeVietnamPro-SemiBold.ttf";
            string bodyTtf = FontsDir + "/NotoSans-Medium.ttf";

            ui.HeadingTmpFont = CreateOrUpdateSdfAsset(headingTtf, HeadingSdfPath);
            ui.BodyTmpFont = CreateOrUpdateSdfAsset(bodyTtf, BodySdfPath);
            EditorUtility.SetDirty(ui);
        }

        private static TMP_FontAsset CreateOrUpdateSdfAsset(string ttfPath, string assetPath)
        {
            if (!File.Exists(ttfPath))
                throw new FileNotFoundException("Missing UI font", ttfPath);

            AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceSynchronousImport);
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
                throw new InvalidOperationException("Could not load UI font " + ttfPath);

            var fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 72, 7, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, false);

            if (fontAsset == null)
                throw new InvalidOperationException("TMP_FontAsset.CreateFontAsset failed for " + ttfPath);

            fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
            string chars = BuildCharacterSet();
            if (!fontAsset.TryAddCharacters(chars, out string missing, true) || !fontAsset.atlasTexture || !fontAsset.material)
                throw new InvalidOperationException($"Incomplete UI font {ttfPath}, missing glyphs: {missing}");

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                fontAsset.atlasTexture.Apply(false, false);
            }
            Debug.Log($"[UiAssetBaker] {fontAsset.name} glyphs={fontAsset.glyphTable.Count} chars={fontAsset.characterTable.Count} atlas={fontAsset.atlasTexture?.width}x{fontAsset.atlasTexture?.height}");

            // WHY: Replace the previous atlas only after validating the new glyphs.
            if (File.Exists(assetPath))
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.atlasTexture != null)
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                ShaderUtilities.GetShaderPropertyIDs();
                fontAsset.material.EnableKeyword("UNDERLAY_ON");
                fontAsset.material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.78f));
                fontAsset.material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                fontAsset.material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
                fontAsset.material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.04f);
                fontAsset.material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("[UiAssetBaker] Baked Vietnamese TMP SDF font: " + assetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        private static string BuildCharacterSet()
        {
            var sb = new StringBuilder(320);
            for (int c = 32; c <= 126; c++) sb.Append((char)c);
            sb.Append(VietnameseLower);
            sb.Append(VietnameseLower.ToUpperInvariant());
            sb.Append(VietnameseMarks);
            sb.Append(ExtraSymbols);
            return sb.ToString();
        }

        public static void BakeAndWireTopDownMinimap(
            GenshinUIManager ui, SanctuaryWeatherManager weather, GameObject playerRoot)
        {
            if (ui == null) return;

            Directory.CreateDirectory(MinimapDir);

            bool headless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            bool preserve = File.Exists(MinimapPath) &&
                (headless || new FileInfo(MinimapPath).Length > 1024 * 1024);
            if (!preserve)
            {
                if (headless)
                    throw new FileNotFoundException("Headless import requires an existing minimap.", MinimapPath);
                RenderTopDownMinimap(weather, playerRoot);
            }

            AssetDatabase.ImportAsset(MinimapPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(MinimapPath) as TextureImporter;
            if (!importer)
                throw new InvalidOperationException("Missing minimap importer for " + MinimapPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = false;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = MinimapSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            ui.MinimapMapTexture = AssetDatabase.LoadAssetAtPath<Sprite>(MinimapPath);
            if (!ui.MinimapMapTexture)
                throw new InvalidOperationException("Could not load minimap sprite " + MinimapPath);
            ui.MinimapWorldCenter = MinimapCenter;
            ui.MinimapHalfExtent = MinimapHalfExtent;
            EditorUtility.SetDirty(ui);
            Debug.Log("[UiAssetBaker] Imported top-down minimap: " + MinimapPath);
        }

        private static void RenderTopDownMinimap(SanctuaryWeatherManager weather, GameObject playerRoot)
        {
            int prevWeather = weather ? weather.WeatherIndex : 0;
            float prevTime = weather ? weather.TimeOfDay : SanctuaryWeatherManager.PlazaHour;
            bool prevPlayerActive = playerRoot && playerRoot.activeSelf;

            if (playerRoot) playerRoot.SetActive(false);

            if (weather)
            {
                weather.SetWeather(1);
                weather.SetTime(13.2f);
                weather.ApplyPreview();
            }

            const int size = MinimapSize;
            var hdrRt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1
            };
            hdrRt.Create();

            var srgbRt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1
            };
            srgbRt.Create();

            var camGo = new GameObject("__MinimapBakerCam");
            camGo.transform.position = new Vector3(MinimapCenter.x, 110f, MinimapCenter.y);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = MinimapHalfExtent;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 240f;
            cam.aspect = 1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.16f, 0.25f, 1f);
            cam.targetTexture = hdrRt;
            cam.allowHDR = true;

            var hd = camGo.AddComponent<HDAdditionalCameraData>();
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR = new Color(0.06f, 0.14f, 0.24f, 1f);
            hd.customRenderingSettings = true;
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.AtmosphericScattering] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.AtmosphericScattering, false);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Volumetrics] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Volumetrics, false);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Bloom] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Bloom, false);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Vignette] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Vignette, false);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.MotionBlur] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.MotionBlur, false);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.DepthOfField] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.DepthOfField, false);

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                cam.Render();
                cam.Render();
                Graphics.Blit(hdrRt, srgbRt);
                RenderTexture.active = srgbRt;
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply(false, false);

                ApplyCartographicGrade(tex);
                File.WriteAllBytes(MinimapPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(camGo);
                hdrRt.Release();
                UnityEngine.Object.DestroyImmediate(hdrRt);
                srgbRt.Release();
                UnityEngine.Object.DestroyImmediate(srgbRt);
                UnityEngine.Object.DestroyImmediate(tex);

                if (playerRoot) playerRoot.SetActive(prevPlayerActive);
                if (weather)
                {
                    weather.SetWeather(prevWeather);
                    weather.SetTime(prevTime);
                    weather.ApplyPreview();
                }
            }
        }

        // WHY: Lift deep HDR shadows into crisp Genshin-style slate-teal water & warm stone contours.
        private static void ApplyCartographicGrade(Texture2D tex)
        {
            Color32[] pixels = tex.GetPixels32();
            int w = tex.width;
            int h = tex.height;
            float[] lum = new float[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                float r = pixels[i].r / 255f;
                float g = pixels[i].g / 255f;
                float b = pixels[i].b / 255f;
                lum[i] = 0.299f * r + 0.587f * g + 0.114f * b;
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    Color32 p = pixels[idx];
                    float r = p.r / 255f;
                    float g = p.g / 255f;
                    float b = p.b / 255f;

                    // Soft shadow lift for bright legibility on a dark obsidian minimap bezel
                    r = Mathf.Pow(Mathf.Clamp01(r), 0.78f) * 0.94f + 0.04f;
                    g = Mathf.Pow(Mathf.Clamp01(g), 0.78f) * 0.96f + 0.06f;
                    b = Mathf.Pow(Mathf.Clamp01(b), 0.78f) * 0.98f + 0.09f;

                    // Crisp subtle contour edge around rooftops, bridges, pools & offshore arenas
                    if (x > 0 && x < w - 1 && y > 0 && y < h - 1)
                    {
                        float dx = Mathf.Abs(lum[idx + 1] - lum[idx - 1]);
                        float dy = Mathf.Abs(lum[idx + w] - lum[idx - w]);
                        float edge = Mathf.Clamp01((dx + dy - 0.10f) * 3.0f);
                        if (edge > 0f)
                        {
                            r = Mathf.Lerp(r, r * 0.72f, edge * 0.45f);
                            g = Mathf.Lerp(g, g * 0.78f, edge * 0.45f);
                            b = Mathf.Lerp(b, b * 0.86f, edge * 0.45f);
                        }
                    }

                    // Gentle radial map-tone warmth on land vs cool teal-blue water
                    bool waterish = b > r + 0.04f && b > g - 0.02f;
                    if (waterish)
                    {
                        r = Mathf.Lerp(r, 0.10f, 0.30f);
                        g = Mathf.Lerp(g, 0.25f, 0.25f);
                        b = Mathf.Lerp(b, 0.36f, 0.20f);
                    }
                    else
                    {
                        r = Mathf.Clamp01(r * 1.04f);
                        g = Mathf.Clamp01(g * 1.02f);
                        b = Mathf.Clamp01(b * 0.96f);
                    }

                    pixels[idx] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        255);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }
    }
}
