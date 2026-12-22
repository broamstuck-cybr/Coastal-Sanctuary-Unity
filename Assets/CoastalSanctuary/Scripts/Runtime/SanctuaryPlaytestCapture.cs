using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    public class SanctuaryPlaytestCapture : MonoBehaviour
    {
        const int Width = 1920, Height = 1080;
        static readonly Vector3 PlazaStone = new(-1.5f, .08f, -9.5f);
        string outputDir;
        int captured;

        void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-playtestCapture");
            if (flag < 0 || flag + 1 >= args.Length) return;
            outputDir = args[flag + 1];
            Directory.CreateDirectory(outputDir);
            Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
            // WHY: Cast timing must stay repeatable even on a slow Vulkan device.
            Time.captureFramerate = 30;
            StartCoroutine(RunCaptureSequence());
        }

        IEnumerator RunCaptureSequence()
        {
            for (int i = 0; i < 24; i++) yield return null;
            if (Screen.width != Width || Screen.height != Height)
            {
                Screen.SetResolution(Width, Height, FullScreenMode.FullScreenWindow);
                for (int i = 0; i < 12; i++) yield return null;
            }
            if (Screen.width != Width || Screen.height != Height)
            {
                Debug.LogError($"[PlaytestCapture] Expected {Width}x{Height}, got {Screen.width}x{Screen.height}.");
                Application.Quit(1);
                yield break;
            }

            var combat = FindFirstObjectByType<GenshinCombatController>();
            var ui = FindFirstObjectByType<GenshinUIManager>();
            var boss = FindFirstObjectByType<CampaignBossDirector>();
            var weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            var cam = Camera.main;
            if (!combat || !ui || !boss || !weather || !cam || !combat.HeroModels[2])
            {
                Debug.LogError("[PlaytestCapture] Incomplete scene or missing Alicia.");
                Application.Quit(1);
                yield break;
            }
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            void SetHudVisible(bool visible)
            {
                foreach (var canvas in canvases)
                    if (canvas) canvas.enabled = visible;
            }

            void Frame(Vector3 eye, Vector3 focus, float fov)
            {
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus-eye));
                cam.fieldOfView = fov;
            }

            void Plaza()
            {
                // WHY: The pool ends at radius 8.25. This tile clears both the rim and the planter.
                combat.TeleportTo(PlazaStone, 195f);
                Frame(new Vector3(-3.48f, 1.42f, -12.92f), new Vector3(8.6f, .32f, .5f), 48f);
            }

            combat.SetMode(GameScreenMode.Play);
            combat.MeleeHeroIndex = 2;
            combat.SetActiveHeroModel(2);
            if (combat.CameraRig) combat.CameraRig.enabled = false;
            SetHudVisible(false);
            weather.AutoCycleTime = false;
            weather.WeatherBlendSeconds = .24f;
            weather.SetWeather(0);
            weather.SetTime(16.8f);
            Plaza();
            yield return Shot("00-afterlight-4k-hero.png", 30, 2);
            yield return Shot("01-afterlight-plaza-mirror.png", 3);

            Frame(new Vector3(6.8f, 2.35f, 9.2f), new Vector3(19.5f, 3f, -.2f), 50f);
            yield return Shot("02-afterlight-cafe-pbr.png", 12);

            Frame(new Vector3(0f, 59f, -110f), new Vector3(0f, 1f, -43f), 60f);
            yield return Shot("03-afterlight-coastal-vista.png", 12);

            // Dedicated front hero close-up of the new Google Flow + Blender Astral Rift Gate!
            Frame(new Vector3(0f, 7.6f, 6.2f), new Vector3(0f, 11.4f, 26f), 46f);
            yield return Shot("16-v21-rift-gate-closeup.png", 14);

            weather.SetWeather(3);
            weather.SetTime(20.15f);
            Plaza();
            yield return Shot("09-afterlight-rain-wet.png", 42);

            weather.SetWeather(0);
            weather.SetTime(16.8f);
            SetHudVisible(true);
            yield return Shot("04-playmode-alicia-idle-hud.png", 38);

            ui.OpenModalForPreview("modes");
            yield return Shot("06-playmode-los1-modes-ui.png", 10);
            ui.OpenModalForPreview("heroes");
            yield return Shot("08-playmode-equipment-runes-ui.png", 10);
            ui.OpenModalForPreview("shop");
            yield return Shot("11-playmode-shop-forge-ui.png", 10);
            ui.OpenModalForPreview("map");
            yield return Shot("12-playmode-world-map-ui.png", 10);
            ui.OpenModalForPreview("none");
            combat.SetActiveHeroModel(2);
            Plaza();
            SetHudVisible(false);
            for (int i = 0; i < 8; i++) yield return null;

            Vector3 pos = combat.transform.position;
            Frame(pos + combat.transform.forward*2.25f + combat.transform.right*.32f + Vector3.up*1.38f,
                pos + Vector3.up*1.13f, 36f);
            yield return Shot("05-playmode-alicia-closeup.png", 14);

            SetHudVisible(true);
            boss.StartMode(GameModeType.WorldBoss, 0, 0, StageDifficulty.Normal, 1);
            if (!boss.IsBossAlive)
            {
                Debug.LogError("[PlaytestCapture] Boss 2204 unavailable.");
                Application.Quit(1);
                yield break;
            }
            Vector3 dir = (boss.transform.position - combat.transform.position).normalized;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            combat.TeleportTo(boss.transform.position - dir*8.55f, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 5; i++) yield return null;
            combat.TriggerSkill(4);
            Vector3 hero = combat.transform.position;
            Vector3 center = hero + dir*3.58f;
            Frame(center + side*9.35f - dir*2.35f + Vector3.up*4.30f, center + Vector3.up*1.42f, 43f);
            yield return Shot("07-playmode-boss2204-combat.png", 14);

            // WHY: Finish the vortex, then leave room for both the cast lock and the shield hit stop.
            for (int i = 0; i < 35; i++) yield return null;
            combat.TriggerSkill(3);
            for (int i = 0; i < 16; i++) yield return null;
            combat.TriggerSkill(2);
            // WHY: K unlocks at 0.34 s. Cast before X pauses the attacker at 0.39 s.
            for (int i = 0; i < 11; i++) yield return null;
            combat.TriggerSkill(0);
            if (combat.SkillCooldowns[0] <= 0f || combat.SkillCooldowns[2] <= 0f ||
                combat.SkillCooldowns[3] <= 0f || combat.SkillCooldowns[4] <= 0f)
            {
                Debug.LogError("[PlaytestCapture] Incomplete skill sequence.");
                Application.Quit(1);
                yield break;
            }
            Vector3 midpoint = Vector3.Lerp(combat.transform.position, boss.transform.position, .47f);
            Frame(midpoint + side*7.1f - dir*2.2f + Vector3.up*3.65f, midpoint + Vector3.up*1.38f, 49f);
            yield return Shot("10-playmode-skill-vfx-showcase.png", 8);

            Debug.Log($"[PlaytestCapture] {captured} images in {outputDir}");
            Application.Quit(captured == 13 ? 0 : 1);
        }

        IEnumerator Shot(string name, int frames, int scale = 1)
        {
            for (int i = 0; i < frames; i++) yield return null;
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outputDir, name);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path, scale);
            yield return null;
            for (int i = 0; i < 60 && !File.Exists(path); i++) yield return null;
            if (!File.Exists(path) || !MatchesSize(path, Width*scale, Height*scale))
            {
                Debug.LogError($"[PlaytestCapture] Missing or wrong size: {name}");
                yield break;
            }
            captured++;
            Debug.Log($"[PlaytestCapture] {name} {Width*scale}x{Height*scale}");
        }

        static bool MatchesSize(string path, int width, int height)
        {
            // WHY: PNG stores width and height as big-endian integers at offset 16.
            using var file = File.OpenRead(path);
            if (file.Length < 24) return false;
            file.Position = 16;
            int ReadDimension() => (file.ReadByte() << 24) | (file.ReadByte() << 16) |
                (file.ReadByte() << 8) | file.ReadByte();
            return ReadDimension() == width && ReadDimension() == height;
        }
    }
}
