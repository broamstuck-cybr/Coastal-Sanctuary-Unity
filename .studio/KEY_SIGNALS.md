# Coastal Sanctuary v26 — Key Signals

- `[QUAN TRỌNG — CẦN ĐỂ Ý]` **HDRP vs URP mismatch:** Runtime scripts actively use **HDRP `17.3.0`** (`UnityEngine.Rendering.HighDefinition`), while `AGENTS.md` and `ASSET_MANIFEST.json` still said URP. Target all v23 shaders, `MaskMap` packs, and planar reflections at HDRP 17.3.0 on Vulkan.
- [QUAN TRỌNG — CẦN ĐỂ Ý] Topaz chỉ có xương của thú đi cùng. Khi tạo cảnh, dùng xương Guinaifen cho thân Topaz, gắn mặt và tóc vào đầu. Cần xem lại cổ, vai, hông và tay cầm kiếm khi chạy và đánh.
- `[QUAN TRỌNG — CẦN ĐỂ Ý]` **Zero Audio Hooks:** Only `AudioListener.volume` exists in `Scripts/Runtime/`; zero `AudioSource`/`AudioClip`/`PlayOneShot` calls exist across all 14 runtime scripts. Add a lightweight SFX hook bus for hits, skills, telegraphs, chests, and UI.
- `[QUAN TRỌNG — CẦN ĐỂ Ý]` **Hit Timing & Input Buffer:** `GenshinCombatController.cs:682` still applies default melee damage at `0.085s` (ahead of `Attack3` slam at frame 17–19/30fps = `~0.57–0.63s`) and lacks attack/dash input buffering. Sync hit contact frames to animations and add `~120ms` input buffer.
- `[QUAN TRỌNG — CẦN ĐỂ Ý]` **Boss 2204 & Pause:** Add explicit `<=50% HP` Phase 2 pacing and sync telegraph contact ratio to `AbyssalSovereign_2204.glb` clip keyframes; enforce consistent pause behavior when opening Settings/Map modals in free-roam.

- `[QUAN TRỌNG — CẦN ĐỂ Ý]` v25 có 12 địa danh. Hai đồi và sống núi Bắc ngoài ảnh 144 m. Dùng chỉ hướng ở mép, giữ tọa độ thật khi dịch chuyển.
