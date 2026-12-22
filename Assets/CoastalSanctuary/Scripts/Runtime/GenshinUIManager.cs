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

    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class GenshinUIManager : MonoBehaviour
    {
        public Sprite LoadingArtwork;
        public Font HeadingFont;
        public Font BodyFont;
        public TMP_FontAsset HeadingTmpFont;
        public TMP_FontAsset BodyTmpFont;
        public Sprite MinimapMapTexture;
        public Vector2 MinimapWorldCenter = new Vector2(0f, -18f);
        public float MinimapHalfExtent = 72f;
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
        Sprite glass, metal, card, disc, ring, jewel, fade, halo, star, emptyStar, vignette, pill, smallRing, chartRing;
        Sprite viewConeSprite, arrowSprite, centerFade, questScrim;
        const float MapPixels = 448f;
        static readonly Color Amber = new Color32(247,185,91,255);
        static readonly Color Hairline = new Color(1, .93f, .78f, .23f);
        static readonly Color Violet = new Color32(200, 164, 255, 255);
        static readonly string[] Difficulties = { "Normal", "Hard", "Hell" };
        static Color Tint(Color color, float opacity) => new Color(color.r, color.g, color.b, opacity);
        static Color OnSurface(bool selected, Color normal, bool useGoldBtn = true) =>
            selected ? (useGoldBtn ? new Color32(255,244,214,255) : Ink) : normal;
        static Sprite Icon(Sprite[] icons, int index) => icons != null && (uint)index < icons.Length ? icons[index] : null;
        readonly System.Collections.Generic.List<Sprite> assets = new();
        M screen, back = M.Title;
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
        Action refreshMap;
        Image load, hp, energy, bossHp, balance, travelFade;
        GameObject bossBackdrop, warTable;
        RectTransform needle, viewCone, minimapLayer;
        readonly Image[] sigils = new Image[5], sweep = new Image[5];
        int heroMaxHp;
        Image bossGuard, bossAttack;
        TMP_Text dashKey, encounter;
        readonly TMP_Text[] timers = new TMP_Text[5], numbers = new TMP_Text[20];
        RectTransform[] dots;
        Camera view;
        float hideAt;
        const int hero = 0;
        int Rank(int h) => D.heroes[h].stars;
        HeroStats Stats(int h) => State.GetHeroStats(h);

        void Awake()
        {
            bodyTmp = BodyTmpFont ? BodyTmpFont : TMP_Settings.defaultFontAsset;
            headingTmp = HeadingTmpFont ? HeadingTmpFont : bodyTmp;
            glass = Make(Shape.Glass); metal = Make(Shape.Metal); disc = Make(Shape.Disc); ring = Make(Shape.Ring);
            jewel = Make(Shape.Jewel); fade = Make(Shape.Fade); halo = Make(Shape.Halo); star = Make(Shape.Star); card = Make(Shape.Card);
            emptyStar = Make(Shape.EmptyStar); vignette = Make(Shape.Vignette); pill = Make(Shape.Pill);
            smallRing = Make(Shape.SmallRing); chartRing = Make(Shape.ChartRing);
            viewConeSprite = Make(Shape.ViewCone); arrowSprite = Make(Shape.Arrow); centerFade = Make(Shape.CenterFade);
            questScrim = Make(Shape.QuestScrim);
            var root = new GameObject("Afterlight", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            canvas.pixelPerfect = true;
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
            Boss.OnRewardsGranted += Reward;
            ready = true;
            Equip();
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

        void Changed() => dirty = true;
        void SyncPause(M mode)
        {
            bool blocking = mode is M.Settings or M.Map or M.Shop or M.Heroes or M.Campaign
                or M.Inventory or M.Quests or M.System || (mode == M.TimeWeather && Boss && Boss.IsInCampaign);
            if (blocking == paused) return;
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
            if(Boss){Boss.OnModeFinished -= Finish;Boss.OnRewardsGranted -= Reward;}
            if(solid) Destroy(solid);
            foreach (var sprite in assets) { Destroy(sprite.texture); Destroy(sprite); }
        }

        enum Shape { Glass, Metal, Disc, Ring, Jewel, Fade, Halo, Star, Card, EmptyStar, Vignette, Pill, SmallRing, ChartRing, ViewCone, Arrow, CenterFade, QuestScrim }

        Sprite Make(Shape kind)
        {
            bool panelKind = kind is Shape.Glass or Shape.Metal or Shape.Card or Shape.Pill;
            int n = kind == Shape.ChartRing ? 512 : panelKind ? 256 : kind == Shape.Arrow ? 128 : 192;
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
                    float radius = kind switch { Shape.Glass => 20, Shape.Metal => 9, Shape.Pill => 32, _ => 12 };
                    float dx = Mathf.Max(0, radius-a), dy = Mathf.Max(0, radius-b);
                    float edge = Mathf.Min(Mathf.Min(a,b),radius-Mathf.Sqrt(dx*dx+dy*dy));
                    c = kind switch
                    {
                        Shape.Glass => Color.Lerp(new Color32(10,16,28,239), new Color32(24,36,54,225), v),
                        Shape.Metal => Color.Lerp(new Color32(219,192,145,255), new Color32(255,244,217,255), v),
                        Shape.Pill => Color.white,
                        _ => Color.Lerp(new Color32(20,30,46,207), new Color32(46,63,85,175), v)
                    };
                    if (kind != Shape.Pill)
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
                else if (kind == Shape.QuestScrim)
                {
                    float edge = Mathf.Min(1f-u,Mathf.Min(v,1-v));
                    c = Tint(Ink,.92f*Mathf.SmoothStep(0,1,edge*5f));
                }
                else if (kind == Shape.CenterFade)
                {
                    float hFade = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                    c = new Color(0.025f, 0.038f, 0.072f, Mathf.SmoothStep(0,1,hFade*1.6f) * .84f);
                }
                else c.a = kind switch
                {
                    Shape.Disc => Mathf.Clamp01((1-r)*96),
                    Shape.Ring => Mathf.Clamp01((.019f-Mathf.Abs(r-.974f))*88),
                    Shape.SmallRing => Mathf.Clamp01((.108f-Mathf.Abs(r-.88f))*18),
                    Shape.ChartRing => Mathf.Clamp01((.006f-Mathf.Abs(r-.99f))*216),
                    Shape.Jewel => Mathf.Clamp01((.5f-Mathf.Abs(u-.5f)-Mathf.Abs(v-.5f))*n),
                    Shape.Fade => Mathf.Pow(1-u,1.55f),
                    Shape.Halo => Mathf.Pow(Mathf.Max(0,1-r*r),2),
                    Shape.Vignette => (1-v)*(1-v),
                    _ => Mathf.SmoothStep(0,1,u)
                };
                pixels[y*n+x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var result = Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,100,0,
                SpriteMeshType.FullRect,panelKind ? Vector4.one*(kind == Shape.Pill ? 33 : kind == Shape.Glass ? 24 : 15) : Vector4.zero);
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
            if (s && (s == glass || s == metal || s == card || s == UiBtnGold || s == UiCardFrame || s == UiModalFrame))
            {
                image.type = s == UiBtnGold ? Image.Type.Simple : Image.Type.Sliced;
                if (s == UiBtnGold) image.preserveAspect = false;
                image.pixelsPerUnitMultiplier = (s == UiCardFrame || s == UiModalFrame)
                    ? 1.5f
                    : Mathf.Clamp(canvas.scaleFactor,.75f,1.5f);
            }
            if (s && s == pill)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 66 / Mathf.Min(w,h);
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
            t.fontSizeMin = Mathf.Min(size,14);
            t.fontSizeMax = size;
            t.textWrappingMode = (value != null && value.IndexOf('\n') >= 0)
                ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        Transform Card(float x,float y,float w,float h)
        {
            var root = Art(panel,card,White,x,y,w,h).transform;
            if (UiCardFrame) Art(root,UiCardFrame,White,0,0,w,h);
            return root;
        }

        Image TileButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,bool selected=false)
        {
            Color frameTint = selected ? new Color32(255, 224, 152, 255) : new Color(0.86f, 0.80f, 0.68f, 0.85f);
            Color fillTint = selected ? new Color(0.18f, 0.14f, 0.08f, 0.94f) : new Color(0.05f, 0.08f, 0.14f, 0.88f);
            var bg = Art(p,UiCardFrame ? UiCardFrame : card,frameTint,x,y,w,h);
            var fill = Art(bg.transform,glass,fillTint,8,8,w-16,h-16);
            fill.transform.SetAsFirstSibling();
            if (selected)
            {
                var glow = Art(bg.transform,halo,new Color(0.95f,0.75f,0.34f,0.22f),4,4,w-8,h-8);
                glow.transform.SetSiblingIndex(1);
            }
            Bind(bg,name,click,selected);
            if (!string.IsNullOrEmpty(name))
                Label(bg.transform,name,16,0,w-32,h,h<=50 ? 17 : 19,selected ? Gold : White);
            return bg;
        }

        Image ButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,bool hot=false)
        {
            Sprite btnSprite = hot ? (UiBtnGold ? UiBtnGold : metal) : (UiCardFrame ? UiCardFrame : card);
            var bg = Art(p,btnSprite,Color.white,x,y,w,h);
            if (!hot && UiCardFrame)
            {
                var fill = Art(bg.transform,glass,new Color(.05f,.08f,.14f,.86f),4,4,w-8,h-8);
                fill.transform.SetAsFirstSibling();
            }
            Bind(bg,name,click,hot);
            Color labelCol = hot
                ? (UiBtnGold ? new Color32(255,244,214,255) : Ink)
                : White;
            if (name.Length > 0) Label(bg.transform,name,16,0,w-32,h,h<=50 ? 17 : 19,labelCol);
            return bg;
        }

        Image Bind(Image bg, string name, Action click, bool hot = false)
        {
            bg.name = name; bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = hot ? new Color(1.08f,1.06f,1.02f) : new Color(1.32f,1.34f,1.44f);
            colors.pressedColor = new Color(.78f,.82f,.88f);
            colors.fadeDuration = D.reducedMotion ? 0 : .08f;
            b.colors = colors;
            b.onClick.AddListener(() => { SanctuaryAudio.PlayUiClick(); click(); });
            return bg;
        }

        void TabAt(Transform p,string name,float x,float y,float w,float h,Action click,bool active)
        {
            var hit = Bind(Art(p,active ? halo : null,active ? Tint(Gold,.14f) : Color.clear,x,y,w,h),name,click);
            var text = Label(hit.transform,name,16,0,w-32,h-16,21,active ? Gold : Muted);
            hit.GetComponent<Button>().targetGraphic = text;
            if (active && UiTabActive)
                Art(hit.transform,UiTabActive,Color.white,8,h-16,w-16,16).preserveAspect = false;
            else if (active && UiDividerGold)
                Art(hit.transform,UiDividerGold,Color.white,8,h-16,w-16,16).preserveAspect = false;
            else
            {
                Art(hit.transform,null,active ? Gold : Hairline,8,h-3,w-16,active ? 2 : 1);
                if (active) Art(hit.transform,jewel,Gold,w/2-6,h-8,12,12);
            }
        }

        Image Ribbon(Transform parent,float x,float y,float w,float h)
        {
            var bg = Art(parent,pill,new Color(.035f,.052f,.095f,.91f),x,y,w,h);
            float hairline = Mathf.Max(1,1/canvas.scaleFactor);
            Art(bg.transform,null,Tint(Gold,.64f),h/2,1,w-h,hairline);
            Art(bg.transform,null,Tint(Gold,.40f),h/2,h-1-hairline,w-h,hairline);
            return bg;
        }

        void Chip(Transform parent,string text,float x,float y,float w,Color tint)
        {
            var bg = Ribbon(parent,x,y,w,40);
            Label(bg.transform,text,8,0,w-16,40,17,tint);
        }

        void Stars(Transform parent,int count,int total,float cx,float y,float size,bool hot=false)
        {
            float step = size+4;
            for (int i=0;i<total;i++)
                Art(parent,i<count ? star : emptyStar,OnSurface(hot,i<count ? Gold : Muted),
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

        Image Portrait(Transform p,int index,float x,float y,float size)
        {
            var cut = Art(p,disc,Color.white,x+3,y+3,size-6,size-6);
            cut.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var s = Icon(HeroPortraits,index);
            if (s)
            {
                float scale = (size-6)/Mathf.Min(s.rect.width,s.rect.height);
                Vector2 dim = s.rect.size*scale;
                Art(cut.transform,s,Color.white,(size-6-dim.x)/2,(size-6-dim.y)/2,dim.x,dim.y);
            }
            else Label(cut.transform,State.Heroes[index].name.Substring(0,1),0,0,size-6,size-6,28,White);
            return Art(p,ring,Gold,x,y,size,size);
        }

        void Equip() => Combat.SetActiveHeroModel(hero);

        void Go(M target)
        {
            if (!HasSystems) return;
            if(screen==M.Settings && target!=M.Settings)State.Save();
            if (Combat.ActiveMode == M.Title || Combat.ActiveMode == M.Play) back = Combat.ActiveMode;
            if (target == M.Loading) started = Time.unscaledTime;
            if (target == M.Campaign && !Boss.IsInCampaign) State.RefreshDailyProgress();
            Combat.SetMode(target);
            SyncPause(Combat.ActiveMode);
            dirty = true;
        }

        public void OpenModalForPreview(string modalName)
        {
            tab = modalName == "runes" ? 2 : modalName == "heroes" ? 1 : 0;
            shopTab = modalName == "forge" ? 1 : 0;
            ShowScreenForCapture(modalName switch
            {
                "modes" => "Campaign", "heroes" or "runes" => "Heroes",
                "shop" or "forge" => "Shop",
                "weather" => "TimeWeather", "none" => "Play", _ => modalName
            },-1,tab);
        }

        public void ShowNotice(string message) => Toast(message);

        public void ShowScreenForCapture(string modeName,int heroIdx=-1,int tabIdx=0)
        {
            if (!HasSystems || !Enum.TryParse(modeName,true,out M target)) return;
            preview = target == M.Loading || !ready;
            Go(target);
            if (target == M.Loading) started -= 1.1f;
            tab = Mathf.Clamp(tabIdx,0,2);
            if (ready) { Draw(); Canvas.ForceUpdateCanvases(); }
        }

        bool CanOpenWarTable => Combat.ActiveMode == M.Play && Combat.PlayerHp>0 &&
            !Boss.IsInCampaign && Combat.NearWarTable;

        void OpenWarTable()
        {
            if (CanOpenWarTable) Go(M.Campaign);
        }

        void Update()
        {
            if (!ready || !HasSystems || SanctuaryPlaytestCapture.Requested || Combat.ActiveMode != M.Play) return;
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && CanOpenWarTable)
            {
                OpenWarTable();
                return;
            }
        }

        void LateUpdate()
        {
            if (!ready) return;
            if (!HasSystems) { enabled=false; return; }
            if (area != Screen.safeArea && Screen.safeArea.width>0) Resize();
            if (dirty || screen != Combat.ActiveMode) Draw();
            float travel = (Time.unscaledTime - Combat.LastTravelTime) / .24f;
            travelFade.enabled = !D.reducedMotion && travel < 1f;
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
            var k = SanctuaryPlaytestCapture.Requested ? null : Keyboard.current;
            if (screen == M.Play)
            {
                bool locked = !SanctuaryPlaytestCapture.Requested && D.freeLookCamera && Mouse.current!=null && Mouse.current.rightButton.isPressed;
                Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !locked;
                Tick();
                if (k!=null && k.cKey.wasPressedThisFrame) { tab=0; Go(M.Heroes); }
                else if (k!=null && k.mKey.wasPressedThisFrame) Go(M.Map);
            }
            if (screen == M.Map && Time.unscaledTime>=nextTick) refreshMap?.Invoke();
            if (screen == M.TimeWeather && clock && Time.unscaledTime>=nextTick) { clock.text = TimeLabel(); nextTick=Time.unscaledTime+.1f; }
            if (k!=null && k.escapeKey.wasPressedThisFrame && screen!=M.Title)
                Go(screen==M.Play ? M.Settings : screen==M.Sit ? M.Play : back);
        }

        void Draw()
        {
            dirty = false;
            string pendingNotice = notice && Time.unscaledTime<hideAt && screen==Combat.ActiveMode ? notice.text : null;
            notice=null;
            refreshMap=null;
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            page = Box(safe,0,0,width,height);
            screen = Combat.ActiveMode;
            SyncPause(screen);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (CameraRig)
            {
                CameraRig.ReducedMotion = D.reducedMotion;
                CameraRig.FreeLookEnabled = screen != M.Play || D.freeLookCamera;
                CameraRig.SetMode(screen==M.Showcase ? CameraMode.ShowcasePedestal :
                    screen==M.Title || screen==M.Loading || (screen!=M.Play && screen!=M.Sit && back==M.Title)
                    ? CameraMode.TitleOrbit : CameraMode.GameplayOrbit);
            }

            if (screen == M.Loading || screen == M.Title) Intro();
            else if (screen == M.Play) Hud();
            else if (screen == M.Showcase) return;
            else if (screen == M.Sit) ButtonAt(page,L("Đứng dậy","Stand up"),width/2-100,height-110,200,62,Combat.TriggerSitToggle);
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
                if (screen==M.Campaign) Modes();
                else if (screen==M.Heroes) Heroes();
                else if (screen==M.Shop) ShopForge();
                else if (screen==M.TimeWeather) Climate();
                else if (screen==M.Map) Map();
                else Settings();
            }
            if (pendingNotice!=null)
            {
                float until = hideAt;
                Toast(pendingNotice);
                hideAt = until;
            }
            if (screen!=M.Play && EventSystem.current && !SanctuaryPlaytestCapture.Requested)
            {
                var first = page.GetComponentInChildren<Button>();
                if (first) EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        void Toast(string message)
        {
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
            var enter = ButtonAt(page,"",96,y,378,76,()=>Go(M.Play),true);
            enter.name = L("Vào Thánh Địa","Enter Sanctuary");
            Label(enter.transform,enter.name,24,0,330,76,26,UiBtnGold ? new Color32(255,244,214,255) : Ink);
            Art(enter.transform,jewel,Ink,28,31,10,14);
            Art(enter.transform,jewel,Ink,340,31,10,14);
            void Nav(int glyph,string title,float x,float w,M target)
            {
                var nav = Bind(Art(page,pill,new Color(.04f,.07f,.12f,.72f),x,y+98,w,54),title,()=>{tab=0;Go(target);});
                Sprite[] tIcons = { HudCombatIcon, HudHeroesIcon, HudGearIcon, HudShopIcon, HudWeatherIcon, HudMapIcon, HudSettingsIcon };
                if (glyph < tIcons.Length && tIcons[glyph])
                    Art(nav.transform,tIcons[glyph],Color.white,14,13,28,28).preserveAspect = true;
                else
                    Glyph(nav.transform,glyph,28,27,.8f,White);
                Label(nav.transform,title,50,0,w-60,54,19,White,true);
            }
            Nav(0,L("Chiến Dịch LoS1","LoS1 Campaign"),96,233,M.Campaign);
            Nav(1,L("Nhân vật","Hero"),341,166,M.Heroes);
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
            SkillBar();

            var hint = Bind(Ribbon(page,mid-128,height-312,256,48),L("Bàn tác chiến","War Table"),OpenWarTable);
            warTable = hint.gameObject;
            Art(hint.transform,UiKeycap ? UiKeycap : disc,UiKeycap ? Color.white : Ink,16,4,40,40);
            Label(hint.transform,"F",16,4,40,40,16,Gold);
            Label(hint.transform,hint.name,64,0,168,48,18,White);
            streak = Label(page,"",width-312,152,280,64,36,Gold);
            nextTick=0;
            Tick();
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
            dots = new RectTransform[Weather.Landmarks?.Length ?? 0];
            for (int i=0;i<dots.Length;i++)
            {
                var pin = Art(face,jewel,Ink,0,0,14,14).rectTransform;
                Center(pin);
                Art(pin,jewel,Weather.Landmarks[i].id=="RiftBossArena" ? Amber : Ice,2,2,10,10);
                dots[i] = pin;
            }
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
            var timePill = Bind(Ribbon(page,248,24,184,40),L("Thời tiết","Weather"),()=>Go(M.TimeWeather));
            clock = Label(timePill.transform,TimeLabel(),8,0,168,40,15,White);

            void Cardinal(string letter,int x,int y)
            {
                Art(page,halo,Tint(Ink,.86f),x-24,y-24,48,48);
                Label(page,letter,x-16,y-16,32,32,letter=="N" ? 18 : 15,Gold,false,true);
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
            wave = Label(root,"",136,96,448,32,15,White);
            bossAttack = Art(root,Icon(SkillIcons,0) ?? jewel,White,312,128,32,32);
            Art(root,Icon(SkillIcons,1) ?? jewel,White,344,128,32,32);
            bossGuard = Art(root,Icon(SkillIcons,3) ?? jewel,White,376,128,32,32);
            encounter = Label(page,"",mid-240,24,480,40,19,Gold);
            bossBackdrop.SetActive(false);
        }

        void HeroVitals(float mid)
        {
            // WHY: Combat uses a normalized health pool. Show the same HP units as equipment.
            heroMaxHp = State.GetHeroCombatStats(hero).hp;
            Art(page,halo,Tint(Ink,.82f),mid-352,height-240,704,312);
            var portrait = Portrait(page,hero,mid-72,height-240,144);
            Bind(portrait,L("Nhân vật","Character"),()=>{tab=0;Go(M.Heroes);});
            if (UiMinimapRing) Art(page,UiMinimapRing,Color.white,mid-96,height-264,192,192);
            var level = Ribbon(page,mid-104,height-136,80,32);
            Label(level.transform,$"Lv. {D.heroes[hero].level}",0,0,80,32,16,Gold,false,true);
            for (int i=0;i<SanctuaryGameState.MaxConstellation;i++)
            {
                float x = mid+88+i*20;
                Art(page,jewel,Gold,x,height-124,12,16);
                Art(page,jewel,i<D.constellations[hero] ? White : Ink,x+2,height-122,8,12);
            }
            hp = Bar(page,mid-224,height-92,448,24,UiHpFillJade ? White : Jade);
            if (UiHpFillJade) hp.sprite = UiHpFillJade;
            if (UiHpFrame) Art(page,UiHpFrame,Color.white,mid-272,height-104,544,48);
            Art(page,centerFade,Color.white,mid-112,height-90,224,20);
            life = Label(page,"",mid-96,height-96,192,32,16,White,false,true);
            energy = Bar(page,mid-208,height-52,416,8,Amber);
            for (int i=-1;i<=1;i+=2)
                Art(page,jewel,Gold,mid+i*216-6,height-56,12,16);

            var dash = Bind(Ribbon(page,mid+232,height-64,88,32),L("Lướt","Dash"),Combat.TriggerDash);
            ShowcaseIcon(dash.transform,Icon(SkillIcons,5),Ice,4,0,32);
            dashKey = Label(dash.transform,"Shift",32,0,48,32,14,Gold);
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
            bool collecting = opened < questChests.Length;
            bool challenge = !collecting && D.bestBossDamage<=0 && D.bestWorldBossDamage<=0;
            questLandmark = collecting ? null : challenge ? "RiftBossArena" : "ArtisanForge";
            questDistance = null;
            questMeters = -1;
            if (!collecting && !challenge && (D.upgrades[0]>=1 || D.ownedRelics.Contains("starblade_forged"))) return;

            string quest = collecting ? L($"Mở Rương Thánh Địa · {opened}/3",$"Open Chests · {opened}/3")
                : challenge ? L("Khiêu chiến Boss 2204","Challenge Boss 2204") : L("Rèn Kiếm Tinh Tú","Forge Starblade");
            Art(page,questScrim,Color.white,0,296,472,120);
            var hit = Bind(Art(page,null,Color.clear,24,312,376,88),quest,()=>
            {
                if (collecting) Go(M.Map);
                else if (challenge) { mode=GameModeType.WorldBoss; Go(M.Campaign); }
                else { shopTab=1; Go(M.Shop); }
            });
            var icon = Art(hit.transform,HudQuestStarIcon ? HudQuestStarIcon : jewel,
                HudQuestStarIcon ? White : Gold,8,40,32,32);
            hit.GetComponent<Button>().targetGraphic = icon;
            Label(hit.transform,L("NHIỆM VỤ","QUEST"),16,0,272,32,16,Gold,true,true).characterSpacing = 2;
            Art(hit.transform,null,Tint(Gold,.64f),16,32,280,1);
            Art(hit.transform,jewel,Gold,6,28,8,9);
            Label(hit.transform,quest,48,40,248,32,17,White,true,true);
            questDistance = Label(hit.transform,"",304,40,64,32,16,Gold,true);
        }

        void UpdateQuestDistance()
        {
            if (!questDistance) return;
            Vector3 player = Combat.transform.position;
            float distance = float.PositiveInfinity;
            if (questLandmark != null)
            {
                if (Weather.TryGetLandmark(questLandmark,out var target))
                    distance = Vector3.Distance(player,target.position);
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
            string[] names = { L("Chế độ","Modes"),L("Trang bị và ngọc","Gear & Runes"),
                L("Cửa hàng và lò rèn","Shop & Forge"),L("Thời tiết","Weather"),L("Bản đồ","Map"),L("Cài đặt","Settings") };
            M[] pages = { M.Campaign,M.Heroes,M.Shop,M.TimeWeather,M.Map,M.Settings };
            var tooltip = Ribbon(page,width-248,88,216,40);
            var tip = Label(tooltip.transform,"",8,0,200,40,16,White);
            tooltip.gameObject.SetActive(false);
            Sprite[] hudIcons = { HudCombatIcon, HudGearIcon, HudShopIcon, HudWeatherIcon, HudMapIcon, HudSettingsIcon };
            for (int i=0;i<names.Length;i++)
            {
                int id = i;
                var btn = Bind(Art(page,disc,new Color(.04f,.06f,.11f,.72f),width-360+i*56,32,48,48),names[i],()=>
                {
                    tab = id == 1 ? 1 : 0;
                    if (id == 2) shopTab = 0;
                    Go(pages[id]);
                });
                Art(btn.transform,ring,Tint(Gold,.42f),0,0,48,48);
                if (hudIcons[id])
                    Art(btn.transform,hudIcons[id],Color.white,6,6,36,36).preserveAspect = true;
                else
                    Glyph(btn.transform,id==0 ? 0 : id+1,24,24,.9f,Color.white);
                var trigger = btn.gameObject.AddComponent<EventTrigger>();
                void Tip(EventTriggerType type,bool show)
                {
                    var entry = new EventTrigger.Entry { eventID=type };
                    entry.callback.AddListener(_=>
                    {
                        tip.text=names[id];
                        tooltip.rectTransform.anchoredPosition = new Vector2(Mathf.Min(width-248,width-444+id*56),-88);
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
                (328,88,Gold), (328,208,Ice), (136,328,Amber), (256,304,Jade), (152,144,Violet)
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
                var cap = Art(root,UiKeycap ? UiKeycap : disc,UiKeycap ? White : Ink,size/2-20,size-20,40,40);
                Label(cap.transform,Keys[slot],0,0,40,40,16,Gold,false,true);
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

        void Tick()
        {
            bool nearGate = CanOpenWarTable;
            if (warTable.activeSelf != nearGate) warTable.SetActive(nearGate);
            hp.fillAmount = Combat.PlayerHp / Mathf.Max(1f,Combat.PlayerMaxHp);
            energy.fillAmount = Combat.Stamina / Mathf.Max(1f,Combat.MaxStamina);
            if (viewCone && view) viewCone.localRotation = Quaternion.Euler(0,0,-view.transform.eulerAngles.y);
            needle.localRotation = Quaternion.Euler(0,0,-Combat.transform.eulerAngles.y);
            float half = Mathf.Max(1f, MinimapHalfExtent);
            float pxPerMeter = MapPixels / (half * 2f);
            Vector2 playerXZ = new Vector2(Combat.transform.position.x, Combat.transform.position.z);
            if (minimapLayer)
            {
                Vector2 offsetFromCenter = (playerXZ - MinimapWorldCenter) * pxPerMeter;
                minimapLayer.anchoredPosition = new Vector2(-offsetFromCenter.x, -offsetFromCenter.y);
            }
            for(int i=0;i<dots.Length;i++)
            {
                bool show=Weather.Landmarks!=null && i<Weather.Landmarks.Length;
                if (!show) { dots[i].gameObject.SetActive(false); continue; }
                Vector3 lm = Weather.Landmarks[i].position;
                Vector2 delta = new Vector2(lm.x - playerXZ.x, lm.z - playerXZ.y) * pxPerMeter;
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
                t.text=pos.z>0?pop.text:"";
                t.color=Color.Lerp(pop.color,Color.clear,Mathf.Clamp01((age-.55f)*2));
                t.rectTransform.anchoredPosition=new Vector2((pos.x-area.xMin)/canvas.scaleFactor-72,
                    (pos.y-area.yMax)/canvas.scaleFactor+age*68);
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
            life.SetText("{0} / {1}",Mathf.CeilToInt(hp.fillAmount*heroMaxHp),heroMaxHp);
            if (!boss && !Boss.IsInCampaign) encounter.text = "";
            else
            {
                string progress = Boss.TotalWaves>0
                    ? L("Đợt ","Wave ")+Boss.CurrentWave+"/"+Boss.TotalWaves : ModeTitle((int)Boss.ActiveMode);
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
                    encounter.text = progress+"   ·   "+foes;
                }
            }
            streak.text=Boss.IsActive && Boss.ComboCount>1?Boss.ComboCount+" COMBO":"";
        }

        void Launch()
        {
            if(Boss.IsInCampaign){Go(M.Play);return;}
            if(mode==GameModeType.Campaign && !State.SelectStage(ch+1,st+1,(StageDifficulty)diff))
            { Toast(L("Chưa mở màn này","Stage locked"));return; }
            if(mode==GameModeType.WorldBoss && State.RemainingBossAttempts==0 ||
                mode==GameModeType.DailyTrial && State.RemainingDailyTrials==0 ||
                mode==GameModeType.DemonTower && D.towerCompleted)
            {Toast(L("Đã hoàn thành","Completed"));return;}
            State.SelectMode(mode);
            Go(M.Play);
            if(mode==GameModeType.Campaign)Boss.StartMode(GameModeType.Campaign,ch,st,(StageDifficulty)diff);
            else Boss.StartMode(mode,0,0,StageDifficulty.Normal,D.towerFloor);
            if(!Boss.IsActive){result=Boss.LastBanner;return;}
            if(mode==GameModeType.WorldBoss)State.BeginWorldBossRun();
        }

        void Reward(int coins,int dust,int souls)
        {
            D.runeDust=(int)Math.Min(int.MaxValue,(long)D.runeDust+dust);
            D.soulStones=(int)Math.Min(int.MaxValue,(long)D.soulStones+souls);
            State.NotifyStateChanged();
        }

        void Finish(GameModeType played,bool won)
        {
            switch(played)
            {
                case GameModeType.Campaign:
                    if(won)
                    {
                        int index=(int)Boss.Difficulty*9+Boss.CurrentChapter*3+Boss.CurrentStage;
                        float ratio=Combat.PlayerHp/Combat.PlayerMaxHp;
                        D.stageStars[index]=Mathf.Max(D.stageStars[index],ratio>.75f?3:ratio>.4f?2:1);
                    }
                    else State.EndCampaignRun();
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
            result=won?L("Chiến thắng","Victory"):L("Kết thúc trận","Battle ended");
        }

        string ModeTitle(int id)=>id switch
        {
            0=>L("Chiến Dịch","Campaign"),1=>L("Boss Thế Giới","World Boss"),
            2=>L("Tháp Quỷ","Demon Tower"),3=>L("Đấu Trường","Arena"),_=>L("Thử Thách Ngày","Daily Trial")
        };

        void Heading(string title)
        {
            Art(panel,jewel,Gold,64,48,16,24);
            Label(panel,title,96,32,512,56,25,White,true,true);
            var wallet = Art(panel,pill,Tint(Ink,.62f),632,32,680,56);
            Label(wallet.transform,$"{D.coins} "+L("Vàng","Gold")+$"   ·   {D.runeDust} "+L("Bụi Ngọc","Dust")+
                $"   ·   {D.soulStones} "+L("Đá Hồn","Souls"),16,0,648,56,17,Gold);
        }

        void Modes()
        {
            Heading(L("Chế độ   ·   LoS1","Modes   ·   LoS1"));
            if(Boss.IsInCampaign)
            {
                Label(panel,ModeTitle((int)mode),280,224,880,96,52,Gold,false,true);
                ButtonAt(panel,L("Tiếp tục","Resume"),424,432,280,72,()=>Go(M.Play),true);
                ButtonAt(panel,L("Rút lui","Retreat"),736,432,280,72,()=>{Boss.RetreatCampaign();Go(M.Play);});
                return;
            }
            for(int i=0;i<5;i++)
            {
                int n=i;
                TabAt(panel,ModeTitle(i),48+272*i,128,256,56,()=>{mode=(GameModeType)n;Changed();},i==(int)mode);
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
                        action=L("Đấu 2v2","Fight 2v2");break;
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
                Chip(info,L("Lính gác","Sentinel"),24,208,136,Muted);
                Chip(info,L("Thương thủ","Lancer"),168,208,160,Muted);
                Chip(info,L("Bóng tối","Shadow"),336,208,136,Muted);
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
            Art(panel,pill,Tint(Ink,.94f),48,208,544,64);
            for (int i=0;i<3;i++)
            {
                int row = i;
                bool chosen = diff==i;
                var segment = Bind(Art(panel,pill,chosen ? Gold : Color.clear,56+i*176,216,176,48),
                    Difficulties[i],()=>{diff=row;Changed();},chosen);
                Label(segment.transform,Difficulties[i],0,0,176,48,20,OnSurface(chosen,Muted,false));
                float y = 304+i*120;
                Label(panel,L("Chương ","Chapter ")+(i+1),48,y,152,104,23,Gold,true);
                for (int j=0;j<3;j++)
                {
                    int col = j;
                    bool open = State.IsStageUnlocked(i+1,j+1,(StageDifficulty)diff);
                    bool selected = ch==i && st==j;
                    var tile = TileButtonAt(panel,"",208+j*224,y,208,104,()=>{ch=row;st=col;Changed();},selected);
                    tile.name = $"{i+1} - {j+1}";
                    Color ink = selected ? Gold : (open ? White : Muted);
                    if (!open)
                    {
                        if (!selected) tile.color = Tint(White,.52f);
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

        void Heroes()
        {
            Heading(L("Nhân vật","Hero"));
            Combat.SetShowcaseTab(tab);
            Showcase();
            string[] tabs = L("Kỹ Năng|Trang Bị|Ngọc Rune","Skills|Equipment|Runes").Split('|');
            for(int i=0;i<3;i++)
            {
                int n=i;
                TabAt(panel,tabs[i],464+i*312,128,304,56,()=>{tab=n;Changed();},tab==i);
            }
            string[] names = tab switch
            {
                0 => L("Thủy triều|Mưa sao|Hộ thuẫn|Xoáy sao","Tide|Meteor|Shield|Vortex").Split('|'),
                1 => L("Vũ khí|Áo giáp|Mũ|Giày|Nhẫn|Dây chuyền","Weapon|Armor|Helm|Boots|Ring|Amulet").Split('|'),
                _ => L("Tấn công|Bạo kích|Sinh lực|Phòng thủ|Hồi chiêu|Hút máu","Attack|Crit rate|Health|Defense|Cooldown|Lifesteal").Split('|')
            };
            for (int i=0;i<names.Length;i++) ItemSlot(i,names[i]);
            if (tab!=0) return;
            var row = Card(464,576,928,176);
            Stars(row,Rank(hero),5,128,72,32);
            int cost = State.GetHeroAscensionCost(hero);
            Label(row,cost==0 ? L("Tối đa","Maximum") : cost+L(" Đá Hồn"," Soul Stones"),264,56,296,64,22,Gold);
            if (cost>0) ButtonAt(row,L("Nâng Sao","Ascend"),592,56,304,64,()=>Upgrade(-1),true);
        }

        void Showcase()
        {
            var root = Card(48,128,384,624);
            var meta = State.Heroes[hero];
            var stats = Stats(hero);
            Art(root,halo,Tint(meta.elementColor,.24f),8,0,368,304);
            Portrait(root,hero,96,40,192);
            if (UiMinimapRing) Art(root,UiMinimapRing,White,64,8,256,256);
            Label(root,meta.name+"   ·   Lv. "+D.heroes[hero].level,24,256,336,48,26,White,false,true);
            Label(root,L(meta.elementVi,meta.elementEn),32,304,144,40,18,Ice);
            Stars(root,Rank(hero),5,272,312,24);
            void Stat(int row,string label,string value)
            {
                const int lineHeight = 40;
                int y=352+row*lineHeight;
                Art(root,null,Hairline,32,y,320,1);
                Label(root,label,32,y,208,lineHeight,17,Muted,true);
                Label(root,value,248,y,104,lineHeight,18,White).alignment = TextAlignmentOptions.Right;
            }
            Stat(0,L("Sinh lực","Health"),stats.hp.ToString());
            Stat(1,L("Tấn công","Attack"),stats.atk.ToString());
            Stat(2,L("Phòng thủ","Defense"),stats.def.ToString());
            Stat(3,L("Tỉ lệ bạo kích","Crit rate"),stats.critRate+"%");
            Stat(4,L("Giảm hồi chiêu","Cooldown reduction"),$"{stats.cdr:0.#}%");
            Stat(5,L("Hút máu","Lifesteal"),$"{stats.lifesteal:0.#}%");
        }

        void ItemSlot(int i,string name)
        {
            int slot = (tab==0 ? 0 : tab==1 ? 4 : 10)+i;
            int level = tab==0 ? D.heroes[hero].skillLevels[i] : tab==1 ? D.equipment[i].enhanceLevel : D.runes[i].level;
            int cost = tab==0 ? State.GetHeroSkillUpgradeCost(hero,i) : tab==1 ?
                State.GetEquipmentUpgradeCost((EquipmentSlot)i) : State.GetRuneUpgradeCost((RuneStat)i);
            int grade = tab==1 ? (int)D.equipment[i].rarity : (level-1)/3;
            Color rarity = grade>=3 ? Gold : grade==2 ? Violet : grade==1 ? Ice : Jade;
            var tile = Card(464+i%2*472,208+i/2*184,456,176);
            Sprite sprite = tab==0 ? Icon(SkillIcons,i+1) : Icon(tab==1 ? EquipmentIcons : RuneIcons,i);
            ShowcaseIcon(tile,sprite,rarity,16,32,112);
            Art(tile,jewel,Ink,96,24,32,40);
            Art(tile,star,rarity,102,34,20,20);
            string bonus;
            if (tab==0)
            {
                name = Keys[i+1]+"   "+name;
                bonus = L("Hệ số ","Multiplier ")+Mathf.RoundToInt(State.GetHeroSkillMultiplier(hero,i)*100)+"%";
            }
            else if (tab==1)
            {
                string stat = i==0 ? "ATK" : i==1 || i==5 ? "HP" : i==4 ? "CRIT" : "DEF";
                bonus = $"{stat}  +{State.GetEquipmentBonus((EquipmentSlot)i):0.##}"+(i==4 ? "%" : "");
            }
            else bonus = $"+{State.GetRuneBonus((RuneStat)i):0.##}"+(i==1 || i>=4 ? "%" : "");
            Label(tile,name,136,16,296,40,21,White,true,true);
            Label(tile,(tab==1 ? "+" : L("Cấp ","Lv. "))+level+"   ·   "+bonus,136,56,296,40,17,rarity,true);
            Label(tile,cost==0 ? L("Tối đa","Max") : cost+(tab==2 ? L(" Bụi"," Dust") : L(" Vàng"," Gold")),
                136,104,112,48,17,Gold,true);
            if (cost>0) ButtonAt(tile,tab==0 ? L("Nâng Cấp","Upgrade") : tab==1 ?
                L("Cường Hóa","Enhance") : L("Nâng Ngọc","Refine"),256,104,176,48,()=>Upgrade(slot));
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
                <0=>State.AscendHeroStar(hero),
                <4=>State.UpgradeHeroSkill(hero,slot),
                <10=>State.UpgradeEquipment((EquipmentSlot)(slot-4)),
                _=>State.UpgradeRune((RuneStat)(slot-10))
            };
            if(success)Equip();
            else Toast(L("Thiếu tài nguyên","Insufficient resources"));
        }

        void SliderAt(float y,float value,Action<float> change)
        {
            var root = Box(panel,176,y,1088,56);
            Art(root,null,Ink,0,25,1088,6);
            Art(root,null,Hairline,0,27,1088,2);
            var fill = Art(root,null,Gold,0,26,0,-52);
            var track = Art(root,null,Color.clear,0,0,1088,56);
            track.raycastTarget = true;
            var handle = Art(track.transform,jewel,Gold,0,0,26,-20);
            handle.rectTransform.pivot = Vector2.one*.5f;
            handle.raycastTarget = true;
            var slider = root.gameObject.AddComponent<Slider>();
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
                var b=TileButtonAt(panel,"",48+i%5*272,128+i/5*168,256,152,()=>{Weather.SetWeather(id);Changed();},active);
                b.name=L(Skies[i],Weather.WeatherNames!=null && i<Weather.WeatherNames.Length ? Weather.WeatherNames[i] : Skies[i]);
                SkyMark(b.transform,i,active ? Gold : (i==6 ? Gold : Ice));
                Label(b.transform,b.name,16,88,224,40,21,active ? Gold : White);
            }
            Card(48,480,1344,272);
            clock=Label(panel,TimeLabel(),144,512,1152,72,34,Gold);
            SliderAt(592,Weather.TimeOfDay/24,v=>{Weather.AutoCycleTime=false;Weather.SetTime(v*23.999f);});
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

        void Map()
        {
            Heading(L("Bản Đồ","Waypoints"));
            var chart = Card(48,128,608,624);
            var frameBg = Art(chart,null,new Color(.06f,.13f,.20f,1f),32,40,544,544);
            if (MinimapMapTexture)
                Art(frameBg.transform,MinimapMapTexture,Color.white,0,0,544,544);
            else
                Art(frameBg.transform,halo,Tint(Ice,.15f),0,0,544,544);
            Art(chart,chartRing,Tint(Gold,.52f),32,40,544,544);
            Art(chart,null,Tint(Gold,.42f),32,40,544,1);
            Art(chart,null,Tint(Gold,.42f),32,583,544,1);
            Art(chart,null,Tint(Gold,.42f),32,40,1,544);
            Art(chart,null,Tint(Gold,.42f),575,40,1,544);
            void Cardinal(string letter,float x,float y)
            {
                var badge = Art(chart,disc,new Color(.03f,.05f,.09f,.98f),x,y,24,24);
                Art(badge.transform,ring,Gold,0,0,24,24);
                Label(badge.transform,letter,0,0,24,24,12,Gold);
            }
            Cardinal("N",292,28);
            Cardinal("S",292,572);
            Cardinal("W",20,300);
            Cardinal("E",564,300);

            var points = Weather.Landmarks ?? Array.Empty<SanctuaryLandmark>();
            float half = Mathf.Max(1f, MinimapHalfExtent);
            Vector2 WorldToChart(Vector3 worldPos)
            {
                float nx = (worldPos.x - MinimapWorldCenter.x) / (half * 2f);
                float nz = (worldPos.z - MinimapWorldCenter.y) / (half * 2f);
                return new Vector2(Mathf.Clamp(nx,-0.42f,0.42f),Mathf.Clamp(-nz,-0.42f,0.42f))*544f;
            }

            int rows = Mathf.Max(1,(points.Length+1)/2);
            float stride = Mathf.Min(104,624f/rows);
            const float rowWidth = 344;
            Color amber = new Color32(255,198,102,255);
            Color pinBase = new Color(.05f,.08f,.14f,.94f);
            Art(panel,halo,Tint(Ink,.65f),608,80,864,720);
            var highlight = Box(panel,0,0,rowWidth,stride);
            Art(highlight,fade,Tint(amber,.16f),0,8,rowWidth,stride-16);
            Art(highlight,halo,Tint(amber,.36f),-9,12,22,stride-24);
            Art(highlight,null,amber,0,22,3,stride-44);
            highlight.gameObject.SetActive(points.Length>0);
            var entries = new (Image pin,TMP_Text number,TMP_Text name,TMP_Text meters,Vector2 rowPosition)[points.Length];
            Vector2 playerOrigin = WorldToChart(Combat.transform.position);
            var placed = new Vector2[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var point=points[i];
                Vector2 origin = WorldToChart(point.position);
                Vector2 marker = origin;
                for(int attempt=0;attempt<48;attempt++)
                {
                    bool clear = (marker-playerOrigin).sqrMagnitude>34*34;
                    for(int j=0;clear && j<i;j++) clear=(marker-placed[j]).sqrMagnitude>34*34;
                    if(clear) break;
                    float a = attempt*2.4f;
                    marker = origin+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(24+attempt*1.1f);
                    const float limit = 544f*0.42f;
                    marker.x = Mathf.Clamp(marker.x,-limit,limit);
                    marker.y = Mathf.Clamp(marker.y,-limit,limit);
                }
                placed[i] = marker;
                var pin = Art(chart,disc,pinBase,288+marker.x,296+marker.y,32,32);
                Art(pin.transform,ring,Gold,0,0,32,32);
                var number = Label(pin.transform,(i+1).ToString(),0,0,32,32,14,Gold);
                string title = point.id=="RiftBossArena" ? L("Cổng Khe Nứt phía Bắc","North Rift Gate") :
                    L(point.labelVi,point.labelEn);
                var row = Art(panel,null,Color.clear,680+i%2*368,128+i/2*stride,rowWidth,stride);
                Bind(row,title,()=>
                {
                    if(Boss.IsInCampaign){Toast(L("Đang trong trận","Battle in progress"));return;}
                    Go(M.Play);
                    Vector3 destination = point.position;
                    if (point.id == "OffshoreBossArena" || point.id == "LanternQuay")
                        destination.y += OffshoreArena.DeckHeight;
                    Combat.TeleportTo(destination,point.yaw);
                    State.RecordLandmarkVisited(point.index);
                });
                if (i>=2) Art(row.transform,null,new Color(1,.93f,.78f,.14f),0,0,rowWidth,1);
                Label(row.transform,(i+1).ToString("00"),8,0,32,stride,16,Gold);
                var name = Label(row.transform,title,48,8,216,stride-16,17,White,true);
                name.textWrappingMode = TextWrappingModes.Normal;
                row.GetComponent<Button>().targetGraphic = name;
                var meters = Label(row.transform,"",272,0,64,stride,15,Muted);
                meters.alignment = TextAlignmentOptions.Right;
                entries[i] = (pin,number,name,meters,row.rectTransform.anchoredPosition);
            }

            var playerArrow = Art(chart,arrowSprite,Color.white,0,0,28,28).rectTransform;
            playerArrow.pivot = Vector2.one*.5f;
            int active = -1;
            Vector3 lastPlayer = Vector3.positiveInfinity;
            void Highlight(int index,bool selected)
            {
                var entry = entries[index];
                entry.pin.color = selected ? Gold : pinBase;
                entry.number.color = selected ? Ink : Gold;
                entry.name.color = selected ? Gold : White;
                entry.meters.color = selected ? Gold : Muted;
                if (selected) highlight.anchoredPosition = entry.rowPosition;
            }
            refreshMap = () =>
            {
                nextTick = Time.unscaledTime+.1f;
                playerArrow.localRotation = Quaternion.Euler(0,0,-Combat.transform.eulerAngles.y);
                Vector3 player = Combat.transform.position;
                if (player==lastPlayer) return;
                lastPlayer = player;
                Vector2 pos = WorldToChart(player);
                playerArrow.anchoredPosition = new Vector2(304+pos.x,-(312+pos.y));
                int nearest = -1;
                float closest = float.PositiveInfinity;
                for (int i=0;i<points.Length;i++)
                {
                    float distance = Vector3.Distance(player,points[i].position);
                    entries[i].meters.SetText("{0}m",Mathf.RoundToInt(distance));
                    if (distance<closest) { closest=distance; nearest=i; }
                }
                if (nearest==active) return;
                if (active>=0) Highlight(active,false);
                if (nearest>=0) Highlight(nearest,true);
                active=nearest;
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
                    48 + i * 336, 128, 320, 56, () => { shopTab = n; Changed(); }, shopTab == i);
            }
            if (shopTab == 0)
            {
                var items = new (string name, string desc, int goldCost, int iconIdx, Action buy)[]
                {
                    (L("Hộp Bụi Ngọc","Rune Dust Crate"), L("+25 Bụi Ngọc","+25 Rune Dust"), 100, 0, () =>
                        { D.runeDust += 25; Toast(L("Đã mua +25 Bụi Ngọc","Bought +25 Dust")); }),
                    (L("Đá Hồn Anh Hùng","Hero Soul Stones"), L("+4 Đá Hồn","+4 Soul Stones"), 120, 5, () =>
                        { D.soulStones += 4; Toast(L("Đã mua +4 Đá Hồn","Bought +4 Souls")); }),
                    (L("Triệu Hồi Tinh Tú","Astral Wish ×1"), L("+2 Mảnh   ·   +15 Bụi Ngọc","+2 Shards   ·   +15 Rune Dust"), 160, 4, () =>
                        { D.wishes++; D.pityCount = (D.pityCount + 1) % 10; D.shards += 2; D.runeDust += 15;
                          if (D.pityCount == 0) { D.soulStones += 8; Toast(L("Nổ Bảo Hiểm! +8 Đá Hồn","Pity Hit! +8 Souls")); }
                          else Toast(L("Triệu hồi +2 Mảnh · +15 Bụi","Wish +2 Shards · +15 Dust")); }),
                    (L("Bình Hồi Sinh Lực","Vitality Elixir"), L("Hồi đầy HP","Full heal"), 60, 2, () =>
                        { Combat.HealFull(); Toast(L("Đã hồi đầy HP","Fully healed")); })
                };
                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    var c = Card(48+i%2*680,208+i/2*280,664,264);
                    Color accent = i switch { 0=>Gold, 1=>Red, 2=>Violet, _=>Jade };
                    ShowcaseIcon(c,Icon(RuneIcons,it.iconIdx),accent,24,32,200);
                    Label(c,it.name,248,32,384,56,25,White,true,true);
                    Label(c,it.desc,248,88,384,48,19,Ice,true);
                    Art(c,null,Hairline,248,152,384,1);
                    Chip(c,it.goldCost+L(" Vàng"," Gold"),248,184,160,Gold);
                    ButtonAt(c,L("Mua","Buy"),432,176,200,56,()=>
                    {
                        if (D.coins < it.goldCost) { Toast(L("Không đủ Vàng","Not enough Gold")); return; }
                        D.coins -= it.goldCost; it.buy(); State.NotifyStateChanged();
                    }, true);
                }
            }
            else
            {
                var forgeList = new (string name, string desc, int gold, int dust, int souls, string id, Sprite ic)[]
                {
                    (L("Kiếm Tinh Tú","Legendary Starblade"),
                     L("Vũ khí cận chiến   ·   Bậc 1","Melee weapon   ·   Rank 1"),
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
            Card(48,128,1344,336);
            void Option(int row,string title,string value,bool active,Action toggle)
            {
                float y = 152+row*112;
                if(row>0) Art(panel,null,Hairline,96,y-24,1248,1);
                Label(panel,title,128,y,704,64,23,White,true);
                TileButtonAt(panel,value,976,y,336,64,()=>{toggle();State.NotifyStateChanged();},active);
            }
            string Yes(bool b)=>b ? L("Bật","On") : L("Tắt","Off");
            Option(0,L("Ngôn ngữ","Language"),L("Tiếng Việt","English"),true,()=>D.vietnamese=!D.vietnamese);
            Option(1,L("Giảm chuyển động","Reduced motion"),Yes(D.reducedMotion),D.reducedMotion,()=>D.reducedMotion=!D.reducedMotion);
            Option(2,L("Giữ chuột phải để xoay","Hold RMB to look"),Yes(D.freeLookCamera),D.freeLookCamera,()=>D.freeLookCamera=!D.freeLookCamera);
            Card(48,488,1344,152);
            var volume=Label(panel,"",128,504,1024,48,23,Gold,true);
            void Volume(float v)
            {
                AudioListener.volume=D.volume=v;
                volume.text=L("Âm lượng   ","Volume   ")+Mathf.RoundToInt(v*100)+"%";
            }
            Volume(D.volume);
            SliderAt(560,D.volume,Volume);
            if(back==M.Play && !Boss.IsInCampaign) ButtonAt(panel,L("Màn Hình Chính","Title Screen"),504,688,432,64,()=>Go(M.Title));
        }
    }
}
