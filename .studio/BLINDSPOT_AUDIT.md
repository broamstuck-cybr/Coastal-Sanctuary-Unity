# Coastal Sanctuary v23 — Blindspot Audit (Read-Only)

Scope: `Assets/CoastalSanctuary/Scripts/Runtime/` (14 files, `14,512` LOC). No code modified.

## [QUAN TRỌNG — CẦN ĐỂ Ý] P0 — Critical Issues
1. **HDRP vs URP Mismatch:** `Packages/manifest.json` has both `HDRP 17.3.0` and `URP 17.3.0`, and **all 6 rendering runtime scripts use HDRP** (`UnityEngine.Rendering.HighDefinition`), yet old docs claimed URP. All v23 shaders, `MaskMap` packs, and planar reflections must target **HDRP 17.3.0**.
2. **Multi-Hero Debt (6 Deleted Characters Still Wired):**
   - `SanctuaryGameState.cs` (`L614–840+`): hardcodes `Traveler`, `Yuna`, `Alicia`, `Mira`, `Orla`, `Lyra`, `partySlot0/1`, `selectedMelee/RangedIndex`.
   - `HeroVisualUpgrader.cs` (`L308–395`): legacy `Lyra` 180° flip + `Roxie` `reverseFacing` (`L348`). Replace with clean `+Z` `Roxie_AAA.glb` Humanoid Avatar.
   - `SanctuaryLivingWorld.cs` (`L340–341`): spawns `NPC_CafeMerchant_Orla` & `NPC_Blacksmith_Traveler`.
   - `SanctuaryPlaytestCapture.cs` (`L50`): hard-fails on `"missing Alicia"`.
   - `GenshinUIManager.cs` (`L24, L785, L1313`): allocates `HeroPortraits[6]` + party-swap UI.
3. **Zero Audio Hooks:** Only `AudioListener.volume` exists (`GenshinUIManager.cs:1757`, `SanctuaryGameState.cs:2074,2534`). Zero `AudioSource`/`AudioClip`/`PlayOneShot` calls across all 14 scripts — combat, Boss, chests, and UI are silent.
4. **Hit Timing & Missing Input Buffer:** `GenshinCombatController.cs:682` fires default melee damage at `0.085s` (ahead of `Attack3` slam at frame 17–19/30fps = `~0.57–0.63s`). No input buffering exists during `attackLock`.

## P1 — Gameplay, Save & UX Risks
5. **Save Migration Safety:** `SanctuaryGameState.cs:2339–2425` checks `schemaVersion`/`saveVersion` and `coins/shards` sentinels cleanly, but `MigrateLegacy` branches on `HeroCount = 6`. Clamp legacy hero indices to `0` (`Roxie_AAA`) while preserving `coins`, `shards`, `clears`, `stageStars`, and `bestWorldBossDamage`.
6. **Boss 2204 Pacing:** `CampaignBossDirector.cs` has windup/stagger/telegraph (`BossMaxHp = 2204f`), but lacks explicit `<=50% HP` Phase 2 escalation and telegraph audio. Re-sync `contact` ratio (`L288`) to `AbyssalSovereign_2204.glb`.
7. **Pause Consistency:** `GenshinUIManager.cs:598` runs `Pause(Boss.IsInCampaign && screen != M.Play)` — free-roam `Settings`/`Map`/`Shop` fail to pause `Time.timeScale`.
8. **HUD Alignment:** `GenshinUIManager.cs:160–170` uses manual `scale = min(w/1600, h/900)` + absolute `Box(...)` offsets with `fontSizeMin = 10` + `Ellipsis`; Vietnamese diacritics risk clipping across aspect ratios.
9. **Café/Plaza Realism:** Old `Core_cafe_1..4` & `Core_plaza_1..3` use flat emissive windows & boxy railings; v23 replaces them with curved wrought-iron filigree, 3D interiors, and wet-grout PBR `MaskMap`.
10. **Clean Positives:** Zero `TODO`/`FIXME`/`PLACEHOLDER` tags in `Scripts/Runtime/`; `GenshinCameraRig.cs` already has `SmoothDamp`, `SphereCast` recovery, shake decay, and `ReducedMotion`.
