using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    // Activates only when launched with "-playtestCapture <dir>" to verify Play Mode pose + live Genshin UI.
    public class SanctuaryPlaytestCapture : MonoBehaviour
    {
        private string outputDir;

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
            if (combat != null)
            {
                combat.SetMode(GameScreenMode.Title);
                for (int i = 0; i < 18; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("09-playmode-title-ui.png");

                combat.SetMode(GameScreenMode.Play);
            }

            for (int i = 0; i < 25; i++) yield return null;
            yield return new WaitForEndOfFrame();
            CaptureFile("06-playmode-roxie-hud.png");

            // Frame Roxie close-up in live Play Mode pose (non-T-pose!).
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<GenshinCameraRig>() : null;
            if (combat != null && cam != null)
            {
                if (rig != null) rig.enabled = false;
                Vector3 basePos = combat.transform.position;
                Debug.Log($"[PLAYTEST_POS] hero={basePos} fwd={combat.transform.forward} melee={combat.MeleeHeroIndex}");
                if (basePos.y < -2f) basePos = new Vector3(0f, 0.05f, -9.24f);
                Vector3 fwd = combat.transform.forward;
                Vector3 right = combat.transform.right;
                Vector3 focus = basePos + Vector3.up * 1.10f;
                // Position camera slightly forward-left of the hero in open plaza air, never clipped inside a pillar/wall.
                cam.transform.position = basePos + fwd * 2.65f + right * 0.45f + Vector3.up * 1.32f;
                cam.transform.LookAt(focus);
                cam.fieldOfView = 36f;

                for (int i = 0; i < 8; i++) yield return null;
                yield return new WaitForEndOfFrame();
                CaptureFile("07-playmode-roxie-portrait.png");
            }

            Debug.Log("[PLAYTEST_CAPTURE] Saved Play Mode screenshots to " + outputDir);
            Application.Quit(0);
        }

        private void CaptureFile(string name)
        {
            string full = Path.Combine(outputDir, name);
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null) return;
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
