using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoastalSanctuary.Runtime
{
    [DisallowMultipleComponent]
    public class GenshinUIManager : MonoBehaviour
    {
        public Sprite LoadingArtwork;
        public Sprite[] HeroPortraits = new Sprite[6];
        public GenshinCombatController Combat;
        public GenshinCameraRig CameraRig;
        public SanctuaryWeatherManager Weather;
        public CampaignBossDirector Boss;

        static readonly Color Slate = new Color32(42, 49, 64, 240);
        static readonly Color Ivory = new Color32(236, 229, 216, 255);
        static readonly Color Ink = new Color32(59, 66, 85, 255);
        static readonly Color Gold = new Color32(211, 188, 142, 255);
        static readonly Color Muted = new Color32(184, 195, 210, 255);
        static readonly Color Glass = new Color32(29, 36, 50, 190);
        static readonly Color Track = new Color32(15, 23, 35, 196);
        static readonly Color Jade = new Color32(126, 218, 165, 255);
        static readonly Color Amber = new Color32(248, 208, 116, 255);
        static readonly Color Crimson = new Color32(224, 106, 96, 255);
        static readonly Color Violet = new Color32(175, 151, 213, 255);
        static readonly Color Clear = new Color(1, 1, 1, 0);

        static readonly Vector2 TL = new Vector2(0, 1);
        static readonly Vector2 TR = new Vector2(1, 1);
        static readonly Vector2 BL = new Vector2(0, 0);
        static readonly Vector2 BR = new Vector2(1, 0);
        static readonly Vector2 TC = new Vector2(.5f, 1);
        static readonly Vector2 BC = new Vector2(.5f, 0);
        static readonly Vector2 MC = new Vector2(.5f, .5f);

        SanctuaryGameState State => SanctuaryGameState.Instance;
        SaveData Save => State.Data;
        bool Vietnamese => State != null && Save.vietnamese;
        string L(string vi, string en) => Vietnamese ? vi : en;

        Font font;
        Canvas canvas;
        RectTransform safe, page, toastRoot;
        Sprite rounded, pill, circle, ring, diamond, star;
        Text toastText, loadText, clockText, healthText, bossText, bannerText;
        Image loadFill, hpFill, staminaFill, bossFill;
        RectTransform staminaRoot, bossRoot, radarNeedle;
        readonly RectTransform[] pips = new RectTransform[8];
        readonly Image[] partyHealth = new Image[2];
        readonly Image[] partyRims = new Image[2];
        readonly Image[] cooldowns = new Image[5];
        readonly Text[] countdowns = new Text[5];
        readonly Text[] damage = new Text[24];
        readonly Sprite[] generated = new Sprite[6];

        SanctuaryGameState subscribed;
        GameScreenMode shownMode;
        GameScreenMode returnMode = GameScreenMode.Play;
        Rect lastSafe;
        Vector2Int lastResolution;
        float loadingStart, toastUntil, nextClock;
        int selectedHero, selectedTab, zoom;
        bool built, dirty, capture, initialized;
        bool draggingVolume;
        Camera worldCamera;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rounded = generated[0] = Shape(96, 0);
            pill = generated[1] = Shape(96, 1);
            circle = generated[2] = Shape(192, 2);
            ring = generated[3] = Shape(192, 3);
            diamond = generated[4] = Shape(64, 4);
            star = generated[5] = Shape(96, 5);

            var root = new GameObject("Coastal Sanctuary UI", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            safe = Stretch(root.transform, "Safe Area");
            UpdateSafeArea();

            toastRoot = Box(safe, "Notification", TC, 0, -145, 670, 64);
            Paint(toastRoot, pill, Slate);
            toastText = Label(toastRoot, "", MC, 0, 0, 628, 55, 20, Ivory);
            toastRoot.gameObject.SetActive(false);
            EnsureEventSystem();
        }

        void Start()
        {
            Resolve();
            if (!capture && Combat != null)
                Combat.SetMode(GameScreenMode.Loading);
            loadingStart = Time.unscaledTime;
            initialized = true;
            Refresh();
        }

        void Resolve()
        {
            if (!Combat) Combat = Object.FindFirstObjectByType<GenshinCombatController>();
            if (!CameraRig) CameraRig = Object.FindFirstObjectByType<GenshinCameraRig>();
            if (!Weather) Weather = Object.FindFirstObjectByType<SanctuaryWeatherManager>();
            if (!Boss) Boss = Object.FindFirstObjectByType<CampaignBossDirector>();
            if (!worldCamera) worldCamera = Camera.main;
            if (subscribed == State) return;
            if (subscribed != null) subscribed.OnStateChanged -= Changed;
            subscribed = State;
            if (subscribed != null) subscribed.OnStateChanged += Changed;
        }

        static void EnsureEventSystem()
        {
            var es = EventSystem.current;
            if (!es) es = Object.FindFirstObjectByType<EventSystem>();
            if (!es) es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            var type = System.Type.GetType(
                "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem", false);
            if (type == null || !typeof(BaseInputModule).IsAssignableFrom(type)) return;
            var module = es.GetComponent(type) as BaseInputModule;
            if (!module) module = es.gameObject.AddComponent(type) as BaseInputModule;
            if (!module) return;
            foreach (var other in es.GetComponents<BaseInputModule>())
                if (other != module) other.enabled = false;
            module.enabled = true;
        }

        void OnDestroy()
        {
            if (subscribed != null) subscribed.OnStateChanged -= Changed;
            foreach (var sprite in generated)
            {
                if (!sprite) continue;
                var texture = sprite.texture;
                Destroy(sprite);
                if (texture) Destroy(texture);
            }
        }

        void Changed()
        {
            if (!draggingVolume) dirty = true;
        }

        void UpdateSafeArea()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            lastResolution = new Vector2Int(w, h);
            lastSafe = Screen.safeArea;
            var r = lastSafe.width > 0 && lastSafe.height > 0 ? lastSafe : new Rect(0, 0, w, h);
            safe.anchorMin = new Vector2(r.xMin / w, r.yMin / h);
            safe.anchorMax = new Vector2(r.xMax / w, r.yMax / h);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        void LateUpdate()
        {
            if (!initialized) return;
            if (lastSafe != Screen.safeArea || Screen.width != lastResolution.x ||
                Screen.height != lastResolution.y) UpdateSafeArea();
            if (!Combat || State != subscribed) Resolve();
            if (!Combat) return;
            if (!built || shownMode != Combat.ActiveMode || dirty) Refresh();
            if (toastRoot.gameObject.activeSelf && Time.unscaledTime >= toastUntil)
                toastRoot.gameObject.SetActive(false);

            if (shownMode == GameScreenMode.Loading)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - loadingStart) / 1.6f);
                loadFill.fillAmount = Mathf.SmoothStep(0, 1, t);
                loadText.text = Mathf.RoundToInt(loadFill.fillAmount * 100) + "%";
                if (!capture && t >= 1) Go(GameScreenMode.Title);
            }
            else if (shownMode == GameScreenMode.Play) UpdateHUD();
            else if (shownMode == GameScreenMode.TimeWeather && clockText && Weather)
                clockText.text = Clock();

            var keyboard = Keyboard.current;
            if (capture || keyboard == null || shownMode != Combat.ActiveMode) return;
            if (keyboard.escapeKey.wasPressedThisFrame && shownMode != GameScreenMode.Loading &&
                shownMode != GameScreenMode.Title && shownMode != GameScreenMode.Sit)
            {
                if (shownMode == GameScreenMode.Play) Go(GameScreenMode.System);
                else Back();
            }
            else if (keyboard.cKey.wasPressedThisFrame && shownMode == GameScreenMode.Play)
                Go(GameScreenMode.Heroes);
        }

        public void ShowScreenForCapture(string modeName, int heroIdx = -1, int tabIdx = 0)
        {
            Resolve();
            if (!Combat || string.IsNullOrWhiteSpace(modeName)) return;
            if (!System.Enum.TryParse(modeName.Trim(), true, out GameScreenMode mode) ||
                !System.Enum.IsDefined(typeof(GameScreenMode), mode)) return;
            capture = true;
            selectedHero = Mathf.Clamp(heroIdx < 0 && State != null
                ? State.GetActiveHeroIndex() : heroIdx, 0, 5);
            selectedTab = Mathf.Clamp(tabIdx, 0, 4);
            loadingStart = Time.unscaledTime - 1.12f;
            Combat.SetMode(mode);
            if (mode == GameScreenMode.Heroes)
            {
                Combat.SetActiveHeroModel(selectedHero);
                Combat.SetShowcaseTab(selectedTab);
            }
            Refresh();
            Canvas.ForceUpdateCanvases();
            if (mode == GameScreenMode.Play) UpdateHUD();
        }

        void Go(GameScreenMode mode)
        {
            if (!Combat) return;
            capture = false;
            var previous = Combat.ActiveMode;
            if (previous == GameScreenMode.Title || previous == GameScreenMode.System ||
                previous == GameScreenMode.Play) returnMode = previous;
            if (previous == GameScreenMode.Heroes && State != null)
                Combat.SetActiveHeroModel(State.GetActiveHeroIndex());
            if (mode == GameScreenMode.Heroes && State != null)
            {
                selectedHero = State.GetActiveHeroIndex();
                selectedTab = zoom = 0;
            }
            if (mode == GameScreenMode.Loading) loadingStart = Time.unscaledTime;
            Combat.SetMode(mode);
            if (mode == GameScreenMode.Heroes)
            {
                Combat.SetActiveHeroModel(selectedHero);
                Combat.SetShowcaseTab(0);
                if (CameraRig) CameraRig.SetShowcaseZoom(0);
            }
            dirty = true;
        }

        void Back() => Go(shownMode == GameScreenMode.System ? GameScreenMode.Play : returnMode);

        void Refresh()
        {
            if (!Combat || !safe) return;
            if (State == null && Combat.ActiveMode != GameScreenMode.Loading &&
                Combat.ActiveMode != GameScreenMode.Title) return;
            if (page)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            shownMode = Combat.ActiveMode;
            dirty = false;
            built = true;
            page = Stretch(safe, shownMode.ToString());
            toastRoot.SetAsLastSibling();
            switch (shownMode)
            {
                case GameScreenMode.Loading: Loading(); break;
                case GameScreenMode.Title: Title(); break;
                case GameScreenMode.Play: HUD(); break;
                case GameScreenMode.System: SystemMenu(); break;
                case GameScreenMode.Heroes: Heroes(); break;
                case GameScreenMode.Campaign: Campaign(); break;
                case GameScreenMode.Shop: Shop(); break;
                case GameScreenMode.Inventory: Inventory(); break;
                case GameScreenMode.Quests: Quests(); break;
                case GameScreenMode.Map: Map(); break;
                case GameScreenMode.TimeWeather: TimeWeather(); break;
                case GameScreenMode.Settings: Settings(); break;
                case GameScreenMode.Sit:
                    ButtonAt(page, L("Đứng · F", "Stand · F"), BC, 0, 65, 210, 54,
                        Combat.TriggerSitToggle, true);
                    break;
            }
        }

        static Sprite Shape(int n, int kind)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Sanctuary Shape " + kind,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[n * n];
            float half = n * .5f, radius = half - 1.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x + .5f - half, v = y + .5f - half;
                float d = Mathf.Sqrt(u * u + v * v);
                float sd;
                if (kind == 0 || kind == 1)
                {
                    float r = kind == 0 ? 18 : radius;
                    float a = Mathf.Abs(u) - radius + r, b = Mathf.Abs(v) - radius + r;
                    sd = new Vector2(Mathf.Max(a, 0), Mathf.Max(b, 0)).magnitude +
                         Mathf.Min(Mathf.Max(a, b), 0) - r;
                }
                else if (kind == 2) sd = d - radius;
                else if (kind == 3) sd = Mathf.Abs(d - radius + 3.2f) - 3.2f;
                else if (kind == 4) sd = (Mathf.Abs(u) + Mathf.Abs(v) - radius) * .707107f;
                else
                {
                    float angle = Mathf.Repeat(Mathf.Atan2(u, v) + Mathf.PI / 5, Mathf.PI * .4f)
                                  - Mathf.PI / 5;
                    Vector2 p = new Vector2(Mathf.Sin(Mathf.Abs(angle)), Mathf.Cos(angle)) * d;
                    Vector2 a = new Vector2(0, radius);
                    Vector2 b = new Vector2(.587785f, .809017f) * radius * .46f;
                    Vector2 e = b - a;
                    sd = ((p.x - a.x) * -e.y + (p.y - a.y) * e.x) / e.magnitude;
                }
                pixels[y * n + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(.5f - sd)));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            float border = kind == 0 ? 21 : kind == 1 ? 47 : 0;
            return Sprite.Create(tex, new Rect(0, 0, n, n), MC, 100, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
        }

        static RectTransform Box(Transform parent, string name, Vector2 anchor,
            float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = MC;
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        static RectTransform Stretch(Transform parent, string name)
        {
            var r = Box(parent, name, MC, 0, 0, 0, 0);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        Image Paint(RectTransform r, Sprite sprite, Color color, bool hit = false)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = hit;
            if (sprite == rounded || sprite == pill)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = sprite == pill
                    ? 96f / Mathf.Max(1, Mathf.Min(r.sizeDelta.x, r.sizeDelta.y)) : 1.5f;
            }
            return image;
        }

        Image Art(Transform p, Sprite s, Color c, Vector2 a, float x, float y, float w, float h)
            => Paint(Box(p, s ? s.name : "Artwork", a, x, y, w, h), s, c);

        Text Label(Transform p, string value, Vector2 a, float x, float y, float w, float h,
            int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = Box(p, "Label", a, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(11, size - 6);
            t.resizeTextMaxSize = size;
            return t;
        }

        Button Bind(Image image, System.Action action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var c = button.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.15f, 1.12f, 1.04f);
            c.selectedColor = new Color(1.09f, 1.07f, 1.02f);
            c.pressedColor = new Color(.8f, .79f, .76f);
            c.disabledColor = new Color(.68f, .68f, .68f, .55f);
            c.fadeDuration = CameraRig && CameraRig.ReducedMotion ? 0 : .1f;
            button.colors = c;
            if (action != null) button.onClick.AddListener(() => action());
            return button;
        }

        Button ButtonAt(Transform p, string text, Vector2 a, float x, float y,
            float w, float h, System.Action action, bool primary = false, bool tile = false)
        {
            var r = Box(p, text, a, x, y, w, h);
            var b = Bind(Paint(r, tile ? rounded : pill, primary ? Ivory : Ink), action);
            Label(r, text, MC, 0, 0, w - 16, h - 5, h >= 60 ? 23 : 19, primary ? Ink : Ivory);
            return b;
        }

        Image Bar(Transform p, Vector2 anchor, float x, float y, float w, float h, Color color,
            float value = 1)
        {
            var r = Art(p, pill, Track, anchor, x, y, w, h).rectTransform;
            var f = Art(r, pill, color, MC, 0, 0, w, h);
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Horizontal;
            f.fillAmount = Mathf.Clamp01(value);
            return f;
        }

        void Line(Transform p, float x1, float y1, float x2, float y2, float thickness, Color color)
        {
            var d = new Vector2(x2 - x1, y2 - y1);
            var r = Art(p, pill, color, MC, (x1 + x2) * .5f, (y1 + y2) * .5f,
                d.magnitude + thickness, thickness).rectTransform;
            r.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void Icon(Transform p, int id, Color c)
        {
            void S(float x, float y, float u, float v) => Line(p, x, y, u, v, 2.5f, c);
            void O(float x, float y, float r) => Art(p, ring, c, MC, x, y, r, r);
            switch (id)
            {
                case 0:
                    S(-12, -12, 12, 12); S(-12, 12, 12, -12);
                    S(-13, -4, -4, -13); S(4, -13, 13, -4); break;
                case 1:
                    O(0, 7, 14); S(-13, -12, -10, -4); S(-10, -4, 0, -1);
                    S(0, -1, 10, -4); S(10, -4, 13, -12); break;
                case 2:
                    S(-12, 7, 12, 7); S(-12, 7, -14, -12); S(12, 7, 14, -12);
                    S(-14, -12, 14, -12); S(-5, 7, -5, 13); S(5, 7, 5, 13); S(-5, 13, 5, 13); break;
                case 3:
                    S(-14, 3, 14, 3); S(-14, 3, -10, 13); S(14, 3, 10, 13); S(-10, 13, 10, 13);
                    S(-11, 1, -11, -12); S(11, 1, 11, -12); S(-11, -12, 11, -12); S(0, -12, 0, -3); break;
                case 4:
                    S(-14, 10, -5, 14); S(-5, 14, 5, 10); S(5, 10, 14, 14);
                    S(-14, 10, -14, -13); S(14, 14, 14, -9); S(-5, 14, -5, -9);
                    S(5, 10, 5, -13); S(-14, -13, -5, -9); S(-5, -9, 5, -13); S(5, -13, 14, -9); break;
                case 5: O(0, 0, 31); S(0, 9, 0, 0); S(0, 0, 7, -4); break;
                case 6: for (int i = -1; i <= 1; i++) S(-12, i * 8, 12, i * 8); break;
                case 7: S(-9, -9, 9, 9); S(-9, 9, 9, -9); break;
                case 8: S(-12, -10, 0, 0); S(0, 0, -12, 10); S(0, -10, 12, 0); S(12, 0, 0, 10); break;
                default: Art(p, star, c, MC, 0, 0, 30, 30); break;
            }
        }

        RectTransform Panel(string title, float width = 1040, float height = 750)
        {
            Paint(Stretch(page, "Veil"), rounded, new Color(0, .025f, .07f, .32f), true);
            var r = Box(page, title, MC, 0, 0, width, height);
            Paint(r, rounded, Slate, true);
            Art(r, diamond, Gold, TL, 38, -44, 19, 19);
            Label(r, title, TL, 265, -44, 410, 48, 30, Ivory, TextAnchor.MiddleLeft);
            Art(r, pill, Gold, TC, 0, -82, width - 64, 2);
            Close(r);
            return r;
        }

        void Close(Transform p)
        {
            var b = ButtonAt(p, "", TR, -42, -42, 46, 46, Back, true);
            b.name = L("Đóng", "Close");
            Icon(b.transform, 7, Ink);
        }

        void Toast(string message, float duration = 2.6f)
        {
            toastText.text = message;
            toastRoot.SetAsLastSibling();
            toastRoot.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + duration;
        }

        void Result(bool success) => Toast(success ? L("Đã hoàn tất", "Completed") :
            L("Không đủ tài nguyên", "Insufficient resources"));

        RectTransform Portrait(Transform p, int index, Vector2 a, float x, float y, float size,
            System.Action action = null)
        {
            var h = State.Heroes[index];
            var r = Box(p, h.name, a, x, y, size, size);
            var bg = Paint(r, circle, Ink);
            if (action != null) Bind(bg, action);
            var mask = Art(r, circle, Color.white, MC, 0, 0, size - 7, size - 7);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            if (HeroPortraits != null && index < HeroPortraits.Length && HeroPortraits[index])
            {
                var portrait = Art(mask.transform, HeroPortraits[index], Color.white, MC, 0, 0, size, size);
                var fit = portrait.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = portrait.sprite.rect.width / portrait.sprite.rect.height;
            }
            else Label(r, h.name.Substring(0, 1), MC, 0, 0, size, size, (int)(size * .48f), Ivory);
            Art(r, ring, h.rarity >= 5 ? Gold : Violet, MC, 0, 0, size, size);
            return r;
        }

        void Loading()
        {
            var full = Stretch(page, "Full Bleed");
            var parent = (RectTransform)canvas.transform;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(safe, parent);
            full.anchorMin = full.anchorMax = MC;
            full.anchoredPosition = bounds.center;
            full.sizeDelta = parent.rect.size;
            Paint(full, rounded, Slate, true);
            if (LoadingArtwork)
            {
                var art = Paint(Stretch(full, "Coast"), LoadingArtwork, Color.white);
                var fit = art.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = LoadingArtwork.rect.width / LoadingArtwork.rect.height;
            }
            Label(page, "COASTAL SANCTUARY", TL, 285, -73, 480, 54, 34, Ivory, TextAnchor.MiddleLeft);
            Label(page, "HẢI CẢNG HOÀNG HÔN", TL, 285, -115, 480, 34, 20, Gold, TextAnchor.MiddleLeft);
            loadFill = Bar(page, BC, 0, 83, 750, 7, Gold, 0);
            for (int i = -1; i <= 1; i += 2) Art(page, diamond, Gold, BC, i * 388, 83, 19, 19);
            loadText = Label(page, "0%", BC, 0, 48, 150, 30, 19, Ivory);
            ButtonAt(page, L("Bỏ qua", "Skip"), BR, -105, 57, 150, 43, () => Go(GameScreenMode.Title));
        }

        void Title()
        {
            var emblem = Box(page, "Tidal Emblem", BC, 0, 231, 320, 100);
            Art(emblem, diamond, Gold, MC, 0, 0, 62, 82);
            Art(emblem, diamond, Ink, MC, 0, 0, 48, 64);
            Art(emblem, star, Ivory, MC, 0, 0, 34, 34);
            for (int i = -1; i <= 1; i += 2)
            {
                Line(emblem, i * 32, 0, i * 124, 0, 2, Gold);
                Line(emblem, i * 32, -8, i * 80, -8, 1.5f, Gold);
                Art(emblem, diamond, Gold, MC, i * 135, 0, 11, 11);
            }
            ButtonAt(page, L("Vào Thánh Địa", "Enter Sanctuary"), BC, 0, 143, 380, 72,
                () => Go(GameScreenMode.Play), true);
            string[] titles = { L("Nhân vật", "Heroes"), L("Thời tiết", "Weather"), L("Cài đặt", "Settings") };
            GameScreenMode[] modes = { GameScreenMode.Heroes, GameScreenMode.TimeWeather, GameScreenMode.Settings };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var b = ButtonAt(page, titles[i], BC, (i - 1) * 167, 64, 152, 44, () => Go(modes[k]));
                b.image.color = new Color(.1f, .14f, .2f, .32f);
                if (i < 2) Label(page, "·", BC, (i - .5f) * 167, 64, 18, 40, 26, Gold);
            }
        }

        string Clock()
        {
            if (!Weather) return "";
            int m = Mathf.FloorToInt(Mathf.Repeat(Weather.TimeOfDay, 24) * 60);
            return $"{m / 60:00}:{m % 60:00}  ·  {Weather.CurrentWeatherName}";
        }

        void HUD()
        {
            var radar = Art(page, circle, Slate, TL, 120, -119, 178, 178).rectTransform;
            Art(radar, ring, Gold, MC, 0, 0, 178, 178);
            Art(radar, ring, new Color(1, 1, 1, .16f), MC, 0, 0, 103, 103);
            Label(radar, "N", MC, 0, 68, 25, 22, 15, Gold);
            for (int i = 0; i < 8; i++)
                pips[i] = Art(radar, diamond, Gold, MC, 0, 0, 11, 11).rectTransform;
            radarNeedle = Box(radar, "Heading", MC, 0, 0, 32, 32);
            Art(radarNeedle, diamond, Ivory, MC, 0, 9, 13, 27);
            Art(radarNeedle, circle, Jade, MC, 0, 0, 12, 12);
            clockText = Label(page, Clock(), TL, 169, -229, 310, 37, 18, Ivory);
            GameScreenMode[] modes = { GameScreenMode.Campaign, GameScreenMode.Heroes,
                GameScreenMode.Inventory, GameScreenMode.Shop, GameScreenMode.Map,
                GameScreenMode.TimeWeather, GameScreenMode.System };
            for (int i = 0; i < modes.Length; i++)
            {
                int k = i;
                var b = ButtonAt(page, "", TR, -442 + 65 * i, -52, 54, 54, () => Go(modes[k]), false, true);
                b.name = modes[i].ToString();
                b.image.color = Glass;
                Icon(b.transform, i, Ivory);
            }
            for (int i = 0; i < 2; i++)
            {
                int slot = i, idx = i == 0 ? Save.selectedMeleeIndex : Save.selectedRangedIndex;
                float y = -183 - i * 106;
                var portrait = Portrait(page, idx, TR, -82, y, 77, () => Combat.SwapParty(slot));
                partyRims[i] = Art(portrait, ring, Ivory, MC, 0, 0, 86, 86);
                Label(page, State.Heroes[idx].name, TR, -207, y + 12, 145, 31, 20, Ivory, TextAnchor.MiddleRight);
                partyHealth[i] = Bar(page, TR, -200, y - 12, 130, 7, Jade);
                var badge = Art(page, circle, Ivory, TR, -47, y - 28, 28, 28);
                Label(badge.transform, (i + 1).ToString(), MC, 0, 0, 24, 24, 16, Ink);
            }
            bossRoot = Box(page, "Tide Warden", TC, 0, -70, 590, 75);
            bossText = Label(bossRoot, "", MC, 0, 17, 580, 35, 23, Ivory);
            bossFill = Bar(bossRoot, MC, 0, -12, 530, 12, Crimson);
            bannerText = Label(page, "", TC, 0, -161, 820, 55, 28, Ivory);
            healthText = Label(page, "", BC, 0, 94, 470, 34, 19, Ivory);
            hpFill = Bar(page, BC, 0, 68, 416, 13, Jade);
            staminaRoot = Box(page, "Stamina", BC, 0, 49, 270, 10);
            staminaFill = Bar(staminaRoot, MC, 0, 0, 270, 7, Amber);
            string[] keys = { "K", "Q", "X", "E", "R" };
            Vector2[] pos = { new Vector2(-119, 111), new Vector2(-329, 88),
                new Vector2(-256, 164), new Vector2(-167, 218), new Vector2(-73, 245) };
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                float s = i == 0 ? 105 : 72;
                var r = Box(page, keys[i], BR, pos[i].x, pos[i].y, s, s);
                Bind(Paint(r, circle, Glass), () => Combat.TriggerSkill(k));
                Art(r, ring, i == 0 ? Gold : Ivory, MC, 0, 0, s, s);
                cooldowns[i] = Art(r, circle, new Color(.04f, .08f, .14f, .82f), MC, 0, 0, s - 5, s - 5);
                cooldowns[i].type = Image.Type.Filled;
                cooldowns[i].fillMethod = Image.FillMethod.Radial360;
                cooldowns[i].fillOrigin = (int)Image.Origin360.Top;
                countdowns[i] = Label(r, keys[i], MC, 0, 2, s - 8, 40, i == 0 ? 29 : 23, Ivory);
            }
            var dash = Art(page, circle, Glass, BR, -228, 60, 68, 68);
            Bind(dash, Combat.TriggerDash);
            Art(dash.transform, ring, Gold, MC, 0, 0, 68, 68);
            Icon(dash.transform, 8, Ivory);
            Label(page, "Shift", BR, -228, 18, 65, 24, 15, Ivory);
            for (int i = 0; i < damage.Length; i++)
            {
                damage[i] = Label(page, "", MC, 0, 0, 220, 65, 30, Amber);
                damage[i].gameObject.SetActive(false);
            }
            nextClock = 0;
        }

        static float Ratio(float n, float d) => d > 0 ? Mathf.Clamp01(n / d) : 0;

        void UpdateHUD()
        {
            if (!hpFill || State == null) return;
            float hp = Ratio(Combat.PlayerHp, Combat.PlayerMaxHp);
            hpFill.fillAmount = hp;
            hpFill.color = hp < .25f ? Crimson : Jade;
            healthText.text = $"AR {State.GetARLevel()}     {Mathf.CeilToInt(Combat.PlayerHp)} / {Mathf.CeilToInt(Combat.PlayerMaxHp)}";
            staminaFill.fillAmount = Ratio(Combat.Stamina, Combat.MaxStamina);
            staminaRoot.gameObject.SetActive(staminaFill.fillAmount < .999f);
            for (int i = 0; i < 2; i++)
            {
                bool active = Save.activeSlot == i;
                partyRims[i].enabled = active;
                if (active) partyHealth[i].fillAmount = hp;
            }
            if (Time.unscaledTime >= nextClock)
            {
                nextClock = Time.unscaledTime + .25f;
                clockText.text = Clock();
            }
            Transform player = CameraRig && CameraRig.GameplayTarget ? CameraRig.GameplayTarget : Combat.transform;
            radarNeedle.localEulerAngles = new Vector3(0, 0, -player.eulerAngles.y);
            for (int i = 0; i < pips.Length; i++)
            {
                bool visible = Weather && Weather.Landmarks != null && i < Weather.Landmarks.Length;
                pips[i].gameObject.SetActive(visible);
                if (!visible) continue;
                Vector3 d = Weather.Landmarks[i].position - player.position;
                pips[i].anchoredPosition = Vector2.ClampMagnitude(new Vector2(d.x, d.z) * .65f, 70);
            }
            string[] keys = { "K", "Q", "X", "E", "R" };
            for (int i = 0; i < 5; i++)
            {
                float t = Combat.SkillCooldowns[i];
                cooldowns[i].fillAmount = Ratio(t, Combat.SkillMaxCooldowns[i]);
                countdowns[i].text = t > .05f ? t.ToString("0.0") : keys[i];
            }
            bool activeBoss = Boss && Boss.BossActive;
            bossRoot.gameObject.SetActive(activeBoss);
            if (activeBoss)
            {
                bossFill.fillAmount = Ratio(Boss.BossHp, Boss.BossMaxHp);
                bossText.text = $"{Boss.BossName}   ·   {Mathf.CeilToInt(Boss.BossHp)} / {Mathf.CeilToInt(Boss.BossMaxHp)}";
            }
            bannerText.text = Boss && Time.time < Boss.BannerUntil ? Boss.LastBanner :
                Boss && Boss.IsInCampaign && !activeBoss
                    ? $"{L("Đợt", "Wave")} {Boss.CurrentWave}/{Boss.TotalWaves}   ·   {Boss.RemainingFoes}" : "";
            UpdateDamage();
        }

        static object Member(object target, params string[] names)
        {
            if (target == null) return null;
            var type = target.GetType();
            foreach (string name in names)
            {
                var field = type.GetField(name);
                if (field != null) return field.GetValue(target);
                var property = type.GetProperty(name);
                if (property != null && property.CanRead) return property.GetValue(target);
            }
            return null;
        }

        void UpdateDamage()
        {
            if (!worldCamera) worldCamera = Camera.main;
            int count = 0;
            if (Boss && worldCamera && Boss.Popups is System.Collections.IEnumerable popups)
            {
                foreach (var popup in popups)
                {
                    if (count >= damage.Length) break;
                    object position = Member(popup, "worldPosition", "position", "worldPos", "Position", "pos");
                    if (!(position is Vector3 point)) continue;
                    Vector3 screen = worldCamera.WorldToScreenPoint(point);
                    if (screen.z <= 0) continue;
                    object value = Member(popup, "text", "Text", "amount", "damage", "value");
                    if (value == null) continue;
                    var t = damage[count++];
                    t.gameObject.SetActive(true);
                    t.text = value.ToString();
                    t.color = Member(popup, "color", "Color") is Color c ? c : Amber;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, null, out var local);
                    t.rectTransform.anchoredPosition = local;
                }
            }
            for (int i = count; i < damage.Length; i++)
                if (damage[i].gameObject.activeSelf) damage[i].gameObject.SetActive(false);
        }

        void SystemMenu()
        {
            var r = Box(page, "Sanctuary Menu", TL, 270, -450, 540, 900);
            Paint(r, rounded, Slate, true);
            int idx = State.GetActiveHeroIndex(), ar = State.GetARLevel();
            Portrait(r, idx, TL, 99, -111, 118);
            Label(r, State.Heroes[idx].name, TL, 313, -78, 263, 42, 28, Ivory, TextAnchor.MiddleLeft);
            Label(r, $"AR {ar}    ·    {Save.xp} XP", TL, 313, -122, 263, 31, 18, Gold, TextAnchor.MiddleLeft);
            int previous = (ar - 1) * 100 + (ar - 1) * (ar - 2) * 25;
            Bar(r, TL, 308, -151, 252, 8, Gold, ar >= 60 ? 1 : Ratio(Save.xp - previous, 100 + 50 * (ar - 1)));
            Label(r, Currency(), TC, 0, -211, 480, 44, 21, Ivory);
            Close(r);
            string[] labels = { L("Nhân vật", "Heroes"), L("Túi đồ", "Inventory"), L("Cửa hàng", "Shop"),
                L("Chiến dịch", "Campaign"), L("Bản đồ", "Map"), L("Ủy thác", "Commissions") };
            GameScreenMode[] modes = { GameScreenMode.Heroes, GameScreenMode.Inventory, GameScreenMode.Shop,
                GameScreenMode.Campaign, GameScreenMode.Map, GameScreenMode.Quests };
            int[] icons = { 1, 2, 3, 0, 4, 9 };
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                var b = ButtonAt(r, "", TC, (i % 3 - 1) * 158, -330 - i / 3 * 152, 143, 137,
                    () => Go(modes[k]), false, true);
                b.name = labels[i];
                Icon(Box(b.transform, "Glyph", MC, 0, 20, 40, 40), icons[i], Gold);
                Label(b.transform, labels[i], MC, 0, -32, 136, 39, 18, Ivory);
            }
            ButtonAt(r, L("Cài đặt", "Settings"), BC, 0, 194, 430, 57, () => Go(GameScreenMode.Settings));
            ButtonAt(r, L("Về màn hình chính", "Return to Title"), BC, 0, 109, 430, 57,
                () => Go(GameScreenMode.Title), true);
        }

        string Currency() => $"{Save.coins:N0} {L("xu", "coins")}     ·     {Save.shards:N0} {L("mảnh sao", "shards")}";

        void Heroes()
        {
            var h = State.Heroes[selectedHero];
            var stats = State.GetHeroStats(selectedHero);
            var drag = Box(page, "Rotate Showcase", MC, -40, 0, 650, 615);
            Paint(drag, rounded, Clear, true);
            var trigger = drag.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entry.callback.AddListener(e =>
            {
                if (CameraRig && e is PointerEventData pointer)
                    CameraRig.RotateShowcase(pointer.delta.x * .25f / Mathf.Max(.01f, canvas.scaleFactor));
            });
            trigger.triggers.Add(entry);
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                var r = Portrait(page, i, TC, (i - 2.5f) * 100, -68, 75, () =>
                {
                    selectedHero = k;
                    Combat.SetActiveHeroModel(k);
                    dirty = true;
                });
                if (i == selectedHero) Art(r, ring, Ivory, MC, 0, 0, 86, 86);
            }
            Close(page);
            string[] tabs = { L("Tổng quan", "Attributes"), L("Vũ khí", "Weapon"),
                L("Thiên phú", "Talents"), L("Tinh hồn", "Constellation"), L("Cốt truyện", "Story") };
            for (int i = 0; i < tabs.Length; i++)
            {
                int k = i;
                var b = ButtonAt(page, tabs[i], TL, 166, -241 - 73 * i, 255, 54, () =>
                {
                    selectedTab = k;
                    Combat.SetShowcaseTab(k);
                    dirty = true;
                }, selectedTab == i);
                Art(b.transform, diamond, selectedTab == i ? Ink : Gold, MC, -99, 0, 14, 14);
            }
            var wing = Box(page, "Hero Details", TR, -235, -460, 415, 680);
            Paint(wing, rounded, Slate, true);
            Label(wing, h.name, TL, 167, -51, 275, 55, 36, Ivory, TextAnchor.MiddleLeft);
            var badge = Art(wing, pill, h.elementColor, TR, -79, -51, 112, 37);
            Label(badge.transform, L(h.elementVi, h.elementEn), MC, 0, 0, 103, 32, 17, Ink);
            for (int i = 0; i < h.rarity; i++) Art(wing, star, Gold, TL, 41 + 26 * i, -99, 23, 23);
            Label(wing, L(h.titleVi, h.titleEn), TL, 209, -138, 358, 38, 19, Muted, TextAnchor.MiddleLeft);
            Art(wing, pill, Gold, TC, 0, -167, 355, 2);
            string[] names = { "HP", "ATK", "DEF", "CRIT", "CDMG", "ER" };
            string[] values = { stats.hp.ToString("N0"), stats.atk.ToString("N0"), stats.def.ToString("N0"),
                stats.critRate + "%", stats.critDmg + "%", stats.energy + "%" };
            for (int i = 0; i < 6; i++)
            {
                float x = 65 + i % 2 * 183, y = -206 - i / 2 * 46;
                Label(wing, names[i], TL, x, y, 74, 30, 16, Muted, TextAnchor.MiddleLeft);
                Label(wing, values[i], TL, x + 83, y, 76, 30, 19, Ivory, TextAnchor.MiddleRight);
            }
            Art(wing, pill, Gold, TC, 0, -330, 355, 2);
            int slot = (int)h.role, rank = Save.constellations[selectedHero];
            string content;
            switch (selectedTab)
            {
                case 1:
                    content = $"{L(h.weaponVi, h.weaponEn)}   +{Save.upgrades[slot]}\n\n{stats.relicLabel}";
                    break;
                case 2:
                    content = L(h.passiveNameVi, h.passiveNameEn) + "\n\n" + L(h.passiveDescVi, h.passiveDescEn);
                    break;
                case 3:
                    var namesC = Vietnamese ? h.constellationNamesVi : h.constellationNamesEn;
                    content = $"C{rank} / 6\n" + (rank < 6 ? namesC[rank] : L("Đã mở toàn bộ", "Fully unlocked"));
                    if (rank < 6)
                        ButtonAt(wing, $"{L("Mở", "Unlock")} C{rank + 1} · {State.GetConstellationCost(selectedHero)}",
                            BC, 0, 154, 310, 45, () => Result(State.UnlockConstellation(selectedHero)));
                    break;
                case 4: content = string.Join("\n\n", Vietnamese ? h.storiesVi : h.storiesEn); break;
                default: content = $"“{L(h.quoteVi, h.quoteEn)}”\n\n{stats.relicLabel}"; break;
            }
            Label(wing, content, TC, 0, selectedTab == 3 ? -407 : -448, 350,
                selectedTab == 3 ? 112 : 211, 19, Ivory, TextAnchor.UpperLeft);
            ButtonAt(wing, L("Ra trận", "Deploy"), BC, 0, 62, 340, 62, () =>
            {
                State.SelectHero(selectedHero);
                Combat.SwapParty((int)h.role);
                Combat.SetActiveHeroModel(selectedHero);
                Go(GameScreenMode.Play);
            }, true);
            string[] dock = { L("Toàn", "Full"), L("Trên", "Upper"), L("Mặt", "Face"), L("Thế", "Pose") };
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                ButtonAt(page, dock[i], BC, (i - 1.5f) * 112 - 42, 67, 101, 47, () =>
                {
                    if (k == 3) Combat.ToggleShowcasePose();
                    else { zoom = k; if (CameraRig) CameraRig.SetShowcaseZoom(k); }
                    dirty = true;
                }, i == 3 ? Combat.ShowcasePoseActive : i == zoom);
            }
        }

        void Campaign()
        {
            var r = Panel(L("Chiến dịch", "Campaign"), 820, 570);
            Art(r, ring, Gold, TC, 0, -187, 137, 137);
            Icon(Box(r, "Warden", TC, 0, -187, 60, 60), 0, Gold);
            Label(r, "Tide Warden", TC, 0, -300, 700, 60, 40, Ivory);
            bool running = Boss && Boss.IsInCampaign;
            string detail = running
                ? $"{L("Đợt", "Wave")} {Boss.CurrentWave}/{Boss.TotalWaves}   ·   {Boss.RemainingFoes} {L("kẻ địch", "foes")}"
                : L("4 đợt tấn công   ·   2.204 HP", "4 waves   ·   2,204 HP");
            Label(r, detail, TC, 0, -367, 700, 42, 23, Gold);
            ButtonAt(r, running ? L("Rút lui", "Retreat") : L("Xuất trận", "Launch"), BC, 0, 92, 370, 66, () =>
            {
                if (!Boss) return;
                if (running) Boss.RetreatCampaign(); else Boss.StartCampaign();
                Go(GameScreenMode.Play);
            }, true).interactable = Boss != null;
        }

        void Shop()
        {
            var r = Panel(L("Cửa hàng", "Shop"), 1160, 790);
            Label(r, Currency(), TR, -297, -43, 390, 40, 19, Gold, TextAnchor.MiddleRight);
            for (int i = 0; i < State.ShopItems.Length; i++)
            {
                var item = State.ShopItems[i];
                var card = Box(r, item.id, TC, (i % 4 - 1.5f) * 274, -211 - i / 4 * 226, 258, 209);
                Paint(card, rounded, Ink);
                Art(card, item.isRelic ? star : diamond, Gold, TC, 0, -29, 29, 29);
                Label(card, L(item.nameVi, item.nameEn), TC, 0, -65, 236, 40, 21, Ivory);
                Label(card, L(item.descVi, item.descEn), TC, 0, -111, 228, 58, 16, Muted);
                bool owned = item.isRelic && Save.ownedRelics.Contains(item.id);
                string cost = item.costCoins > 0 ? $"{item.costCoins} {L("xu", "coins")}" : "";
                if (item.costShards > 0) cost += $"  {item.costShards} {L("mảnh", "shards")}";
                ButtonAt(card, owned ? L("Đã sở hữu", "Owned") : cost.Trim(), BC, 0, 34, 218, 43,
                    () => Result(State.BuyItem(item.id)), true).interactable = !owned;
            }
            Art(r, pill, Gold, BC, 0, 213, 1080, 2);
            Label(r, L("Cầu nguyện tinh tú", "Astral Wish"), BL, 255, 140, 425, 48, 27, Ivory, TextAnchor.MiddleLeft);
            Label(r, $"{L("Đã cầu nguyện", "Wishes")}  {Save.wishes}    ·    {Save.pityCount}/10",
                BL, 255, 92, 425, 34, 18, Gold, TextAnchor.MiddleLeft);
            ButtonAt(r, "×1   ·   " + (Save.shards > 0 ? L("1 mảnh", "1 shard") : L("60 xu", "60 coins")),
                BR, -432, 117, 244, 57, () => Wish(1), true);
            ButtonAt(r, "×10   ·   " + L("8 mảnh", "8 shards"), BR, -163, 117, 244, 57, () => Wish(10), true);
        }

        void Wish(int count)
        {
            var results = State.PerformWish(count);
            if (results == null || results.Length == 0) { Result(false); return; }
            string message = "";
            for (int i = 0; i < results.Length; i++)
            {
                if (i > 0) message += i == 5 ? "\n" : "  ·  ";
                message += L(results[i].labelVi, results[i].labelEn);
            }
            Toast(message, count == 1 ? 3 : 6);
        }

        void Inventory()
        {
            var r = Panel(L("Túi đồ", "Inventory"));
            Label(r, Currency(), TR, -289, -44, 378, 37, 19, Gold, TextAnchor.MiddleRight);
            Label(r, L("Rèn vũ khí", "Weapon Forge"), TL, 262, -128, 435, 42, 25, Ivory, TextAnchor.MiddleLeft);
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                float y = -200 - i * 83;
                string role = i == 0 ? L("Cận chiến", "Melee") : L("Tầm xa", "Ranged");
                Label(r, $"{role}    +{Save.upgrades[i]} / 5", TL, 231, y, 370, 49, 22, Ivory, TextAnchor.MiddleLeft);
                bool can = State.GetWeaponUpgradeCost(i, out int coins, out int shards);
                string cost = can ? $"{coins} {L("xu", "coins")}  ·  {shards} {L("mảnh", "shards")}" : "";
                Label(r, cost, TC, 36, y, 260, 40, 18, Gold);
                ButtonAt(r, can ? L("Nâng cấp", "Upgrade") : L("Tối đa", "Maximum"), TR, -157, y, 213, 52,
                    () => Result(State.UpgradeWeapon(slot)), true).interactable = can;
            }
            Art(r, pill, Gold, TC, 0, -348, 950, 2);
            Label(r, L("Di vật", "Relics"), TL, 243, -397, 394, 47, 25, Ivory, TextAnchor.MiddleLeft);
            int n = 0;
            foreach (var item in State.ShopItems)
            {
                if (!item.isRelic || !Save.ownedRelics.Contains(item.id)) continue;
                float x = 270 + n % 2 * 480, y = -464 - n / 2 * 62;
                Art(r, star, Gold, TL, x - 204, y, 22, 22);
                Label(r, L(item.nameVi, item.nameEn), TL, x + 24, y, 400, 48, 20, Ivory, TextAnchor.MiddleLeft);
                n++;
            }
            if (n == 0) Label(r, L("Chưa có di vật", "No relics owned"), TC, 0, -512, 650, 62, 22, Muted);
        }

        void Quests()
        {
            var r = Panel(L("Ủy thác", "Commissions"), 1140, 810);
            for (int i = 0; i < State.Commissions.Length; i++)
            {
                var q = State.Commissions[i];
                int progress = State.GetCommissionProgress(q.id);
                bool claimed = State.IsCommissionClaimed(q.id);
                float y = -132 - i * 76;
                Label(r, L(q.titleVi, q.titleEn), TL, 225, y + 10, 365, 33, 20, Ivory, TextAnchor.MiddleLeft);
                Label(r, $"{q.coins} {L("xu", "coins")}  ·  {q.shards} {L("mảnh", "shards")}  ·  {q.xp} XP",
                    TL, 225, y - 16, 365, 25, 15, Gold, TextAnchor.MiddleLeft);
                Bar(r, TC, 36, y, 264, 9, claimed ? Jade : Gold, Ratio(progress, q.goal));
                Label(r, $"{Mathf.Min(progress, q.goal)}/{q.goal}", TR, -332, y, 103, 35, 18, Ivory);
                ButtonAt(r, claimed ? L("Đã nhận", "Claimed") : L("Nhận thưởng", "Claim Reward"),
                    TR, -149, y, 208, 46, () => Result(State.ClaimCommission(q.id)), !claimed)
                    .interactable = !claimed && progress >= q.goal;
            }
        }

        void Map()
        {
            var r = Panel(L("Bản đồ thánh địa", "Sanctuary Map"), 1020, 690);
            if (!Weather || Weather.Landmarks == null) return;
            for (int i = 0; i < Mathf.Min(8, Weather.Landmarks.Length); i++)
            {
                int k = i;
                var landmark = Weather.Landmarks[i];
                float x = (i % 2 - .5f) * 475, y = -165 - i / 2 * 133;
                var b = ButtonAt(r, L(landmark.labelVi, landmark.labelEn), TC, x, y, 442, 101, () =>
                {
                    Combat.TeleportTo(landmark.position, landmark.yaw);
                    State.RecordLandmarkVisited(k);
                    Go(GameScreenMode.Play);
                }, false, true);
                Art(b.transform, diamond, Save.foundLandmarks.Contains(k) ? Jade : Gold, MC, -188, 0, 24, 34);
            }
        }

        Slider SliderAt(Transform p, float x, float y, float w, float max, float value,
            UnityEngine.Events.UnityAction<float> changed)
        {
            var r = Box(p, "Slider", TC, x, y, w, 48);
            Paint(r, pill, Clear, true);
            Art(r, pill, Track, MC, 0, 0, w, 9);
            var fillArea = Stretch(r, "Fill Area");
            fillArea.offsetMin = new Vector2(0, 19);
            fillArea.offsetMax = new Vector2(0, -19);
            var fill = Paint(Stretch(fillArea, "Gold"), pill, Gold);
            var handleArea = Stretch(r, "Handle Area");
            handleArea.offsetMin = new Vector2(13, 0);
            handleArea.offsetMax = new Vector2(-13, 0);
            var handle = Art(handleArea, circle, Ivory, MC, 0, 0, 27, 27);
            handle.raycastTarget = true;
            var slider = r.gameObject.AddComponent<Slider>();
            slider.minValue = 0;
            slider.maxValue = max;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(changed);
            return slider;
        }

        void TimeWeather()
        {
            var r = Panel(L("Thời gian và thời tiết", "Time & Weather"), 1020, 700);
            if (!Weather) return;
            clockText = Label(r, Clock(), TC, 0, -151, 890, 67, 36, Gold);
            SliderAt(r, 0, -226, 840, 24, Weather.TimeOfDay, Weather.SetTime);
            for (int i = 0; i <= 4; i++)
                Label(r, $"{i * 6:00}:00", TC, -420 + i * 210, -265, 100, 30, 16, Muted);
            Art(r, pill, Gold, TC, 0, -312, 902, 2);
            for (int i = 0; i < Mathf.Min(10, Weather.WeatherNames.Length); i++)
            {
                int k = i;
                ButtonAt(r, Weather.WeatherNames[i], TC, (i % 2 - .5f) * 454, -361 - i / 2 * 65,
                    429, 50, () => { Weather.SetWeather(k); dirty = true; }, Weather.WeatherIndex == i);
            }
        }

        void Settings()
        {
            var r = Panel(L("Cài đặt", "Settings"), 960, 700);
            string[] labels = { L("Ngôn ngữ", "Language"), L("Máy quay", "Camera"),
                L("Chất lượng", "Quality"), L("Âm lượng", "Volume"), L("Giảm chuyển động", "Reduced Motion") };
            for (int i = 0; i < labels.Length; i++)
                Label(r, labels[i], TL, 210, -158 - i * 105, 321, 50, 22, Ivory, TextAnchor.MiddleLeft);

            void Apply()
            {
                if (CameraRig)
                {
                    CameraRig.FreeLookEnabled = Save.freeLookCamera;
                    CameraRig.ReducedMotion = Save.reducedMotion;
                }
                State.NotifyStateChanged();
                dirty = true;
            }

            ButtonAt(r, "Tiếng Việt", TC, 48, -158, 216, 51, () =>
            {
                Save.vietnamese = true;
                Apply();
            }, Vietnamese);
            ButtonAt(r, "English", TC, 284, -158, 216, 51, () =>
            {
                Save.vietnamese = false;
                Apply();
            }, !Vietnamese);
            ButtonAt(r, Save.freeLookCamera ? L("Tự do", "Free Look") : L("Kéo để xoay", "Drag"),
                TC, 166, -263, 452, 51, () =>
                {
                    Save.freeLookCamera = !Save.freeLookCamera;
                    Apply();
                }, true);
            string[] quality = { L("Thấp", "Low"), L("Vừa", "Medium"), L("Cao", "High") };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                ButtonAt(r, quality[i], TC, 10 + i * 156, -368, 142, 51, () =>
                {
                    Save.qualityPreset = k;
                    int levels = QualitySettings.names.Length;
                    if (levels > 0) QualitySettings.SetQualityLevel(Mathf.RoundToInt(k * .5f * (levels - 1)), true);
                    Apply();
                }, Save.qualityPreset == i);
            }
            var volumeText = Label(r, Mathf.RoundToInt(Save.volume * 100) + "%",
                TC, 357, -473, 85, 42, 19, Gold);
            var volume = SliderAt(r, 113, -473, 344, 1, Save.volume, value =>
            {
                Save.volume = value;
                AudioListener.volume = value;
                volumeText.text = Mathf.RoundToInt(value * 100) + "%";
                if (!draggingVolume)
                {
                    draggingVolume = true;
                    State.NotifyStateChanged();
                    draggingVolume = false;
                }
            });
            var trigger = volume.gameObject.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => draggingVolume = true);
            trigger.triggers.Add(down);
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ =>
            {
                State.NotifyStateChanged();
                draggingVolume = false;
            });
            trigger.triggers.Add(up);
            ButtonAt(r, Save.reducedMotion ? L("Bật", "On") : L("Tắt", "Off"),
                TC, 166, -578, 452, 51, () =>
                {
                    Save.reducedMotion = !Save.reducedMotion;
                    Apply();
                }, Save.reducedMotion);
        }
    }
}
