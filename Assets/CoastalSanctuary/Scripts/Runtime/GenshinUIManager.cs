using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using M = CoastalSanctuary.Runtime.GameScreenMode;

namespace CoastalSanctuary.Runtime
{

    internal sealed class UiButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISubmitHandler
    {
        Button button;
        internal bool PlayClick = true;
        bool hovering, pressed, animating;
        float target = 1f;

        void Awake() => button = GetComponent<Button>();

        void Animate()
        {
            target = pressed ? .955f : hovering ? 1.045f : 1f;
            animating = true;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!button.IsInteractable() || !Cursor.visible) return;
            hovering = true;
            if (e.delta.sqrMagnitude > 0f) SanctuaryAudio.PlayUiHover();
            Animate();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovering = pressed = false;
            Animate();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!button.IsInteractable() || e.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            if (PlayClick) SanctuaryAudio.PlayUiClick();
            Animate();
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = false;
            Animate();
        }

        public void OnSubmit(BaseEventData e)
        {
            if (PlayClick && button.IsInteractable()) SanctuaryAudio.PlayUiClick();
        }

        void Update()
        {
            if (!animating) return;
            bool reduced = SanctuaryGameState.Instance.Data.reducedMotion;
            float scale = reduced ? 1f :
                Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 1.1f);
            transform.localScale = Vector3.one * scale;
            animating = !reduced && scale != target;
        }
    }

    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class GenshinUIManager : MonoBehaviour
    {
        public Sprite LoadingArtwork;
        public Font HeadingFont;
        public Font BodyFont;
        public TMP_FontAsset HeadingTmpFont;
        public TMP_FontAsset BodyTmpFont;
        public Sprite PotionElixirIcon;
        public Sprite MinimapMapTexture;
        public Vector2 MinimapWorldCenter = new Vector2(0f, -18f);
        public float MinimapHalfExtent = 72f;
        public string[] HeroNames;
        public Sprite[] HeroPortraits = new Sprite[SanctuaryGameState.HeroCount];
        public Sprite[] EquipmentIcons = new Sprite[6];
        public Sprite[] RuneIcons = new Sprite[6];
        public Sprite[] SkillIcons = new Sprite[6];
        [Header("Hand-Painted Google Flow Fantasy UI Kit")]
        public Sprite UiBtnGold;
        public Sprite UiHpFrame;
        public Sprite UiHpFillJade;
        public Sprite UiBossHpFrame;
        public Sprite UiBossFillCrimson;
        public Sprite UiModalFrame;
        public Sprite UiTabActive;
        public Sprite UiCardFrame;
        public Sprite UiDividerGold;
        public Sprite UiMinimapRing;
        public Sprite UiKeycap;
        public Sprite UiPartySlot;
        public Sprite HudCombatIcon;
        public Sprite HudHeroesIcon;
        public Sprite HudGearIcon;
        public Sprite HudShopIcon;
        public Sprite HudWeatherIcon;
        public Sprite HudMapIcon;
        public Sprite HudSettingsIcon;
        public Sprite HudCloseIcon;
        public Sprite HudQuestStarIcon;
        public Sprite VfxSlashArc, VfxAstrolabe, VfxShockwave, VfxStarFlare;
        public GenshinCombatController Combat;
        public GenshinCameraRig CameraRig;
        public SanctuaryWeatherManager Weather;
        public CampaignBossDirector Boss;

        static readonly Color Gold = new Color32(228,210,174,255), Ink = new Color32(18,24,36,255),
            Ice = new Color32(138,214,255,255), White = new Color32(246,244,238,255),
            Muted = new Color32(192,204,222,255),
            Jade = new Color32(111,233,184,255), Red = new Color32(243,91,83,255);
        static readonly string[] Keys = { "K","Q","X","E","R" };
        static readonly string[] Skies = { "Sau Mưa","Quang","Mưa Phùn","Mưa","Giông","Sương Biển","Ráng Chiều","Ánh Sao","Gió Hoa","Tuyết Biển" };
        SanctuaryGameState State => SanctuaryGameState.Instance;
        SaveData D => State.Data;
        string L(string vi, string en) => D.vietnamese ? vi : en;
        TMP_FontAsset bodyTmp, headingTmp;
        Canvas canvas;
        RectTransform page, safe, panel;
        Sprite glass, metal, card, disc, ring, jewel, fade, halo, star, emptyStar, vignette, trim, smallRing, chartRing;
        Sprite viewConeSprite, arrowSprite, centerFade, questScrim, bladeShade;
        const float MapPixels = 448f;
        static readonly Color Amber = new Color32(247,185,91,255);
        static readonly Color Hairline = new Color(1, .93f, .78f, .23f);
        static readonly Color Violet = new Color32(200, 164, 255, 255);
        static readonly string[] Difficulties = { "Normal", "Hard", "Hell" };
        static Color Tint(Color color, float opacity) => new Color(color.r, color.g, color.b, opacity);
        static readonly Color ButtonGold = new Color32(229,195,106,255);
        static readonly Color KeyGold = new Color32(230,198,124,255);
        static readonly Key[] MenuKeys = { Key.J, Key.C, Key.V, Key.T, Key.M, Key.Escape };
        static readonly M[] MenuPages = { M.Campaign, M.Heroes, M.Heroes, M.Shop, M.Map, M.Settings };
        static Sprite Icon(Sprite[] icons, int index) => icons != null && (uint)index < icons.Length ? icons[index] : null;
        readonly System.Collections.Generic.List<Sprite> assets = new();
        M screen, back = M.Title, showcaseReturn = M.Play;
        bool viewerDrawerOpen = true, viewerPhotoMode;
        int viewerBackdrop, viewerZoomPreset, rosterFilter;
        string viewerAction = "Standby";
        Action refreshViewer;
        static readonly string[] ViewerActions =
            { "Standby", "Walk", "Run", "Attack1", "Attack2", "Attack3", "SkillQ", "SkillX", "SkillE", "SkillR" };
        static readonly string[] Elements = { "All", "Ice", "Lightning", "Quantum", "Fire", "Wind", "Physical", "Imaginary" };
        static readonly string[] ElementsVi = { "Tất cả", "Băng", "Lôi", "Lượng Tử", "Hỏa", "Phong", "Vật Lý", "Số Ảo" };
        GameModeType mode;
        int tab, shopTab, ch, st, diff;
        string result;
        float started, nextTick;
        bool dirty, ready, paused, preview;
        Rect area;
        float width, height;
        TMP_Text clock, life, wave, streak, enemy, notice, questDistance;
        readonly Transform[] questChests = new Transform[3];
        string questLandmark;
        int questMeters;
        Action refreshMap, refreshHero;
        Action<Transform> revealHero;
        int shownHero = -1;
        int trackedLandmark = -1;
        bool previewArena;
        RectTransform trackedPulse, questBearing;
        Image load, hp, energy, bossHp, balance, travelFade;
        GameObject bossBackdrop, firstFocus;
        CanvasGroup interactHint, potionGroup;
        Image potionSweep, damageEdges;
        TMP_Text potionCount;
        readonly Image[] diamonds = new Image[SanctuaryGameState.MaxConstellation];
        int shownPotions, shownLevel;
        bool previewSummary, adjustingSlider;
        RectTransform focusMark;
        TMP_Text interactKey, interactAction;
        SanctuaryLivingWorld world;
        RectTransform needle, viewCone, minimapLayer;
        readonly Image[] sigils = new Image[5], sweep = new Image[5];
        Image bossGuard, bossAttack;
        TMP_Text dashKey, encounter;
        readonly TMP_Text[] timers = new TMP_Text[5], numbers = new TMP_Text[20];
        RectTransform[] dots;
        Camera view;
        float hideAt;
        // WHY: All appearances share the existing skills, stars and equipment save.
        const int ProgressSlot = 0;
        const int RosterTab = 3;
        string HeroName(int index)
        {
            if (HeroNames != null && (uint)index < HeroNames.Length && !string.IsNullOrWhiteSpace(HeroNames[index]))
                return HeroNames[index];
            if (Combat.HeroNames != null && (uint)index < Combat.HeroNames.Length && !string.IsNullOrWhiteSpace(Combat.HeroNames[index]))
                return Combat.HeroNames[index];
            return Combat.ActiveHeroName;
        }
        string ActiveHeroName() => HeroName(Combat.ActiveHeroIndex);

        int Rank(int h) => D.heroes[h].stars;
        HeroStats Stats(int h) => State.GetHeroStats(h);

        void Awake()
        {
            bodyTmp = BodyTmpFont ? BodyTmpFont : TMP_Settings.defaultFontAsset;
            headingTmp = HeadingTmpFont ? HeadingTmpFont : bodyTmp;
            glass = Make(Shape.Glass); metal = Make(Shape.Metal); disc = Make(Shape.Disc); ring = Make(Shape.Ring);
            jewel = Make(Shape.Jewel); fade = Make(Shape.Fade); halo = Make(Shape.Halo); star = Make(Shape.Star); card = Make(Shape.Card);
            emptyStar = Make(Shape.EmptyStar); vignette = Make(Shape.Vignette); trim = Make(Shape.Trim);
            smallRing = Make(Shape.SmallRing); chartRing = Make(Shape.ChartRing);
            viewConeSprite = Make(Shape.ViewCone); arrowSprite = Make(Shape.Arrow); centerFade = Make(Shape.CenterFade);
            questScrim = Make(Shape.QuestScrim);
            bladeShade = Make(Shape.BladeShade);
            var root = new GameObject("Afterlight", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            canvas.pixelPerfect = true;
            damageEdges = Art(root.transform,Make(Shape.Damage),Color.clear,0,0,0,0);
            damageEdges.rectTransform.anchorMin = Vector2.zero;
            damageEdges.rectTransform.anchorMax = Vector2.one;
            safe = Box(root.transform,0,0,1,1);
            travelFade = Art(root.transform,null,Ink,0,0,0,0);
            travelFade.rectTransform.anchorMin = Vector2.zero;
            travelFade.rectTransform.anchorMax = Vector2.one;
            travelFade.enabled = false;
            var es = FindFirstObjectByType<EventSystem>();
            if (!es) es = new GameObject("EventSystem",typeof(EventSystem)).GetComponent<EventSystem>();
            if (!es.TryGetComponent<InputSystemUIInputModule>(out var input))
                input = es.gameObject.AddComponent<InputSystemUIInputModule>();
            foreach (var other in es.GetComponents<BaseInputModule>()) other.enabled = other == input;
            Resize();
        }

        bool HasSystems => Combat && State && Weather && Boss;

        void Start()
        {
            if (!Combat) Combat = FindFirstObjectByType<GenshinCombatController>();
            if (!Boss) Boss = FindFirstObjectByType<CampaignBossDirector>();
            if (!Weather) Weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            if (!CameraRig) CameraRig = FindFirstObjectByType<GenshinCameraRig>();
            view = Camera.main;
            if (!HasSystems) { enabled = false; return; }
            mode=D.selectedMode; ch=D.selectedChapter-1; st=D.selectedStage-1; diff=(int)D.selectedDifficulty;
            State.OnStateChanged += Changed;
            Boss.OnModeFinished += Finish;
            world = FindFirstObjectByType<SanctuaryLivingWorld>();
            ready = true;
            if (!preview) Go(M.Loading);
            Draw();
        }

        void Resize()
        {
            area = Screen.safeArea;
            if (area.width <= 0 || area.height <= 0) area = new Rect(0,0,Screen.width,Screen.height);
            float scale = Mathf.Max(.01f, Mathf.Min(area.width/1600, area.height/900));
            canvas.scaleFactor = scale;
            width = area.width/scale; height = area.height/scale;
            safe.sizeDelta = new Vector2(width,height);
            safe.anchoredPosition = new Vector2(area.xMin, area.yMax-Screen.height)/scale;
            dirty = true;
        }

        void Changed()
        {
            if (adjustingSlider || RefreshHeroSelection()) return;
            if (screen == M.Play && Combat.ActiveMode == M.Play &&
                (shownPotions != State.Potions || shownLevel != State.ConstellationLevel)) return;
            dirty = true;
        }

        void SyncPause(M mode)
        {
            bool blocking = mode is M.Settings or M.Map or M.Shop or M.Heroes or M.Campaign
                or M.Inventory or M.Quests or M.System || (mode == M.TimeWeather && Boss && Boss.IsInCampaign);
            if (blocking == paused && mode != M.Showcase) return;
            Time.timeScale = blocking ? 0f : 1f;
            paused = blocking;
        }

        void OnDisable()
        {
            paused = false;
            Time.timeScale = 1f;
            if (canvas) canvas.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnEnable()
        {
            if (ready && Combat) SyncPause(Combat.ActiveMode);
            if (canvas) canvas.enabled = true;
            dirty = true;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (State) State.OnStateChanged -= Changed;
            if (Boss) Boss.OnModeFinished -= Finish;
            if(solid) Destroy(solid);
            foreach (var sprite in assets) { Destroy(sprite.texture); Destroy(sprite); }
        }

        enum Shape { Glass, Metal, Disc, Ring, Jewel, Fade, Halo, Star, Card, EmptyStar, Vignette, Trim, SmallRing, ChartRing, ViewCone, Arrow, CenterFade, QuestScrim, BladeShade, Damage }

        Sprite Make(Shape kind)
        {
            bool panelKind = kind is Shape.Glass or Shape.Metal or Shape.Card;
            int n = kind == Shape.Trim ? 8 : kind == Shape.ChartRing ? 512 : panelKind ? 256 : kind == Shape.Arrow ? 128 : 192;
            var texture = new Texture2D(n,n,TextureFormat.RGBA32,false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[n*n];
            for (int y=0;y<n;y++) for (int x=0;x<n;x++)
            {
                float u = (x+.5f)/n, v = (y+.5f)/n;
                float a = Mathf.Min(u,1-u)*n, b = Mathf.Min(v,1-v)*n;
                float px = 2*u-1, py = 2*v-1;
                float r = new Vector2(px,py).magnitude;
                Color c = Color.white;
                if (panelKind)
                {
                    float radius = kind switch { Shape.Glass => 20, Shape.Metal => 9, _ => 6 };
                    float dx = Mathf.Max(0, radius-a), dy = Mathf.Max(0, radius-b);
                    float edge = Mathf.Min(Mathf.Min(a,b),radius-Mathf.Sqrt(dx*dx+dy*dy));
                    c = kind switch
                    {
                        Shape.Glass => Color.Lerp(new Color32(10,16,28,239), new Color32(24,36,54,225), v),
                        Shape.Metal => ButtonGold,
                        _ => Color.white
                    };
                    if (kind != Shape.Card)
                    {
                        Color line = kind == Shape.Metal ? Color.white : new Color(1,.93f,.8f,kind == Shape.Glass ? .6f : .24f);
                        c = Color.Lerp(c,line,Mathf.Clamp01(1.5f-edge));
                    }
                    c.a *= Mathf.Clamp01(edge+.5f);
                }
                else if (kind == Shape.Star || kind == Shape.EmptyStar)
                {
                    float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(px,py)+Mathf.PI/5,2*Mathf.PI/5)-Mathf.PI/5);
                    float edge = .96f-r*(Mathf.Cos(angle)+2.28f*Mathf.Sin(angle));
                    c.a = Mathf.Clamp01(edge*48)*Mathf.Clamp01(kind == Shape.Star ? 1 : (.29f-edge)*48);
                }
                else if (kind == Shape.ViewCone)
                {
                    float ang = Mathf.Abs(Mathf.Atan2(px, py));
                    float half = 36f * Mathf.Deg2Rad;
                    float arc = Mathf.Clamp01((half - ang) * 8f);
                    float radial = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4.5f);
                    c = new Color(0.76f, 0.93f, 1.0f, arc * Mathf.Pow(radial, 1.15f) * 0.42f);
                }
                else if (kind == Shape.Arrow)
                {
                    float ax = Mathf.Abs(px);
                    float tipDist = (0.78f - py) * 0.56f;
                    float notch = -0.58f + ax * 0.55f;
                    float insideOuter = Mathf.Min(tipDist - ax, py - notch);
                    float fill = Mathf.Clamp01((insideOuter - 0.05f) * 28f);
                    float rim = Mathf.Clamp01((insideOuter + 0.06f) * 28f);
                    c = Color.Lerp(new Color(0.08f, 0.10f, 0.16f, 1f), new Color(1.0f, 0.92f, 0.72f, 1f), fill);
                    c.a = rim;
                }
                else if (kind == Shape.QuestScrim || kind == Shape.BladeShade)
                {
                    float edge = Mathf.Min(1f-u,Mathf.Min(v,1-v));
                    if (kind == Shape.BladeShade) edge = Mathf.Min(edge,u)*2;
                    c = Tint(Ink,.92f*Mathf.SmoothStep(0,1,edge*5f));
                }
                else if (kind == Shape.CenterFade)
                {
                    float hFade = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                    c = new Color(0.025f, 0.038f, 0.072f, Mathf.SmoothStep(0,1,hFade*1.6f) * .84f);
                }
                else if (kind == Shape.Jewel)
                {
                    float light = px < 0 ? (py > 0 ? 1f : .86f) : (py > 0 ? .92f : .72f);
                    c = new Color(light,light,light,Mathf.Clamp01((1-Mathf.Abs(px)-Mathf.Abs(py))*n*.5f));
                }
                else c.a = kind switch
                {
                    Shape.Disc => Mathf.Clamp01((1-r)*96),
                    Shape.Ring => Mathf.Clamp01((.019f-Mathf.Abs(r-.974f))*88),
                    Shape.SmallRing => Mathf.Clamp01((.108f-Mathf.Abs(r-.88f))*18),
                    Shape.ChartRing => Mathf.Clamp01((.006f-Mathf.Abs(r-.99f))*216),
                    Shape.Fade => Mathf.Pow(1-u,1.55f),
                    Shape.Halo => Mathf.Pow(Mathf.Max(0,1-r*r),2),
                    Shape.Damage => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1f,
                        Mathf.Max(Mathf.Max(Mathf.Abs(px),Mathf.Abs(py)),r*.81f))),
                    Shape.Vignette => (1-v)*(1-v),
                    _ => 1f
                };
                pixels[y*n+x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var result = Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,100,0,
                SpriteMeshType.FullRect,kind == Shape.Trim ? Vector4.one : panelKind ? Vector4.one*(kind == Shape.Glass ? 24 : 15) : Vector4.zero);
            assets.Add(result);
            return result;
        }

        static RectTransform Box(Transform parent,float x,float y,float w,float h)
        {
            var rt = (RectTransform)new GameObject("Layer",typeof(RectTransform)).transform;
            rt.SetParent(parent,false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x,-y);
            rt.sizeDelta = new Vector2(w,h);
            return rt;
        }

        Image Art(Transform p,Sprite s,Color color,float x,float y,float w,float h)
        {
            var image = Box(p,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite = s; image.color = color; image.raycastTarget = false;
            if (s && (s == glass || s == metal || s == card || s == trim || s == UiCardFrame || s == UiModalFrame))
            {
                image.type = Image.Type.Sliced;
                if (s == UiCardFrame) image.pixelsPerUnitMultiplier = Mathf.Clamp(220f / Mathf.Min(w,h),1.6f,4.2f);
                else if (s == UiModalFrame) image.pixelsPerUnitMultiplier = 1.5f;
                else if (s == trim) image.fillCenter = false;
                else image.pixelsPerUnitMultiplier = Mathf.Clamp(canvas.scaleFactor,.75f,1.5f);
            }
            return image;
        }

        TMP_Text Label(Transform p,string value,float x,float y,float w,float h,int size,Color color,bool left=false,bool serif=false)
        {
            var t = Box(p,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            var f = serif ? headingTmp : bodyTmp;
            if (f) t.font = f;
            t.text = value ?? "";
            t.color = color;
            t.fontSize = size;
            t.fontStyle = FontStyles.Normal;
            t.richText = false;
            t.raycastTarget = false;
            t.characterSpacing = serif ? 0.6f : 0.25f;
            t.alignment = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            t.extraPadding = true;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(size,17);
            t.fontSizeMax = size;
            t.textWrappingMode = (value != null && value.IndexOf('\n') >= 0)
                ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        Image Frame(Transform parent,float w,float h,Color tint,float scale=0)
        {
            var frame = Art(parent,UiCardFrame ? UiCardFrame : trim,tint,0,0,w,h);
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.sizeDelta = Vector2.zero;
            if (UiCardFrame && scale>0) frame.pixelsPerUnitMultiplier = scale;
            return frame;
        }

        Transform Card(float x,float y,float w,float h)
        {
            var root = Art(panel,card,new Color32(14,21,34,232),x,y,w,h).transform;
            if (h>=60f) Frame(root,w,h,new Color(.92f,.88f,.80f,.92f));
            return root;
        }

        Image TileButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,bool selected=false)
        {
            Color frameTint = selected ? Color.white : new Color(.86f,.80f,.68f,.85f);
            var bg = Art(p,card,new Color32(14,21,34,232),x,y,w,h);
            if (selected) Art(bg.transform,halo,Tint(ButtonGold,.18f),4,4,w-8,h-8);
            Frame(bg.transform,w,h,frameTint);
            Bind(bg,name,click,selected);
            if (!string.IsNullOrEmpty(name))
                Label(bg.transform,name,16,0,w-32,h,h<=50 ? 17 : 19,selected ? Gold : White);
            return bg;
        }

        Image ButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,bool hot=false)
        {
            bool metalFallback = hot && !UiBtnGold;
            bool painted = hot && UiBtnGold && w/h<=5.2f;
            Image bg;
            if (painted || metalFallback)
            {
                bg = Art(p,painted ? UiBtnGold : metal,Color.white,x,y,w,h);
                if (painted)
                {
                    bg.type = Image.Type.Simple;
                    bg.preserveAspect = false;
                }
            }
            else
            {
                bg = Art(p,card,new Color32(15,22,35,236),x,y,w,h);
                Frame(bg.transform,w,h,hot ? Color.white : Tint(Gold,.58f),
                    Mathf.Clamp(220f / Mathf.Min(w,h),2.2f,4.4f));
                if (hot) Art(bg.transform,trim,Tint(Gold,.54f),8,8,w-16,h-16);
            }
            Bind(bg,name,click,hot);
            if (name.Length > 0)
            {
                var label = Label(bg.transform,name,18,0,w-36,h,h<=50 ? 18 : 20,metalFallback ? Ink : White);
                if (painted)
                {
                    // WHY: The painted scrolls reach 76 px into the 360 px button at the text baseline.
                    float inset = Mathf.Max(18f/w,76f/360f);
                    label.rectTransform.anchorMin = new Vector2(inset,0);
                    label.rectTransform.anchorMax = new Vector2(1-inset,1);
                    label.rectTransform.anchoredPosition = label.rectTransform.sizeDelta = Vector2.zero;
                }
                label.fontSizeMin = 14;
                if (hot) label.fontStyle = FontStyles.Bold;
            }
            return bg;
        }

        Image Bind(Image bg, string name, Action click, bool hot = false, bool playClick = true)
        {
            bg.name = name; bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            if (!firstFocus) firstFocus = bg.gameObject;
            var rt = bg.rectTransform;
            rt.pivot = Vector2.one*.5f;
            rt.anchoredPosition += new Vector2(rt.sizeDelta.x,-rt.sizeDelta.y)*.5f;
            bg.gameObject.AddComponent<UiButtonJuice>().PlayClick = playClick;
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = hot ? new Color(1.08f,1.06f,1.02f) : new Color(1.32f,1.34f,1.44f);
            colors.pressedColor = hot ? new Color(1f,.99f,.96f) : new Color(.78f,.82f,.88f);
            colors.fadeDuration = D.reducedMotion ? 0 : .08f;
            b.colors = colors;
            b.onClick.AddListener(() => click());
            return bg;
        }

        Button TabAt(Transform p,string name,float x,float y,float w,float h,Action click,bool active)
        {
            var hit = Bind(Art(p,active ? halo : null,active ? Tint(Gold,.14f) : Color.clear,x,y,w,h),name,click);
            if (active) firstFocus = hit.gameObject;
            var text = Label(hit.transform,name,16,0,w-32,h-16,21,active ? Gold : Muted);
            var button = hit.GetComponent<Button>();
            button.targetGraphic = text;
            if (active && UiTabActive)
                Art(hit.transform,UiTabActive,Color.white,8,h-16,w-16,16).preserveAspect = false;
            else if (active && UiDividerGold)
                Art(hit.transform,UiDividerGold,Color.white,8,h-16,w-16,16).preserveAspect = false;
            else
            {
                Art(hit.transform,null,active ? Gold : Hairline,8,h-3,w-16,active ? 2 : 1);
                if (active) Art(hit.transform,jewel,Gold,w/2-6,h-8,12,12);
            }
            return button;
        }

        Image Ribbon(Transform parent,float x,float y,float w,float h,float opacity=.34f,Sprite backdrop=null)
        {
            var bg = Art(parent,backdrop,Tint(Ink,backdrop ? .65f : .94f),x,y,w,h);
            Art(bg.transform,null,Tint(Gold,opacity),0,0,w,1);
            Art(bg.transform,null,Tint(Gold,opacity),0,h-1,w,1);
            return bg;
        }

        GameObject TabUnderline(Transform parent,float x,float y,float w)
        {
            if (UiTabActive) return Art(parent,UiTabActive,Color.white,x,y,w,12).gameObject;
            var line = Art(parent,null,KeyGold,x,y+5,w,2);
            Art(line.transform,jewel,KeyGold,w/2-4,-4,8,10);
            return line.gameObject;
        }

        void Chip(Transform parent,string text,float x,float y,float w,Color tint)
        {
            var bg = Ribbon(parent,x,y,w,40);
            Label(bg.transform,text,8,0,w-16,40,18,tint);
        }

        void Stars(Transform parent,int count,int total,float cx,float y,float size,bool hot=false)
        {
            float step = size+4;
            for (int i=0;i<total;i++)
                Art(parent,i<count ? star : emptyStar,i<count ? (hot ? ButtonGold : Gold) : Muted,
                    cx+(i-(total-1)*.5f)*step-size/2,y,size,size);
        }

        Image Bar(Transform p,float x,float y,float w,float h,Color c,float amount=1)
        {
            Art(p,null,Tint(Ink,.84f),x-1,y-1,w+2,h+2);
            var fill = Art(p,null,c,x,y,w,h);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            fill.sprite = Solid;
            fill.fillAmount = amount;
            return fill;
        }

        Sprite solid;
        Sprite Solid
        {
            get
            {
                if (!solid) solid = Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.zero);
                return solid;
            }
        }

        bool RefreshHeroSelection()
        {
            if (refreshHero == null || shownHero == Combat.ActiveHeroIndex) return false;
            shownHero = Combat.ActiveHeroIndex;
            refreshHero();
            return true;
        }

        Image ActivePortrait(Transform p,float x,float y,float size,TMP_Text title,bool withLevel)
        {
            var cut = Art(p,disc,Ink,x+3,y+3,size-6,size-6);
            cut.gameObject.AddComponent<Mask>();
            var picture = Art(cut.transform,null,Color.white,0,0,size-6,size-6);
            picture.preserveAspect = true;
            var initial = Label(cut.transform,"",0,0,size-6,size-6,28,White);
            refreshHero = () =>
            {
                string name = ActiveHeroName();
                title.text = withLevel ? $"{name}   ·   Lv. {D.heroes[ProgressSlot].level}" : name;
                picture.sprite = Icon(HeroPortraits,Combat.ActiveHeroIndex);
                picture.enabled = picture.sprite;
                initial.text = picture.sprite ? "" : name.Substring(0,1);
            };
            return Art(p,ring,Gold,x,y,size,size);
        }

        void Go(M target)
        {
            if (!HasSystems) return;
            if (screen == M.Settings && target != M.Settings) State.Save();
            if (screen == M.System && target != M.System)
            {
                if (!previewSummary) State.ClearPendingBattleSummary();
                previewSummary = false;
            }
            if (target == M.Showcase && Combat.ActiveMode != M.Showcase)
            {
                showcaseReturn = Combat.ActiveMode == M.Heroes ? M.Heroes : M.Play;
                viewerPhotoMode = false;
                viewerDrawerOpen = true;
                viewerZoomPreset = 0;
            }
            if (target == M.Heroes && Combat.ActiveMode != M.Showcase) rosterFilter = 0;
            if (Combat.ActiveMode == M.Title || Combat.ActiveMode == M.Play) back = Combat.ActiveMode;
            if (target == M.Loading) started = Time.unscaledTime;
            if (target == M.Campaign && !Boss.IsInCampaign) State.RefreshDailyProgress();
            Combat.SetMode(target);
            SyncPause(Combat.ActiveMode);
            dirty = true;
        }

        public void OpenModalForPreview(string modalName)
        {
            previewArena = modalName == "map";
            if (modalName == "victory")
            {
                previewSummary = !State.BattleSummary.hasPendingSummary;
                ShowScreenForCapture(nameof(M.System));
                return;
            }
            tab = modalName switch
            {
                "roster" => RosterTab, "heroes" or "equipment" => 1, "runes" => 2, _ => 0
            };
            shopTab = modalName == "forge" ? 1 : 0;
            ShowScreenForCapture(modalName switch
            {
                "modes" => "Campaign", "roster" or "heroes" or "equipment" or "runes" => "Heroes",
                "shop" or "forge" => "Shop",
                "weather" => "TimeWeather", "none" => "Play", _ => modalName
            },-1,tab);
        }

        internal void OpenWorldMenu(M target, bool forge = false)
        {
            shopTab = forge ? 1 : 0;
            Go(target);
        }

        public void ShowNotice(string message) => Toast(message);

        public void ShowScreenForCapture(string modeName,int heroIdx=-1,int tabIdx=0)
        {
            if (!HasSystems || !Enum.TryParse(modeName,true,out M target)) return;
            preview = target == M.Loading || !ready;
            if (target == M.Showcase && heroIdx >= 0) Combat.SetActiveHeroModel(heroIdx);
            Go(target);
            if (target == M.Loading) started -= 1.1f;
            tab = Mathf.Clamp(tabIdx,0,RosterTab);
            if (ready) { Draw(); Canvas.ForceUpdateCanvases(); }
        }

        void LateUpdate()
        {
            if (!ready) return;
            if (!HasSystems) { enabled=false; return; }
            if (area != Screen.safeArea && Screen.safeArea.width>0) Resize();
            if (!SanctuaryPlaytestCapture.Requested && Combat.ActiveMode == M.Play &&
                !Boss.IsActive && State.BattleSummary.hasPendingSummary)
                Go(M.System);
            if (dirty || screen != Combat.ActiveMode) Draw();
            else RefreshHeroSelection();
            if (screen == M.Showcase && viewerAction != Combat.ShowcaseAction)
                refreshViewer?.Invoke();
            UpdateDamageEdges();
            if (focusMark && EventSystem.current)
            {
                var selected = EventSystem.current.currentSelectedGameObject;
                bool show = selected && selected.transform.IsChildOf(page);
                if (focusMark.gameObject.activeSelf != show) focusMark.gameObject.SetActive(show);
                if (show && focusMark.parent != selected.transform)
                {
                    revealHero?.Invoke(selected.transform);
                    focusMark.SetParent(selected.transform,false);
                    focusMark.anchoredPosition = new Vector2(-6,0);
                }
            }
            float travel = (Time.unscaledTime - Combat.LastTravelTime) / .24f;
            travelFade.enabled = screen != M.Showcase && !D.reducedMotion && travel < 1f;
            if (travelFade.enabled) travelFade.color = Tint(Ink,Mathf.SmoothStep(.96f,0f,travel));
            if(result!=null && screen==M.Play){Toast(result);result=null;}
            if (notice && Time.unscaledTime>=hideAt) notice.transform.parent.gameObject.SetActive(false);
            if (screen == M.Loading)
            {
                float t = preview ? .72f : Mathf.Clamp01((Time.unscaledTime-started)/1.55f);
                load.fillAmount = Mathf.SmoothStep(0,1,t);
                for (int i=0;i<5;i++)
                {
                    bool lit = load.fillAmount*5 >= i+.5f;
                    sigils[i].color = lit ? White : Tint(Gold,.38f);
                    sigils[i].transform.parent.GetComponent<Image>().enabled = lit;
                }
                if (t>=1) Go(M.Title);
                return;
            }
            if (screen == M.Play) Tick();
            if (screen == M.Play || (screen == M.Sit && world)) UpdateInteraction();
            if (screen == M.Map) refreshMap?.Invoke();
            if (screen == M.TimeWeather && clock && Time.unscaledTime>=nextTick) { clock.text = TimeLabel(); nextTick=Time.unscaledTime+.1f; }

            var k = Keyboard.current;
            if (k == null || SanctuaryPlaytestCapture.Requested || screen == M.Title) return;
            var focus = EventSystem.current?.currentSelectedGameObject;
            if (focus && (focus.TryGetComponent<TMP_InputField>(out var tmp) && tmp.isFocused ||
                          focus.TryGetComponent<InputField>(out var input) && input.isFocused)) return;
            if (screen == M.Play)
            {
                if (k.uKey.wasPressedThisFrame) { Go(M.Showcase); Draw(); return; }
                for (int i=0;i<MenuKeys.Length;i++)
                {
                    if (!k[MenuKeys[i]].wasPressedThisFrame) continue;
                    SanctuaryAudio.PlayUiClick();
                    OpenShortcut(i);
                    break;
                }
            }
            else if (screen == M.Showcase && k.escapeKey.wasPressedThisFrame)
            {
                if (viewerPhotoMode) { viewerPhotoMode = false; dirty = true; }
                else Go(showcaseReturn);
                Draw();
            }
            else if (k.escapeKey.wasPressedThisFrame || screen == M.Map && k.mKey.wasPressedThisFrame) Go(screen==M.Sit ? M.Play : back);
        }

        void OpenShortcut(int index)
        {
            tab = MenuKeys[index] == Key.V ? 1 : RosterTab;
            shopTab = 0;
            Go(MenuPages[index]);
        }

        void UpdateDamageEdges()
        {
            float ratio = Combat.PlayerHp / Mathf.Max(1f,Combat.PlayerMaxHp);
            float alpha = 0f;
            if (ratio > 0f && ratio < .30f)
                alpha = D.reducedMotion ? .18f : .22f + .08f*Mathf.Sin(Time.unscaledTime*2f*Mathf.PI*.85f);
            float age = Time.unscaledTime - Combat.LastDamagedTime;
            if (age >= 0f && age < .28f)
                alpha = Mathf.Max(alpha,Mathf.SmoothStep(D.reducedMotion ? .22f : .68f,0f,age/.28f));
            damageEdges.enabled = alpha > 0f && screen is not (M.Title or M.Loading or M.Showcase);
            if (damageEdges.enabled) damageEdges.color = new Color(.82f,.025f,.105f,alpha);
        }

        void Draw()
        {
            dirty = false;
            string pendingNotice = notice && Time.unscaledTime<hideAt && screen==Combat.ActiveMode ? notice.text : null;
            notice=null;
            refreshMap=null;
            refreshHero=null;
            refreshViewer=null;
            revealHero=null;
            shownHero=-1;
            firstFocus=null;
            focusMark=null;
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            page = Box(safe,0,0,width,height);
            screen = Combat.ActiveMode;
            SyncPause(screen);
            Shader.SetGlobalFloat("_SanctuaryReducedMotion",D.reducedMotion ? 1f : 0f);
            if (screen != M.Play) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (CameraRig)
            {
                CameraRig.ReducedMotion = D.reducedMotion;
                CameraRig.FreeLookEnabled = D.freeLookCamera;
                CameraRig.SetMode(screen==M.Showcase ? CameraMode.ShowcasePedestal :
                    screen==M.Title || screen==M.Loading || (screen!=M.Play && screen!=M.Sit && back==M.Title)
                    ? CameraMode.TitleOrbit : CameraMode.GameplayOrbit);
            }

            if (screen == M.Loading || screen == M.Title) Intro();
            else if (screen == M.Play) Hud();
            else if (screen == M.Showcase) ModelViewer();
            else if (screen == M.Sit)
            {
                if (world) InteractionPrompt(width/2-160,height-128);
                else ButtonAt(page,L("Đứng dậy","Stand up"),width/2-100,height-110,200,62,Combat.TriggerSitToggle);
            }
            else
            {
                Art(page,null,new Color(.01f,.02f,.05f,.60f),0,0,width,height).raycastTarget=true;
                panel = Art(page,UiModalFrame ? UiModalFrame : (UiCardFrame ? UiCardFrame : glass),Color.white,(width-1440)/2,(height-800)/2,1440,800).rectTransform;
                if (!UiModalFrame && UiCardFrame) Art(panel,glass,new Color(.05f,.08f,.14f,.90f),16,16,1408,768).transform.SetAsFirstSibling();
                Art(panel,halo,new Color(.14f,.46f,.82f,.18f),-140,-180,980,720);
                Art(panel,halo,new Color(.82f,.52f,.22f,.10f),760,360,860,620);
                if (UiDividerGold)
                    Art(panel,UiDividerGold,Color.white,48,96,1344,24).preserveAspect = false;
                else
                    Art(panel,null,new Color(0.89f,0.82f,0.68f,0.28f),48,108,1344,1);
                var closeBtn = Bind(Art(panel,HudCloseIcon ? HudCloseIcon : disc,
                    HudCloseIcon ? Color.white : Tint(Ink,.8f),1336,32,56,56),L("Đóng","Close"),()=>Go(back));
                closeBtn.preserveAspect = true;
                if (!HudCloseIcon)
                {
                    Art(closeBtn.transform,ring,new Color(0.92f,0.86f,0.74f,0.45f),0,0,56,56);
                    Stroke(closeBtn.transform,19,19,37,37,2,White);
                    Stroke(closeBtn.transform,19,37,37,19,2,White);
                }
                firstFocus = null;
                if (screen==M.System) Summary();
                else if (screen==M.Campaign) Modes();
                else if (screen==M.Heroes) Heroes(closeBtn.GetComponent<Button>());
                else if (screen==M.Shop) ShopForge();
                else if (screen==M.TimeWeather) Climate();
                else if (screen==M.Map) Map();
                else Settings();
                if (!firstFocus) firstFocus = closeBtn.gameObject;
            }
            RefreshHeroSelection();
            if (pendingNotice!=null && screen != M.Showcase)
            {
                float until = hideAt;
                Toast(pendingNotice);
                hideAt = until;
            }
            if (screen == M.Showcase && viewerPhotoMode) return;
            if (!SanctuaryPlaytestCapture.Requested && screen is not (M.Play or M.Sit) && firstFocus)
            {
                focusMark = Art(page,jewel,KeyGold,0,0,10,16).rectTransform;
                focusMark.anchorMin = focusMark.anchorMax = new Vector2(0,.5f);
                focusMark.pivot = Vector2.one*.5f;
                focusMark.gameObject.SetActive(false);
                EventSystem.current?.SetSelectedGameObject(firstFocus);
            }
        }

        void Toast(string message)
        {
            if (screen == M.Showcase) return;
            if (!notice || !notice.transform.IsChildOf(page))
            {
                var bg = Ribbon(page,width/2-328,screen==M.Play ? 192 : height-56,656,48);
                notice = Label(bg.transform,"",16,0,624,48,19,White);
            }
            notice.transform.parent.gameObject.SetActive(true);
            notice.text = message; hideAt = Time.unscaledTime+2.6f;
        }

        void Intro()
        {
            if (screen==M.Loading)
            {
                float w = width+(Screen.width-area.width)/canvas.scaleFactor;
                float h = height+(Screen.height-area.height)/canvas.scaleFactor;
                float ratio = LoadingArtwork ? LoadingArtwork.rect.width/LoadingArtwork.rect.height : w/h;
                float aw = Mathf.Max(w,h*ratio);
                Art(page,LoadingArtwork,LoadingArtwork ? Color.white : Ink,(w-aw)/2-area.xMin/canvas.scaleFactor,
                    (h-aw/ratio)/2+(area.yMax-Screen.height)/canvas.scaleFactor,aw,aw/ratio);
                Art(page,vignette,Tint(Ink,.94f),-area.xMin/canvas.scaleFactor,
                    h*.59f+(area.yMax-Screen.height)/canvas.scaleFactor,w,h*.41f);
                Label(page,"COASTAL SANCTUARY",58,36,610,60,32,White,true,true);
                float cx = width/2;
                Art(page,halo,Tint(Gold,.22f),cx-352,height-82,704,32);
                load = Bar(page,cx-312,height-67,624,3,Gold,0);
                for (int i=0;i<5;i++)
                {
                    float x = cx+(i-2)*40;
                    var glow = Art(page,halo,Tint(Gold,.42f),x-23,height-128,46,46);
                    sigils[i] = Art(glow.transform,jewel,White,16,13,14,20);
                }
                return;
            }
            Art(page,fade,Tint(Ink,.88f),0,0,1040,height);
            Label(page,"C O A S T A L",96,94,494,60,36,Gold,true,true);
            Label(page,"SANCTUARY",91,142,635,114,80,White,true,true);
            Art(page,null,Gold,96,270,458,1);
            Art(page,jewel,Gold,560,263,14,15);
            float y = height-212;
            Art(page,halo,Tint(Ink,.62f),-200,y-126,1060,420);
            ButtonAt(page,L("Vào Thánh Địa","Enter Sanctuary"),96,y,378,76,()=>Go(M.Play),true);
            void Nav(int glyph,string title,float x,float w,M target)
            {
                var nav = ButtonAt(page,"",x,y+98,w,54,()=>{tab=RosterTab;Go(target);});
                nav.name = title;
                Sprite[] tIcons = { HudCombatIcon, HudHeroesIcon, HudGearIcon, HudShopIcon, HudWeatherIcon, HudMapIcon, HudSettingsIcon };
                if (glyph < tIcons.Length && tIcons[glyph])
                    Art(nav.transform,tIcons[glyph],Color.white,14,13,28,28).preserveAspect = true;
                else
                    Glyph(nav.transform,glyph,28,27,.8f,White);
                Label(nav.transform,title,50,0,w-60,54,19,White,true);
            }
            Nav(0,L("Chiến Dịch LoS1","LoS1 Campaign"),96,233,M.Campaign);
            Nav(1,L("Nhân Vật","Hero"),341,166,M.Heroes);
            Nav(6,L("Cài Đặt","Settings"),519,156,M.Settings);
        }

        string TimeLabel()
        {
            int mins = Mathf.FloorToInt(Weather.TimeOfDay*60)%1440;
            return $"{mins/60:00}:{mins%60:00} · "+L(Skies[Mathf.Clamp(Weather.WeatherIndex,0,Skies.Length-1)],Weather.CurrentWeatherName);
        }

        void Hud()
        {
            float mid = width/2;
            for (int i=0;i<numbers.Length;i++) numbers[i]=Label(page,"",0,0,144,48,25,White);
            Compass();
            QuestTracker();
            HudMenu();
            BossRibbon(mid);
            HeroVitals(mid);
            SquadBar();
            SkillBar();

            InteractionPrompt(mid+64,height-360);
            var combo = Art(page,centerFade,White,width-312,176,280,72);
            streak = Label(combo.transform,"",0,0,280,72,34,Gold);
            nextTick=0;
        }

        static Color ElementInk(Color hue) => Color.Lerp(hue,White,.58f);

        void RoundPortrait(Transform root,int index,float x,float y,float size)
        {
            var mask = Art(root,disc,Ink,x,y,size,size);
            mask.gameObject.AddComponent<Mask>();
            var sprite = Icon(HeroPortraits,index);
            if (sprite) Art(mask.transform,sprite,Color.white,0,0,size,size).preserveAspect = true;
            else Label(mask.transform,HeroName(index).Substring(0,1),0,0,size,size,20,Gold);
        }

        Image Keycap(Transform parent,float x,float y,float size)
        {
            var cap = Art(parent,UiKeycap ? UiKeycap : card,UiKeycap ? Color.white : Ink,x,y,size,size);
            cap.preserveAspect = true;
            if (!UiKeycap) Art(cap.transform,trim,Gold,1,1,size-2,size-2);
            return cap;
        }

        void SquadKey(Transform parent,int slot,float x,float y,float size=28)
        {
            var cap = Keycap(parent,x,y,size);
            Label(cap.transform,(slot+1).ToString(),0,0,size,size,15,KeyGold).fontStyle = FontStyles.Bold;
        }

        void SquadBar()
        {
            for (int i=0;i<4;i++)
            {
                int slot = i, index = State.GetSquadSlot(i);
                if (index >= State.Heroes.Length) continue;
                var meta = State.Heroes[index];
                var hit = Bind(Art(page,null,Color.clear,width-318,256+72*i,300,66),
                    HeroName(index),()=>Combat.SwapParty(slot),playClick:false);
                var root = hit.transform;
                if (!UiPartySlot) Art(root,card,new Color32(14,21,34,232),0,0,300,66);
                var glow = Art(root,halo,Tint(KeyGold,.36f),218,-16,98,98);
                RoundPortrait(root,index,243,9,48);
                Image bezel;
                if (UiPartySlot)
                {
                    bezel = Art(root,UiPartySlot,Color.white,0,0,300,66);
                    bezel.type = Image.Type.Simple;
                    bezel.preserveAspect = true;
                    // WHY: The painted scrolls cross both text baselines near the portrait.
                    Art(root,bladeShade,Color.white,44,15,192,36);
                }
                else
                {
                    bezel = Frame(root,300,66,Color.white);
                    Art(root,ring,Gold,242,8,50,50);
                }
                hit.GetComponent<Button>().targetGraphic = bezel;
                SquadKey(root,slot,-2,20,26);
                var title = Label(root,HeroName(index),30,10,200,28,17,White);
                title.fontStyle = FontStyles.Bold;
                title.fontSizeMin = 13;
                var detail = Label(root,L(meta.elementVi,meta.elementEn)+" · "+L(meta.pathVi,meta.pathEn),
                    30,35,200,22,12,Tint(ElementInk(meta.elementColor),.90f));
                detail.fontSizeMin = 10;
                title.alignment = detail.alignment = TextAlignmentOptions.Right;
                title.margin = new Vector4(0,0,12,0);
                detail.margin = new Vector4(0,0,12,0);
                refreshHero += () =>
                {
                    bool active = Combat.ActiveHeroIndex == index;
                    glow.enabled = active;
                    bezel.color = active ? Color.white : new Color(.84f,.86f,.90f,.88f);
                    title.color = active ? Gold : White;
                };
            }
        }

        void InteractionPrompt(float x,float y)
        {
            var hint = Bind(Ribbon(page,x,y,320,56),L("Tương tác","Interact"),
                () => { if (world) world.TryExecuteBestInteract(Combat.transform.position); });
            interactHint = hint.gameObject.AddComponent<CanvasGroup>();
            interactHint.alpha = 0;
            Keycap(hint.transform,8,8,40);
            interactKey = Label(hint.transform,"",8,8,40,40,18,KeyGold);
            interactAction = Label(hint.transform,"",64,0,232,56,18,White,true);
        }

        void Compass()
        {
            Art(page,halo,Tint(Ink,.76f),-32,-32,384,384);
            var compass = Bind(Art(page,disc,Ink,64,64,192,192),L("Bản đồ","Map"),()=>Go(M.Map));
            var mask = compass.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            var face = compass.transform;
            minimapLayer = Box(face,0,0,MapPixels,MapPixels);
            Center(minimapLayer);
            Art(minimapLayer,MinimapMapTexture,MinimapMapTexture ? Color.white : Ink,0,0,MapPixels,MapPixels);
            Art(face,disc,Tint(Ink,.34f),0,0,192,192);
            for (int i=1;i<=2;i++)
            {
                int r=i*32;
                Art(face,chartRing,Tint(Gold,.36f),96-r,96-r,2*r,2*r);
            }
            Stroke(face,0,96,192,96,1,Hairline);
            Stroke(face,96,0,96,192,1,Hairline);
            trackedPulse = null;
            dots = new RectTransform[Weather.Landmarks?.Length ?? 0];
            for (int i=0;i<dots.Length;i++)
            {
                var pin = Art(face,jewel,Ink,0,0,14,14).rectTransform;
                Center(pin);
                var point = Weather.Landmarks[i];
                bool tracked = trackedLandmark == point.index;
                Art(pin,jewel,tracked ? KeyGold : PinColor(Category(point)),2,2,10,10);
                if (tracked)
                {
                    trackedPulse = Art(pin,smallRing,KeyGold,-8,-8,30,30).rectTransform;
                    Center(trackedPulse);
                }
                dots[i] = pin;
            }
            if (trackedPulse) trackedPulse.parent.SetAsLastSibling();
            viewCone = Art(face,viewConeSprite,Color.white,0,0,184,184).rectTransform;
            needle = Art(face,arrowSprite,Color.white,0,0,28,28).rectTransform;
            Center(viewCone);
            Center(needle);
            if (UiMinimapRing) Art(page,UiMinimapRing,Color.white,32,32,256,256);
            else Art(page,ring,Gold,60,60,200,200);
            Cardinal("N",160,32);
            Cardinal("E",288,160);
            Cardinal("S",160,288);
            Cardinal("W",32,160);
            var timePill = Bind(Ribbon(page,248,24,208,40),L("Thời tiết","Weather"),()=>Go(M.TimeWeather));
            clock = Label(timePill.transform,TimeLabel(),8,0,192,40,18,White);
            var constellation = Ribbon(page,272,72,168,32);
            shownLevel = -1;
            for (int i=0;i<diamonds.Length;i++)
            {
                float x = 16+i*24;
                Art(constellation.transform,jewel,KeyGold,x,6,16,20);
                diamonds[i] = Art(constellation.transform,jewel,Ink,x+2,9,12,14);
            }

            void Cardinal(string letter,int x,int y)
            {
                Art(page,halo,Tint(Ink,.86f),x-24,y-24,48,48);
                Label(page,letter,x-16,y-16,32,32,letter=="N" ? 20 : 18,Gold,false,true);
            }
        }

        static void Center(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one*.5f;
            rect.anchoredPosition = Vector2.zero;
        }

        void BossRibbon(float mid)
        {
            var root = Box(page,mid-360,16,720,160);
            bossBackdrop = root.gameObject;
            Art(root,centerFade,Color.white,0,0,720,128);
            enemy = Label(root,"",104,0,512,40,22,Gold,false,true);
            bossHp = Bar(root,120,64,480,16,UiBossFillCrimson ? White : Red);
            if (UiBossFillCrimson) bossHp.sprite = UiBossFillCrimson;
            if (UiBossHpFrame) Art(root,UiBossHpFrame,Color.white,0,32,720,72);
            else Art(root,null,Gold,120,60,480,1);
            balance = Bar(root,128,88,464,4,Amber,0);
            wave = Label(root,"",56,96,608,32,18,White);
            bossAttack = Art(root,Icon(SkillIcons,0) ?? jewel,White,312,128,32,32);
            Art(root,Icon(SkillIcons,1) ?? jewel,White,344,128,32,32);
            bossGuard = Art(root,Icon(SkillIcons,3) ?? jewel,White,376,128,32,32);
            var banner = Art(page,centerFade,White,mid-328,16,656,64);
            encounter = Label(banner.transform,"",24,8,608,48,19,Gold);
            bossBackdrop.SetActive(false);
        }

        void HeroVitals(float mid)
        {
            Art(page,halo,Tint(Ink,.82f),mid-352,height-240,704,312);
            var level = Ribbon(page,mid-136,height-136,272,32);
            var name = Label(level.transform,"",12,0,248,32,18,Gold,false,true);
            var portrait = ActivePortrait(page,mid-72,height-240,144,name,true);
            Bind(portrait,L("Nhân Vật","Character"),()=>{tab=RosterTab;Go(M.Heroes);});
            if (UiMinimapRing) Art(page,UiMinimapRing,Color.white,mid-96,height-264,192,192);
            level.transform.SetAsLastSibling();
            hp = Bar(page,mid-224,height-92,448,24,UiHpFillJade ? White : Jade);
            if (UiHpFillJade) hp.sprite = UiHpFillJade;
            if (UiHpFrame) Art(page,UiHpFrame,Color.white,mid-272,height-104,544,48);
            Art(page,centerFade,Color.white,mid-112,height-90,224,20);
            life = Label(page,"",mid-96,height-96,192,32,18,White,false,true);
            energy = Bar(page,mid-208,height-52,416,8,Amber);
            for (int i=-1;i<=1;i+=2)
                Art(page,jewel,Gold,mid+i*216-6,height-56,12,16);

            var dash = Bind(Ribbon(page,width-512,height-72,112,48),L("Lướt","Dash"),Combat.TriggerDash);
            ShowcaseIcon(dash.transform,Icon(SkillIcons,5),Ice,8,8,32);
            dashKey = Label(dash.transform,"Shift",40,0,64,48,18,Gold);
            PotionSlot();
        }

        void PotionSlot()
        {
            var slot = Bind(Art(page,disc,Tint(Ink,.95f),width-496,height-192,80,80),
                L("Bình Hồi Sinh Lực","Vitality Elixir"),()=>Combat.TryUsePotion());
            var root = slot.transform;
            potionGroup = slot.gameObject.AddComponent<CanvasGroup>();
            Art(root,ring,KeyGold,0,0,80,80);
            Art(root,PotionElixirIcon,White,8,4,64,64).preserveAspect = true;
            potionSweep = Art(root,disc,Tint(Ink,.54f),2,2,76,76);
            potionSweep.type = Image.Type.Filled;
            potionSweep.fillMethod = Image.FillMethod.Radial360;
            potionSweep.fillOrigin = (int)Image.Origin360.Top;
            var cap = Keycap(root,26,64,28);
            Label(cap.transform,"H",0,0,28,28,15,KeyGold);
            var count = Ribbon(root,52,40,48,32);
            potionCount = Label(count.transform,"",0,0,48,32,18,White);
            shownPotions = -1;
        }

        void QuestTracker()
        {
            int opened = 0;
            for (int i=0;i<questChests.Length;i++)
            {
                string id = "chest_"+i;
                bool found = D.ownedRelics.Contains(id);
                if (found) opened++;
                questChests[i] = found ? null : transform.Find("SanctuaryTreasureChests/TreasureChest_"+id);
            }
            int tracked = TrackedIndex(Weather.Landmarks);
            bool guiding = tracked >= 0;
            bool collecting = opened < questChests.Length;
            bool challenge = !collecting && D.bestBossDamage<=0 && D.bestWorldBossDamage<=0;
            questLandmark = guiding ? Weather.Landmarks[tracked].id :
                collecting ? null : challenge ? "OffshoreBossArena" : "ArtisanForge";
            questBearing = null;
            questDistance = null;
            questMeters = -1;
            if (!guiding && !collecting && !challenge && (D.upgrades[0]>=1 || D.ownedRelics.Contains("starblade_forged"))) return;

            string quest = guiding ? State.GetLandmarkName(Weather.Landmarks[tracked]) : collecting ? L($"Mở Rương Thánh Địa · {opened}/3",$"Open Chests · {opened}/3")
                : challenge ? L("Khiêu chiến Boss 2204","Challenge Boss 2204") : L("Rèn Tinh Kiếm","Forge Starblade");
            Art(page,questScrim,Color.white,0,296,472,120);
            var hit = Bind(Art(page,null,Color.clear,24,312,400,88),quest,()=>
            {
                if (guiding || collecting) Go(M.Map);
                else if (challenge) { mode=GameModeType.WorldBoss; Go(M.Campaign); }
                else { shopTab=1; Go(M.Shop); }
            });
            var icon = Art(hit.transform,guiding ? arrowSprite : HudQuestStarIcon ? HudQuestStarIcon : jewel,
                guiding || HudQuestStarIcon ? White : Gold,8,40,32,32);
            if (guiding)
            {
                questBearing = icon.rectTransform;
                questBearing.pivot = Vector2.one*.5f;
                questBearing.anchoredPosition = new Vector2(24,-56);
            }
            hit.GetComponent<Button>().targetGraphic = icon;
            Label(hit.transform,guiding ? L("ĐÃ GHIM","TRACKING") : L("NHIỆM VỤ","QUEST"),16,0,272,32,18,Gold,true,true).characterSpacing = 2;
            Art(hit.transform,null,Tint(Gold,.64f),16,32,280,1);
            Art(hit.transform,jewel,Gold,6,28,8,9);
            Label(hit.transform,quest,48,40,264,32,18,White,true,true);
            questDistance = Label(hit.transform,"",320,40,72,32,18,Gold,true);
        }

        void UpdateQuestDistance()
        {
            if (!questDistance) return;
            Vector3 player = Combat.transform.position;
            float distance = float.PositiveInfinity;
            if (questLandmark != null)
            {
                if (Weather.TryGetLandmark(questLandmark,out var target))
                {
                    Vector3 delta = target.position - player;
                    distance = delta.magnitude;
                    if (questBearing)
                    {
                        float heading = view ? view.transform.eulerAngles.y : Combat.transform.eulerAngles.y;
                        questBearing.localRotation = Quaternion.Euler(0,0,heading-Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
                        questBearing.gameObject.SetActive(distance > 1f);
                    }
                }
            }
            else
            {
                foreach (var chest in questChests)
                    if (chest) distance = Mathf.Min(distance,Vector3.Distance(player,chest.position));
            }
            int meters = float.IsInfinity(distance) ? -1 : Mathf.RoundToInt(distance);
            if (meters==questMeters) return;
            questMeters = meters;
            questDistance.text = meters<0 ? "" : $"{meters}m";
        }

        void HudMenu()
        {
            string[] names = { L("Chế độ chơi","Game modes"), L("Đổi Nhân Vật","Switch Hero"),
                L("Trang bị · Ngọc Rune","Gear · Runes"), L("Cửa hàng · Lò rèn","Shop · Forge"),
                L("Bản đồ","Map"), L("Cài đặt","Settings") };
            var tooltip = Ribbon(page,width-296,112,264,48);
            var tip = Label(tooltip.transform,"",8,0,248,48,18,White);
            tooltip.gameObject.SetActive(false);
            Sprite[] hudIcons = { HudCombatIcon, HudHeroesIcon, HudGearIcon, HudShopIcon, HudMapIcon, HudSettingsIcon };
            for (int i=0;i<names.Length;i++)
            {
                int id = i;
                var btn = Bind(Art(page,disc,Tint(Ink,.90f),width-400+i*64,24,56,56),names[i],()=>OpenShortcut(id));
                Art(btn.transform,ring,Tint(Gold,.80f),0,0,56,56);
                if (hudIcons[id])
                    Art(btn.transform,hudIcons[id],Color.white,8,6,40,40).preserveAspect = true;
                else Glyph(btn.transform,id<4 ? id : id+1,28,26,1f,Color.white);
                bool escape = MenuKeys[i] == Key.Escape;
                var cap = escape ? Ribbon(btn.transform,6,48,44,28) : Keycap(btn.transform,14,48,28);
                Label(cap.transform,escape ? "Esc" : MenuKeys[i].ToString(),0,0,escape ? 44 : 28,28,15,KeyGold);
                var trigger = btn.gameObject.AddComponent<EventTrigger>();
                void Tip(EventTriggerType type,bool show)
                {
                    var entry = new EventTrigger.Entry { eventID=type };
                    entry.callback.AddListener(_=>
                    {
                        tip.text=names[id];
                        tooltip.rectTransform.anchoredPosition = new Vector2(Mathf.Min(width-296,width-504+id*64),-112);
                        tooltip.gameObject.SetActive(show);
                    });
                    trigger.triggers.Add(entry);
                }
                Tip(EventTriggerType.PointerEnter,true);
                Tip(EventTriggerType.PointerExit,false);
                Tip(EventTriggerType.Select,true);
                Tip(EventTriggerType.Deselect,false);
            }
        }

        void SkillBar()
        {
            // WHY: Slots follow the combat controller (X precedes E), positions follow the arc K-Q-E-X.
            (int x,int y,Color tint)[] positions =
            {
                (328,88,Gold), (336,200,Ice), (136,280,Amber), (248,280,Jade), (152,144,Violet)
            };
            Art(page,halo,Tint(Ink,.66f),width-448,height-432,544,536);
            var orbit = Art(page,chartRing,Tint(Gold,.62f),width-344,height-336,384,384);
            orbit.type = Image.Type.Filled;
            orbit.fillMethod = Image.FillMethod.Radial360;
            orbit.fillOrigin = (int)Image.Origin360.Top;
            orbit.fillClockwise = false;
            orbit.fillAmount = .30f;
            for (int i=0;i<positions.Length;i++)
            {
                int slot = i;
                bool burst = slot==4;
                float size = burst ? 144 : 88;
                var (dx,dy,tint) = positions[slot];
                float x = width-dx-size/2, y = height-dy-size/2;
                var btn = Bind(Art(page,disc,Tint(Ink,.94f),x,y,size,size),Keys[slot],
                    ()=>Combat.TriggerSkill(slot));
                var root = btn.transform;
                Art(root,halo,Tint(tint,.36f),0,0,size,size);
                var icon = Icon(SkillIcons,slot);
                if (icon) Art(root,icon,White,4,4,size-8,size-8).preserveAspect = true;
                else Art(root,jewel,tint,size*.35f,size*.30f,size*.3f,size*.4f);
                var cover = sweep[slot] = Art(root,disc,Tint(Ink,.84f),2,2,size-4,size-4);
                cover.type = Image.Type.Filled;
                cover.fillMethod = Image.FillMethod.Radial360;
                cover.fillOrigin = (int)Image.Origin360.Top;
                Art(root,ring,Gold,0,0,size,size);
                if (burst && UiMinimapRing) Art(root,UiMinimapRing,White,-24,-24,192,192);
                else
                {
                    Art(root,chartRing,Tint(Gold,.8f),-4,-4,size+8,size+8);
                    Art(root,jewel,Gold,size/2-4,-8,8,12);
                }
                timers[slot] = Label(root,"",8,size/2-20,size-16,40,23,White,false,true);
                var cap = Keycap(root,size/2-20,size-20,40);
                Label(cap.transform,Keys[slot],0,0,40,40,18,Gold,false,true);
            }
        }

        void Stroke(Transform parent,float x1,float y1,float x2,float y2,float thickness,Color color)
        {
            Vector2 d = new Vector2(x2-x1,y1-y2);
            var line = Art(parent,null,color,0,0,d.magnitude+thickness*.5f,thickness).rectTransform;
            line.pivot = Vector2.one*.5f;
            line.anchoredPosition = new Vector2((x1+x2)/2,-(y1+y2)/2);
            line.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
        }

        void Glyph(Transform parent,int id,float x,float y,float scale,Color tint)
        {
            var g = Box(parent,x-16*scale,y-16*scale,32,32);
            g.localScale = Vector3.one*scale;
            void Line(float a,float b,float c,float d) => Stroke(g,a,b,c,d,2,tint);
            void Circle(float cx,float cy,float r) => Art(g,smallRing,tint,cx-r,cy-r,r*2,r*2);
            switch(id)
            {
                case 0:
                    for (int i=-1;i<=1;i+=2)
                    {
                        Line(16-12*i,28,16+11*i,5);
                        Line(16+11*i,5,16+6*i,6);
                        Line(16+11*i,5,16+10*i,10);
                        Line(16-12*i,20,16-4*i,28);
                    }
                    break;
                case 1:
                    Circle(16,10,6);
                    Line(4,28,6,22); Line(6,22,12,19); Line(12,19,20,19);
                    Line(20,19,26,22); Line(26,22,28,28); Line(4,28,28,28);
                    break;
                case 2:
                    Line(16,2,27,14); Line(27,14,16,30); Line(16,30,5,14); Line(5,14,16,2);
                    Art(g,jewel,tint,11,8,10,15);
                    break;
                case 3:
                    Line(6,11,26,11); Line(6,11,4,28); Line(4,28,28,28); Line(28,28,26,11);
                    Line(11,14,11,7); Line(11,7,16,3); Line(16,3,21,7); Line(21,7,21,14);
                    Art(g,jewel,tint,13,16,6,8);
                    break;
                case 4:
                    Circle(16,16,8);
                    for (int i=0;i<8;i++)
                    {
                        float dx=Mathf.Cos(i*Mathf.PI/4),dy=Mathf.Sin(i*Mathf.PI/4);
                        Line(16+11*dx,16+11*dy,16+15*dx,16+15*dy);
                    }
                    break;
                case 5:
                    Circle(16,16,14);
                    Line(10,23,14,13); Line(14,13,22,9); Line(22,9,18,19); Line(18,19,10,23);
                    break;
                default:
                    for (int i=0;i<3;i++)
                    {
                        int cy=7+i*9, cx=i==1 ? 21 : 11;
                        Line(3,cy,cx-4,cy); Line(cx+4,cy,29,cy);
                        Art(g,disc,tint,cx-3,cy-3,6,6);
                    }
                    break;
            }
        }

        void UpdateInteraction()
        {
            if (!interactHint) return;
            bool available = false;
            if (world && world.TryGetBestInteract(Combat.transform.position, out var key, out var action, out _))
            {
                available = true;
                interactKey.text = key;
                interactAction.text = action;
            }
            if (interactHint.interactable != available)
                interactHint.blocksRaycasts = interactHint.interactable = available;
            interactHint.alpha = Mathf.MoveTowards(interactHint.alpha,available ? 1f : 0f,Time.unscaledDeltaTime*8f);
        }

        void Tick()
        {
            if (shownLevel != State.ConstellationLevel)
            {
                shownLevel = State.ConstellationLevel;
                for (int i=0;i<diamonds.Length;i++) diamonds[i].color = i<shownLevel ? KeyGold : Ink;
            }
            if (shownPotions != State.Potions)
            {
                shownPotions = State.Potions;
                potionCount.SetText("×{0}",shownPotions);
                potionGroup.alpha = shownPotions == 0 ? .52f : 1f;
            }
            potionSweep.fillAmount = Combat.PotionCooldownRemaining / GenshinCombatController.PotionCooldownMax;
            hp.fillAmount = Combat.PlayerHp / Mathf.Max(1f,Combat.PlayerMaxHp);
            energy.fillAmount = Combat.Stamina / Mathf.Max(1f,Combat.MaxStamina);
            if (viewCone && view) viewCone.localRotation = Quaternion.Euler(0,0,-view.transform.eulerAngles.y);
            needle.localRotation = Quaternion.Euler(0,0,-Combat.transform.eulerAngles.y);
            float half = Mathf.Max(1f, MinimapHalfExtent);
            Vector2 playerXZ = new Vector2(Combat.transform.position.x, Combat.transform.position.z);
            Vector2 offset = playerXZ - MinimapWorldCenter;
            // WHY: Keep the coastline in sight beyond the illustrated area, with dots on the same scale.
            float beyond = Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.y)) - half;
            float pxPerMeter = Mathf.Min(MapPixels/(half*2f),40f/Mathf.Max(1f,beyond));
            minimapLayer.localScale = Vector3.one * (2f*half*pxPerMeter/MapPixels);
            minimapLayer.anchoredPosition = -offset * pxPerMeter;
            for(int i=0;i<dots.Length;i++)
            {
                bool show=Weather.Landmarks!=null && i<Weather.Landmarks.Length;
                if (!show) { dots[i].gameObject.SetActive(false); continue; }
                Vector3 lm = Weather.Landmarks[i].position;
                Vector2 delta = new Vector2(lm.x - playerXZ.x, lm.z - playerXZ.y) * pxPerMeter;
                if (trackedLandmark == Weather.Landmarks[i].index && trackedPulse)
                {
                    dots[i].gameObject.SetActive(true);
                    dots[i].anchoredPosition = Vector2.ClampMagnitude(delta,78f);
                    Pulse(trackedPulse);
                    continue;
                }
                bool inside = delta.sqrMagnitude <= 88*88 && delta.sqrMagnitude >= 14*14;
                dots[i].gameObject.SetActive(inside);
                if (inside) dots[i].anchoredPosition = delta;
            }
            for(int i=0;i<numbers.Length;i++)
            {
                var t=numbers[i];
                if (!view || i>=Boss.Popups.Count) {t.text="";continue;}
                var pop=Boss.Popups[Boss.Popups.Count-1-i];
                var pos=view.WorldToScreenPoint(pop.worldPos);
                float age=Time.time-pop.bornTime;
                t.fontSizeMax = pop.isCrit ? 32f : 25f;
                t.text=pos.z>0?pop.text:"";
                t.color=Color.Lerp(pop.color,Color.clear,Mathf.Clamp01((age-.55f)*2));
                float y = (pos.y-area.yMax)/canvas.scaleFactor + age*68f;
                if (Boss.BossActive) y = Mathf.Min(y,-215f);
                t.rectTransform.anchoredPosition = new Vector2((pos.x-area.xMin)/canvas.scaleFactor-72,y);
            }
            bool updateText = Time.unscaledTime>=nextTick;
            for (int i=0;i<sweep.Length;i++)
            {
                float cd = Combat.SkillCooldowns[i];
                sweep[i].fillAmount = cd / Mathf.Max(.01f,Combat.SkillMaxCooldowns[i]);
                if (updateText) timers[i].text = cd >= 1 ? Mathf.CeilToInt(cd).ToString() : cd > .05f ? cd.ToString("0.0") : "";
            }
            bool boss = Boss.BossActive;
            if (bossBackdrop.activeSelf != boss) bossBackdrop.SetActive(boss);
            if (boss)
            {
                bossHp.fillAmount = Boss.BossHp / Mathf.Max(1f,Boss.BossMaxHp);
                balance.fillAmount = Boss.BossStagger;
                bossGuard.color = Boss.IsBossBroken ? Tint(White,.25f) : White;
                bossAttack.color = bossHp.fillAmount<=.5f ? Amber : White;
            }
            if (!updateText) return;
            nextTick=Time.unscaledTime+.066f;
            clock.text=TimeLabel();
            UpdateQuestDistance();
            dashKey.text = Combat.DashCooldownRemaining>0 ? Combat.DashCooldownRemaining.ToString("0.0") : "Shift";
            life.SetText("{0} / {1}",Mathf.CeilToInt(Combat.PlayerHp),Combat.PlayerMaxHp);
            if (!boss && !Boss.IsInCampaign) encounter.text = "";
            else
            {
                string progress = Boss.TotalWaves>0
                    ? L("Đợt ","Wave ")+Boss.CurrentWave+"/"+Boss.TotalWaves : ModeTitle((int)Boss.ActiveMode);
                bool quay = Boss.ActiveMode == GameModeType.Campaign && Boss.CurrentChapter == 0 && Boss.CurrentStage == 0;
                if (quay)
                    progress = State.GetStageName(1,1) + " · " + progress;
                if (boss)
                {
                    encounter.text = "";
                    enemy.text = Boss.BossName;
                    string phase = Boss.IsBossBroken ? L("Choáng","Break") :
                        L("Pha ","Phase ")+(bossHp.fillAmount>.5f ? 1 : 2);
                    wave.text = Boss.PhaseBannerVisible ? Boss.StatusBanner :
                        $"{progress}   ·   {phase}   ·   {Mathf.CeilToInt(Boss.BossHp)} HP";
                }
                else
                {
                    string foes = Boss.RemainingFoes>0 ? L("Còn lại ","Remaining ")+Boss.RemainingFoes :
                        L("Chuẩn bị","Get ready");
                    if (quay && Boss.RemainingFoes > 0)
                        foes = L("Lính Gác Biển","Sea Sentinel") + " ×" + Boss.RemainingFoes;
                    encounter.text = progress+"   ·   "+foes;
                }
            }
            encounter.transform.parent.gameObject.SetActive(encounter.text.Length > 0);
            streak.transform.parent.gameObject.SetActive(Boss.IsActive && Boss.ComboCount>1);
            streak.text=Boss.IsActive && Boss.ComboCount>1?Boss.ComboCount+" COMBO":"";
        }

        void Summary()
        {
            var data = previewSummary ? new BattleSummaryData
            {
                isVictory = true, stageId = "1-1", stageTitle = State.GetStageName(1,1),
                stars = 3, totalDamageDealt = 18420, maxCombo = 27, durationSec = 76f,
                remainingHpRatio = .82f, goldEarned = 150, soulStonesEarned = 2, dustEarned = 10, potionsEarned = 1
            } : State.BattleSummary;
            bool won = data.isVictory;
            Color accent = won ? KeyGold : new Color32(238,142,131,255);
            Label(panel,won ? L("Chiến Thắng","Victory") : L("Thất Bại","Defeat"),
                360,24,720,72,44,accent,false,true);
            var title = Label(panel,"",136,32,216,56,22,Gold,true,true);
            ActivePortrait(panel,56,24,72,title,false);
            Label(panel,$"{data.stageTitle}  ·  {data.stageId}",240,120,960,40,23,White);
            for (int i=0;i<3;i++)
            {
                bool lit = won && i<data.stars;
                float x = 608+i*80;
                if (lit) Art(panel,halo,Tint(ButtonGold,.24f),x-16,152,96,96);
                Art(panel,star,lit ? new Color32(240,201,109,255) : new Color32(59,68,88,255),x,168,64,64);
            }

            void Stat(int index,string name,string value)
            {
                var cell = Card(176+552*(index%2),256+112*(index/2),536,96);
                Label(cell,name,32,16,256,64,21,Muted,true);
                Label(cell,value,296,16,208,64,30,White,false,true).alignment = TextAlignmentOptions.Right;
            }
            int seconds = Mathf.FloorToInt(data.durationSec);
            Stat(0,L("Sát Thương","Damage"),data.totalDamageDealt.ToString("0"));
            Stat(1,L("Combo Cao Nhất","Best Combo"),data.maxCombo.ToString());
            Stat(2,L("Thời Gian","Time"),$"{seconds/60:00}:{seconds%60:00}");
            Stat(3,L("Máu Còn Lại","HP Remaining"),$"{Mathf.RoundToInt(data.remainingHpRatio*100)}%");
            Art(panel,null,Hairline,176,504,392,1);
            Art(panel,null,Hairline,872,504,392,1);
            Label(panel,L("Phần Thưởng","Rewards"),576,480,288,48,23,Gold,false,true);
            int step = data.potionsEarned>0 ? 272 : 360;
            void Reward(int i,int amount,string unit,Color tint)
            {
                var row = Ribbon(panel,(data.potionsEarned>0 ? 184 : 188)+i*step,544,step-16,56);
                Label(row.transform,$"+{amount}  {unit}",12,0,step-40,56,20,tint);
            }
            Reward(0,data.goldEarned,L("Vàng","Gold"),ButtonGold);
            Reward(1,data.soulStonesEarned,L("Đá Hồn","Soul Stones"),Violet);
            Reward(2,data.dustEarned,L("Bụi Ngọc","Rune Dust"),Ice);
            if (data.potionsEarned>0) Reward(3,data.potionsEarned,L("Bình Hồi","Potions"),Jade);

            const int perChapter = SanctuaryGameState.StagesPerChapter;
            int current = Boss.CurrentChapter*perChapter + Boss.CurrentStage;
            bool campaign = Boss.ActiveMode == GameModeType.Campaign;
            bool tower = Boss.ActiveMode == GameModeType.DemonTower;
            bool hasNext = previewSummary || won && (campaign && current+1 < SanctuaryGameState.StageCount &&
                State.IsStageUnlocked((current+1)/perChapter+1,(current+1)%perChapter+1,Boss.Difficulty)
                || tower && Boss.CurrentTowerFloor < D.towerFloor);
            void Replay(bool advance)
            {
                if (previewSummary) { Go(back); return; }
                mode = Boss.ActiveMode;
                int index = current + (advance ? 1 : 0);
                if (campaign)
                {
                    ch = index/perChapter;
                    st = index%perChapter;
                    diff = (int)Boss.Difficulty;
                }
                Launch(tower ? Boss.CurrentTowerFloor + (advance ? 1 : 0) : D.towerFloor);
            }
            ButtonAt(panel,L("Đánh Lại","Retry"),176,664,352,72,()=>Replay(false),true);
            var next = ButtonAt(panel,L("Màn Tiếp Theo","Next Stage"),544,664,352,72,()=>Replay(true));
            next.GetComponent<Button>().interactable = hasNext;
            if (!hasNext) next.gameObject.AddComponent<CanvasGroup>().alpha = .5f;
            ButtonAt(panel,L("Về Thánh Địa","Return to Sanctuary"),912,664,352,72,()=>Go(M.Play));
        }

        void Launch() => Launch(D.towerFloor);

        void Launch(int towerFloor)
        {
            if(Boss.IsInCampaign){Go(M.Play);return;}
            if(mode==GameModeType.Campaign && !State.IsStageUnlocked(ch+1,st+1,(StageDifficulty)diff))
            { Toast(L("Chưa mở màn này","Stage locked"));return; }
            if(mode==GameModeType.WorldBoss && State.RemainingBossAttempts==0 ||
                mode==GameModeType.DailyTrial && State.RemainingDailyTrials==0 ||
                mode==GameModeType.DemonTower && D.towerCompleted)
            {Toast(L("Đã hoàn thành","Completed"));return;}
            State.SelectMode(mode);
            Go(M.Play);
            if(mode==GameModeType.Campaign)Boss.StartMode(GameModeType.Campaign,ch,st,(StageDifficulty)diff);
            else Boss.StartMode(mode,0,0,StageDifficulty.Normal,towerFloor);
            if(!Boss.IsActive){result=Boss.LastBanner;return;}
            if(mode==GameModeType.WorldBoss)State.BeginWorldBossRun();
        }

        void Finish(GameModeType played,bool won)
        {
            switch(played)
            {
                case GameModeType.Campaign:
                    if (!won) State.EndCampaignRun();
                    break;
                case GameModeType.WorldBoss:
                    D.worldBossRunActive=false;
                    D.bestWorldBossDamage=Mathf.Max(D.bestWorldBossDamage,Mathf.RoundToInt(Boss.TotalDamage));
                    if(won){D.bossDefeatedCount++;D.worldBossTier=Mathf.Min(10,D.worldBossTier+1);}
                    break;
                case GameModeType.DemonTower:
                    if(won)
                    {
                        D.towerBestFloor=Mathf.Max(D.towerBestFloor,Boss.CurrentTowerFloor);
                        D.towerFloor=Boss.UnlockedTowerFloor;
                        D.towerCompleted=D.towerBestFloor>=50;
                    }
                    break;
                case GameModeType.Arena:
                    if(won)D.arenaWins++;else D.arenaLosses++;
                    D.arenaRating=Boss.ArenaRating;
                    break;
                case GameModeType.DailyTrial:
                    if(won)D.dailyTrialClears=Mathf.Min(3,D.dailyTrialClears+1);
                    break;
            }
            State.NotifyStateChanged();
            Combat.HealFull();
            result = State.BattleSummary.hasPendingSummary ? null : L("Kết thúc trận","Battle ended");
        }

        string ModeTitle(int id)=>id switch
        {
            0=>L("Chiến Dịch","Campaign"),1=>L("Boss Thế Giới","World Boss"),
            2=>L("Tháp Quỷ","Demon Tower"),3=>L("Quyết Đấu 1v1","Duel 1v1"),_=>L("Thử Thách Ngày","Daily Trial")
        };

        void Heading(string title)
        {
            Art(panel,jewel,Gold,64,48,16,24);
            Label(panel,title,96,32,512,56,25,White,true,true);
            var wallet = Ribbon(panel,640,38,668,44,.30f,centerFade).transform;
            Label(wallet,D.coins+" "+L("Vàng","Gold"),8,0,208,44,18,Gold);
            Art(wallet,jewel,Gold,220,16.5f,8,11);
            Label(wallet,D.runeDust+" "+L("Bụi Ngọc","Dust"),232,0,204,44,18,Gold);
            Art(wallet,jewel,Gold,440,16.5f,8,11);
            Label(wallet,D.soulStones+" "+L("Đá Hồn","Souls"),452,0,208,44,18,Gold);
        }

        void Modes()
        {
            Heading(L("Chế độ   ·   LoS1","Modes   ·   LoS1"));
            if(Boss.IsInCampaign)
            {
                Label(panel,ModeTitle((int)Boss.ActiveMode),280,224,880,96,52,Gold,false,true);
                ButtonAt(panel,L("Tiếp tục","Resume"),424,432,280,72,()=>Go(M.Play),true);
                ButtonAt(panel,L("Rút lui","Retreat"),736,432,280,72,()=>{Boss.RetreatCampaign();Go(M.Play);});
                return;
            }
            for(int i=0;i<5;i++)
            {
                int n=i;
                TabAt(panel,ModeTitle(i),48+272*i,128,256,56,()=>{if ((int)mode!=n) { mode=(GameModeType)n; Changed(); }},i==(int)mode);
            }
            string action, detail;
            bool campaign = mode==GameModeType.Campaign;
            bool unlocked = !campaign || State.IsStageUnlocked(ch+1,st+1,(StageDifficulty)diff);
            if (campaign)
            {
                StageGrid();
                action = L("Vào Trận","Enter Battle");
                detail = State.GetStageName(ch+1,st+1);
            }
            else
            {
                Art(panel,halo,new Color(.12f,.52f,.95f,.32f),176,192,560,440);
                Art(panel,ring,Gold,344,240,224,224);
                Glyph(panel,(int)mode,456,352,4,Gold);

                switch(mode)
                {
                    case GameModeType.WorldBoss:
                        detail="2204   ·   12 500 HP\n"+L("Kỷ lục ","Best ")+D.bestWorldBossDamage+"   /   "+L("Bậc ","Tier ")+D.worldBossTier;
                        action=L("Khiêu Chiến","Challenge");break;
                    case GameModeType.DemonTower:
                        detail=L("Tầng ","Floor ")+D.towerFloor+" / 50   ·   "+L("Bậc ","Tier ")+(1+(D.towerFloor-1)/10);
                        for(int i=0;i<50;i++)Art(panel,jewel,i<D.towerFloor?Gold:Color.gray,56+i*16,496,12,24);
                        action=L("Leo Tháp","Climb");break;
                    case GameModeType.Arena:
                        detail=State.GetArenaTierName()
                            +"   ·   "+D.arenaRating+$"\n{D.arenaWins} W   /   {D.arenaLosses} L";
                        action=L("Quyết Đấu 1v1","Duel 1v1");break;
                    default:
                        Label(panel,L("Vàng    ·    Bụi Ngọc    ·    Đá Hồn","Gold    ·    Rune Dust    ·    Soul Stones"),72,488,768,64,23,Gold);
                        detail=State.RemainingDailyTrials+" / 3   ·   00:00 UTC";
                        action=L("Bắt Đầu","Begin");break;
                }
                Label(panel,ModeTitle((int)mode),72,568,768,72,38,White,false,true);
            }
            var info = Card(896,208,496,544);
            Art(info,halo,Tint(Ice,.09f),8,0,480,224);
            Label(info,campaign ? $"{ch+1} - {st+1}    /    {Difficulties[diff]}" : ModeTitle((int)mode),
                24,24,448,40,19,Gold);
            Label(info,detail,24,72,448,96,30,White,false,campaign);
            Art(info,null,Hairline,32,184,432,1);
            if (campaign)
            {
                if (ch == 0 && st == 0)
                    Chip(info,L("Lính Gác Biển · Thống Soái 2204","Sea Sentinel · Sovereign 2204"),24,208,448,Muted);
                else
                {
                    Chip(info,L("Lính gác","Sentinel"),24,208,136,Muted);
                    Chip(info,L("Thương thủ","Lancer"),168,208,160,Muted);
                    Chip(info,L("Bóng tối","Shadow"),336,208,136,Muted);
                }
                Label(info,L("4 đợt   ·   Trùm cuối","4 waves   ·   Stage boss"),24,256,448,40,18,Ice);
            }
            int index=ch*3+st;
            (int coins,int dust,int souls)=mode switch
            {
                GameModeType.Campaign=>((150+35*index)*(diff+1),(10+index*2)*(diff+1),2*(diff+1)),
                GameModeType.WorldBoss=>(1250,160,25),
                GameModeType.DemonTower=>(90+18*D.towerFloor,12+3*D.towerFloor,D.towerFloor%5==0?12:3),
                GameModeType.Arena=>(220,24,5),
                _=>(500,60,10)
            };
            Label(info,L("Phần thưởng","Rewards"),32,304,432,40,20,White,false,true);
            Chip(info,coins+L(" Vàng"," Gold"),24,352,136,Gold);
            Chip(info,dust+L(" Bụi Ngọc"," Dust"),168,352,160,Ice);
            Chip(info,souls+L(" Đá Hồn"," Souls"),336,352,136,Violet);
            if (!unlocked) Label(info,L("Chưa mở màn này","Stage locked"),40,440,416,64,21,Muted);
            else if (mode!=GameModeType.DailyTrial || State.RemainingDailyTrials>0)
                ButtonAt(info,action,40,440,416,64,Launch,true);
            else Label(info,L("Đã hoàn thành","Completed"),40,440,416,64,21,Jade);
        }

        void StageGrid()
        {
            Ribbon(panel,48,208,544,64);
            for (int i=0;i<3;i++)
            {
                int row = i;
                bool chosen = diff==i;
                var setActive = GildedTab(panel,Difficulties[i],56+i*176,216,176,48,
                    ()=>{if (diff!=row) { diff=row; Changed(); }});
                setActive(chosen);
                float y = 304+i*120;
                Label(panel,L("Chương ","Chapter ")+(i+1),48,y+8,152,36,20,Gold,true);
                var chapter = Label(panel,State.GetChapterName(i+1),48,y+44,152,56,18,White,true);
                chapter.textWrappingMode = TextWrappingModes.Normal;
                for (int j=0;j<3;j++)
                {
                    int col = j;
                    bool open = State.IsStageUnlocked(i+1,j+1,(StageDifficulty)diff);
                    bool selected = ch==i && st==j;
                    var tile = TileButtonAt(panel,"",208+j*224,y,208,104,()=>{if (ch!=row || st!=col) { ch=row; st=col; Changed(); }},selected);
                    tile.name = $"{i+1} - {j+1}";
                    Color ink = selected ? Gold : (open ? White : Muted);
                    if (!open)
                    {
                        if (!selected) tile.color = Tint(Ink,.74f);
                        Art(tile.transform,smallRing,ink,16,14,16,18);
                        Art(tile.transform,null,ink,15,22,18,13);
                    }
                    Label(tile.transform,tile.name,40,16,128,40,22,ink);
                    Stars(tile.transform,State.GetStageStars(i+1,j+1,(StageDifficulty)diff),3,104,56,24,selected);
                }
            }
            Art(panel,null,Hairline,48,672,816,1);
            int total = State.GetTotalCampaignStars();
            Art(panel,star,Gold,48,704,32,32);
            Label(panel,L("Tổng sao   ","Total stars   ")+total+" / 81",88,696,256,48,20,Gold,true);
            Bar(panel,352,718,512,4,Gold,total/81f);
        }

        void Heroes(Button close)
        {
            Heading(L("Nhân Vật","Character"));
            Combat.SetShowcaseTab(tab);
            var viewerEntry = Showcase();
            string[] tabs = L("Đổi Nhân Vật|Kỹ Năng|Trang Bị|Ngọc Rune","Switch Hero|Skills|Equipment|Runes").Split('|');
            var buttons = new Button[tabs.Length];
            for (int i=0;i<tabs.Length;i++)
            {
                int n = i==0 ? RosterTab : i-1;
                buttons[i] = TabAt(panel,tabs[i],464+i*232,128,232,56,
                    ()=>{ if (tab!=n) { tab=n; Changed(); } },tab==n);
            }
            if (tab==RosterTab)
            {
                Roster(buttons,close,viewerEntry);
                return;
            }
            string[] names = tab switch
            {
                0 => L("Thủy triều|Mưa sao|Hộ thuẫn|Xoáy sao","Tide|Meteor|Shield|Vortex").Split('|'),
                1 => L("Vũ khí|Áo giáp|Mũ|Giày|Nhẫn|Dây chuyền","Weapon|Armor|Helm|Boots|Ring|Amulet").Split('|'),
                _ => L("Tấn công|Bạo kích|Sinh lực|Phòng thủ|Hồi chiêu|Hút máu","Attack|Crit rate|Health|Defense|Cooldown|Lifesteal").Split('|')
            };
            for (int i=0;i<names.Length;i++) ItemSlot(i,names[i]);
            if (tab!=0) return;
            var row = Card(464,528,928,88);
            Stars(row,Rank(ProgressSlot),5,128,28,32);
            int cost = State.GetHeroAscensionCost(ProgressSlot);
            Label(row,cost==0 ? L("Tối đa","Maximum") : cost+L(" Đá Hồn"," Soul Stones"),256,16,296,56,20,Gold);
            if (cost>0) ButtonAt(row,L("Nâng Sao","Ascend"),592,16,304,56,()=>Upgrade(-1),true);
            Constellations();
        }

        Button ElementTab(int filter)
        {
            bool active = rosterFilter == filter;
            string caption = L(ElementsVi[filter],Elements[filter]);
            var hit = Bind(Art(panel,active ? halo : null,active ? Tint(Gold,.14f) : Color.clear,
                464+116*filter,192,116,38),caption,()=>
            {
                if (rosterFilter == filter) return;
                rosterFilter = filter;
                dirty = true;
            });
            var label = Label(hit.transform,caption,4,0,108,30,17,active ? KeyGold : Muted);
            if (active)
            {
                label.fontStyle = FontStyles.Bold;
                TabUnderline(hit.transform,10,30,96);
            }
            var button = hit.GetComponent<Button>();
            button.targetGraphic = label;
            return button;
        }

        void Roster(Button[] tabs,Button close,Button viewerEntry)
        {
            const int columns = 6, tileWidth = 144, tileHeight = 152, gap = 8;
            const int rowHeight = tileHeight + gap, viewportHeight = 412;
            Art(panel,null,Hairline,464,230,928,1);
            var filters = new Button[Elements.Length];
            for (int i=0;i<filters.Length;i++) filters[i] = ElementTab(i);

            var squad = Card(464,668,928,84);
            Label(squad,L("Đội Hình Nhanh","Quick Squad"),16,0,160,84,19,Gold,true,true);
            var slots = new Button[4];
            for (int i=0;i<slots.Length;i++)
            {
                int slot = i, index = State.GetSquadSlot(i);
                if (index >= State.Heroes.Length) continue;
                var bg = Bind(Art(squad,card,new Color32(15,22,35,236),184+i*184,13,176,58),HeroName(index),
                    ()=>State.SetSquadSlot(slot,Combat.ActiveHeroIndex));
                slots[i] = bg.GetComponent<Button>();
                Frame(bg.transform,176,58,Tint(Gold,.45f),4f);
                SquadKey(bg.transform,slot,8,16,26);
                RoundPortrait(bg.transform,index,38,9,40);
                Art(bg.transform,ring,Gold,37,8,42,42);
                Label(bg.transform,HeroName(index),84,0,84,58,17,White,true).fontSizeMin = 12;
            }

            var matches = new System.Collections.Generic.List<int>();
            int available = Mathf.Min(Combat.HeroModels?.Length ?? 0,State.Heroes.Length);
            for (int i=0;i<available;i++)
                if (rosterFilter == 0 || State.Heroes[i].elementEn == Elements[rosterFilter]) matches.Add(i);
            int count = matches.Count;
            if (count==0)
            {
                Label(panel,L("Chưa có nhân vật","No heroes available"),464,424,928,56,22,Muted);
                return;
            }

            var view = Art(panel,null,Color.clear,464,240,928,viewportHeight);
            view.raycastTarget = true;
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48;
            scroll.inertia = !D.reducedMotion;
            int rows = (count+columns-1)/columns;
            int extent = Mathf.Max(viewportHeight,rows*rowHeight+gap);
            var content = Box(view.transform,0,0,920,extent);
            scroll.content = content;
            if (extent>viewportHeight)
            {
                float track = viewportHeight-2*gap;
                float length = track*viewportHeight/extent;
                Art(view.transform,null,Hairline,924,gap,4,track);
                var thumb = Art(view.transform,null,KeyGold,924,gap,4,length).rectTransform;
                scroll.onValueChanged.AddListener(v=>
                    thumb.anchoredPosition = new Vector2(924,-gap-(1-v.y)*(track-length)));
            }

            var cards = new Button[count];
            for (int i=0;i<count;i++)
            {
                int index = matches[i];
                var meta = State.Heroes[index];
                string name = HeroName(index);
                var bg = Art(content,card,new Color32(13,19,31,240),
                    12+i%columns*(tileWidth+gap),gap+i/columns*rowHeight,tileWidth,tileHeight);
                Bind(bg,name,()=>Combat.SetActiveHeroModel(index));
                cards[i] = bg.GetComponent<Button>();
                cards[i].interactable = Combat.HeroModels[index];
                // WHY: Keep the keyboard focus marker outside the clipped portrait and nameplate.
                var face = Box(bg.transform,0,0,tileWidth,tileHeight);
                face.gameObject.AddComponent<RectMask2D>();
                Color radiance = meta.rarity==5 ? new Color32(216,174,92,68) : new Color32(142,154,208,52);
                Art(face,halo,radiance,-8,-16,160,148);
                var sprite = Icon(HeroPortraits,index);
                if (sprite) Art(face,sprite,Color.white,18,8,108,98).preserveAspect = true;
                else Label(face,name.Substring(0,1),18,8,108,98,40,Gold);
                var plate = Art(face,null,new Color32(10,15,26,240),4,100,136,48).transform;
                Art(plate,null,Tint(Gold,.32f),0,0,136,1);
                var caption = Label(plate,name,6,1,124,28,17,White);
                caption.fontStyle = FontStyles.Bold;
                caption.fontSizeMin = 14;
                Stars(plate,meta.rarity,meta.rarity,68,29,13,true);
                Frame(bg.transform,tileWidth,tileHeight,new Color(.82f,.78f,.70f,.62f),4.2f);
                int slot = State.GetSquadSlotOfHero(index);
                if (slot >= 0) SquadKey(bg.transform,slot,6,6);
            }

            for (int i=0;i<count;i++)
            {
                cards[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i%columns==0 ? viewerEntry : cards[i-1],
                    selectOnRight = i%columns==columns-1 || i+1==count ? null : cards[i+1],
                    selectOnUp = i<columns ? filters[rosterFilter] : cards[i-columns],
                    selectOnDown = i+columns<count ? cards[i+columns] : slots[Mathf.Min(i%columns,3)]
                };
            }

            revealHero = selected =>
            {
                if (selected.parent!=content) return;
                float top = -((RectTransform)selected).anchoredPosition.y-tileHeight/2-gap;
                float offset = Mathf.Clamp(content.anchoredPosition.y,top+rowHeight+gap-viewportHeight,top);
                scroll.StopMovement();
                content.anchoredPosition = new Vector2(0,offset);
            };
            var mark = Box(content,0,0,tileWidth,tileHeight);
            Art(mark,halo,Tint(KeyGold,.18f),82,2,60,60);
            Art(mark,halo,Tint(KeyGold,.12f),2,102,48,48);
            Frame(mark,tileWidth,tileHeight,Color.white,4.2f);
            var seal = Keycap(mark,114,6,24);
            Stroke(seal.transform,6,12,10,16,2,KeyGold);
            Stroke(seal.transform,10,16,17,8,2,KeyGold);
            close.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = tabs[0] };
            for (int i=0;i<tabs.Length;i++)
            {
                tabs[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i==0 ? viewerEntry : tabs[i-1],
                    selectOnRight = i+1==tabs.Length ? null : tabs[i+1],
                    selectOnUp = close,
                    selectOnDown = filters[rosterFilter]
                };
            }
            refreshHero += () =>
            {
                int pos = matches.IndexOf(Combat.ActiveHeroIndex);
                mark.gameObject.SetActive(pos>=0);
                if (pos < 0) return;
                var active = cards[pos];
                mark.SetParent(active.transform,false);
                revealHero(active.transform);
            };
        }

        void Constellations()
        {
            int level = State.ConstellationLevel;
            int cost = State.GetConstellationUnlockCost(level+1);
            var row = Card(464,624,928,128);
            Label(row,L("Cung Mệnh (C1–C6)","Constellations (C1–C6)"),24,12,280,40,20,Gold,true,true);
            Label(row,$"+{level*4}% HP · +{level*4}% ATK",24,64,248,40,18,White,true);
            for (int i=0;i<SanctuaryGameState.MaxConstellation;i++)
            {
                int x = 296+i*48;
                bool lit = i<level;
                Art(row,jewel,lit ? KeyGold : Muted,x,28,28,36);
                if (!lit) Art(row,jewel,Ink,x+3,32,22,28);
                Label(row,$"C{i+1}",x-8,68,44,32,18,lit ? KeyGold : Muted);
            }
            Label(row,cost>0 ? cost+L(" Đá Hồn"," Soul Stones") : "C6",592,8,304,36,18,Gold);
            string action = cost>0 ? L($"Mở Bậc C{level+1}",$"Unlock C{level+1}") : L("Đã Tối Đa","Max Level");
            var unlock = ButtonAt(row,action,592,52,304,56,()=>
            {
                if (dirty) return;
                if (Boss.IsActive || !State.UnlockConstellation(0))
                {
                    SanctuaryAudio.PlayError();
                    Toast(Boss.IsActive ? L("Đang trong trận","Battle in progress") : L("Thiếu Đá Hồn","Not enough Soul Stones"));
                    return;
                }
                Combat.RefreshCombatStats();
            },cost>0);
            unlock.GetComponent<Button>().interactable = cost>0;
        }

        string ArchetypeName(HeroArchetype type) => type switch
        {
            HeroArchetype.Assassin => L("Thích Khách","Assassin"),
            HeroArchetype.Brawler => L("Cận Chiến","Brawler"),
            HeroArchetype.Arcane => L("Pháp Sư","Arcane"),
            _ => L("Kiếm Sĩ","Swordmaster")
        };

        void HeroBadges(Transform parent,float x,float y,float w)
        {
            var ribbon = Ribbon(parent,x,y,w,34).transform;
            float first = w*.29f, second = w*.65f;
            var elementText = Label(ribbon,"",4,0,first-12,34,16,White);
            Art(ribbon,jewel,Gold,first-3,12.5f,6,9);
            var pathText = Label(ribbon,"",first+8,0,second-first-16,34,16,White);
            Art(ribbon,jewel,Gold,second-3,12.5f,6,9);
            var roleText = Label(ribbon,"",second+8,0,w-second-12,34,16,Gold);
            elementText.fontSizeMin = pathText.fontSizeMin = roleText.fontSizeMin = 13;
            refreshHero += () =>
            {
                var meta = State.GetActiveHero();
                elementText.color = ElementInk(meta.elementColor);
                elementText.text = L(meta.elementVi,meta.elementEn);
                pathText.text = L(meta.pathVi,meta.pathEn);
                roleText.text = ArchetypeName(meta.archetype);
            };
        }

        Button Showcase()
        {
            var root = Card(48,128,384,624);
            var glow = Art(root,halo,Color.clear,32,0,320,240);
            var title = Label(root,"",24,196,336,44,26,White,false,true);
            ActivePortrait(root,116,36,152,title,true);
            if (UiMinimapRing) Art(root,UiMinimapRing,White,92,12,200,200);
            var four = Box(root,0,240,384,24);
            var five = Box(root,0,240,384,24);
            Stars(four,4,4,192,0,22,true);
            Stars(five,5,5,192,0,22,true);
            HeroBadges(root,20,276,344);
            var values = new TMP_Text[6];
            string[] labels = { "HP", "ATK", "DEF", "CRIT", "CDR", L("Hút máu","Lifesteal") };
            for (int row=0;row<labels.Length;row++)
            {
                int y=324+row*36;
                Art(root,null,Hairline,32,y,320,1);
                Label(root,labels[row],32,y,208,36,18,Muted,true);
                values[row] = Label(root,"",248,y,104,36,18,White);
                values[row].alignment = TextAlignmentOptions.Right;
            }
            refreshHero += () =>
            {
                var meta = State.GetActiveHero();
                glow.color = Tint(meta.elementColor,.28f);
                five.gameObject.SetActive(meta.rarity == 5);
                four.gameObject.SetActive(meta.rarity == 4);
                var stats = Stats(Combat.ActiveHeroIndex);
                values[0].text = stats.hp.ToString();
                values[1].text = stats.atk.ToString();
                values[2].text = stats.def.ToString();
                values[3].text = stats.critRate+"%";
                values[4].text = $"{stats.cdr:0.#}%";
                values[5].text = $"{stats.lifesteal:0.#}%";
            };
            return ButtonAt(root,L("Phòng Soi 3D","3D Viewer"),32,552,320,48,
                ()=>Go(M.Showcase),true).GetComponent<Button>();
        }

        void CycleViewer(int step)
        {
            int count = State.Heroes.Length;
            if (count < 2) return;
            Combat.SetActiveHeroModel((Combat.ActiveHeroIndex+step+count)%count);
            dirty = true;
        }

        void CycleButton(Transform parent,int direction,float x,float y)
        {
            var bg = Bind(Keycap(parent,x,y,40),
                direction < 0 ? L("Trước","Previous") : L("Sau","Next"),()=>CycleViewer(direction));
            Stroke(bg.transform,20-4*direction,13,20+4*direction,20,2,KeyGold);
            Stroke(bg.transform,20+4*direction,20,20-4*direction,27,2,KeyGold);
        }

        Action<bool> GildedTab(Transform parent,string caption,float x,float y,float w,float h,Action click)
        {
            var hit = Bind(Art(parent,null,Color.clear,x,y,w,h),caption,click);
            var wash = Art(hit.transform,null,Tint(ButtonGold,.18f),0,0,w,h);
            var edge = Art(hit.transform,trim,Tint(Gold,.28f),0,0,w,h);
            var underline = TabUnderline(hit.transform,8,h-12,w-16);
            var label = Label(hit.transform,caption,4,0,w-8,h,h<=40 ? 17 : 18,White);
            label.fontSizeMin = 14;
            return active =>
            {
                hit.color = active ? Ink : new Color32(16,23,36,190);
                wash.enabled = active;
                edge.enabled = !active;
                underline.SetActive(active);
                label.color = active ? KeyGold : White;
                label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                label.margin = new Vector4(0,0,0,active ? 8 : 0);
            };
        }

        void ViewerChoice(Transform parent,string caption,float x,float y,float w,Func<bool> selected,Action click)
        {
            var setActive = GildedTab(parent,caption,x,y,w,40,()=>
            {
                click();
                refreshViewer?.Invoke();
            });
            refreshViewer += ()=>setActive(selected());
        }

        void ViewerSwitch(Transform parent,string caption,float y,Func<bool> read,Action<bool> write)
        {
            var hit = Bind(Art(parent,null,Color.clear,20,y,300,48),caption,()=>
            {
                write(!read());
                refreshViewer?.Invoke();
            });
            var title = Label(hit.transform,caption,0,0,208,48,18,White,true);
            title.fontSizeMin = 15;
            hit.GetComponent<Button>().targetGraphic = title;
            var rail = Box(hit.transform,216,10,84,28);
            Art(rail,null,Tint(Gold,.48f),0,14,40,1);
            Art(rail,jewel,Gold,0,11,4,6);
            Art(rail,jewel,Gold,36,11,4,6);
            var glow = Art(rail,halo,Tint(KeyGold,.32f),2,-4,36,36);
            var seal = Art(rail,jewel,KeyGold,13,5,14,18);
            var hollow = Art(rail,jewel,Ink,15,8,10,12);
            var state = Label(rail,"",42,0,42,28,16,Gold);
            refreshViewer += () =>
            {
                bool on = read();
                glow.enabled = on;
                seal.color = on ? KeyGold : new Color32(166,151,132,255);
                hollow.enabled = !on;
                state.text = on ? L("Bật","On") : L("Tắt","Off");
                state.color = on ? Gold : Muted;
                state.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
            };
        }

        Transform ViewerPanel(float x,float y,float w,float h)
        {
            var bg = Art(page,card,new Color32(12,18,30,232),x,y,w,h);
            bg.raycastTarget = true;
            Frame(bg.transform,w,h,new Color(.92f,.88f,.80f,.92f),Mathf.Clamp(220f / Mathf.Min(w,h),1.8f,4.2f));
            return bg.transform;
        }

        void ViewerDrawer()
        {
            var root = ViewerPanel(width-372,92,340,700);
            CycleButton(root,-1,20,18);
            CycleButton(root,1,280,18);
            Label(root,ActiveHeroName(),68,10,204,32,21,White,false,true);
            Label(root,$"{Combat.ActiveHeroIndex+1} / {State.Heroes.Length}",68,40,204,24,16,Gold);
            Art(root,null,Hairline,20,76,300,1);
            Label(root,L("Góc nhìn","Camera Framing"),20,86,300,36,19,Gold,true,true);
            string[] frames = { L("Toàn thân","Full body"), L("Nửa người","Half body"), L("Cận mặt","Close-up") };
            for (int i=0;i<frames.Length;i++)
            {
                int preset = i;
                ViewerChoice(root,frames[i],20+102*i,132,96,()=>viewerZoomPreset==preset,()=>
                {
                    viewerZoomPreset = preset;
                    CameraRig.SetShowcaseZoom(preset);
                });
            }
            ButtonAt(root,L("Đặt lại góc nhìn","Reset view"),20,184,300,44,()=>
            {
                viewerZoomPreset = 0;
                CameraRig.ResetShowcaseView();
                refreshViewer?.Invoke();
            });
            Art(root,null,Hairline,20,244,300,1);
            ViewerSwitch(root,L("Dáng đứng chờ gốc","Native standby"),256,
                ()=>Combat.ShowcaseStandbyEnabled,Combat.SetShowcaseStandby);
            ViewerSwitch(root,L("Tạm dừng động tác","Pause motion"),304,
                ()=>Combat.ShowcasePaused,Combat.SetShowcasePaused);
            ViewerSwitch(root,L("Tự xoay 360°","Auto-rotate 360°"),352,
                ()=>CameraRig.ShowcaseAutoRotate,on=>CameraRig.ShowcaseAutoRotate=on);
            ViewerSwitch(root,L("Kéo dịch góc nhìn","Pan camera"),400,
                ()=>CameraRig.ShowcasePanEnabled,on=>CameraRig.ShowcasePanEnabled=on);
            Art(root,null,Hairline,20,460,300,1);
            Label(root,L("Tốc độ động tác","Playback speed"),20,474,220,36,19,Gold,true,true);
            var speed = Label(root,"",244,474,76,36,18,White);
            speed.alignment = TextAlignmentOptions.Right;
            void SpeedLabel(float value) => speed.SetText("{0:1}×",value);
            SpeedLabel(Combat.ShowcasePlaybackSpeed);
            SliderAt(32,510,276,Combat.ShowcasePlaybackSpeed,v=>
            {
                Combat.SetShowcasePlaybackSpeed(v);
                SpeedLabel(Combat.ShowcasePlaybackSpeed);
            },.1f,2f,root);
            Art(root,null,Hairline,20,576,300,1);
            Label(root,L("Màu nền Studio","Studio backdrop"),20,590,300,36,19,Gold,true,true);
            void Backdrop(int id)
            {
                viewerBackdrop = id;
                CameraRig.SetShowcaseBackdrop(id);
            }
            ViewerChoice(root,L("Thánh Địa","Sanctuary"),20,636,94,()=>viewerBackdrop==0,()=>Backdrop(0));
            for (int i=1;i<=5;i++)
            {
                int index = i;
                var hit = Bind(Art(root,disc,Ink,120+40*(i-1),636,40,40),L("Nền ","Backdrop ")+i,()=>
                {
                    Backdrop(index);
                    refreshViewer?.Invoke();
                });
                var glow = Art(hit.transform,halo,Tint(KeyGold,.40f),-8,-8,56,56);
                Art(hit.transform,disc,GenshinCameraRig.ShowcaseBackdropColor(index),5,5,30,30);
                var outline = Art(hit.transform,ring,Gold,1,1,38,38);
                Art(hit.transform,ring,Tint(Gold,.64f),4,4,32,32);
                var tick = Art(hit.transform,disc,Tint(Ink,.90f),9,9,22,22);
                Stroke(tick.transform,5,11,9,15,2,KeyGold);
                Stroke(tick.transform,9,15,17,6,2,KeyGold);
                refreshViewer += ()=>
                {
                    bool active = viewerBackdrop==index;
                    glow.enabled = active;
                    tick.gameObject.SetActive(active);
                    outline.color = active ? KeyGold : Tint(Gold,.58f);
                };
            }
        }

        void ModelViewer()
        {
            if (viewerPhotoMode)
            {
                ButtonAt(page,L("Hiện Giao Diện","Show UI"),width-212,28,180,48,
                    ()=>{viewerPhotoMode=false; dirty=true;});
                return;
            }

            var meta = State.GetActiveHero();
            var root = ViewerPanel(32,28,576,128);
            var exit = ButtonAt(root,"",16,16,136,44,()=>Go(showcaseReturn));
            exit.name = L("Quay Lại","Back");
            Stroke(exit.transform,28,15,21,22,2,KeyGold);
            Stroke(exit.transform,21,22,28,29,2,KeyGold);
            Label(exit.transform,exit.name,34,0,88,44,18,White).fontSizeMin = 15;
            Label(root,ActiveHeroName(),168,10,196,54,28,White,true,true);
            Stars(root,meta.rarity,meta.rarity,422,29,18,true);
            Art(root,jewel,Tint(Gold,.72f),493,33,6,10);
            Art(root,trim,Tint(Gold,.46f),504,22,56,32);
            Label(root,meta.version,504,22,56,32,16,Gold);
            HeroBadges(root,16,76,424);
            CycleButton(root,-1,460,72);
            CycleButton(root,1,516,72);

            ButtonAt(page,L("Ẩn Giao Diện","Hide UI"),width-404,28,176,48,()=>
                { viewerPhotoMode=true; dirty=true; });
            if (CameraRig)
            {
                viewerBackdrop = CameraRig.ShowcaseBackdropIndex;
                ButtonAt(page,L("Điều Khiển","Controls"),width-216,28,184,48,()=>
                    { viewerDrawerOpen=!viewerDrawerOpen; dirty=true; },viewerDrawerOpen);
            }

            refreshViewer = ()=>viewerAction = Combat.ShowcaseAction;
            if (viewerDrawerOpen && CameraRig) ViewerDrawer();
            var bar = ViewerPanel((width-1128)/2,height-88,1128,64);
            string[] actions = L("Đứng chờ|Đi bộ|Chạy|Đánh 1|Đánh 2|Đánh 3|Chiêu Q|Chiêu X|Chiêu E|Chiêu R",
                "Standby|Walk|Run|Attack 1|Attack 2|Attack 3|Skill Q|Skill X|Skill E|Skill R").Split('|');
            for (int i=0;i<ViewerActions.Length;i++)
            {
                string action = ViewerActions[i];
                ViewerChoice(bar,actions[i],8+112*i,12,104,()=>viewerAction==action,
                    ()=>Combat.PreviewShowcaseAction(action));
            }
            refreshViewer();
        }

        void ItemSlot(int i,string name)
        {
            int slot = (tab==0 ? 0 : tab==1 ? 4 : 10)+i;
            int level = tab==0 ? D.heroes[ProgressSlot].skillLevels[i] : tab==1 ? D.equipment[i].enhanceLevel : D.runes[i].level;
            int cost = tab==0 ? State.GetHeroSkillUpgradeCost(ProgressSlot,i) : tab==1 ?
                State.GetEquipmentUpgradeCost((EquipmentSlot)i) : State.GetRuneUpgradeCost((RuneStat)i);
            int grade = tab==1 ? (int)D.equipment[i].rarity : (level-1)/3;
            Color rarity = grade>=3 ? Gold : grade==2 ? Violet : grade==1 ? Ice : Jade;
            int stride = tab==0 ? 160 : 184;
            var tile = Card(464+i%2*472,208+i/2*stride,456,stride-8);
            Sprite sprite = tab==0 ? Icon(SkillIcons,i+1) : Icon(tab==1 ? EquipmentIcons : RuneIcons,i);
            if (tab==1 && i==0) name = L("Tinh Kiếm","Starblade");
            var meta = State.GetActiveHero();
            ShowcaseIcon(tile,sprite,tab==0 ? meta.elementColor : rarity,16,tab==0 ? 20 : 32,112);
            Art(tile,jewel,Ink,96,24,32,40);
            Art(tile,star,rarity,102,34,20,20);
            string bonus;
            if (tab==0)
            {
                if (meta.skillNamesVi?.Length > i && meta.skillNamesEn?.Length > i)
                    name = L(meta.skillNamesVi[i],meta.skillNamesEn[i]);
                name = Keys[i+1]+"   "+name;
                bonus = L("Hệ số ","Multiplier ")+Mathf.RoundToInt(State.GetHeroSkillMultiplier(ProgressSlot,i)*100)+"%";
            }
            else if (tab==1)
            {
                string stat = i==0 ? "ATK" : i==1 || i==5 ? "HP" : i==4 ? "CRIT" : "DEF";
                bonus = $"{stat}  +{State.GetEquipmentBonus((EquipmentSlot)i):0.##}"+(i==4 ? "%" : "");
            }
            else bonus = $"+{State.GetRuneBonus((RuneStat)i):0.##}"+(i==1 || i>=4 ? "%" : "");
            int top = tab==0 ? 8 : 16;
            Label(tile,name,136,top,296,40,21,White,true,true);
            Label(tile,(tab==1 ? "+" : L("Cấp ","Lv. "))+level+"   ·   "+bonus,136,top+36,296,40,18,rarity,true);
            Label(tile,cost==0 ? L("Tối đa","Max") : cost+(tab==2 ? L(" Bụi"," Dust") : L(" Vàng"," Gold")),
                136,top+80,120,48,18,Gold,true);
            if (cost>0) ButtonAt(tile,tab==0 ? L("Nâng Cấp","Upgrade") : tab==1 ?
                L("Cường Hóa","Enhance") : L("Nâng Ngọc","Refine"),264,top+80,168,48,()=>Upgrade(slot));
        }

        void ShowcaseIcon(Transform parent,Sprite sprite,Color accent,float x,float y,float size)
        {
            Art(parent,halo,Tint(accent,.22f),x,y,size,size);
            if (sprite) Art(parent,sprite,Color.white,x,y,size,size).preserveAspect = true;
            else Art(parent,jewel,accent,x+size*.35f,y+size*.28f,size*.3f,size*.44f);
        }

        void Upgrade(int slot)
        {
            if(dirty)return;
            if(Boss.IsActive){Toast(L("Đang trong trận","Battle in progress"));return;}
            bool success=slot switch
            {
                <0=>State.AscendHeroStar(ProgressSlot),
                <4=>State.UpgradeHeroSkill(ProgressSlot,slot),
                <10=>State.UpgradeEquipment((EquipmentSlot)(slot-4)),
                _=>State.UpgradeRune((RuneStat)(slot-10))
            };
            if(success)Combat.RefreshCombatStats();
            else Toast(L("Thiếu tài nguyên","Insufficient resources"));
        }

        void SliderAt(float x,float y,float w,float value,Action<float> change,float min=0f,float max=1f,Transform parent=null)
        {
            var root = Box(parent ? parent : panel,x,y,w,56);
            var track = Art(root,null,Color.clear,0,0,w,56);
            track.raycastTarget = true;
            Art(root,null,Ink,0,24,w,8);
            var fill = Art(Box(root,0,24,w,8),null,ButtonGold,0,0,0,-2);
            fill.rectTransform.pivot = Vector2.one*.5f;
            var handle = Art(track.transform,jewel,KeyGold,0,0,26,-20);
            handle.rectTransform.pivot = Vector2.one*.5f;
            handle.raycastTarget = true;
            var slider = root.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.handleRect = handle.rectTransform;
            slider.fillRect = fill.rectTransform;
            slider.targetGraphic = handle;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v=>change(v));
        }

        void Climate()
        {
            Heading(L("Thời Tiết","Weather"));
            for(int i=0;i<Skies.Length;i++)
            {
                int id=i;
                bool active = Weather.WeatherIndex==i;
                var b=TileButtonAt(panel,"",48+i%5*272,128+i/5*168,256,152,()=>
                {
                    if (Weather.WeatherIndex==id) return;
                    Weather.SetWeather(id);
                    Changed();
                },active);
                b.name=L(Skies[i],Weather.WeatherNames!=null && i<Weather.WeatherNames.Length ? Weather.WeatherNames[i] : Skies[i]);
                SkyMark(b.transform,i,active ? Gold : (i==6 ? Gold : Ice));
                Label(b.transform,b.name,16,88,224,40,21,active ? Gold : White);
            }
            Card(48,480,1344,272);
            clock=Label(panel,TimeLabel(),144,512,1152,72,34,Gold);
            SliderAt(176,592,1088,Weather.TimeOfDay/24,v=>{Weather.AutoCycleTime=false;Weather.SetTime(v*23.999f);});
            for(int i=0;i<=4;i++)Label(panel,$"{i*6:00}:00",128+i*272,656,96,48,19,White);
        }

        void SkyMark(Transform p,int id,Color color)
        {
            void Line(float x,float y,float x2,float y2) => Stroke(p,x,y,x2,y2,3,color);
            if (id==1) Glyph(p,4,128,55,1.8f,color);
            else if (id==7)
            {
                Art(p,star,color,103,34,42,42);
                Art(p,jewel,color,145,24,12,20);
                Art(p,jewel,color,150,56,8,14);
            }
            else if (id==9)
            {
                for(int i=0;i<6;i++)
                {
                    float dx=Mathf.Cos(i*Mathf.PI/3), dy=Mathf.Sin(i*Mathf.PI/3);
                    Line(128,55,128+28*dx,55+28*dy);
                    for(int j=-1;j<=1;j+=2)
                        Line(128+16*dx,55+16*dy,128+22*dx+7*j*dy,55+22*dy-7*j*dx);
                }
            }
            else if (id==5 || id==8)
            {
                for(int i=0;i<3;i++) Line(98+i*7,40+i*14,146-i*6,40+i*14);
                if(id==8) Art(p,star,color,138,48,24,24);
            }
            else if (id==6)
            {
                Art(p,smallRing,color,109,26,38,38);
                Line(94,54,162,54); Line(102,64,154,64); Line(115,74,141,74);
            }
            else
            {
                if(id==0) Art(p,smallRing,color,131,21,33,33);
                Line(96,54,107,40); Line(107,40,116,40); Line(116,40,127,28);
                Line(127,28,141,33); Line(141,33,146,43); Line(146,43,156,46);
                Line(156,46,160,57); Line(160,57,96,57);
                if(id==4)
                {
                    Line(133,58,122,70); Line(122,70,134,70); Line(134,70,123,84);
                }
                else if(id!=0)
                    for(int i=0;i<3;i++) Line(114+i*17,66,110+i*17,id==2 ? 71 : 79);
            }
        }

        sealed class MapViewportController : MonoBehaviour, IScrollHandler, IPointerDownHandler, IBeginDragHandler, IDragHandler
        {
            RectTransform viewport, chart;
            Vector2 grabOffset;
            public float Zoom { get; private set; } = 1f;
            public Vector2 Project(Vector2 pos) => chart.anchoredPosition + pos * Zoom;

            public void Initialize(RectTransform image)
            {
                viewport = (RectTransform)transform;
                chart = image;
            }

            void Move(Vector2 offset)
            {
                Vector2 limit = (chart.sizeDelta * Zoom - viewport.sizeDelta) * .5f;
                chart.anchoredPosition = Vector2.Max(-limit,Vector2.Min(limit,offset));
            }

            public void Reveal(Vector2 pos)
            {
                Vector2 margin = viewport.sizeDelta * .5f - new Vector2(48,76);
                Vector2 projected = Project(pos);
                if (Mathf.Abs(projected.x)>margin.x || Mathf.Abs(projected.y)>margin.y)
                    Move(-pos * Zoom);
            }

            void SetZoom(float target, Vector2 cursor)
            {
                float next = Mathf.Clamp(target,1f,2.2f);
                Vector2 anchored = cursor + (chart.anchoredPosition - cursor) * (next / Zoom);
                Zoom = next;
                chart.localScale = Vector3.one * Zoom;
                Move(anchored);
            }

            public void Step(float delta, Vector2 anchor)
            {
                SetZoom(Zoom+delta,viewport.rect.Contains(anchor) ? anchor : Vector2.zero);
            }

            public void ResetView()
            {
                SetZoom(1f,Vector2.zero);
                Move(Vector2.zero);
            }

            bool Local(PointerEventData e,out Vector2 p) =>
                RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,e.position,e.pressEventCamera,out p);

            public void OnScroll(PointerEventData e)
            {
                if (e.scrollDelta.y != 0f && Local(e,out var p))
                    SetZoom(Zoom+Mathf.Sign(e.scrollDelta.y)*.15f,p);
            }

            public void OnPointerDown(PointerEventData e)
            {
                if (Local(e,out var p)) grabOffset = p - chart.anchoredPosition;
            }

            public void OnDrag(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left && Local(e,out var p)) Move(p-grabOffset);
            }

            // WHY: A pin's Button receives pointer-down first, but the viewport owns its drag.
            public void OnBeginDrag(PointerEventData e)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,e.pressPosition,e.pressEventCamera,out var p))
                    grabOffset = p - chart.anchoredPosition;
            }
        }

        enum MapCategory { All, Combat, Service, Explore }

        static MapCategory Category(SanctuaryLandmark point) => point.id switch
        {
            "RiftBossArena" or "OffshoreBossArena" or "LanternQuay" => MapCategory.Combat,
            "ArtisanForge" or "CafePergola" or "PlazaFountain" or "HarborPergola" or "cafe" => MapCategory.Service,
            _ => MapCategory.Explore
        };

        string CategoryName(MapCategory category) => category switch
        {
            MapCategory.Combat => L("Chiến Đấu","Combat"),
            MapCategory.Service => L("Dịch Vụ","Services"),
            MapCategory.Explore => L("Khám Phá","Explore"),
            _ => L("Tất cả","All")
        };

        static Color PinColor(MapCategory category) => category switch
        {
            MapCategory.Combat => Amber,
            MapCategory.Service => new Color32(97,235,217,255),
            _ => new Color32(255,236,195,255)
        };

        string MapDescription(SanctuaryLandmark point) => point.id switch
        {
            "LanternQuay" => L("Vượt 4 đợt quái và hạ Thống Soái 2204.","Fight four waves and defeat Sovereign 2204."),
            "OffshoreBossArena" => L("Thách đấu Boss 2204 để lập kỷ lục sát thương.","Challenge Boss 2204 for a new damage record."),
            "RiftBossArena" => L("Vượt khe nứt để đối đầu Boss 2204.","Cross the rift to confront Boss 2204."),
            "ArtisanForge" => L("Cường hóa trang bị và rèn Tinh Kiếm.","Upgrade gear and forge the Starblade."),
            "CafePergola" or "cafe" => L("Ghé quán mua bình máu và đá hồn.","Buy potions and Soul Stones at the café."),
            "PlazaFountain" => L("Từ quảng trường, theo cầu ra hai đấu trường.","Follow the bridges to the two arenas."),
            "HarborPergola" => L("Nghỉ chân dưới mái vòm nhìn ra cảng.","Rest beneath the arches overlooking the port."),
            "WinterGarden" => L("Dạo vườn hoa phía tây quảng trường.","Stroll through the garden west of the plaza."),
            "EastOverlook" => L("Ngắm toàn cảnh đảo từ sườn đồi phía đông.","Look across the island from the eastern hill."),
            "WestOverlook" => L("Ngắm hoàng hôn bên vách đá phía tây.","Watch the sunset from the western cliffs."),
            "NorthRidge" => L("Nhìn xuống khe nứt từ sống núi phía bắc.","Look down on the rift from the northern ridge."),
            "ObservatorySpire" => L("Lên đỉnh tháp để quan sát hai cây cầu.","Survey both bridges from the top of the spire."),
            _ => State.GetLandmarkName(point)
        };

        int TrackedIndex(SanctuaryLandmark[] points)
        {
            if (points != null && trackedLandmark >= 0)
                for (int i=0;i<points.Length;i++)
                    if (points[i].index == trackedLandmark) return i;
            return -1;
        }

        void Pulse(RectTransform pulse)
        {
            float scale = D.reducedMotion ? 1f : 1f+.09f*Mathf.Sin(Time.unscaledTime*3.2f);
            pulse.localScale = Vector3.one * scale;
        }

        void Visit(SanctuaryLandmark point, bool battle)
        {
            if (Boss.IsInCampaign)
            {
                Toast(L("Đang trong trận","Battle in progress"));
                return;
            }
            var challenge = point.id == "LanternQuay" ? GameModeType.Campaign : GameModeType.WorldBoss;
            if (battle)
            {
                mode = challenge;
                if (mode == GameModeType.Campaign) ch = st = diff = 0;
                Launch();
                return;
            }
            Vector3 destination = point.position;
            if (point.id is "OffshoreBossArena" or "LanternQuay")
                destination = Boss.TryGetBeaconPosition(challenge,out var beacon)
                    ? beacon + Vector3.back * 1.5f : destination + Vector3.up * OffshoreArena.DeckHeight;
            Go(M.Play);
            Combat.TeleportTo(destination,point.yaw);
            State.RecordLandmarkVisited(point.index);
            SanctuaryAudio.PlayTravelChime();
        }

        const float ChartSize = 740f, ChartHeight = 600f;

        MapViewportController ChartViewport()
        {
            var bezel = Card(48,128,ChartSize+24,ChartHeight+24);
            var surface = Art(bezel,null,Ink,12,12,ChartSize,ChartHeight);
            surface.raycastTarget = true;
            var viewport = surface.rectTransform;
            Center(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var chart = Art(viewport,MinimapMapTexture,Color.white,0,0,ChartSize,ChartSize).rectTransform;
            Center(chart);
            var controller = viewport.gameObject.AddComponent<MapViewportController>();
            controller.Initialize(chart);
            for (int i=0;i<4;i++)
            {
                bool right = (i&1)!=0, bottom = (i&2)!=0;
                float x = right ? ChartSize+12 : 12, y = bottom ? ChartHeight+12 : 12;
                float dx = right ? -1 : 1, dy = bottom ? -1 : 1;
                Stroke(bezel,x,y,x+dx*ChartSize*.5f,y,1,KeyGold);
                Stroke(bezel,x,y,x,y+dy*ChartHeight*.5f,1,KeyGold);
                Stroke(bezel,x+dx*32,y,x,y+dy*32,2,KeyGold);
                Art(bezel,jewel,Ink,x+dx*16-8,y+dy*16-8,16,16);
                Art(bezel,jewel,KeyGold,x+dx*16-5,y+dy*16-5,10,10);
            }
            void Cardinal(string letter,float x,float y)
            {
                var badge = Art(bezel,disc,Ink,x-16,y-16,32,32);
                Art(badge.transform,ring,KeyGold,0,0,32,32);
                Label(badge.transform,letter,0,0,32,32,18,Gold,false,true);
            }
            Cardinal("N",382,12);
            Cardinal("S",382,612);
            Cardinal("W",12,312);
            Cardinal("E",752,312);
            return controller;
        }

        void ZoomControls(MapViewportController controller,RectTransform selection)
        {
            var bar = Ribbon(controller.transform,564,536,160,48);
            void Step(int direction,float x)
            {
                var button = Bind(Keycap(bar.transform,x,2,44),
                    direction>0 ? L("Phóng to","Zoom in") : L("Thu nhỏ","Zoom out"),()=>controller.Step(.2f*direction,selection.anchoredPosition));
                Stroke(button.transform,13,22,31,22,2,Gold);
                if (direction>0) Stroke(button.transform,22,13,22,31,2,Gold);
            }
            Step(-1,4);
            var reset = Bind(Art(bar.transform,null,Color.clear,52,0,56,48),L("Đặt lại","Reset"),controller.ResetView);
            Label(reset.transform,"1×",0,0,56,48,19,Gold);
            Step(1,112);
        }

        Image ChartPin(Transform viewport,SanctuaryLandmark point,Action click)
        {
            MapCategory group = Category(point);
            Color color = PinColor(group);
            var hit = Bind(Art(viewport,halo,Tint(color,.46f),0,0,44,44),State.GetLandmarkName(point),click);
            Center(hit.rectTransform);
            var pin = hit.transform;
            if (group == MapCategory.Combat)
            {
                Art(pin,jewel,Ink,0,0,44,44);
                Art(pin,jewel,color,2,2,40,40);
                Art(pin,disc,Ink,7,7,30,30);
                Art(pin,ring,color,7,7,30,30);
                if (HudCombatIcon) Art(pin,HudCombatIcon,White,10,10,24,24).preserveAspect = true;
                else Glyph(pin,0,22,22,.7f,color);
            }
            else if (group == MapCategory.Service)
            {
                Art(pin,disc,Ink,5,5,34,34);
                Art(pin,smallRing,color,7,7,30,30);
                Art(pin,jewel,color,15,13,14,18);
                Art(pin,jewel,Ink,19,18,6,8);
            }
            else
            {
                Art(pin,disc,Ink,8,8,28,28);
                Art(pin,ring,color,9,9,26,26);
                Art(pin,jewel,color,18,12,8,20);
                Art(pin,jewel,color,12,18,20,8);
            }
            return hit;
        }

        void Map()
        {
            var points = Weather.Landmarks ?? Array.Empty<SanctuaryLandmark>();
            Art(panel,jewel,Gold,64,48,16,24);
            Label(panel,L("Bản Đồ","World Map"),96,32,240,56,28,White,true,true);
            var counter = Label(panel,"",1056,32,248,56,20,Gold,false,true);
            counter.alignment = TextAlignmentOptions.Right;
            var controller = ChartViewport();
            var viewport = controller.transform;
            if (points.Length == 0)
            {
                Label(panel,L("Chưa có địa danh","No locations"),832,368,552,64,22,Muted);
                return;
            }

            float scale = ChartSize / (2f * Mathf.Max(1f,MinimapHalfExtent));
            Vector2 ChartPoint(Vector3 worldPos) => (new Vector2(worldPos.x,worldPos.z)-MinimapWorldCenter)*scale;

            // WHY: The two overlooks and the north ridge are beyond the painted 144 m square.
            Vector2 Project(Vector2 pos)
            {
                Vector2 p = controller.Project(pos);
                if (Mathf.Max(Mathf.Abs(pos.x),Mathf.Abs(pos.y)) <= ChartSize*.5f) return p;
                float edge = Mathf.Max(Mathf.Abs(p.x)/330f,Mathf.Abs(p.y)/260f);
                p /= Mathf.Max(1f,edge);
                // WHY: Leave room for the compass letters and the rift directly below north.
                if (Mathf.Abs(p.x)<56f) p.x = Mathf.Sign(p.x)*56f;
                else if (Mathf.Abs(p.y)<48f) p.y = Mathf.Sign(p.y)*48f;
                return p;
            }

            var cone = Art(viewport,viewConeSprite,White,0,0,176,176).rectTransform;
            Center(cone);
            var selection = Box(viewport,0,0,56,56);
            Center(selection);
            Art(selection,halo,Tint(Amber,.58f),-12,-12,80,80);
            Art(selection,ring,Ink,-1,-1,58,58);
            Art(selection,ring,KeyGold,0,0,56,56);
            for (int i=0;i<4;i++)
            {
                float angle = i*Mathf.PI*.5f;
                Art(selection,jewel,KeyGold,24+28*Mathf.Cos(angle),23+28*Mathf.Sin(angle),8,10);
            }

            int selected = previewArena ? -1 : TrackedIndex(points);
            previewArena = false;
            if (selected<0) selected = Mathf.Max(0,Array.FindIndex(points,p=>p.id=="LanternQuay"));
            var detail = Card(832,128,560,240);
            var badge = Ribbon(detail,32,24,136,32);
            var category = Label(badge.transform,"",0,0,136,32,17,Gold);
            var visited = Label(detail,"",184,24,344,32,18,Jade);
            visited.alignment = TextAlignmentOptions.Right;
            var title = Label(detail,"",32,64,408,48,26,White,true,true);
            title.fontSizeMin = 22;
            var meters = Label(detail,"",448,64,80,48,21,Gold);
            meters.alignment = TextAlignmentOptions.Right;
            var description = Label(detail,"",32,112,496,32,18,Muted,true);
            Art(detail,null,Hairline,32,152,496,1);
            var travel = ButtonAt(detail,L("Dịch Chuyển","Travel"),32,168,160,48,()=>Visit(points[selected],false),true);
            var track = Art(detail,card,new Color32(15,22,35,236),200,168,168,48);
            Frame(track.transform,168,48,Tint(Gold,.58f),4.4f);
            var trackText = Label(track.transform,"",0,0,144,48,18,Gold);
            trackText.fontSizeMin = 15;
            Center(trackText.rectTransform);
            Bind(track,"",ToggleTrack);
            var fight = ButtonAt(detail,L("Vào Trận","Enter Battle"),376,168,152,48,()=>Visit(points[selected],true));
            firstFocus = track.gameObject;
            Label(panel,L("Địa danh","Locations"),848,376,360,40,21,Gold,true,true);
            var listCount = Label(panel,"",1264,376,112,40,18,Muted);
            listCount.alignment = TextAlignmentOptions.Right;

            const int listHeight = 320, rowHeight = 48;
            var list = Art(panel,null,Tint(Ink,.52f),832,424,560,listHeight);
            list.raycastTarget = true;
            list.gameObject.AddComponent<RectMask2D>();
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;
            scroll.inertia = !D.reducedMotion;
            var content = Box(list.transform,0,0,544,listHeight);
            scroll.content = content;
            var thumb = Art(list.transform,null,KeyGold,552,0,4,80).rectTransform;
            var entries = new (RectTransform pin,Vector2 pos,Image row,Image bar,TMP_Text label,TMP_Text distance)[points.Length];
            for (int i=0;i<points.Length;i++)
            {
                int index = i;
                var point = points[i];
                string name = State.GetLandmarkName(point);
                var pos = ChartPoint(point.position);
                var pin = ChartPin(viewport,point,()=>Select(index,false));
                if (Mathf.Max(Mathf.Abs(pos.x),Mathf.Abs(pos.y)) > ChartSize*.5f)
                {
                    var bearing = Art(pin.transform,arrowSprite,White,0,0,16,16).rectTransform;
                    Center(bearing);
                    bearing.anchoredPosition = pos.normalized * 22f;
                    bearing.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(pos.x,pos.y)*Mathf.Rad2Deg);
                }
                var row = Bind(Art(content,null,Color.clear,8,0,536,rowHeight),name,()=>Select(index,true));
                var bar = Art(row.transform,null,Amber,0,6,4,36);
                Art(row.transform,null,Hairline,16,47,504,1);
                var group = Category(point);
                Art(row.transform,group==MapCategory.Service ? smallRing : group==MapCategory.Combat ? jewel : star,
                    PinColor(group),16,16,16,16);
                var label = Label(row.transform,name,48,0,360,rowHeight,18,White,true);
                row.GetComponent<Button>().targetGraphic = label;
                var distance = Label(row.transform,"",416,0,104,rowHeight,18,Muted);
                distance.alignment = TextAlignmentOptions.Right;
                entries[i] = (pin.rectTransform,pos,row,bar,label,distance);
            }
            var arrow = Art(viewport,arrowSprite,White,0,0,32,32).rectTransform;
            Center(arrow);
            ZoomControls(controller,selection);

            var chips = new Action<bool>[4];
            for (int i=0;i<chips.Length;i++)
            {
                var group = (MapCategory)i;
                string caption = CategoryName(group);
                chips[i] = GildedTab(panel,caption,352+i*160,36,152,48,()=>Filter(group));
            }

            void UpdateTrack()
            {
                bool pinned = points[selected].index == trackedLandmark;
                track.name = trackText.text = pinned ? L("Bỏ Ghim","Unpin") : L("Ghim Đường Đi","Track");
                trackText.color = pinned ? Jade : Gold;
            }

            void ToggleTrack()
            {
                int index = points[selected].index;
                trackedLandmark = trackedLandmark == index ? -1 : index;
                UpdateTrack();
            }

            void RevealRow(RectTransform row)
            {
                float y = -row.anchoredPosition.y - rowHeight*.5f;
                float offset = Mathf.Clamp(content.anchoredPosition.y,y+rowHeight-listHeight,y);
                scroll.StopMovement();
                content.anchoredPosition = new Vector2(0,Mathf.Max(0,offset));
            }

            void Select(int index,bool reveal)
            {
                selected = index;
                var point = points[index];
                var group = Category(point);
                category.color = ElementInk(PinColor(group));
                category.text = CategoryName(group);
                title.text = State.GetLandmarkName(point);
                description.text = MapDescription(point);
                bool known = D.foundLandmarks.Contains(point.index);
                visited.text = known ? L("Đã khám phá","Discovered") : L("Chưa tới","Unvisited");
                visited.color = known ? Jade : Muted;
                bool combat = group == MapCategory.Combat;
                fight.gameObject.SetActive(combat);
                travel.rectTransform.sizeDelta = new Vector2(combat ? 160 : 240,48);
                travel.rectTransform.anchoredPosition = new Vector2(combat ? 112 : 152,-192);
                track.rectTransform.sizeDelta = new Vector2(combat ? 168 : 240,48);
                track.rectTransform.anchoredPosition = new Vector2(combat ? 284 : 408,-192);
                UpdateTrack();
                for (int i=0;i<entries.Length;i++)
                {
                    bool active = i==index;
                    var entry = entries[i];
                    entry.bar.enabled = active;
                    entry.row.color = active ? Tint(Amber,.13f) : Color.clear;
                    entry.label.color = active ? Amber : White;
                    entry.distance.color = active ? Amber : Muted;
                }
                RevealRow(entries[index].row.rectTransform);
                if (reveal) controller.Reveal(entries[index].pos);
                meters.SetText("{0}m",Mathf.RoundToInt(Vector3.Distance(Combat.transform.position,point.position)));
            }

            void Filter(MapCategory filter)
            {
                for (int i=0;i<chips.Length;i++) chips[i]((MapCategory)i == filter);
                int count = 0, first = -1;
                for (int i=0;i<points.Length;i++)
                {
                    bool visible = filter == MapCategory.All || Category(points[i]) == filter;
                    entries[i].row.gameObject.SetActive(visible);
                    entries[i].pin.gameObject.SetActive(visible);
                    if (!visible) continue;
                    if (first<0) first=i;
                    entries[i].row.rectTransform.anchoredPosition = new Vector2(276,-rowHeight*(count+.5f));
                    count++;
                }
                listCount.SetText("{0} / {1}",count,points.Length);
                content.sizeDelta = new Vector2(544,Mathf.Max(listHeight,count*rowHeight));
                content.anchoredPosition = Vector2.zero;
                thumb.gameObject.SetActive(content.sizeDelta.y>listHeight);
                thumb.sizeDelta = new Vector2(4,listHeight*listHeight/content.sizeDelta.y);
                detail.gameObject.SetActive(count>0);
                selection.gameObject.SetActive(count>0);
                if (first<0) return;
                int next = entries[selected].row.gameObject.activeSelf ? selected : first;
                Select(next,filter!=MapCategory.All || controller.Zoom>1f);
            }

            counter.SetText(L("Khám Phá {0}/{1}","Discovered {0}/{1}"),D.foundLandmarks.Count,SanctuaryGameState.LandmarkCount);
            Filter(MapCategory.All);
            Vector3 previous = Vector3.positiveInfinity;
            Vector2 lastOffset = Vector2.positiveInfinity;
            float lastZoom = 0;
            GameObject lastFocus = null;
            refreshMap = () =>
            {
                Vector3 player = Combat.transform.position;
                var focus = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                bool moved = player != previous;
                Vector2 offset = controller.Project(Vector2.zero);
                bool chartMoved = lastOffset != offset || lastZoom != controller.Zoom;
                for (int i=0;i<entries.Length;i++)
                {
                    var entry = entries[i];
                    // WHY: Only the chart scales. Its sibling markers retain their screen-sized hit areas.
                    if (chartMoved) entry.pin.anchoredPosition = Project(entry.pos);
                    if (moved)
                    {
                        int m = Mathf.RoundToInt(Vector3.Distance(player,points[i].position));
                        entry.distance.SetText("{0}m",m);
                        if (i==selected) meters.SetText("{0}m",m);
                    }
                    if (focus && focus!=lastFocus && focus==entry.row.gameObject) RevealRow(entry.row.rectTransform);
                }
                previous = player;
                lastOffset = offset;
                lastZoom = controller.Zoom;
                lastFocus = focus;
                thumb.anchoredPosition = new Vector2(552,-content.anchoredPosition.y*listHeight/content.sizeDelta.y);
                selection.anchoredPosition = entries[selected].pin.anchoredPosition;
                Pulse(selection);
                arrow.anchoredPosition = cone.anchoredPosition = Project(ChartPoint(player));
                arrow.localRotation = Quaternion.Euler(0,0,-Combat.transform.eulerAngles.y);
                cone.localRotation = view ? Quaternion.Euler(0,0,-view.transform.eulerAngles.y) : arrow.localRotation;
                cone.localScale = Vector3.one*Mathf.Sqrt(controller.Zoom);
            };
            refreshMap();
        }

        void ShopForge()
        {
            Heading(L("Cửa Hàng & Lò Rèn","Shop & Forge"));
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                TabAt(panel, L("Cửa Hàng|Lò Rèn","Shop|Forge").Split('|')[i],
                    48 + i * 336, 128, 320, 56, () => { if (shopTab!=n) { shopTab=n; Changed(); } }, shopTab == i);
            }
            if (shopTab == 0)
            {
                int[] icons = { 0, 5, 4, 2 };
                for (int i = 0; i < icons.Length; i++)
                {
                    var item = State.ShopItems[i];
                    var c = Card(48+i%2*680,208+i/2*280,664,264);
                    Color accent = i switch { 0=>Gold, 1=>Red, 2=>Violet, _=>Jade };
                    if (item.potionBonus>0) ShowcaseIcon(c,PotionElixirIcon,Red,24,32,200);
                    else ShowcaseIcon(c,Icon(RuneIcons,icons[i]),accent,24,32,200);
                    Label(c,L(item.nameVi,item.nameEn),248,32,384,56,25,White,true,true);
                    string description = item.potionBonus>0 ? L("+1 Bình vào túi (H)","+1 Potion in bag (H)") :
                        L(item.descVi,item.descEn);
                    Label(c,description,248,88,384,48,19,Ice,true);
                    Art(c,null,Hairline,248,152,384,1);
                    Chip(c,item.costCoins+L(" Vàng"," Gold"),248,184,160,Gold);
                    ButtonAt(c,L("Mua","Buy"),432,176,200,56,()=>
                    {
                        if (State.BuyItem(item.id))
                            Toast(L("Đã mua ","Bought ") + L(item.nameVi,item.nameEn));
                        else
                        {
                            SanctuaryAudio.PlayError();
                            Toast(item.potionBonus > SanctuaryGameState.MaxPotions - State.Potions
                                ? L("Túi bình đã đầy","Potion bag full") : L("Không đủ Vàng","Not enough Gold"));
                        }
                    }, true);
                }
            }
            else
            {
                var forgeList = new (string name, string desc, int gold, int dust, int souls, string id, Sprite ic)[]
                {
                    (L("Tinh Kiếm","Starblade"),
                     ActiveHeroName()+L("   ·   Bậc 1","   ·   Rank 1"),
                     240, 20, 4, "starblade_forged",
                     Icon(EquipmentIcons,0)),
                    (L("Thánh Vật Hải Cảng","Harbor Sanctuary Relic"),
                     L("Vũ khí tầm xa   ·   Bậc 1","Ranged weapon   ·   Rank 1"),
                     200, 15, 3, "harbor_relic",
                     Icon(EquipmentIcons,5))
                };
                for (int i = 0; i < forgeList.Length; i++)
                {
                    int slot=i;
                    var fg = forgeList[slot];
                    var c = Card(48+i*680,208,664,544);
                    ShowcaseIcon(c,fg.ic,i==0 ? Gold : Ice,216,16,232);
                    Label(c,fg.name,32,264,600,56,29,Gold,false,true);
                    Label(c,fg.desc,32,320,600,48,19,White);
                    Chip(c,$"{fg.gold} {L("Vàng","Gold")}    ·    {fg.dust} {L("Bụi","Dust")}    ·    {fg.souls} {L("Đá Hồn","Souls")}",
                        80,384,504,Gold);
                    // WHY: Save normalization drops forge IDs but retains weapon ranks.
                    bool Acquired() => D.upgrades[slot] >= 1 || D.ownedRelics.Contains(fg.id);
                    if (Acquired())
                        Label(c,L("Đã sở hữu","Owned"),152,448,360,64,22,Jade);
                    else
                        ButtonAt(c,L("Rèn Ngay","Forge Now"),152,448,360,64,()=>
                        {
                            if (Acquired()) return;
                            if (D.coins < fg.gold || D.runeDust < fg.dust || D.soulStones < fg.souls)
                            { Toast(L("Thiếu nguyên liệu rèn","Missing forge materials")); return; }
                            D.coins -= fg.gold; D.runeDust -= fg.dust; D.soulStones -= fg.souls;
                            D.ownedRelics.Add(fg.id);
                            D.upgrades[slot] = Math.Max(D.upgrades[slot], 1);
                            State.NotifyStateChanged();
                            Toast(L("Rèn thành công ","Forged ") + fg.name + "!");
                        }, true);
                }
            }
        }

        void Settings()
        {
            Heading(L("Cài Đặt","Settings"));
            Card(48,128,1344,440);
            float Row(int index,string name)
            {
                float y = 144+index*72;
                if (index>0) Art(panel,null,Hairline,96,y-8,1248,1);
                Label(panel,name,104,y,384,56,21,White,true);
                return y;
            }

            void Choice(int index,string title,string left,string right,bool selected,Action<bool> set)
            {
                float y = Row(index,title);
                void Select(bool value)
                {
                    if (value == selected) return;
                    set(value);
                    State.NotifyStateChanged();
                }
                var a = ButtonAt(panel,left,520,y,400,56,()=>Select(true),selected);
                var b = ButtonAt(panel,right,936,y,400,56,()=>Select(false),!selected);
                if (index==0) firstFocus = (selected ? a : b).gameObject;
            }

            void Percent(int index,string title,float value,Action<float> set,float min=0f,float max=1f)
            {
                float y = Row(index,title);
                var readout = Label(panel,"",1224,y,112,56,21,KeyGold);
                readout.alignment = TextAlignmentOptions.Right;
                readout.SetText("{0}%",Mathf.RoundToInt(value*100));
                SliderAt(536,y,664,value,v=>
                {
                    int percent = Mathf.RoundToInt(v*100);
                    readout.SetText("{0}%",percent);
                    // WHY: The saved properties notify synchronously while the slider owns the pointer.
                    adjustingSlider = true;
                    try { set(percent*.01f); }
                    finally { adjustingSlider = false; }
                },min,max);
            }

            Choice(0,L("Ngôn ngữ","Language"),"Tiếng Việt","English",D.vietnamese,v=>D.vietnamese=v);
            Choice(1,L("Kiểu xoay camera","Camera control"),L("Tự do (Alt hiện chuột)","Free look (Alt for cursor)"),
                L("Giữ chuột phải","Hold right mouse"),D.freeLookCamera,v=>D.freeLookCamera=v);
            Percent(2,L("Độ nhạy chuột","Mouse sensitivity"),State.CameraSensitivity,v=>State.CameraSensitivity=v,.25f,2.5f);
            Percent(3,L("Cường độ rung","Camera shake"),State.ShakeStrength,v=>State.ShakeStrength=v);
            Choice(4,L("Giảm chuyển động","Reduced motion"),L("Bật","On"),L("Tắt","Off"),D.reducedMotion,v=>D.reducedMotion=v);
            Percent(5,L("Âm lượng","Volume"),D.volume,v=>SanctuaryAudio.SetVolume(D.volume=v));

            var keys = Card(48,584,1344,104);
            Label(keys,L("Bảng Phím Tắt","Keyboard"),24,8,192,88,20,Gold,true,true);
            Art(keys,null,Hairline,224,16,1,72);
            void Hint(int x,int y,int w,string key,string action)
            {
                int size = key.Length>6 ? 120 : key.Length>3 ? 88 : 56;
                var cap = Ribbon(keys,x,y,size,36);
                Label(cap.transform,key,0,0,size,36,17,KeyGold);
                Label(keys,action,x+size+8,y,w-size-8,36,18,White,true);
            }
            Hint(248,12,216,"WASD",L("Di chuyển","Move"));
            Hint(464,12,200,"LMB/K",L("Đánh","Attack"));
            Hint(664,12,224,"Q/E/X/R",L("Kỹ năng","Skills"));
            Hint(888,12,216,"Shift",L("Lướt","Dash"));
            Hint(1104,12,216,"H",L("Bình máu","Potion"));
            Hint(248,56,216,"F",L("Tương tác","Interact"));
            Hint(464,56,200,"Alt",L("Chuột","Cursor"));
            Hint(664,56,224,"J/C/V/T/M",L("Bảng","Menus"));
            Hint(888,56,216,"Esc",L("Đóng","Close"));
            if (back==M.Play && !Boss.IsInCampaign)
                ButtonAt(panel,L("Màn Hình Chính","Title Screen"),504,704,432,56,()=>Go(M.Title));
        }
    }
}
