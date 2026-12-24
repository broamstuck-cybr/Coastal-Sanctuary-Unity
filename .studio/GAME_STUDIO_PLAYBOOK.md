# Coastal Sanctuary — Game Studio Playbook (Unity 6.3 HDRP)

Synthesized from the studio's open-source references (`awesome-gamedev-agent-skills`, `Claude-Code-Game-Studios` MIT, and `mattpocock/skills`) to stop AI slop and ship cohesive AAA-grade craft.

## 1. Studio Role Checklist (Before Every Major Change)

| Role | What Must Be Checked |
| :--- | :--- |
| **Art Director** | Silhouette clarity, warm/cool value separation, unified painted icon style (no flat vector placeholders beside painted RPG icons), lighting mood match to Afterlight targets. |
| **Unity UI Specialist** | Display-only UI requesting mutations through commands/events; consistent 9-slice filigree framing; zero runtime heap spikes or unnecessary modal rebuilds; crisp `1920x1080` + scaled-viewport layout. |
| **UX Designer** | Clear first-60s affordance (`[F]` context pill, keycap badges `J/C/V/T/M/H/Esc`), focus selection for keyboard/gamepad (`EventSystem.SetSelectedGameObject`), unmistakable end-of-loop summary (Victory/Defeat). |
| **Combat / Gameplay Programmer** | Zero cosmetic stats — HP/ATK/DEF/CRIT/CDR/Lifesteal drive live math; frame-rate-independent `deltaTime`/`unscaledDeltaTime`; input buffer clears on pause/death/teleport; single interaction resolver. |
| **Technical Artist** | HDRP shader discipline (`[Header]` groups, named constants, minimal variants, `lerp`/`smoothstep` over dynamic branches, zero texture reads in loops), Linux Vulkan compatibility. |
| **QA Lead** | Evidence from real Linux Vulkan screenshots (not assumptions), zero CS/shader/`NullReference` errors, clean save/load backwards compatibility, disk cleanup after verification. |

## 2. Unity HDRP UI Anti-Slop Rules

- **Typography hierarchy:** Crisp Vietnamese TMP SDF (`246/246` glyphs), body/readouts `>= 18px` at `1920x1080` (`17px` floor for sub-labels; tiny keycap badges only `13–15px`), zero clipped descenders or overlapping floating text.
- **Color restraint & contrast:** One cohesive nocturnal slate-navy + burnished gold palette. Active/primary gold buttons **must** use dark charcoal-navy ink (`#121824`, contrast `>= 8:1`) — never white text on bright gold.
- **Framing & icon parity:** Use ornate 9-slice borders consistently. Every item/skill/potion icon must share the same painted RPG craft level — flag flat geometric/vector icons immediately as polish debt.
- **Diegetic feedback & motion safety:** Subtle edge damage flash (`< 0.3s`), gentle low-HP vignette (`< 1.2 Hz`, WCAG 2.3.1 safe), hover/press button scale in `unscaledDeltaTime`, and full respect for `reducedMotion`.
- **Single-source consistency:** Mode names (`Quyết Đấu 1v1`), stage names (`Bến Đèn Lồng`), weapon names (`Tinh Kiếm`), enemy rosters, currencies (`Vàng`, `Đá Hồn`, `Bụi Ngọc`), and potion bags (`H`) must match across HUD, Shop, Campaign, and Combat.

## 3. Shift-Left Verification (Check While Writing, Never After 20 Minutes)

1. Verify every new symbol, namespace, and caller signature right when editing C# scripts.
2. Check Vietnamese glyph coverage (`246/246`), contrast ratio (`>= 7:1` primary actions), and keybind conflicts (e.g., LMB attack vs camera orbit) **before** launching a full player build.
3. Keep gameplay data decoupled and testable; inspect `git diff` early for duplicate handlers, orphan currencies, or placeholder geometry.
4. Keep heavy builds and temporary captures out of git; delete `Builds/` and temp logs as soon as verification finishes.

## 4. Blind-Spot Red-Teaming (Mandatory Before Claiming Done)

Before presenting any milestone as finished, explicitly write down **3 honest weaknesses or assumptions** that a serious AAA player would notice in the live screenshots (for example: flat placeholder icon beside painted art, plain map backdrop without coastal terrain contours, floating combat damage overlapping HUD ornaments, or untested manual mouse-feel edge cases). Never hide flaws behind praise.

## 5. Linked Studio Skills (Available to Both Antigravity & Astra/Codex)

- **Unity Core:** `unity-animation`, `unity-csharp-scripting`, `unity-input-system`, `unity-physics`, `unity-scriptableobjects`, `unity-build-pipeline`
- **Visual & Loop Craft:** `game-visuals`, `game-loop`, `game-systems-craft`, `game-ui-ux`, `game-feel`, `camera-systems`, `input-systems`, `audio-design`
- **Studio Passes:** `studio-team-ui`, `studio-team-combat`, `studio-team-polish`, `studio-ux-design`, `studio-ux-review`, `studio-design-system`, `studio-art-bible`, `studio-consistency-check`, `studio-playtest-report`
- **Engineering Discipline:** `codebase-design`, `diagnosing-bugs`, `improve-codebase-architecture`
