using System.IO;
using CoastalSanctuary.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CoastalSanctuary.Editor
{
    public static class SanctuaryQuickSetup
    {
        private const string ScenePath = "Assets/CoastalSanctuary/Scenes/CoastalSanctuary.unity";
        private const string MoodAssetPath = "Assets/CoastalSanctuary/Settings/AfterlightMoodProfile.asset";

        [MenuItem("Coastal Sanctuary/1. Build Starter Scene")]
        public static void BuildStarterScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Twilight directional sun
            var sunGo = new GameObject("Twilight Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.72f, 0.48f);
            sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(26f, -34f, 0f);

            // Global Post-Processing Volume (ACES + Bloom)
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            volume.sharedProfile = profile;
            AssetDatabase.CreateAsset(profile, "Assets/CoastalSanctuary/Settings/SanctuaryVolume.asset");

            // Mood profile asset
            var mood = ScriptableObject.CreateInstance<AfterlightMoodProfile>();
            AssetDatabase.CreateAsset(mood, MoodAssetPath);
            mood.ApplyToScene(WeatherPresetId.DuskHarbor, sun);

            // Plaza & Ocean base planes
            var plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plaza.name = "Sanctuary Plaza Base";
            plaza.transform.position = new Vector3(0f, -0.25f, 0f);
            plaza.transform.localScale = new Vector3(48f, 0.25f, 48f);

            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean Surface";
            ocean.transform.position = new Vector3(0f, -1.6f, 0f);
            ocean.transform.localScale = new Vector3(30f, 1f, 30f);

            // Hero anchor
            var heroAnchor = new GameObject("HeroAnchor");
            heroAnchor.transform.position = Vector3.zero;
            var cc = heroAnchor.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.35f;
            heroAnchor.AddComponent<ThirdPersonHeroController>();

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.transform.position = new Vector3(0f, 2.2f, -4.6f);
            camGo.transform.LookAt(new Vector3(0f, 1.25f, 0f));
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Coastal Sanctuary] Starter scene saved to " + ScenePath);
        }

        [MenuItem("Coastal Sanctuary/2. Verify Bundled Assets")]
        public static void VerifyBundledAssets()
        {
            string[] expected =
            {
                "Assets/CoastalSanctuary/Art/Characters/Roxie.glb",
                "Assets/CoastalSanctuary/Art/Characters/Lyra.glb",
                "Assets/CoastalSanctuary/Art/Characters/Traveler.vrm",
                "Assets/CoastalSanctuary/Art/Characters/Yuna.vrm",
                "Assets/CoastalSanctuary/Art/Characters/Mira.vrm",
                "Assets/CoastalSanctuary/Art/Characters/Orla.vrm",
                "Assets/CoastalSanctuary/Art/Weapons/Astrolabe.glb",
                "Assets/CoastalSanctuary/Art/Environment/coastal.glb"
            };
            int missing = 0;
            foreach (var path in expected)
            {
                if (!File.Exists(path))
                {
                    Debug.LogError("[Coastal Sanctuary] Missing asset: " + path);
                    missing++;
                }
            }
            Debug.Log($"[Coastal Sanctuary] Asset check complete. Missing={missing}");
        }
    }
}
