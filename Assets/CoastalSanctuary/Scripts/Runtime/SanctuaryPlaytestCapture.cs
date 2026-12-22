using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    // Activates when launched with "-playtestCapture <dir>" to verify live v18 Play Mode:
    // unobstructed peaceful Hub (01/02/03/04/05/09), ALL 6 Flow hero portraits & crisp Vietnamese UI (06/08/11),
    // dedicated Offshore Combat Arena + Boss 2204 (07), and spectacular 5-skill elemental VFX (07/10).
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

            for (int i = 0; i < 30; i++) yield return null;

            // --- PART A: Peaceful Sanctuary Hub (Sảnh Chung — ZERO enemies/bosses!) ---
            if (cam != null)
            {
                if (rig != null) rig.enabled = false;
                SetHudVisible(false);
                if (weather != null) { weather.AutoCycleTime = false; weather.SetWeather(0); weather.SetTime(16.8f); }

                // 01: Clear hero shot positioned IN FRONT of foreground planter — Alicia 100% unobstructed!
                if (combat != null) combat.TeleportTo(new Vector3(0.4f, 0.08f, 6.2f), 22f);
                cam.transform.position = new Vector3(-1.4f, 2.05f, 9.6f);
                cam.transform.LookAt(new Vector3(7.4f, 3.1f, -9.5f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 16; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("01-afterlight-plaza-mirror.png");

                // 02: Coastal Café 2-story close-up (wet granite specular broken at matte mortar seams)
                cam.transform.position = new Vector3(6.8f, 2.35f, 9.2f);
                cam.transform.LookAt(new Vector3(19.5f, 3.0f, -0.2f));
                cam.fieldOfView = 50f;
                for (int i = 0; i < 12; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("02-afterlight-cafe-pbr.png");

                // 03: Wide elevated panoramic vista of the whole Sanctuary + Offshore Battle Arenas!
                cam.transform.position = new Vector3(-30f, 26f, 44f);
                cam.transform.LookAt(new Vector3(4f, 3.5f, 2f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 12; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("03-afterlight-coastal-vista.png");

                // 09: Twilight Rain wet reflections + warm lantern streaks + fine raindrops
                if (weather != null) { weather.SetWeather(3); weather.SetTime(18.6f); }
                if (combat != null) combat.TeleportTo(new Vector3(0.4f, 0.08f, 6.2f), 22f);
                cam.transform.position = new Vector3(-1.4f, 2.05f, 9.6f);
                cam.transform.LookAt(new Vector3(7.4f, 3.1f, -9.5f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 18; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("09-afterlight-rain-wet.png");

                // Restore golden-hour framing + live HUD
                if (weather != null) { weather.SetWeather(0); weather.SetTime(16.8f); }
                SetHudVisible(true);
                if (combat != null) combat.TeleportTo(new Vector3(0.4f, 0.08f, 6.2f), 22f);
                cam.transform.position = new Vector3(-1.4f, 2.05f, 9.6f);
                cam.transform.LookAt(new Vector3(7.4f, 3.1f, -9.5f));
                cam.fieldOfView = 52f;
                for (int i = 0; i < 14; i++) yield return null;
            }

            // --- PART B: Live HUD & All 6 New Google Flow Hero Portraits + Clean Vietnamese Typography ---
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

                ui.OpenModalForPreview("map");
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("12-playmode-world-map-ui.png");

                ui.OpenModalForPreview("none");
                for (int i = 0; i < 8; i++) yield return null;
            }

            // 05: Crisp front close-up of Alicia VRM in bright sunlit plaza (check Genshin face/hair/dress lighting!)
            if (combat != null && cam != null)
            {
                Vector3 basePos = combat.transform.position;
                Vector3 fwd = combat.transform.forward;
                Vector3 right = combat.transform.right;
                Vector3 focus = basePos + Vector3.up * 1.15f;
                cam.transform.position = basePos + fwd * 2.15f + right * 0.25f + Vector3.up * 1.32f;
                cam.transform.LookAt(focus);
                cam.fieldOfView = 35f;
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("05-playmode-alicia-closeup.png");
            }

            // --- PART C: DEDICATED OFFSHORE COMBAT ARENA + Boss 2204 + Spectacular 5-Skill VFX! ---
            if (boss != null && cam != null && combat != null)
            {
                boss.StartMode(GameModeType.WorldBoss, 0, 0, StageDifficulty.Normal, 1);
                for (int i = 0; i < 18; i++) yield return null;

                // 07: Boss 2204 inside Offshore_AstralCrown Arena + Ultimate R Celestial Vortex + crisp Boss HP Banner!
                combat.TriggerSkill(4); // R - Celestial Vortex Ultimate
                boss.ApplyPlayerAttack(combat.transform.position + combat.transform.forward * 2.5f, 10f, 340f, true, true);
                Vector3 heroPos = combat.transform.position;
                var bossObj = GameObject.Find("Abyssal Rift Warden");
                Vector3 targetPos = bossObj != null ? bossObj.transform.position : heroPos + combat.transform.forward * 7f;
                Vector3 midPoint = Vector3.Lerp(heroPos, targetPos, 0.50f) + Vector3.up * 1.7f;
                Vector3 dir = targetPos - heroPos; dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                cam.transform.position = heroPos - dir * 4.2f + side * 5.4f + Vector3.up * 3.4f;
                cam.transform.LookAt(midPoint);
                cam.fieldOfView = 54f;
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("07-playmode-boss2204-combat.png");

                // 10: Elemental Skills Showcase (E Astral Aegis + X Starfall Meteor + Q Tidal Wave!)
                combat.TriggerSkill(3); // E - Astral Aegis
                yield return null; yield return null;
                combat.TriggerSkill(2); // X - Starfall Meteor
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("10-playmode-skill-vfx-showcase.png");
            }

            Debug.Log("[PlaytestCapture] Finished capturing " + captured + " live v18 Vulkan screenshots to " + outputDir);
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
