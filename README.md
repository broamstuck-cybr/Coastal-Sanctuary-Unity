# Coastal Sanctuary — Unity 6.3 LTS (`6000.3.31f1`)

Dự án game 3D **Coastal Sanctuary** chạy trên **Unity 6.3 LTS URP** — giữ nguyên dung lượng gọn nhẹ trên máy và tích hợp sẵn các gói tốt nhất cho làm game anime kiểu Genshin Impact & hỗ trợ AI điều khiển trực tiếp Unity Editor.

## Tài nguyên & Gói đã tích hợp sẵn
- **UniVRM (`v0.131.5`):** Đọc trực tiếp file `.vrm` và `.glb` kèm vật lý tóc/váy SpringBone.
- **MCP for Unity (`CoplayDev/unity-mcp`):** Cầu nối cho AI (Antigravity, Claude, Cursor) điều khiển trực tiếp Unity Editor.
- **lilToon (`jp.lilxyzw.liltoon`):** Shader toon/anime đa năng hỗ trợ URP (ánh tóc, viền nét, bóng da mượt).
- **Unity 6.3 Core Packages:** URP, Cinemachine 3, Input System, Animation Rigging, VFX Graph, uGUI.
- **Tài sản Coastal Sanctuary (`24 MB`):**
  - 6 nhân vật: `Roxie.glb`, `Lyra.glb`, `Traveler.vrm`, `Yuna.vrm`, `Mira.vrm`, `Orla.vrm`
  - Vũ khí & bối cảnh: `Astrolabe.glb`, `coastal.glb`
  - 10 hoạt ảnh Astra v13: `Idle`, `Walk`, `Run`, `Jump`, `Sit`, `WeaponInspect`, `Skill1–4`
  - Giao diện: ảnh chờ 2K `loading-sanctuary.webp` + 6 ảnh đại diện nhân vật

## Bắt đầu nhanh
1. Mở **Unity Hub** → đăng nhập tài khoản Unity miễn phí (**Personal License**).
2. Bấm **Add project from disk** → chọn thư mục `CoastalSanctuary`.
3. Chờ Unity nhập gói lần đầu, sau đó mở menu **`Coastal Sanctuary → 1. Build Starter Scene`** để dựng sẵn cảnh mẫu có ánh sáng hoàng hôn, ACES + Bloom, sảnh và điểm đặt nhân vật.
4. Kết nối AI: mở menu **`Window → MCP for Unity`** để bật cầu nối cho AI làm việc thẳng trong Editor.

## Xuất game trên GitHub Cloud (không tốn ổ cứng máy)
Dự án đã có sẵn `.github/workflows/build-unity.yml` (dùng GameCI). Sau khi thêm `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` vào **Settings → Secrets → Actions** trên GitHub, bạn vào tab **Actions → Build Unity Cloud** rồi chọn `StandaloneWindows64`, `StandaloneLinux64`, `Android` hoặc `WebGL` để tải file cài trực tiếp từ cloud.

## Tạo nhân vật & tài nguyên 3D siêu nét trên Google Colab A100
[![Open In Colab](https://colab.research.google.com/assets/colab-badge.svg)](https://colab.research.google.com/github/broamstuck-cybr/Coastal-Sanctuary-Unity/blob/main/notebooks/Coastal_3D_Studio_A100.ipynb)

- File notebook: `notebooks/Coastal_3D_Studio_A100.ipynb` (gồm **`microsoft/TRELLIS.2-4B` bản 4K**, **`tencent/Hunyuan3D-2mv` 3 góc + `Hunyuan3D-2.1` full PBR 9 góc** và **`VAST-AI-Research/SkinTokens` / TokenRig** tự gắn xương thế hệ mới thay thế UniRig).
- Bộ ảnh mẫu đã cắt sạch: `notebooks/inputs/goddess_front.png`, `goddess_side.png`, `goddess_back.png` (từ `refs/goddess_bible/`).
- Vì repo đang ở chế độ **private**, trong Colab bạn bật **Include private repos** khi mở từ GitHub (hoặc tải file `.ipynb` lên Colab).
