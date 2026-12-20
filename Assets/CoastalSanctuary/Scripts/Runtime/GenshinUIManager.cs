using System;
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
        public Sprite[] HeroPortraits = new Sprite[6];
        public Sprite[] EquipmentIcons = new Sprite[6];
        public Sprite[] RuneIcons = new Sprite[6];
        public Sprite[] SkillIcons = new Sprite[6];
        public GenshinCombatController Combat;
        public GenshinCameraRig CameraRig;
        public SanctuaryWeatherManager Weather;
        public CampaignBossDirector Boss;

        static readonly Color Gold = new Color32(223,191,132,255), Ink = new Color32(11,16,24,255),
            Ice = new Color32(133,219,255,255), White = new Color32(255,248,228,255),
            Jade = new Color32(111,233,184,255), Red = new Color32(243,91,83,255);
        static readonly string[] Keys = { "K","Q","W","E","R","Shift" };
        static readonly string[] Skies = { "Sau Mưa","Quang","Mưa Phùn","Mưa","Giông","Sương Biển","Ráng Chiều","Ánh Sao","Gió Hoa","Tuyết Biển" };
        SanctuaryGameState State => SanctuaryGameState.Instance;
        SaveData D => State.Data;
        string L(string vi, string en) => D.vietnamese ? vi : en;
        Font font;
        Canvas canvas;
        RectTransform page, safe, panel;
        Sprite glass, metal, disc, ring, jewel, fade, halo, star;
        readonly System.Collections.Generic.List<Sprite> assets = new();
        M screen, back = M.Title;
        GameModeType mode;
        int hero, tab, shopTab, ch, st, diff;
        float dashUntil;
        string result;
        float started, previousScale, nextTick, wDown = -1;
        bool dirty, ready, paused, preview, pointerGuard;
        float previousAttack;
        Rect area;
        float width, height;
        Text clock, life, wave, streak, enemy, notice;
        Image load, hp, energy, bossHp, balance;
        GameObject bossBackdrop;
        RectTransform needle;
        readonly Image[] sigils = new Image[5], sweep = new Image[6], bars = new Image[2], rims = new Image[2];
        readonly Text[] timers = new Text[6], numbers = new Text[20];
        readonly float[] health = new float[6];
        readonly RectTransform[] dots = new RectTransform[8];
        Camera view;
        float hideAt;
        int Active => State.GetActiveHeroIndex();
        int Rank(int h) => D.heroes[h].stars;
        float Drain(int h) => Stats(h).lifesteal;
        float Reduction(int h) => Stats(h).cdr;
        HeroStats Stats(int h) => State.GetHeroStats(h);

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Array.Fill(health, 1f);
            glass = Make(0); metal = Make(1); disc = Make(2); ring = Make(3);
            jewel = Make(4); fade = Make(5); halo = Make(6); star = Make(7);
            var root = new GameObject("Afterlight", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            safe = Box(root.transform,0,0,1,1);
            var es = FindFirstObjectByType<EventSystem>();
            if (!es) es = new GameObject("EventSystem",typeof(EventSystem)).GetComponent<EventSystem>();
            if (!es.TryGetComponent<InputSystemUIInputModule>(out var input))
                input = es.gameObject.AddComponent<InputSystemUIInputModule>();
            foreach (var other in es.GetComponents<BaseInputModule>()) other.enabled = other == input;
            Resize();
        }

        void Start()
        {
            if (!Combat) Combat = FindFirstObjectByType<GenshinCombatController>();
            if (!Boss) Boss = FindFirstObjectByType<CampaignBossDirector>();
            if (!Weather) Weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            if (!CameraRig) CameraRig = FindFirstObjectByType<GenshinCameraRig>();
            view = Camera.main;
            if (!Combat || !State || !Weather || !Boss) { enabled = false; return; }
            if (!System.IO.File.Exists(State.SavePath) && D.selectedRangedIndex == 3)
                State.SetParty(2,5);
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
        void Pause(bool value)
        {
            if (paused == value) return;
            if (value) previousScale = Time.timeScale;
            Time.timeScale = value ? 0 : previousScale;
            paused = value;
        }

        void OnDisable()
        {
            Pause(false);
            if (canvas) canvas.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnEnable()
        {
            if (canvas) canvas.enabled = true;
            dirty = true;
        }

        void OnDestroy()
        {
            if (State) State.OnStateChanged -= Changed;
            if(Boss){Boss.OnModeFinished -= Finish;Boss.OnRewardsGranted -= Reward;}
            if(solid) Destroy(solid);
            foreach (var sprite in assets) { Destroy(sprite.texture); Destroy(sprite); }
        }

        Sprite Make(int kind)
        {
            int n = kind < 2 ? 96 : 192;
            var texture = new Texture2D(n,n,TextureFormat.RGBA32,false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[n*n];
            for (int y=0;y<n;y++) for (int x=0;x<n;x++)
            {
                float u = (x+.5f)/n, v = (y+.5f)/n;
                float a = Mathf.Min(u,1-u)*n, b = Mathf.Min(v,1-v)*n;
                float edge = Mathf.Min(Mathf.Min(a,b),(a+b-12)*.7071f);
                float r = new Vector2(2*u-1,2*v-1).magnitude;
                float d = Mathf.Abs(a-12)+Mathf.Abs(b-12);
                Color c = Color.white;
                if (kind < 2)
                {
                    c = kind == 0 ? Color.Lerp(new Color32(11,16,24,225),new Color32(29,45,63,237),v*v)
                        : Color.Lerp(new Color32(168,130,70,255),new Color32(216,181,114,255),v);
                    if (edge < 2 || Mathf.Abs(edge-5)<.65f || d<4) c = Gold;
                    if (kind == 1 && edge<4) c = v>.5f ? White : new Color32(115,77,32,255);
                    if (d<1.6f) c = White;
                    c.a *= Mathf.Clamp01(edge+.5f);
                }
                else c.a = kind switch
                {
                    2 => Mathf.Clamp01((1-r)*96),
                    3 => Mathf.Clamp01((.025f-Mathf.Abs(r-.959f))*96) + .5f*Mathf.Clamp01((.01f-Mathf.Abs(r-.88f))*96),
                    4 => Mathf.Clamp01((.5f-Mathf.Abs(u-.5f)-Mathf.Abs(v-.5f))*n),
                    5 => Mathf.Pow(1-u,1.55f),
                    6 => Mathf.Pow(Mathf.Max(0,1-r*r),3),
                    _ => Mathf.Clamp01((.65f+.3f*Mathf.Cos(5*Mathf.Atan2(2*u-1,2*v-1))-r)*96)
                };
                pixels[y*n+x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var result = Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,100,0,
                SpriteMeshType.FullRect,kind<2 ? Vector4.one*18 : Vector4.zero);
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
            if (s == glass || s == metal) image.type = Image.Type.Sliced;
            return image;
        }

        Text Label(Transform p,string value,float x,float y,float w,float h,int size,Color color,bool left=false)
        {
            var t = Box(p,x,y,w,h).gameObject.AddComponent<Text>();
            t.font = font; t.text = value; t.color = color; t.fontSize = size;
            t.fontStyle = FontStyle.Bold; t.supportRichText = false; t.raycastTarget = false;
            t.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = size;
            if (color != Ink)
            {
                var shadow = t.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0,0,0,.85f);
                shadow.effectDistance = new Vector2(1,-2);
            }
            return t;
        }

        Image ButtonAt(Transform p,string name,float x,float y,float w,float h,Action click,bool hot=false)
        {
            var bg = Art(p,hot?metal:glass,Color.white,x,y,w,h);
            bg.name = name; bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1.22f,1.23f,1.4f);
            colors.pressedColor = new Color(.7f,.8f,.9f);
            colors.fadeDuration = D.reducedMotion ? 0 : .09f;
            b.colors = colors;
            b.onClick.AddListener(()=>click());
            if (name.Length>0) Label(bg.transform,name,9,3,w-18,h-6,22,hot?Ink:White);
            return bg;
        }

        Image Bar(Transform p,float x,float y,float w,float h,Color c,float amount=1)
        {
            Art(p,null,Ink,x-2,y-2,w+4,h+4);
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
            if (HeroPortraits != null && index<HeroPortraits.Length && HeroPortraits[index])
            {
                var s = HeroPortraits[index];
                float scale = (size-6)/Mathf.Min(s.rect.width,s.rect.height);
                Vector2 dim = s.rect.size*scale;
                Art(cut.transform,s,Color.white,(size-6-dim.x)/2,(size-6-dim.y)/2,dim.x,dim.y);
            }
            else Label(cut.transform,State.Heroes[index].name.Substring(0,1),0,0,size-6,size-6,28,White);
            return Art(p,ring,Gold,x,y,size,size);
        }

        void Equip()
        {
            Combat.MeleeHeroIndex = D.selectedMeleeIndex;
            Combat.RangedHeroIndex = D.selectedRangedIndex;
            Combat.SetActiveHeroModel(Active);
        }

        void Swap(int slot)
        {
            if (D.activeSlot==slot || Combat.PlayerHp<=0)return;
            Combat.SwapParty(slot);
            State.SetActiveSlot(slot);
        }

        void Go(M target)
        {
            if(screen==M.Settings && target!=M.Settings)State.Save();
            if (Combat.ActiveMode == M.Title || Combat.ActiveMode == M.Play) back = Combat.ActiveMode;
            if (target == M.Loading) started = Time.unscaledTime;
            if (target == M.Heroes) hero = Active;
            if (target == M.Campaign && !Boss.IsInCampaign) State.RefreshDailyProgress();
            Combat.SetMode(target);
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
            if (!Combat || !State || !Enum.TryParse(modeName,true,out M target)) return;
            preview = target == M.Loading || !ready;
            Go(target);
            if (target == M.Loading) started -= 1.1f;
            hero = heroIdx<0 ? Active : Mathf.Clamp(heroIdx,0,5);
            tab = Mathf.Clamp(tabIdx,0,2);
            if (ready) { Draw(); Canvas.ForceUpdateCanvases(); }
        }

        void Update()
        {
            if (!ready || Combat.ActiveMode != M.Play) return;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && EventSystem.current &&
                EventSystem.current.IsPointerOverGameObject())
            {
                previousAttack = Combat.SkillCooldowns[0];
                Combat.SkillCooldowns[0] = 1;
                pointerGuard = true;
            }
            var k = Keyboard.current;
            if (k == null) return;
            if (k.wKey.wasPressedThisFrame) wDown = Time.unscaledTime;
            if (k.wKey.wasReleasedThisFrame && wDown>=0 && Time.unscaledTime-wDown<.16f) Combat.TriggerSkill(2);

        }

        void LateUpdate()
        {
            if (!ready) return;
            if (pointerGuard)
            {
                Combat.SkillCooldowns[0] = Mathf.Max(0,previousAttack-Time.deltaTime);
                pointerGuard = false;
            }
            if (area != Screen.safeArea && Screen.safeArea.width>0) Resize();
            if (dirty || screen != Combat.ActiveMode) Draw();
            if(result!=null && screen==M.Play){Toast(result);result=null;}
            if (notice && Time.unscaledTime>=hideAt) notice.transform.parent.gameObject.SetActive(false);
            if (screen == M.Loading)
            {
                float t = preview ? .72f : Mathf.Clamp01((Time.unscaledTime-started)/1.55f);
                load.fillAmount = Mathf.SmoothStep(0,1,t);
                for (int i=0;i<5;i++) sigils[i].color = t*5>=i ? Gold : Ink;
                if (t>=1) Go(M.Title);
                return;
            }
            var k = Keyboard.current;
            if (screen == M.Play)
            {
                bool locked = D.freeLookCamera && Mouse.current!=null && Mouse.current.rightButton.isPressed;
                Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !locked;
                if(k!=null && k.digit1Key.wasPressedThisFrame) Swap(0);
                if(k!=null && k.digit2Key.wasPressedThisFrame) Swap(1);
                if(k!=null && (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame))dashUntil=Time.time+.55f;
                Tick();
                if (k!=null && k.cKey.wasPressedThisFrame) { tab=0; Go(M.Heroes); }
            }
            if (screen == M.TimeWeather && clock && Time.unscaledTime>=nextTick) { clock.text = TimeLabel(); nextTick=Time.unscaledTime+.1f; }
            if (k!=null && k.escapeKey.wasPressedThisFrame && screen!=M.Title)
                Go(screen==M.Play ? M.Settings : screen==M.Sit ? M.Play : back);
        }

        void Draw()
        {
            dirty = false;
            notice=null;
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            page = Box(safe,0,0,width,height);
            screen = Combat.ActiveMode;
            Pause(Boss.IsInCampaign && screen!=M.Play);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (CameraRig)
            {
                CameraRig.ReducedMotion = D.reducedMotion;
                CameraRig.FreeLookEnabled = screen != M.Play || D.freeLookCamera;
                CameraRig.SetMode(screen==M.Title || screen==M.Loading || (screen!=M.Play && screen!=M.Sit && back==M.Title)
                    ? CameraMode.TitleOrbit : CameraMode.GameplayOrbit);
            }
            if(screen!=M.Play)wDown=-1;
            if (screen == M.Loading || screen == M.Title) Intro();
            else if (screen == M.Play) Hud();
            else if (screen == M.Sit) ButtonAt(page,L("Đứng dậy","Stand up"),width/2-100,height-110,200,62,Combat.TriggerSitToggle);
            else
            {
                Art(page,null,new Color(.01f,.03f,.07f,.52f),0,0,width,height).raycastTarget=true;
                panel = Art(page,glass,Color.white,(width-1320)/2,(height-764)/2,1320,764).rectTransform;
                Art(panel,halo,new Color(.12f,.44f,.77f,.24f),-90,-140,900,700);
                Art(panel,null,Gold,40,94,1240,1);
                ButtonAt(panel,"×",1222,24,60,54,()=>Go(back));
                if (screen==M.Campaign) Modes();
                else if (screen==M.Heroes) Heroes();
                else if (screen==M.Shop) ShopForge();
                else if (screen==M.TimeWeather) Climate();
                else if (screen==M.Map) Map();
                else Settings();
            }
            if (screen!=M.Play && EventSystem.current)
            {
                var first = page.GetComponentInChildren<Button>();
                if (first) EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        void Toast(string message)
        {
            if (!notice || !notice.transform.IsChildOf(page))
            {
                var bg = Art(page,glass,Color.white,width/2-330,height-184,660,58);
                notice = Label(bg.transform,"",10,0,640,58,21,White);
            }
            notice.transform.parent.gameObject.SetActive(true);
            notice.text = message; hideAt = Time.unscaledTime+2.6f;
        }

        void Intro()
        {
            if (screen==M.Loading)
            {
                float w = Screen.width/canvas.scaleFactor, h = Screen.height/canvas.scaleFactor;
                float ratio = LoadingArtwork ? LoadingArtwork.rect.width/LoadingArtwork.rect.height : w/h;
                float aw = Mathf.Max(w,h*ratio);
                Art(page,LoadingArtwork,LoadingArtwork ? Color.white : Ink,(w-aw)/2-area.xMin/canvas.scaleFactor,
                    (h-aw/ratio)/2+(area.yMax-Screen.height)/canvas.scaleFactor,aw,aw/ratio);
                Art(page,halo,Ink,width/2-600,height-300,1200,500);
                load = Bar(page,width/2-410,height-75,820,5,Gold,0);
                for (int i=0;i<5;i++)
                {
                    float cx = width/2+(i-2)*62;
                    Art(page,halo,Gold,cx-33,height-158,66,66);
                    sigils[i] = Art(page,jewel,Gold,cx-11,height-140,22,30);
                }
                return;
            }
            Art(page,fade,Ink,0,0,Mathf.Min(width,1250),height);
            Art(page,ring,Gold,80,98,94,94);
            Art(page,jewel,Ice,106,80,42,130);
            Art(page,jewel,White,74,136,106,18);
            Label(page,"C O A S T A L",202,75,524,74,44,Gold,true);
            Label(page,"SANCTUARY",197,131,715,100,80,White,true);
            Art(page,null,Gold,202,244,438,2);
            Label(page,"·   LoS 6.1.6",658,223,200,44,22,Gold,true);
            float x = width/2-580, y = height-144;
            Art(page,halo,Ink,x-200,y-105,1560,300);
            ButtonAt(page,L("Vào Thánh Địa","Enter Sanctuary"),x,y,326,78,()=>Go(M.Play),true);
            ButtonAt(page,L("Chiến Dịch LoS1","LoS1 Campaign"),x+344,y,314,78,()=>Go(M.Campaign));
            ButtonAt(page,L("Đội Hình","Party"),x+676,y,234,78,()=>{tab=0;Go(M.Heroes);});
            ButtonAt(page,L("Cài Đặt","Settings"),x+928,y,232,78,()=>Go(M.Settings));
        }

        string TimeLabel()
        {
            int mins = Mathf.FloorToInt(Weather.TimeOfDay*60)%1440;
            return $"{mins/60:00}:{mins%60:00}   ·   "+L(Skies[Weather.WeatherIndex],Weather.CurrentWeatherName);
        }

        void Hud()
        {
            float mid = width/2;
            Art(page,disc,Ink,29,25,166,166);
            Art(page,ring,Gold,26,22,172,172);
            Art(page,ring,new Color(.45f,.78f,1,.32f),56,52,112,112);
            for (int i=0;i<8;i++) dots[i] = Art(page,jewel,Ice,0,0,9,11).rectTransform;
            needle = Art(page,jewel,Gold,107,72,10,43).rectTransform;
            needle.pivot = new Vector2(.5f,.16f); needle.anchoredPosition = new Vector2(112,-108);
            Label(page,"N",96,30,32,26,18,White);
            Art(page,glass,Color.white,207,30,242,54);
            clock = Label(page,TimeLabel(),215,31,226,52,20,White);
            string[] wallet = { D.coins.ToString(),D.shards.ToString(),D.runeDust.ToString() };
            for (int i=0;i<3;i++)
            {
                float x = 207+99*i;
                Art(page,glass,Color.white,x,94,96,43);
                Art(page,i==0?disc:i==1?jewel:star,i==0?Gold:Ice,x+11,106,18,19);
                Label(page,wallet[i],x+31,95,56,40,17,White);
            }
            // Compact live Quest Tracker pill
            int chestsOpened = (D.ownedRelics.Contains("chest_0")?1:0) + (D.ownedRelics.Contains("chest_1")?1:0) + (D.ownedRelics.Contains("chest_2")?1:0);
            string questLine = chestsOpened < 3
                ? L($"Mở Rương Thánh Địa  {chestsOpened}/3", $"Open Sanctuary Chests  {chestsOpened}/3")
                : D.bestBossDamage <= 0
                    ? L("Khiêu chiến Boss 2204", "Challenge Boss 2204")
                    : L("Rèn Kiếm Tinh Tú · Lò Rèn", "Forge Starblade · Forge");
            var questBtn = ButtonAt(page,"",30,186,294,54,()=>Go(chestsOpened<3?M.Map:M.Shop));
            Art(questBtn.transform,null,Gold,0,8,4,38);
            Label(questBtn.transform,L("NHIỆM VỤ","QUEST"),16,4,260,18,11,Gold,true);
            Label(questBtn.transform,questLine,16,22,268,26,15,White,true);

            string[] names = { L("Chế Độ LoS1","LoS1 Modes"),L("Nhân Vật & Trang Bị","Heroes & Gear"),
                L("Ngọc Rune","Runes"),L("Cửa Hàng & Lò Rèn","Shop & Forge"),
                L("Thời Tiết","Weather"),L("Bản Đồ","Map"),L("Cài Đặt","Settings") };
            M[] pages = { M.Campaign,M.Heroes,M.Heroes,M.Shop,M.TimeWeather,M.Map,M.Settings };
            var tooltip = Art(page,glass,Color.white,width-490,100,460,46);
            var tip = Label(tooltip.transform,"",8,0,444,46,20,White);
            tooltip.gameObject.SetActive(false);
            for (int i=0;i<7;i++)
            {
                int id=i;
                var btn = ButtonAt(page,"",width-524+i*72,28,62,62,()=>{tab=id==2?2:0;Go(pages[id]);});
                btn.name=names[i];
                Glyph(btn.transform,id==3?5:id>3?id-1:id,31f,31f,0.95f);
                var trigger=btn.gameObject.AddComponent<EventTrigger>();
                void Tip(EventTriggerType type,string text)
                {
                    var entry=new EventTrigger.Entry {eventID=type};
                    entry.callback.AddListener(_=>{tip.text=text;tooltip.gameObject.SetActive(text.Length>0);});
                    trigger.triggers.Add(entry);
                }
                Tip(EventTriggerType.PointerEnter,names[i]); Tip(EventTriggerType.PointerExit,"");
            }
            for (int i=0;i<2;i++)
            {
                int slot=i, h=i==0?D.selectedMeleeIndex:D.selectedRangedIndex;
                var btn=ButtonAt(page,"",width-248,154+i*102,220,88,()=>Swap(slot));
                rims[i]=Portrait(btn.transform,h,135,5,78);
                Label(btn.transform,State.Heroes[h].name+"   "+(i+1),14,13,117,38,21,White);
                bars[i]=Bar(btn.transform,17,57,108,7,Jade);
            }
            bossBackdrop=Art(page,glass,new Color(1f,1f,1f,.86f),mid-292,8,584,128).gameObject;
            wave=Label(bossBackdrop.transform,"",57,6,470,40,21,White);
            enemy=Label(bossBackdrop.transform,"",23,44,538,40,21,Gold);
            var gauge=Box(bossBackdrop.transform,50,90,484,28);
            bossHp=Bar(gauge,0,0,484,14,Red);
            balance=Bar(gauge,0,21,484,5,Gold);
            for(int i=1;i<10;i++) Art(gauge,null,Ink,i*48.4f,-1,3,16);
            bossBackdrop.SetActive(false);
            streak=Label(page,"",width-331,375,294,80,49,Gold);
            Art(page,halo,Ink,mid-427,height-142,854,225);
            life=Label(page,"",mid-240,height-106,480,40,21,White);
            hp=Bar(page,mid-224,height-60,448,11,Jade);
            energy=Bar(page,mid-171,height-39,342,5,Gold);
            float[] xs={107,430,336,240,135,67}, ys={100,82,135,195,259,409};
            for(int i=0;i<6;i++)
            {
                int id=i;
                float size=i==4?120:i==0?108:80, r=size/2;
                float x=width-xs[i]-r,y=height-ys[i]-r;
                Art(page,halo,i==4?Gold:Ink,x-r/2,y-r/2,size*1.5f,size*1.5f);
                var b=ButtonAt(page,"",x,y,size,size,()=>{if(id==5){Combat.TriggerDash();dashUntil=Time.time+.55f;}else Combat.TriggerSkill(id);});
                b.sprite=disc;b.type=Image.Type.Simple;b.color=i==4?new Color(.06f,.29f,.53f):Ink;
                Sprite sIcon = SkillIcons != null && i < SkillIcons.Length ? SkillIcons[i] : null;
                if (sIcon != null)
                {
                    Art(b.transform,sIcon,Color.white,2,2,size-4,size-4);
                }
                else
                {
                    Art(b.transform,ring,i==4?Gold:Ice,0,0,size,size);
                    Glyph(b.transform,new[]{0,3,1,2,4,6}[i],r,r-3,size/73);
                }
                var cover=sweep[i]=Art(b.transform,disc,new Color(0,0,0,.79f),2,2,size-4,size-4);
                cover.type=Image.Type.Filled;cover.fillMethod=Image.FillMethod.Radial360;cover.fillOrigin=2;
                timers[i]=Label(b.transform,"",0,0,size,size,23,White);
                Art(b.transform,glass,Color.white,r-29,size-20,58,34);
                Label(b.transform,Keys[i],r-28,size-19,56,32,16,Gold);
            }
            for(int i=0;i<numbers.Length;i++) numbers[i]=Label(page,"",0,0,140,48,25,White);
            nextTick=0;
            Tick();
        }

        void Glyph(Transform p,int id,float x,float y,float scale)
        {
            void Part(Sprite s,float dx,float dy,float w,float h,float angle=0)
            {
                var t=Art(p,s,Gold,0,0,w*scale,h*scale).rectTransform;
                t.pivot=Vector2.one*.5f;
                t.anchoredPosition=new Vector2(x+dx*scale,-y-dy*scale);
                t.localRotation=Quaternion.Euler(0,0,angle);
            }
            switch(id)
            {
                case 0: Part(jewel,0,0,9,48,45);Part(jewel,0,0,9,48,-45);break;
                case 1: Part(disc,0,-9,15,15);Part(jewel,0,8,35,19);break;
                case 2: Part(jewel,0,0,23,39);Part(jewel,-14,4,6,16);Part(jewel,14,4,6,16);break;
                case 3: Part(disc,0,0,16,16);Part(jewel,0,0,4,43);Part(jewel,0,0,43,4);Part(ring,0,0,31,31);break;
                case 4: Part(ring,0,0,37,37);Part(jewel,0,0,11,46,-32);break;
                case 5: Part(ring,0,0,25,25);for(int i=0;i<4;i++)Part(jewel,0,0,5,41,45*i);Part(disc,0,0,15,15);break;
                default: for(int i=-1;i<=1;i++)Part(jewel,i*10,0,7,29,-26);break;
            }
        }

        void Tick()
        {
            bool boss=Boss.BossActive;
            float fraction=Combat.PlayerHp/Combat.PlayerMaxHp;
            health[Active]=hp.fillAmount=fraction;
            energy.fillAmount=Combat.Stamina/Combat.MaxStamina;
            for(int i=0;i<2;i++)
            {
                bars[i].fillAmount=health[i==0?D.selectedMeleeIndex:D.selectedRangedIndex];
                rims[i].color=i==D.activeSlot?Gold:Color.gray;
            }
            needle.localRotation=Quaternion.Euler(0,0,-Combat.transform.eulerAngles.y);
            for(int i=0;i<dots.Length;i++)
            {
                bool show=i<Weather.Landmarks.Length;
                dots[i].gameObject.SetActive(show);
                if (!show) continue;
                var delta=Weather.Landmarks[i].position-Combat.transform.position;
                dots[i].anchoredPosition=new Vector2(108,-103)+Vector2.ClampMagnitude(new Vector2(delta.x,delta.z)*.7f,62);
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
                t.rectTransform.anchoredPosition=new Vector2((pos.x-area.xMin)/canvas.scaleFactor-70,
                    (pos.y-area.yMax)/canvas.scaleFactor+age*68);
            }
            if(Time.unscaledTime<nextTick)return;
            nextTick=Time.unscaledTime+.066f;
            clock.text=TimeLabel();
            life.text=$"AR {State.GetARLevel()}     ·     {Combat.PlayerHp:0} / {Combat.PlayerMaxHp:0}";
            wave.text=Boss.IsInCampaign ? (Boss.TotalWaves>1?
                L("Đợt ","Wave ")+Boss.CurrentWave+"/"+Boss.TotalWaves:ModeTitle((int)Boss.ActiveMode))+
                (Boss.RemainingFoes==0?"   GO →":"   ·   "+Boss.RemainingFoes):"";
            enemy.text=boss?Boss.BossName+"   ·   "+(Boss.IsBossBroken?"BREAK":L("Pha ","Phase ")+
                (Boss.BossHp>Boss.BossMaxHp*.5f?1:2))+"   "+Mathf.CeilToInt(Boss.BossHp):"";
            if (bossBackdrop) bossBackdrop.SetActive(boss || Boss.IsInCampaign);
            bossHp.transform.parent.gameObject.SetActive(boss);
            bossHp.fillAmount=boss?Boss.BossHp/Boss.BossMaxHp:0;
            balance.fillAmount=boss?Boss.BossStagger:0;
            streak.text=Boss.IsActive && Boss.ComboCount>1?Boss.ComboCount+" COMBO":"";
            for(int i=0;i<6;i++)
            {
                float cd=i==5?Mathf.Max(0,dashUntil-Time.time):Combat.SkillCooldowns[i];
                sweep[i].fillAmount=cd/(i==5?.55f:Combat.SkillMaxCooldowns[i]);
                timers[i].text=cd>.1f?cd.ToString("0.0"):"";
            }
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
            Array.Fill(health,1f);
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
            Array.Fill(health,1f);
            result=won?L("Chiến thắng","Victory"):L("Kết thúc trận","Battle ended");
        }

        string ModeTitle(int id)=>id switch
        {
            0=>L("Chiến Dịch","Campaign"),1=>L("Boss Thế Giới","World Boss"),
            2=>L("Tháp Quỷ","Demon Tower"),3=>L("Đấu Trường","Arena"),_=>L("Thử Thách Ngày","Daily Trial")
        };

        void Heading(string title)
        {
            Art(panel,jewel,Gold,42,32,22,38);
            Label(panel,title,85,18,602,65,32,White,true);
            Label(panel,$"{D.coins} "+L("Vàng","Gold")+$"    ·    {D.runeDust} "+L("Bụi Ngọc","Dust")+
                $"    ·    {D.soulStones} "+L("Đá Hồn","Souls"),688,25,510,52,18,Gold);
        }

        void Modes()
        {
            Heading("LoS1   /   6.1.6");
            if(Boss.IsInCampaign)
            {
                Label(panel,ModeTitle((int)mode),240,215,840,100,54,Gold);
                ButtonAt(panel,L("Tiếp tục","Resume"),375,415,270,74,()=>Go(M.Play),true);
                ButtonAt(panel,L("Rút lui","Retreat"),675,415,270,74,()=>{Boss.RetreatCampaign();Go(M.Play);});
                return;
            }
            for(int i=0;i<5;i++)
            {
                int n=i;
                ButtonAt(panel,ModeTitle(i),41+249*i,119,239,62,()=>{mode=(GameModeType)n;Changed();},i==(int)mode);
            }
            string action, detail="";
            if(mode==GameModeType.Campaign)
            {
                for(int i=0;i<3;i++)
                {
                    int n=i;
                    ButtonAt(panel,new[]{"Normal","Hard","Hell"}[i],44+164*i,211,154,53,()=>{diff=n;Changed();},diff==i);
                    Label(panel,L("Chương ","Chapter ")+(i+1),44,285+i*101,170,78,23,Gold,true);
                    for(int j=0;j<3;j++)
                    {
                        int m=j;
                        var b=ButtonAt(panel,"",213+j*185,285+i*101,171,84,()=>{ch=n;st=m;Changed();},ch==i&&st==j);
                        Label(b.transform,$"{i+1}  -  {j+1}",0,6,171,36,22,ch==i&&st==j?Ink:White);
                        for(int k=0;k<3;k++)Art(b.transform,star,k<D.stageStars[diff*9+i*3+j]?White:Color.gray,49+k*26,46,22,22);
                    }
                }
                action=L("Vào Trận","Enter Battle");
                detail=State.GetStageName(ch+1,st+1)+"\n"+State.GetDifficultyName((StageDifficulty)diff);
                Label(panel,State.IsStageUnlocked(ch+1,st+1,(StageDifficulty)diff)?
                    L("Tổng sao   ","Total stars   ")+State.GetTotalCampaignStars()+" / 81":L("Chưa mở màn này","Stage locked"),48,606,718,63,23,Ice);
            }
            else
            {
                Art(panel,halo,new Color(.1f,.52f,.95f,.4f),148,179,540,430);
                Art(panel,ring,Gold,303,218,224,224);
                Glyph(panel,(int)mode,415,330,4);

                switch(mode)
                {
                    case GameModeType.WorldBoss:
                        detail="2204   ·   12 500 HP\n"+L("Kỷ lục ","Best ")+D.bestWorldBossDamage+"   /   "+L("Bậc ","Tier ")+D.worldBossTier;
                        action=L("Khiêu Chiến","Challenge");break;
                    case GameModeType.DemonTower:
                        detail=L("Tầng ","Floor ")+D.towerFloor+" / 50   ·   "+L("Bậc ","Tier ")+(1+(D.towerFloor-1)/10);
                        for(int i=0;i<50;i++)Art(panel,jewel,i<D.towerFloor?Gold:Color.gray,70+i*14,460,11,26);
                        action=L("Leo Tháp","Climb");break;
                    case GameModeType.Arena:
                        detail=State.GetArenaTierName()
                            +"   ·   "+D.arenaRating+$"\n{D.arenaWins} W   /   {D.arenaLosses} L";
                        action=L("Đấu 2v2","Fight 2v2");break;
                    default:
                        Label(panel,L("Vàng    ·    Bụi Ngọc    ·    Đá Hồn","Gold    ·    Rune Dust    ·    Soul Stones"),50,466,730,68,25,Gold);
                        detail=State.RemainingDailyTrials+" / 3   ·   00:00 UTC";
                        action=L("Bắt Đầu","Begin");break;
                }
                Label(panel,ModeTitle((int)mode),50,550,730,76,38,White);
            }
            Art(panel,glass,Color.white,816,215,454,490);
            Label(panel,detail,838,245,410,105,30,Gold);
            Label(panel,L("Phần thưởng","Rewards"),845,378,396,52,23,Ice);
            int index=ch*3+st;
            (int coins,int dust,int souls)=mode switch
            {
                GameModeType.Campaign=>((150+35*index)*(diff+1),(10+index*2)*(diff+1),2*(diff+1)),
                GameModeType.WorldBoss=>(1250,160,25),
                GameModeType.DemonTower=>(90+18*D.towerFloor,12+3*D.towerFloor,D.towerFloor%5==0?12:3),
                GameModeType.Arena=>(220,24,5),
                _=>(500,60,10)
            };
            string reward=coins+" "+L("Vàng","Gold")+"   ·   "+dust+" "+L("Bụi Ngọc","Dust")+"   ·   "+souls+" "+L("Đá Hồn","Souls");
            Label(panel,reward,835,435,416,92,21,White);
            if(mode!=GameModeType.DailyTrial || State.RemainingDailyTrials>0)
                ButtonAt(panel,action,868,582,350,79,Launch,true);
        }

        void Heroes()
        {
            Heading(L("Đội Hình","Party"));
            for(int i=0;i<6;i++)
            {
                int h=i;
                var b=ButtonAt(panel,"",40+i*208,120,198,99,()=>{hero=h;Changed();},hero==i);
                Portrait(b.transform,i,10,14,70);
                Label(b.transform,State.Heroes[i].name,80,15,106,40,21,hero==i?Ink:White);
                for(int j=0;j<Rank(i);j++)Art(b.transform,star,hero==i?Ink:Gold,85+j*18,58,17,17);
            }
            Portrait(panel,hero,115,246,200);
            var s=Stats(hero);
            Label(panel,State.Heroes[hero].name,45,450,340,46,29,White);
            Label(panel,$"HP {s.hp}    ATK {s.atk}    DEF {s.def}\nCRIT {s.critRate}%   CDR {Reduction(hero)}%\n"+
                L("Hút máu ","Lifesteal ")+Drain(hero)+"%",40,497,350,114,21,Ice);
            if(hero!=Active && !Boss.IsActive)
                ButtonAt(panel,L("Ra Trận","Deploy"),82,634,267,65,()=>{
                    health[Active]=Combat.PlayerHp/Combat.PlayerMaxHp;
                    State.SelectHero(hero); Equip();
                },true);
            for(int i=0;i<3;i++)
            {
                int n=i;
                ButtonAt(panel,L("Kỹ Năng|Trang Bị|Ngọc Rune","Skills|Equipment|Runes").Split('|')[i],
                    414+i*290,246,278,60,()=>{tab=n;Changed();},tab==i);
            }
            string[] names=tab==0?Keys:tab==1?L("Vũ khí|Áo giáp|Mũ|Giày|Nhẫn|Dây chuyền",
                "Weapon|Armor|Helm|Boots|Ring|Amulet").Split('|'):L("ATK|CRIT|HP|DEF|CDR|Hút máu","ATK|CRIT|HP|DEF|CDR|Lifesteal").Split('|');
            for(int i=0;i<(tab==0?4:6);i++)
            {
                int slot=(tab==0?0:tab==1?4:10)+i;
                int level=tab==0?D.heroes[hero].skillLevels[i]-1:tab==1?D.equipment[i].enhanceLevel:D.runes[i].level;
                int cost=tab==0?State.GetHeroSkillUpgradeCost(hero,i):tab==1?State.GetEquipmentUpgradeCost((EquipmentSlot)i):State.GetRuneUpgradeCost((RuneStat)i);
                var tile=Art(panel,glass,Color.white,414+i%2*435,332+i/2*128,422,116);
                int grade=tab==1?(int)D.equipment[i].rarity:level/3;
                Color rarity=grade>=3?Gold:grade>=2?new Color(.82f,.61f,1):grade>=1?Ice:Jade;
                Sprite itemSprite = tab == 1 && EquipmentIcons != null && i < EquipmentIcons.Length ? EquipmentIcons[i]
                    : tab == 2 && RuneIcons != null && i < RuneIcons.Length ? RuneIcons[i]
                    : tab == 0 && SkillIcons != null && i + 1 < SkillIcons.Length ? SkillIcons[i + 1]
                    : null;
                if (itemSprite != null)
                {
                    Art(tile.transform,itemSprite,Color.white,12,22,68,68);
                }
                else
                {
                    Art(tile.transform,ring,rarity,14,25,64,64);
                    Glyph(tile.transform,slot%6,46,57,.86f);
                }
                Label(tile.transform,names[i+(tab==0?1:0)]+(tab==0?"  Lv. "+(level+1):"  +"+level),85,16,155,42,20,White,true);
                bool max=cost<=0;
                Label(tile.transform,max?"MAX":cost+" "+(tab==2?L("Bụi","Dust"):L("Vàng","Gold")),85,56,150,40,18,Gold,true);
                if(!max)ButtonAt(tile.transform,tab==0?L("Nâng Cấp","Upgrade"):tab==1?L("Cường Hóa","Enhance"):L("Nâng Ngọc","Refine"),
                    240,28,166,60,()=>Upgrade(slot));
            }
            if(tab==0)
            {
                int cost=State.GetHeroAscensionCost(hero);
                Label(panel,Rank(hero)==5?"MAX":cost+" "+L("Đá Hồn","Soul Stones"),420,602,380,74,24,Gold);
                if(Rank(hero)<5)ButtonAt(panel,L("Nâng Sao","Ascend"),845,600,410,74,()=>Upgrade(-1),true);
            }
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
            var root=Box(panel,150,y,1020,58);
            Art(root,null,Ink,0,25,1020,8).raycastTarget=true;
            Art(root,null,Gold,0,28,1020,2);
            var track=Art(root,null,Color.clear,0,0,1020,58);
            track.raycastTarget=true;
            var handle=Art(track.transform,jewel,Gold,0,0,34,-8);
            handle.rectTransform.pivot=Vector2.one*.5f;
            handle.raycastTarget=true;
            var slider=root.gameObject.AddComponent<Slider>();
            slider.handleRect=handle.rectTransform;
            slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v=>change(v));
        }

        void Climate()
        {
            Heading(L("Thời Tiết","Weather"));
            for(int i=0;i<10;i++)
            {
                int id=i;
                var b=ButtonAt(panel,"",61+i%5*242,142+i/5*149,228,133,()=>{Weather.SetWeather(id);Changed();},Weather.WeatherIndex==i);
                Glyph(b.transform,i==7?4:3,114,43,1.25f);
                Label(b.transform,L(Skies[i],Weather.WeatherNames[i]),9,78,210,43,22,i==Weather.WeatherIndex?Ink:White);
            }
            clock=Label(panel,TimeLabel(),120,465,1080,75,36,Gold);
            SliderAt(562,Weather.TimeOfDay/24,v=>{Weather.AutoCycleTime=false;Weather.SetTime(v*23.999f);});
            for(int i=0;i<=4;i++)Label(panel,$"{i*6:00}:00",104+i*255,630,92,50,19,White);
        }

        void Map()
        {
            Heading(L("Bản Đồ","Waypoints"));
            Art(panel,disc,Ink,88,134,548,548);
            Art(panel,ring,Gold,88,134,548,548);
            Art(panel,ring,Ice,206,252,312,312);
            Label(panel,"N",342,150,40,35,22,Gold);
            float extent=1;
            foreach(var place in Weather.Landmarks)extent=Mathf.Max(extent,(place.position-Combat.transform.position).magnitude);
            Art(panel,jewel,White,355,396,14,24);
            for(int i=0;i<Weather.Landmarks.Length;i++)
            {
                var point=Weather.Landmarks[i];
                var delta=(point.position-Combat.transform.position)*(222/extent);
                Label(panel,(i+1).ToString(),342+delta.x,388-delta.z,40,40,25,Gold);
                ButtonAt(panel,(i+1)+"   ·   "+L(point.labelVi,point.labelEn),690,132+i*73,530,62,()=>{
                    if(Boss.IsInCampaign){Toast(L("Đang trong trận","Battle in progress"));return;}
                    Go(M.Play);
                    Combat.TeleportTo(point.position,point.yaw);
                    State.RecordLandmarkVisited(point.index);
                });
            }
        }

        void ShopForge()
        {
            Heading(L("Cửa Hàng & Lò Rèn","Shop & Forge"));
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                ButtonAt(panel, L("Cửa Hàng|Lò Rèn","Shop|Forge").Split('|')[i],
                    44 + i * 310, 120, 290, 58, () => { shopTab = n; Changed(); }, shopTab == i);
            }
            if (shopTab == 0)
            {
                var items = new (string name, string desc, int goldCost, int iconIdx, Action buy)[]
                {
                    (L("Hộp Bụi Ngọc","Rune Dust Crate"), L("+25 Bụi Ngọc","+25 Rune Dust"), 100, 1, () =>
                        { D.runeDust += 25; Toast(L("Đã mua +25 Bụi Ngọc","Bought +25 Dust")); }),
                    (L("Đá Hồn Anh Hùng","Hero Soul Stones"), L("+4 Đá Hồn","+4 Soul Stones"), 120, 5, () =>
                        { D.soulStones += 4; Toast(L("Đã mua +4 Đá Hồn","Bought +4 Souls")); }),
                    (L("Triệu Hồi Tinh Tú","Astral Wish ×1"), L("Ngẫu nhiên báu vật","Random relic bonus"), 160, 4, () =>
                        { D.wishes++; D.pityCount = (D.pityCount + 1) % 10; D.shards += 2; D.runeDust += 15;
                          if (D.pityCount == 0) { D.soulStones += 8; Toast(L("Nổ Bảo Hiểm! +8 Đá Hồn","Pity Hit! +8 Souls")); }
                          else Toast(L("Triệu hồi +2 Mảnh · +15 Bụi","Wish +2 Shards · +15 Dust")); }),
                    (L("Bình Hồi Sinh Lực","Vitality Elixir"), L("Hồi 100% HP đội hình","Full heal party"), 60, 2, () =>
                        { Combat.HealFull(); Array.Fill(health, 1f); Toast(L("Đã hồi đầy HP","Fully healed")); })
                };
                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    var card = Art(panel, glass, Color.white, 44 + (i % 2) * 624, 212 + (i / 2) * 238, 600, 210);
                    Sprite ic = RuneIcons != null && it.iconIdx < RuneIcons.Length ? RuneIcons[it.iconIdx] : null;
                    if (ic != null) Art(card.transform, ic, Color.white, 28, 42, 118, 118);
                    Label(card.transform, it.name, 168, 30, 404, 48, 25, White, true);
                    Label(card.transform, it.desc, 168, 76, 404, 38, 19, Ice, true);
                    ButtonAt(card.transform, it.goldCost + " " + L("Vàng","Gold"), 168, 128, 256, 56, () =>
                    {
                        if (D.coins < it.goldCost) { Toast(L("Không đủ Vàng","Not enough Gold")); return; }
                        D.coins -= it.goldCost; it.buy(); State.Save(); State.NotifyStateChanged();
                    }, true);
                }
            }
            else
            {
                bool hasBlade = D.ownedRelics.Contains("starblade_forged");
                bool hasRelic = D.ownedRelics.Contains("harbor_relic");
                var forgeList = new (string name, string desc, int gold, int dust, int souls, bool done, string id, Sprite ic)[]
                {
                    (L("Kiếm Tinh Tú","Legendary Starblade"),
                     L("Cộng vĩnh viễn +18% ATK đội hình","Permanent +18% Party ATK"),
                     240, 20, 4, hasBlade, "starblade_forged",
                     EquipmentIcons != null && EquipmentIcons.Length > 0 ? EquipmentIcons[0] : null),
                    (L("Thánh Vật Hải Cảng","Harbor Sanctuary Relic"),
                     L("Cộng vĩnh viễn +12% CRIT & +20% HP","Permanent +12% CRIT & +20% HP"),
                     200, 15, 3, hasRelic, "harbor_relic",
                     EquipmentIcons != null && EquipmentIcons.Length > 5 ? EquipmentIcons[5] : null)
                };
                for (int i = 0; i < forgeList.Length; i++)
                {
                    var fg = forgeList[i];
                    var card = Art(panel, glass, Color.white, 44 + i * 624, 224, 600, 440);
                    if (fg.ic != null) Art(card.transform, fg.ic, Color.white, 226, 36, 148, 148);
                    Label(card.transform, fg.name, 30, 198, 540, 48, 28, Gold);
                    Label(card.transform, fg.desc, 30, 250, 540, 42, 19, Ice);
                    Label(card.transform, $"{fg.gold} {L("Vàng","Gold")}  ·  {fg.dust} {L("Bụi","Dust")}  ·  {fg.souls} {L("Đá Hồn","Souls")}",
                        30, 298, 540, 38, 18, White);
                    if (fg.done)
                        Label(card.transform, L("ĐÃ RÈN HOÀN TẤT","FORGED"), 140, 358, 320, 56, 22, Jade);
                    else
                        ButtonAt(card.transform, L("Rèn Ngay","Forge Now"), 150, 356, 300, 62, () =>
                        {
                            if (D.coins < fg.gold || D.runeDust < fg.dust || D.soulStones < fg.souls)
                            { Toast(L("Thiếu nguyên liệu rèn","Missing forge materials")); return; }
                            D.coins -= fg.gold; D.runeDust -= fg.dust; D.soulStones -= fg.souls;
                            D.ownedRelics.Add(fg.id);
                            D.upgrades[i] = Math.Max(D.upgrades[i], 1);
                            State.Save(); State.NotifyStateChanged();
                            Toast(L("Rèn thành công ","Forged ") + fg.name + "!");
                        }, true);
                }
            }
        }

        void Settings()
        {
            Heading(L("Cài Đặt","Settings"));
            void Option(string title,string value,int row,Action toggle)
            {
                Label(panel,title,143,136+row*91,560,70,24,White,true);
                ButtonAt(panel,value,765,136+row*91,408,65,()=>{toggle();State.NotifyStateChanged();});
            }
            string Yes(bool b)=>b?L("Bật","On"):L("Tắt","Off");
            Option(L("Ngôn ngữ","Language"),L("Tiếng Việt","English"),0,()=>D.vietnamese=!D.vietnamese);
            Option(L("Giảm chuyển động","Reduced motion"),Yes(D.reducedMotion),1,()=>D.reducedMotion=!D.reducedMotion);
            Option(L("Giữ chuột phải để xoay","Hold RMB to look"),Yes(D.freeLookCamera),2,()=>D.freeLookCamera=!D.freeLookCamera);
            var volume=Label(panel,"",145,417,1020,60,23,Gold,true);
            void Volume(float v)
            {
                AudioListener.volume=D.volume=v;
                volume.text=L("Âm lượng   ","Volume   ")+Mathf.RoundToInt(v*100)+"%";
            }
            Volume(D.volume);
            SliderAt(480,D.volume,Volume);
            if(back==M.Play && !Boss.IsInCampaign) ButtonAt(panel,L("Màn Hình Chính","Title Screen"),448,612,424,66,()=>Go(M.Title));
        }
    }
}
