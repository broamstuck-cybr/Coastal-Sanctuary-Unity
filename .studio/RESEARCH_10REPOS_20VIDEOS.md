# Coastal Sanctuary v23 — Research Digest (10 Open-Source Repos + 20 Technical Breakdowns)

All entries below were verified via live web search during v23 pre-production. Techniques are extracted directly into actionable rules for `arch-sculptor`, `hero-boss-artist`, and `astra-engineer`.

> **Pipeline note:** `CoastalSanctuary` runs **Unity 6.3 LTS (`6000.3.31f1`) with HDRP `17.3.0` on Linux Vulkan** (even though `Packages/manifest.json` also carries URP `17.3.0` and older docs said URP). Adapt all URP shader patterns directly to HDRP/CustomHLSL or `HDRP/Lit`.

---

## Part A — 10 Verified Open-Source GitHub Repositories

| # | Repository | Verified URL | Core Technique Extracted for v23 |
| :- | :--- | :--- | :--- |
| 1 | `stalomeow/StarRailNPRShader` | `https://github.com/stalomeow/StarRailNPRShader` | Multi-channel ILM/ramp toon shading, smooth hair/skin shadow transitions, custom bloom + tonemapping tuned for bright highlights without blowing out silver hair (`Roxie_AAA.glb`). |
| 2 | `Gaolingx/GenshinCelShaderURP` | `https://github.com/Gaolingx/GenshinCelShaderURP` | Face SDF shadow-map lookup driven by head-forward horizontal light yaw angle (`step(sdf, angleThreshold)`), eliminating jagged `N·L` cheek/nose shadows. |
| 3 | `Hoyotoon/HoyoToon` (+ `Hoyotoon/HoyoToon-Blender`) | `https://github.com/Hoyotoon/HoyoToon` | Multi-band ramp textures, inverted-hull outlines weighted by vertex color (thin at eyes/jaw/joints, crisper on silhouette), and Blender-to-engine material parity checks. |
| 4 | `festivities/Blender-miHoYo-Shaders` | `https://github.com/festivities/Blender-miHoYo-Shaders` | Hair shadow proxy / specular "angel ring" band setup and Blender preview shader verification before glTF export. |
| 5 | `Wafflus/unity-genshin-impact-movement-system` | `https://github.com/Wafflus/unity-genshin-impact-movement-system` | State-machine locomotion using New Input System + smooth camera-relative inertia, dash acceleration curves, and turn smoothing tuned for responsive ARPG feel. |
| 6 | `saturday06/VRM-Addon-for-Blender` | `https://github.com/saturday06/VRM-Addon-for-Blender` | Clean Humanoid bone naming, rest-pose alignment (`+Z` forward, `Y-up`, applied scale `1.0`), and spring-bone metadata discipline for hair/coat skirts. |
| 7 | `atteneder/glTFast` (HDRP note: `KhronosGroup/UnityGLTF`) | `https://github.com/atteneder/glTFast` | High-performance glTF 2.0 runtime/editor PBR import (`MaskMap` channel packing: R=Metallic, G=AO, B=Detail, A=Smoothness) and clean HDRP/Lit material conversion. |
| 8 | `Poly-Haven/polyhavenassets` | `https://github.com/Poly-Haven/polyhavenassets` | CC0 1K PBR map sets (Albedo, OpenGL Normal, Roughness/AO) for aged walnut wood, mossy coastal limestone, hammered wrought iron, coastal plaster, and wet cobblestone. |
| 9 | `Unity-Technologies/WaterScenes` | `https://github.com/Unity-Technologies/WaterScenes` | Official HDRP Water System samples: planar reflections, Fresnel grazing brightness, caustics/refraction, and shoreline foam layering for the mirror pool & bay. |
| 10 | `lilxyzw/lilToon` | `https://github.com/lilxyzw/lilToon` | Anti-aliased stylized rim lighting, matcap accents for antique brass/silk, and soft skin subsurface-like warmth under twilight HDRP lighting. |

*Bonus verified references:* `ColinLeung-NiloCat/UnityURPToonLitShaderExample` (depth-offset outline trick), `Siesta-Games/URP-PlanarReflections` (lightweight mirrored-camera math), `NoiRC256/URPSimpleGenshinShaders` (minimal SDF face shader), `LukaManstein/sp-graphics-tweaks` (*Silver Palace* shader cache/fog notes).

---

## Part B — 20 Verified Technical Breakdowns (Videos, GDC Talks & Engineering Articles)

### Genshin Impact & Honkai: Star Rail
1. **GDC 2021 — Haoyu Cai (`miHoYo`):** *'Genshin Impact': Crafting an Anime-Style Open World* (GDC Vault / YouTube). Core art pillars, architectural silhouette readability, and scaling cohesive anime aesthetics across biomes.
2. **Unity Korea Tech Talk — Jack He (`miHoYo`):** *From mobile to high-end PC: Achieving high quality anime style rendering on Unity* (YouTube). Custom ramp lighting, environment-to-character shadow casting, and scalable post-processing.
3. **GDC 2015 — Junya C. Motomura (`Arc System Works`):** *Guilty Gear Xrd's Art Style: The X Factor Between 2D and 3D* (GDC Vault / YouTube). Foundational custom vertex-normal editing, camera-biased shading, and intentional outline thickness weighting.
4. **80 Level — HyeungKun Park:** *Setting Up a Genshin Impact-Style Shader in Unreal Engine 5* (`80.lv`). Adapting NPR shadow ramps, crisp metallic rim highlights, and hard/soft threshold control outside Unity.
5. **80 Level — fenixzela:** *Learn How To Set Up Genshin Impact-style RVT Environment In UE5* (`80.lv`). Smooth object-to-ground stone/moss blending so plazas, planters, and steps never look pasted onto flat planes.
6. **Community Shader Deep Dive (YouTube):** *Face SDF Shadow Texture Baking & Thresholding* (`step(SDF, LightAngleThreshold)` in Blender/Unity). Standard blueprint for symmetrical face UV + horizontal yaw shadow sweep.
7. **Honkai: Star Rail Breakdown (YouTube):** *StellarToon / HSR Character Shader Analyses*. Multi-stage outlines, tighter hair-to-face shadow proxies, and elevated brocade/brass material separation over pure flat cel.

### Wuthering Waves & Silver Palace
8. **Digital Foundry / Console Technical Analysis:** *Wuthering Waves PS5 Pro & Rendering Evaluation* (YouTube). Balancing fast ARPG camera motion, upscaling clarity, and rich material sheen on dark coats and stone.
9. **Wuthering Waves Community Breakdown (YouTube):** *Resonator Combat Feel, Hitstop & Dynamic Camera Zoom*. Using micro-freeze frames on heavy finishers + brief FOV punch/zoom to give melee combos crisp weight.
10. **80 Level / Open-Source Tooling:** *WuWa Setup Wizard* (`.uemodel` Blender NPR material setup). Hair "angel ring" anisotropic highlight band and crisp dark-fabric specular separation vs flat matte anime shading.
11. **Engine Comparison Breakdown (YouTube):** *Wuthering Waves (UE4) vs Silver Palace (UE5) Tech Comparison*. Foliage motion, character cloth/hair physics, and lighting continuity between hero silhouette and urban stone architecture.
12. **Silver Palace Performance & Graphics Breakdown (YouTube / `hone.gg` / `gmtreks.com`):** *UE5 Lumen GI, Volumetric Fog & Crowd Density*. Twilight cool-ambient + warm-lantern contrast, dense architectural depth behind arched windows, and avoiding flat glowing wall cards.

### Afterlight (OpenAI) & GTA 6
13. **OpenAI Engineering Post — Thomas Ricouard:** *Afterlight: Real-Time Global Illumination & Browser Path-Tracing Showcase* (`openai.com`). Golden-hour low-angle sunlight cutting through arched openings, 2+ bounce warm-vs-cool fill inside shaded recesses, and toggleable GI verification.
14. **Afterlight Water & Wet-Tile Notes (`openai.com` / `vedit.in`):** *Mirrored Planar Reflections & Per-Tile Gloss Variation*. Separate wet glossy tile faces from matte/rough dark grout lines for realistic specular breaks instead of uniform wet plastic floors.
15. **Digital Foundry — *Grand Theft Auto VI* Trailer 2 Tech Breakdown** (YouTube / `eurogamer.net` / `digitalfoundry.net`). Temporal stability of bounce GI (zero flicker/crawling), hybrid RT + SSR reflections on wet masonry and glass, and transparent/layered glass depth.
16. **GTA 6 Material & Hair Notes (Digital Foundry / `digitalfoundry.net`):** *Strand-Based Hair, Subtle Skin Sheen & Weighted Cloth Physics*. Avoiding stiff helmet-hair silhouettes and uniform rubbery cloth by giving layered fabric, leather, and antique metal distinct roughness bands.

### Game Feel, Architecture & Procedural Math
17. **Masahiro Sakurai (`Masahiro Sakurai on Creating Games`, YouTube):** *Stop for Big Moments!* & *Eight Hit Stop Techniques*. Scale hitstop duration cleanly (light `1–2 frames`, finisher `3–5 frames`, boss slam `5–7 frames`) and freeze victim slightly longer than attacker for readability.
18. **Jan Willem Nijman (`Vlambeer`, YouTube):** *The Art of Screenshake* (INDIGO Classes). Layer directional micro-shake, subtle impact flash, spark/dust burst, and crisp audio hit cues so every hit feels unmistakably weighty.
19. **GDC — Martin Jonasson & Petri Purho:** *Juice It or Lose It* (YouTube). Anticipation windup, snappy overshoot recovery, eased UI transitions, and immediate audio-visual confirmation on every press.
20. **Iñigo Quilez (`iquilezles.org` / YouTube) & Blender Curve/Bevel Wrought-Iron Workflows:** Signed Distance Functions for crisp beveled/curved silhouette math and **Blender Curve + Bevel + Weighted Normal modifiers** for ornate S/C-scroll wrought-iron railings, chamfered timber posts, and turned finials.

---

## Part C — Actionable Spec Matrix for v23 Builders

| Domain | Owner | Concrete Rule to Ship in v23 |
| :--- | :--- | :--- |
| **Beveled Curved Architecture & Wrought-Iron Railings** | `arch-sculptor` | **Zero 90° unchamfered cubes.** All walnut posts/beams/curbs/planters get real bevels + molded caps/bases + `Weighted Normal`. Both café floors & stairs use **curve-swept S-scroll/C-scroll wrought-iron filigree** with turned finials and beveled handrails. Arched dark-mullion windows require **real 3D interior depth** (shelves, espresso counter, hanging fluted lanterns — never flat emissive yellow walls). |
| **Multi-Map PBR Patina & Wet Grout Specular Breaks** | `arch-sculptor` + `astra-engineer` | Every surface binds `1K` CC0 Albedo + Normal + packed HDRP `MaskMap` (R=Metallic, G=AO, A=Smoothness). Granite/cobble rain states break specular **specifically along dark matte grout lines** (smooth tiles `0.78–0.92`, rough grout `0.15–0.30`). Keep stone/wood micro-patina & base moss grounding. |
| **Semi-Realistic Mature Anime Hero & Boss Lighting** | `hero-boss-artist` + `astra-engineer` | **Single unified mature ~1.72m heroine (`Roxie_AAA.glb`)**: face SDF/smooth-normal lighting (zero jagged cheek shadows), layered pearl-silver hair with anisotropic sheen, brocade/leather/antique-brass roughness separation, subtle inverted-hull outline weighted thinner at face/joints. **Boss 2204 (`AbyssalSovereign_2204.glb`)** & **Sentinel (`CoastalSentinel_V23.glb`)**: sharp beveled dark-obsidian plate + weathered gold filigree + recessed glowing sapphire core (zero melted blobs). |
| **Camera Inertia, Hit Timing & Hitstop** | `astra-engineer` | Match melee damage frame to **visual weapon impact** (fix `Attack3` slam firing early at `0.085s` vs frame 17–19 @ 30fps!). Add **~120ms input buffer** for combo/dash/skill, scale hitstop (`0.025s` light / `0.055s` finisher / `0.08s` skill), directional micro-shake + subtle FOV punch (respecting `ReducedMotion`), and clean HDRP Planar Reflection mirror pool. |
| **Boss Combat Telegraphs & Pacing** | `astra-engineer` + `hero-boss-artist` | Ground telegraph fill sweeps clearly to 100% synced to `Boss_Cleave` / `Boss_Slam` impact contact frame. Distinct 2-phase rhythm (`>50%` deliberate readable swings; `<=50%` faster chain + sapphire shockwave ring). Clear `Boss_Stagger` punish window with glowing core cue. |
| **Single-Hero Loop & Audio Hooks** | `astra-engineer` | One unified hero (`Roxie_AAA.glb`) across gameplay, portraits, save migration, and living-world NPCs (retire deleted hero names `Alicia/Traveler/Yuna/Orla/Mira/Lyra`). Add **minimal `AudioSource` hook bus** for footsteps, blade swing, hit impact, skill cast, Boss telegraph warning, chest open, and UI click — even if using clean procedural Web/Unity synth clips. |
| **Pixel-Aligned Minimalist HUD** | `astra-engineer` | Single crisp circular portrait (`portrait_roxie_aaa.png`) + slender jade HP/stamina bars + borderless quest tracker with soft shadow legible over bright portals. Strict 8px grid/padding, Vietnamese diacritic headroom, zero overflow/clipping, consistent Pause (`Time.timeScale = 0`) across Settings/Map modals in both hub and campaign. |
