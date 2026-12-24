# Coastal Sanctuary v23 — Design Bible

**Engine:** Unity 6.3 LTS (`6000.3.31f1`), **HDRP `17.3.0`**, Linux **Vulkan**, `Input System`, `uGUI`/`TMP`.
**Visual Target:** Google Flow 2K targets (`targets-v23/*.png`) — *Afterlight* golden-twilight bounce contrast + *Silver Palace* beveled Victorian-coastal craft + *Genshin/HSR* clean mature anime hero clarity.

## 1. Core Loop (30 Seconds)
1. **Explore / Decide:** Roam the beveled coastal café, ornate wrought-iron plaza, mirror pool, chests, and Rift Gate (`WASD`, `Shift` sprint, `F` interact, `M` fast travel).
2. **Engage / Action:** Enter Rift Gate or fight **Abyssal Sovereign (2204)** with the selected hero (`K` 3-hit combo, `Q` tidal wave, `E` hex shield, `X` starfall, `R` celestial burst, `Space` jump, `Shift/Right-Click` dash).
3. **Feedback / Juice:** Frame-synced hit timing (no premature `0.085s` hits), `~120ms` input buffering, scaled hitstop (`0.025–0.08s`), directional camera shake + subtle FOV pulse, impact flash, damage popups, and distinct SFX hooks.
4. **Reward / Progress:** Break Boss stagger bar -> clear wave/floor -> earn Gold, Dust, Souls & Runes -> upgrade gear at Shrine/Forge -> challenge higher floor or toggle 10 weather moods.

## 2. Roster & Boss Identity
- **Hero roster** — Press `C` to choose one of 34 heroes from `HSR/roster_manifest.json`. Jingliu starts at index 0. Each hero has a matching 512×512 portrait, 13 shared Humanoid clips and the Starblade in the right hand.
- **Boss 2204:** `AbyssalSovereign_2204.glb` (~2.8m, `<45k` tris, `<8 MB`), beveled obsidian/antique-gold armor, glowing sapphire core, 5 NLA clips (`Boss_Idle/Walk/Cleave/Slam/Stagger`). Phase 2 at `<=50% HP`.
- **Elite:** `CoastalSentinel_V23.glb` (~2.0m, `<22k` tris, `<4 MB`), matching obsidian/brass/sapphire language, 4 NLA clips (`Sentinel_Idle/Walk/Strike/Stagger`).

## 3. Environment & Lighting Budgets
- **Café & Plaza:** `CoastalCafe_Afterlight.glb` + `CoastalPlazaDetails_Afterlight.glb`, zero unchamfered boxes, curve-swept S/C-scroll wrought-iron railings, true 3D interior café depth, `1K` CC0 PBR (`Albedo + Normal + HDRP MaskMap`).
- **Reflections & Rain:** HDRP Planar Reflection mirror pool; wet rain state separates glossy stone (`0.78–0.92` smoothness) from dark rough grout (`0.15–0.30`).
- **HUD:** Single-hero portrait + slender jade HP/stamina bars + borderless shadowed quest tracker, 8px spacing grid, crisp Vietnamese/English text (`>=4.5:1` contrast, zero clipping).

## 4. Technical Contracts
- **Asset Gate:** `python3 "$STUDIO_ROOT/scripts/asset_3d_gate.py" --project .` exits cleanly.
- **Save Safety:** Bump/migrate legacy `schemaVersion` safely so old multi-hero saves retain progress in slot 0 and persist the selected roster index separately (zero crashes or lost currency).
- **Perf Target:** Smooth real-time Linux Vulkan (`1920×1080` capture + `3840×2160` hero shot), zero shader/NullReference errors, clean disk hygiene.
