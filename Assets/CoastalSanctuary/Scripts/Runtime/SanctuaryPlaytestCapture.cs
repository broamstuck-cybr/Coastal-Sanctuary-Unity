using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    // Activates when launched with "-playtestCapture <dir>" to capture live Play Mode cinematic Afterlight vistas,
    // animated Alicia VRM hero poses, Boss 2204 combat, rain reflections, and ALL 100% Google Flow Fantasy UI screens.
    public class SanctuaryPlaytestCapture : MonoBehaviour
    {
        private string outputDir;
        private int captured;

        private void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-playtestCapture")
                {
                    outputDir = args[i + 1];
                    break;
                }
            }

            if (string.IsNullOrEmpty(outputDir))
                return;

            Directory.CreateDirectory(outputDir);
            StartCoroutine(RunCaptureSequence());
        }

        private IEnumerator RunCaptureSequence()
        {
            for (int i = 0; i < 24; i++) yield return null;

            var combat = FindFirstObjectByType<GenshinCombatController>();
            var ui = FindFirstObjectByType<GenshinUIManager>();
            var boss = FindFirstObjectByType<CampaignBossDirector>();
            var weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<GenshinCameraRig>() : null;
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            void SetHudVisible(bool visible)
            {
                foreach (var c in canvases) c.enabled = visible;
            }

            if (combat != null)
                combat.SetMode(GameScreenMode.Play);

            // Wait for AliciaAnimator & SpringBones to settle nicely out of bind pose
            for (int i = 0; i < 35; i++) yield return null;

            // --- PART A: Pure Cinema Afterlight Environment Shots (HUD Hidden, Live Play Mode!) ---
            if (cam != null)
            {
                if (rig != null) rig.enabled = false;
                SetHudVisible(false);
                if (weather != null) { weather.AutoCycleTime = false; weather.SetWeather(1); weather.SetTime(17.15f); }

                // 01: Iconic diagonal Afterlight vaulted skylight + golden shafts + turquoise pool mirror + NW Observatory & bay
                cam.transform.position = new Vector3(7.6f, 2.55f, 8.2f);
                cam.transform.LookAt(new Vector3(-4.2f, 2.1f, -3.5f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 14; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("01-afterlight-plaza-mirror.png");

                // 02: Warm amber East Café arcade + walnut/marble bar + glowing lanterns reflecting on wet slate mortar joints
                cam.transform.position = new Vector3(-5.8f, 2.15f, 6.8f);
                cam.transform.LookAt(new Vector3(10.6f, 1.9f, -1.2f));
                cam.fieldOfView = 50f;
                for (int i = 0; i < 12; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("02-afterlight-cafe-pbr.png");

                // 03: Wide elevated panoramic 260m Coastal Bay vista (vaulted hall, exterior terrace, observatory spire, town, sea cliffs)
                cam.transform.position = new Vector3(-28f, 22f, 38f);
                cam.transform.LookAt(new Vector3(4f, 3.0f, -18f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 12; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("03-afterlight-coastal-vista.png");

                // 09: Twilight Rain wet reflections + warm lantern streaks + fine raindrops
                if (weather != null) { weather.SetWeather(3); weather.SetTime(18.6f); }
                cam.transform.position = new Vector3(-5.2f, 2.1f, 7.6f);
                cam.transform.LookAt(new Vector3(3.4f, 1.4f, -3.2f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 18; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("09-afterlight-rain-wet.png");

                // Restore clear golden-hour weather & live camera rig for HUD/gameplay shots
                if (weather != null) { weather.SetWeather(0); weather.SetTime(17.25f); }
                SetHudVisible(true);
                if (rig != null) rig.enabled = true;
                for (int i = 0; i < 14; i++) yield return null;
            }

            // --- PART B: Live Gameplay HUD & 100% Google Flow Chrome Modals ---
            yield return new WaitForEndOfFrame();
            CaptureFile("04-playmode-alicia-idle-hud.png");

            if (ui != null)
            {
                ui.OpenModalForPreview("modes");
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("06-playmode-los1-modes-ui.png");

                ui.OpenModalForPreview("heroes");
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("08-playmode-equipment-runes-ui.png");

                ui.OpenModalForPreview("shop");
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("11-playmode-shop-forge-ui.png");

                ui.OpenModalForPreview("none");
                for (int i = 0; i < 8; i++) yield return null;
            }

            // 05: Crisp front close-up of Alicia VRM in natural mocap idle stance inside the golden-hour colonnade
            if (combat != null && cam != null)
            {
                if (rig != null) rig.enabled = false;
                Vector3 basePos = combat.transform.position;
                Vector3 fwd = combat.transform.forward;
                Vector3 right = combat.transform.right;
                Vector3 focus = basePos + Vector3.up * 1.16f;
                cam.transform.position = basePos + fwd * 2.25f + right * 0.35f + Vector3.up * 1.36f;
                cam.transform.LookAt(focus);
                cam.fieldOfView = 34f;
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("05-playmode-alicia-closeup.png");
            }

            // 07: Live Boss 2204 battle clearly framing Boss 2204, Alicia, AND the new Google Flow Boss HP Banner!
            if (boss != null && cam != null && combat != null)
            {
                boss.StartMode(GameModeType.WorldBoss, 0, 0, StageDifficulty.Normal, 1);
                for (int i = 0; i < 18; i++) yield return null;
                combat.TriggerSkill(1);
                boss.ApplyPlayerAttack(combat.transform.position + combat.transform.forward * 2f, 8f, 120f, false, true);

                Vector3 heroPos = combat.transform.position;
                // Find the spawned Boss 2204 transform so we frame both hero & boss reliably!
                var bossObj = GameObject.Find("Abyssal Rift Warden");
                Vector3 targetPos = bossObj != null ? bossObj.transform.position : heroPos + combat.transform.forward * 6.5f;
                Vector3 midPoint = Vector3.Lerp(heroPos, targetPos, 0.55f) + Vector3.up * 1.6f;
                Vector3 dir = (targetPos - heroPos);
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                cam.transform.position = heroPos - dir * 3.8f + side * 4.4f + Vector3.up * 3.2f;
                cam.transform.LookAt(midPoint);
                cam.fieldOfView = 52f;
                for (int i = 0; i < 14; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("07-playmode-boss2204-combat.png");
            }

            Debug.Log("[PlaytestCapture] Finished capturing " + captured + " live Vulkan screenshots to " + outputDir);
            Application.Quit(0);
        }

        private void CaptureFile(string name)
        {
            string path = Path.Combine(outputDir, name);
            ScreenCapture.CaptureScreenshot(path, 1);
            captured++;
            Debug.Log("[PlaytestCapture] Saved " + path);
        }
    }
}
