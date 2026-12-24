using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CoastalSanctuary.Runtime
{
    public class SanctuaryPlaytestCapture : MonoBehaviour
    {
        const int Width = 1920, Height = 1080, TrailerFrames = 660;
        static readonly string[] Args = Environment.GetCommandLineArgs();
        static readonly int Stills = Array.IndexOf(Args, "-playtestCapture");
        static readonly int Trailer = Array.IndexOf(Args, "-recordTrailer");
        internal static bool Requested { get; } = Stills >= 0 || Trailer >= 0;

        static readonly Vector3 PlazaStone = new(-1.5f, .08f, -9.5f);
        static readonly Vector3 CafeEye = new(11.6f, 3.1f, 8.8f);
        static readonly Vector3 CafeFocus = new(20.2f, 3.35f, 0.1f);
        static readonly Vector3 GateFocus = new(0f, 11.4f, 26f);

        GenshinCombatController combat;
        GenshinUIManager ui;
        CampaignBossDirector boss;
        SanctuaryWeatherManager weather;
        Camera cam;
        Canvas[] canvases;
        string outputDir;
        Vector3 forward, side;
        Transform hero, heroHead, leftEye, rightEye;
        float revealSide;

        IEnumerator Start()
        {
            if (!Requested) yield break;
            bool success = false;
            try
            {
                int flag = Trailer >= 0 ? Trailer : Stills;
                if ((Trailer >= 0 && Stills >= 0) || flag + 1 >= Args.Length ||
                    string.IsNullOrWhiteSpace(Args[flag + 1]) || Args[flag + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new ArgumentException("Specify -playtestCapture <dir> or -recordTrailer <framesDir>.");

                outputDir = Path.GetFullPath(Args[flag + 1]);
                Directory.CreateDirectory(outputDir);
                Application.runInBackground = true;
                if (EventSystem.current) EventSystem.current.enabled = false;
                Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
                Time.captureFramerate = 30;
                for (int i = 0; i < 24; i++) yield return null;
                if (Screen.width != Width || Screen.height != Height)
                {
                    Screen.SetResolution(Width, Height, FullScreenMode.FullScreenWindow);
                    for (int i = 0; i < 12; i++) yield return null;
                }
                if (Screen.width != Width || Screen.height != Height)
                    throw new InvalidOperationException($"Expected {Width}x{Height}, got {Screen.width}x{Screen.height}.");

                PrepareScene();
                var shots = new List<(string name, int frames, Action setup, Action<int> tick, int scale)>();
                if (Trailer >= 0)
                {
                    for (int frame = 0; frame < TrailerFrames; frame++)
                        shots.Add(($"frame_{frame:D4}.png", 0, null, null, 1));
                    DirectTrailer(0);
                    for (int i = 0; i < 12; i++) yield return null;
                }
                else
                {
                    PlanStills(shots);
                }

                // WHY: Submit before rendering and advance exactly one simulation tick per movie frame.
                for (int i = 0; i < shots.Count; i++)
                {
                    var shot = shots[i];
                    if (Trailer >= 0) DirectTrailer(i);
                    shot.setup?.Invoke();
                    for (int tick = 0; tick < shot.frames; tick++)
                    {
                        shot.tick?.Invoke(tick);
                        yield return null;
                    }
                    string path = Path.Combine(outputDir, shot.name);
                    if (File.Exists(path)) File.Delete(path);
                    ScreenCapture.CaptureScreenshot(path, shot.scale);
                    yield return null;
                }

                // WHY: Disk latency must not insert unrecorded frames in the middle of a sweep.
                int captured = 0;
                foreach (var shot in shots)
                {
                    string path = Path.Combine(outputDir, shot.name);
                    int retries = 90;
                    while (!CompletePng(path, Width * shot.scale, Height * shot.scale))
                    {
                        if (--retries == 0)
                            throw new IOException($"Missing, incomplete or incorrectly sized PNG: {path}");
                        yield return null;
                    }
                    captured++;
                }
                success = captured == shots.Count;
                Debug.Log($"[PlaytestCapture] {captured}/{shots.Count} PNGs in {outputDir}");
            }
            finally
            {
                if (combat) combat.CaptureMove = Vector3.zero;
                Time.captureFramerate = 0;
                Time.timeScale = 1f;
                Application.Quit(success ? 0 : 1);
            }
        }

        void PrepareScene()
        {
            combat = FindFirstObjectByType<GenshinCombatController>();
            ui = FindFirstObjectByType<GenshinUIManager>();
            boss = FindFirstObjectByType<CampaignBossDirector>();
            weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            cam = Camera.main;
            if (!combat || !combat.CameraRig || !ui || !ui.isActiveAndEnabled || !boss || !weather || !cam ||
                !ui.MinimapMapTexture || !ui.HeadingTmpFont || !ui.BodyTmpFont)
                throw new InvalidOperationException("Incomplete scene or HUD assets.");

            canvases = ui.GetComponentsInChildren<Canvas>(true);
            if (canvases.Length == 0) throw new InvalidOperationException("Missing HUD canvas.");
            combat.SetMode(GameScreenMode.Play);
            SelectHero(0);
            if (combat.CameraRig) combat.CameraRig.enabled = false;
            Time.timeScale = 1f;
            HudVisible(false);
            weather.AutoCycleTime = false;
            weather.WeatherBlendSeconds = .24f;
            weather.SetWeather(0);
            weather.SetTime(Trailer >= 0 ? 18.1f : 16.8f);
            combat.TeleportTo(PlazaStone, 195f);
        }

        void SelectHero(int index)
        {
            if (combat.HeroModels == null || combat.HeroModels.Length <= index || !combat.HeroModels[index] ||
                combat.WeaponModels == null || combat.WeaponModels.Length <= index || !combat.WeaponModels[index] ||
                ui.HeroPortraits == null || ui.HeroPortraits.Length <= index || !ui.HeroPortraits[index])
                throw new InvalidOperationException($"Missing model, sword or portrait for hero {index}.");

            combat.SetActiveHeroModel(index);
            if (combat.ActiveHeroIndex != index || !combat.HeroModels[index].activeInHierarchy)
                throw new InvalidOperationException($"Could not activate hero {index}.");

            hero = combat.HeroModels[index].transform;
            var animator = hero.GetComponentInChildren<Animator>();
            heroHead = animator && animator.avatar && animator.avatar.isValid && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            leftEye = rightEye = null;
            foreach (var bone in hero.GetComponentsInChildren<Transform>(true))
            {
                if (!heroHead && bone.name == "Head_M") heroHead = bone;
                if (bone.name is "eye_L" or "EyeL") leftEye = bone;
                if (bone.name is "eye_R" or "EyeR") rightEye = bone;
            }
        }

        void ShowcaseHero(int index, float offset)
        {
            SelectHero(index);
            HudVisible(true);
            Frame(hero.position + HeroFront() * 4.2f + hero.right * offset + Vector3.up * 1.13f,
                hero.position + Vector3.up * .73f + hero.right * .76f, 36f);
        }

        void HudVisible(bool visible)
        {
            foreach (var canvas in canvases)
                if (canvas) canvas.enabled = visible;
        }

        void Frame(Vector3 eye, Vector3 focus, float fov)
        {
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
            cam.fieldOfView = fov;
        }

        Vector3 HeroFront()
        {
            var facing = hero.forward;
            if (!heroHead || !leftEye || !rightEye) return facing;
            var gaze = (leftEye.position + rightEye.position) * .5f - heroHead.position;
            return Vector3.Dot(gaze, facing) < 0f ? -facing : facing;
        }

        void FrameHud() => Frame(new Vector3(-3.48f, 1.7f, -13.55f), new Vector3(3.64f, .78f, -5.15f), 46f);

        void StartBoss()
        {
            ui.OpenModalForPreview("none");
            SelectHero(0);
            combat.CaptureMove = Vector3.zero;
            combat.SetMode(GameScreenMode.Play);
            Time.timeScale = 1f;
            boss.StartMode(GameModeType.WorldBoss, 0, 0, StageDifficulty.Normal, 1);
            if (!boss.IsBossAlive || !GameObject.Find("AbyssalSovereign_2204"))
                throw new InvalidOperationException("Missing AbyssalSovereign_2204 in the World Boss arena.");
            forward = Vector3.ProjectOnPlane(boss.transform.position - combat.transform.position, Vector3.up).normalized;
            side = Vector3.Cross(forward, Vector3.up);
        }

        void StageFight(float distance)
        {
            Time.timeScale = 1f;
            combat.TeleportTo(boss.transform.position - forward * distance, Quaternion.LookRotation(forward).eulerAngles.y);
            combat.ResetCooldownsForCapture();
        }

        void Cast(int slot)
        {
            if (!boss.IsBossAlive || combat.SkillCooldowns[slot] > 0f)
                throw new InvalidOperationException($"Encounter or skill {slot} unavailable.");
            combat.TriggerSkill(slot);
            if (combat.SkillCooldowns[slot] <= 0f)
                throw new InvalidOperationException($"Skill {slot} did not start at frame {Time.frameCount}.");
        }

        void PlanStills(List<(string name, int frames, Action setup, Action<int> tick, int scale)> shots)
        {
            void Add(string name, int frames, Action setup, Action<int> tick = null, int scale = 1)
                => shots.Add((name, frames, setup, tick, scale));

            Add("00-afterlight-4k-hero.png", 30, () =>
                Frame(new Vector3(-3.48f, 1.42f, -12.92f), new Vector3(8.6f, .32f, .5f), 48f), scale: 2);
            Add("01-afterlight-plaza-mirror.png", 12, () =>
                Frame(new Vector3(-3.6f, 2.35f, -10.8f), new Vector3(4.5f, .7f, 2.2f), 54f));
            Add("02-afterlight-cafe-pbr.png", 12, () =>
            {
                weather.SetTime(17.55f);
                Frame(CafeEye, CafeFocus, 48f);
            });
            Add("02b-afterlight-cafe-railing-closeup.png", 12, () =>
                Frame(new Vector3(11.95f, 3.15f, 5.7f), new Vector3(17.5f, 3.65f, 2.8f), 42f));
            Add("02c-v25-lantern-glass-closeup.png", 16, () =>
            {
                weather.SetTime(18.5f);
                Frame(new Vector3(16.97f, 2.445f, .37f), new Vector3(17.96f, 2.505f, .12f), 32f);
            });
            Add("03-afterlight-coastal-vista.png", 12, () =>
            {
                weather.SetTime(17.55f);
                Frame(new Vector3(0f, 59f, -110f), new Vector3(0f, 1f, -43f), 60f);
            });
            Add("16-v21-rift-gate-closeup.png", 14, () =>
                Frame(new Vector3(0f, 7.6f, 6.2f), GateFocus, 46f));
            Add("09-afterlight-rain-wet.png", 42, () =>
            {
                weather.SetWeather(3);
                weather.SetTime(20.15f);
                Frame(new Vector3(.25f, .62f, -12.6f), new Vector3(7.2f, .18f, -6.8f), 52f);
            });
            Add("04-playmode-roxie-idle-hud.png", 38, () =>
            {
                weather.SetWeather(0);
                weather.SetTime(16.8f);
                HudVisible(true);
                FrameHud();
            });
            Add("05-playmode-roxie-closeup.png", 14, () =>
            {
                HudVisible(false);
                Frame(hero.position + HeroFront() * 3.12f + hero.right * .36f + Vector3.up * 1.08f,
                    hero.position + Vector3.up * .86f, 36f);
            });
            Add("17-v23-roxie-face-closeup.png", 12, () =>
            {
                var focus = leftEye && rightEye ? (leftEye.position + rightEye.position) * .5f :
                    heroHead ? heroHead.position : hero.position + Vector3.up * 1.48f;
                Frame(focus + HeroFront() * 1.05f + hero.right * .11f + Vector3.up * .05f, focus, 32f);
            });
            Add("17b-v25-roxie-back-3q.png", 12, () =>
            {
                var focus = hero.position + Vector3.up * .88f;
                var rearLeft = Quaternion.AngleAxis(35f, Vector3.up) * -HeroFront();
                Frame(focus + rearLeft * 2.6f + Vector3.up * .16f, focus, 44f);
            });
            Add("05b-v26-acheron-showcase.png", 24, () => ShowcaseHero(1, -.62f));
            Add("05c-v26-kafka-showcase.png", 24, () => ShowcaseHero(2, 1.48f));
            Add("06-playmode-los1-modes-ui.png", 10, () =>
            {
                SelectHero(0);
                FrameHud();
                HudVisible(true);
                ui.OpenModalForPreview("modes");
            });
            Add("08-playmode-equipment-runes-ui.png", 10, () => ui.OpenModalForPreview("equipment"));
            Add("08b-v26-roster-selector-ui.png", 10, () => ui.OpenModalForPreview("roster"));
            Add("08c-v27-model-viewer-3d.png", 24, () =>
            {
                ui.ShowScreenForCapture("Showcase", 0);
                combat.CameraRig.enabled = true;
                combat.CameraRig.ResetShowcaseView();
                combat.PreviewShowcaseAction("Standby");
            });
            Add("08d-v27-model-viewer-action.png", 14, () =>
            {
                ui.ShowScreenForCapture("Showcase", 1);
                combat.CameraRig.ResetShowcaseView();
                combat.PreviewShowcaseAction("SkillQ");
            });
            Add("11-playmode-shop-forge-ui.png", 10, () =>
            {
                combat.CameraRig.enabled = false;
                ui.OpenModalForPreview("shop");
                SelectHero(0);
                FrameHud();
            });
            Add("12-playmode-world-map-ui.png", 10, () => ui.OpenModalForPreview("map"));
            Add("13-playmode-settings-ui.png", 10, () => ui.OpenModalForPreview("settings"));

            Add("07-playmode-boss2204-combat.png", 26, () =>
            {
                StartBoss();
                StageFight(6.8f);
                FrameFight(7.6f, -2.8f, 3.35f, 1.35f, 46f);
                Cast(1);
            });
            Add("14-v23-boss2204-closeup.png", 8, () =>
            {
                HudVisible(false);
                Vector3 target = boss.transform.position;
                Frame(target - forward * 4f + side * 1.65f + Vector3.up * 1.14f, target + Vector3.up * 1.44f, 40f);
            });
            Add("10-playmode-skill-vfx-showcase.png", 41, () =>
            {
                StageFight(5.3f);
                FrameFight(7.1f, -2.2f, 3.65f, 1.38f, 49f);
                Cast(3);
            }, tick =>
            {
                if (tick == 16) Cast(2);
                if (tick == 27) Cast(0);
                if (tick == 39) Cast(1);
            });
            Add("18-v23-combo-slash-vfx.png", 50, () =>
            {
                StageFight(3.25f);
                FrameFight(5.05f, -.65f, 1.72f, 1.08f, 43f);
                Cast(0);
            }, tick =>
            {
                if (tick == 15 || tick == 30) Cast(0);
                if (tick == 48)
                {
                    combat.ReleaseSlamForCapture();
                    Cast(1);
                }
            });
            Add("18b-v27-acheron-lightning-vfx.png", 8, () =>
            {
                SelectHero(1);
                StageFight(5.3f);
                FrameFight(5.05f, -.65f, 1.72f, 1.08f, 43f);
                Cast(1);
            });
            Add("19-v23-aegis-starfall-vfx.png", 33, () =>
            {
                SelectHero(0);
                StageFight(5.9f);
                FrameFight(6.65f, -1.8f, 3.55f, 1.65f, 50f);
                Cast(3);
            }, tick => { if (tick == 16) Cast(2); });
            Add("20-v23-burst-ultimate-vfx.png", 15, () =>
            {
                StageFight(3.75f);
                var hero = combat.transform.position;
                Frame(hero + side * 4.25f + forward * 2.35f + Vector3.up * .83f, hero + Vector3.up * 1.59f, 50f);
                Cast(4);
            });
            Add("15-v24-victory-summary-ui.png", 10, () =>
            {
                HudVisible(true);
                ui.OpenModalForPreview("victory");
            });
        }

        void FrameFight(float lateral, float depth, float height, float aim, float fov)
        {
            Vector3 center = Vector3.Lerp(combat.transform.position, boss.transform.position, .46f);
            Frame(center + side * lateral + forward * depth + Vector3.up * height, center + Vector3.up * aim, fov);
        }

        void DirectTrailer(int frame)
        {
            float Ease(int start, int end) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, frame));

            if (frame < 120)
            {
                float t = Ease(0, 119);
                Frame(Vector3.Lerp(CafeEye, new Vector3(12.65f, 3.25f, 4.7f), t),
                    Vector3.Lerp(CafeFocus, new Vector3(18.5f, 3.16f, 2.55f), t), Mathf.Lerp(50f, 43f, t));
            }
            else if (frame < 210)
            {
                float t = Ease(120, 209);
                Frame(Vector3.Lerp(new Vector3(-7.45f, .88f, -5.2f), new Vector3(1.3f, 8f, 3.8f), t),
                    Vector3.Lerp(new Vector3(2.5f, .55f, 4.8f), GateFocus, t), Mathf.Lerp(54f, 47f, t));
            }
            else if (frame < 300)
            {
                if (frame == 210)
                {
                    combat.SetMode(GameScreenMode.Play);
                    combat.TeleportTo(new Vector3(-3f, .08f, -11.65f), 90f);
                    revealSide = Mathf.Sign(HeroFront().x);
                }
                float t = Ease(210, 299);
                combat.CaptureMove = Vector3.right * (.67f * Ease(226, 242) * (1f - Ease(280, 296)));
                Vector3 hero = combat.transform.position;
                Frame(hero + Vector3.Lerp(new Vector3(2.05f * revealSide, 1.38f, -.45f),
                        new Vector3(.9f * revealSide, 1.24f, -3.7f), t),
                    hero + Vector3.up * Mathf.Lerp(1.28f, .94f, t), Mathf.Lerp(34f, 39f, t));
            }
            else if (frame < 390)
            {
                if (frame == 300)
                {
                    StartBoss();
                    StageFight(10.5f);
                }
                float t = Ease(300, 389);
                Vector3 target = boss.transform.position;
                Vector3 orbit = Quaternion.AngleAxis(Mathf.Lerp(-54f, 35f, t), Vector3.up) * -forward;
                Frame(target + orbit * Mathf.Lerp(6.8f, 4.35f, t) + Vector3.up * Mathf.Lerp(.78f, 1.62f, t),
                    target + Vector3.up * 1.44f, Mathf.Lerp(46f, 40f, t));
            }
            else if (frame < 465)
            {
                if (frame == 390) StageFight(3.1f);
                if (frame == 390 || frame == 409 || frame == 429) Cast(0);
                float t = Ease(390, 464);
                FrameFight(Mathf.Lerp(5.6f, 4.5f, t), Mathf.Lerp(-2.2f, 1.45f, t),
                    Mathf.Lerp(1.35f, 2.8f, t), 1.25f, 45f);
            }
            else if (frame < 525)
            {
                if (frame == 465)
                {
                    StageFight(7.4f);
                    Cast(1);
                }
                float t = Ease(465, 524);
                FrameFight(Mathf.Lerp(7.3f, 5.9f, t), Mathf.Lerp(-3.8f, -.85f, t),
                    Mathf.Lerp(2.4f, 1.25f, t), 1.2f, 45f);
            }
            else if (frame < 585)
            {
                if (frame == 525) Cast(3);
                if (frame == 542) Cast(2);
                float t = Ease(525, 584);
                FrameFight(Mathf.Lerp(5.9f, 7.65f, t), Mathf.Lerp(-.85f, -2.2f, t),
                    Mathf.Lerp(1.25f, 4.6f, t), Mathf.Lerp(1.2f, 1.85f, t), Mathf.Lerp(45f, 51f, t));
            }
            else
            {
                if (frame == 585)
                {
                    combat.ResetCooldownsForCapture();
                    Time.timeScale = 1f;
                    HudVisible(true);
                    Cast(4);
                }
                float t = Ease(585, 659);
                Vector3 hero = combat.transform.position;
                Vector3 orbit = Quaternion.AngleAxis(Mathf.Lerp(-32f, 38f, t), Vector3.up) * side;
                Frame(hero + orbit * Mathf.Lerp(3.8f, 9.1f, t) + Vector3.up * Mathf.Lerp(.88f, 3.95f, t),
                    hero + forward * (1.45f * t) + Vector3.up * Mathf.Lerp(1.53f, 1.05f, t), 48f);
            }
        }

        static bool CompletePng(string path, int width, int height)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (file.Length < 45) return false;
                uint ReadUInt() => (uint)((file.ReadByte() << 24) | (file.ReadByte() << 16) |
                    (file.ReadByte() << 8) | file.ReadByte());
                if (ReadUInt() != 0x89504E47 || ReadUInt() != 0x0D0A1A0A) return false;
                file.Position = 16;
                if (ReadUInt() != width || ReadUInt() != height) return false;
                // WHY: A PNG header can exist while the encoder is still writing the image.
                file.Seek(-12, SeekOrigin.End);
                return ReadUInt() == 0 && ReadUInt() == 0x49454E44 && ReadUInt() == 0xAE426082;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
