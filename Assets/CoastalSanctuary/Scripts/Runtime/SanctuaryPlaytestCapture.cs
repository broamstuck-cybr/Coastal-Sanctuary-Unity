using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    // Activates only when launched with "-playtestCapture <dir>" to verify live Play Mode, animations, Boss 2204, and all redesigned UI panels.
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
            for (int i = 0; i < 20; i++) yield return null;

            var combat = FindFirstObjectByType<GenshinCombatController>();
            var ui = FindFirstObjectByType<GenshinUIManager>();
            var boss = FindFirstObjectByType<CampaignBossDirector>();
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<GenshinCameraRig>() : null;

            if (combat != null)
            {
                combat.SetMode(GameScreenMode.Play);
            }

            for (int i = 0; i < 25; i++) yield return null;
            yield return new WaitForEndOfFrame();
            CaptureFile("04-playmode-roxie-idle-hud.png");

            // 1. LoS1 6.1.6 5-Mode War Table modal
            if (ui != null)
            {
                ui.OpenModalForPreview("modes");
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("06-playmode-los1-modes-ui.png");

                // 2. Hero + 6-Slot Equipment / Rune UI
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

            // 2b. Living-world view showing Café NPC, Treasure Chest, Stone Lanterns, Harbor Statue & Seagulls
            if (cam != null)
            {
                if (rig != null) rig.enabled = false;
                cam.transform.position = new Vector3(-2.5f, 5.8f, -15.2f);
                cam.transform.LookAt(new Vector3(1.5f, 1.8f, 1.2f));
                cam.fieldOfView = 50f;
                for (int i = 0; i < 12; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("12-living-world-chests-npcs.png");
            }

            // 3. Front close-up of Roxie in animated Idle stance (zero T-pose!)
            if (combat != null && cam != null)
            {
                if (rig != null) rig.enabled = false;
                Vector3 basePos = combat.transform.position;
                Vector3 fwd = combat.transform.forward;
                Vector3 right = combat.transform.right;
                Vector3 focus = basePos + Vector3.up * 1.18f;
                cam.transform.position = basePos + fwd * 2.35f + right * 0.35f + Vector3.up * 1.38f;
                cam.transform.LookAt(focus);
                cam.fieldOfView = 34f;
                for (int i = 0; i < 8; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("05-playmode-roxie-closeup.png");
            }

            // 4. Live Boss 2204 combat shot!
            if (boss != null && cam != null && combat != null)
            {
                boss.StartMode(GameModeType.WorldBoss, 0, 0, StageDifficulty.Normal, 1);
                for (int i = 0; i < 16; i++) yield return null;
                // WHY: A fixed count of GPU frames can miss the entire cast on an integrated GPU.
                int previousRate = Time.captureFramerate;
                Time.captureFramerate = 30;
                var caster = combat.GetComponentInChildren<Animator>();
                combat.TriggerSkill(1);
                boss.ApplyPlayerAttack(combat.transform.position + combat.transform.forward * 2f, 8f, 120f, false, true);
                Vector3 basePos = combat.transform.position;
                cam.transform.position = basePos + new Vector3(-5.5f, 3.8f, -6.5f);
                cam.transform.LookAt(basePos + new Vector3(0f, 1.8f, 5.5f));
                cam.fieldOfView = 48f;
                for (int i = 0; i < 24; i++)
                {
                    yield return new WaitForEndOfFrame();
                    if (!caster || !caster.isInitialized) continue;
                    var state = caster.GetCurrentAnimatorStateInfo(0);
                    if (state.IsName("SkillQ") && state.normalizedTime >= .28f) break;
                }
                Time.captureFramerate = previousRate;
                CaptureFile("07-playmode-boss2204-combat.png");
            }

            if (captured == 7)
                Debug.Log("[PLAYTEST_CAPTURE] Saved 7 Play Mode screenshots to " + outputDir);
            else
                Debug.LogError($"[PLAYTEST_CAPTURE] Saved {captured} of 7 Play Mode screenshots.");
            Application.Quit(captured == 7 ? 0 : 1);
        }

        private void CaptureFile(string name)
        {
            string full = Path.Combine(outputDir, name);
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null) return;
            File.WriteAllBytes(full, tex.EncodeToPNG());
            captured++;
            Destroy(tex);
        }
    }
}
