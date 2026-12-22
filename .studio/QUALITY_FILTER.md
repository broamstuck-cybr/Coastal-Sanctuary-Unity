# Coastal Sanctuary — Permanent Quality Filter (Anti-AI-Slop Gate)

Applies to **every** environment, character, boss, shader, UI, and trailer pass on Coastal Sanctuary. **No build may be declared complete if ANY rule below fails.**

## 1. Architecture & Environment Craft
- **ZERO hyper-square / boxy geometry:** Every visible structural edge (timber posts, beams, stone curbs, planters, sills, arches) must have real bevels/chamfers and molded caps/bases — never raw unchamfered 90° boxes.
- **ZERO square boxy railings:** Balconies, terraces, plazas, and stairs must use curved S/C-scroll wrought-iron filigree, turned finials, and beveled curved handrails.
- **ZERO flat glowing window cards:** Café and sanctuary windows require recessed mullions and **true 3D interior depth** (shelves, furniture, fixtures, ceiling beams, hanging lanterns).
- **Multi-map PBR + Wet Grout Breaks:** Every hero architectural surface binds real CC0 `Albedo + Normal + HDRP MaskMap` (no uniform plastic shine). Wet/rain granite must break reflections at rough dark grout lines.
- **Zero double-geometry z-fighting:** Old boxy meshes must be trimmed cleanly before placing upgraded `.glb` modules.

## 2. Character, Boss & Style Cohesion
- **ZERO clashing multi-style characters:** Exactly **ONE** unified protagonist style (`Roxie_AAA.glb`, ~1.72m mature semi-realistic anime proportions). No mixing chibi VRM dolls (`Alicia`, `Traveler`, `Yuna`, `Orla`, `Mira`, `Lyra`) with realistic worlds.
- **ZERO warped/chibi/blank faces:** Smooth normals, clear expressive eyes/brows/lashes/mouth, SDF/ramp face lighting with no jagged cheek/nose shadow glitches.
- **ZERO blobby melted bosses/elites:** Boss 2204 and Elites must have sharp beveled armor plates, distinct silhouette/horn/core contrast, clean woven cloaks, and rigid weapon attachment matching the hero's craft level.
- **Zero broken rigging or facing hacks:** Standard `+Z` forward, `Y-up`, applied `scale=1`, clean Unity Humanoid bones (no 180° runtime flip band-aids), accurate weapon grip in `Hand.R`.

## 3. UI, HUD & Vietnamese Typography
- **ZERO crooked, overlapping, or overflowing UI text:** Strict 8px spacing grid, consistent padding across HUD and all modals, full headroom for Vietnamese diacritics (`ắ, ệ, ữ, ổ`), zero cramped ellipsis truncation.
- **High contrast over bright scenes:** Borderless quest trackers and floating labels use soft drop shadows/scrims so text stays legible (`>=4.5:1`) over portals, sky, and bloom.
- **Single-hero HUD parity:** Portraits, skills, stats, and save state must reflect `Roxie_AAA` consistently on every screen.

## 4. Mandatory Visual Parity Gate (Before Completion)
1. **Google Flow 2K Target Alignment:** Every upgraded pillar (Café/Plaza, Hero, Boss 2204, HUD) must be compared **side-by-side** against its Google Flow target image (`targets-v23/*.png`).
2. **Real Vulkan Live Inspection:** Capture and open real Linux Vulkan screenshots (`00-afterlight-4k-hero.png` + `1920×1080` close-ups + trailer keyframes) via image inspection — **never trust logs or Blender viewport alone**.
3. **Asset & Hygiene Gate:** Run `python3 "$STUDIO_ROOT/scripts/asset_3d_gate.py" --project .`, confirm zero compiler/shader/`NullReference` errors, delete old replaced assets & raw trailer frames, and log verified parity in the QA verdict.
