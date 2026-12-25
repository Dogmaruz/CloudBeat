using System;
using System.Collections.Generic;
using System.Linq;
using CloudBeat.Game;
using RhythmGame.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace RadioArchipelago.UI
{
    /// <summary>
    /// Native menu and session views for Radio Archipelago. View references are cached,
    /// catalog rows are bound by stable order, and controller notifications update visible data.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class RadioMenuPresenter : MonoBehaviour, IGamePresentation
    {
        private static readonly Color Ink = new Color32(27,49,83,255);
        private static readonly Color Muted = new Color32(103,123,143,255);
        private static readonly Color Cream = new Color32(251,242,225,255);
        private static readonly Color Paper = new Color32(255,250,240,255);
        private static readonly Color Mint = new Color32(80,193,169,255);
        private static readonly Color Coral = new Color32(245,108,82,255);
        private static readonly Color LineColor = new Color32(218,209,193,255);
        private const int RowsInView = 6;

        private IslandRun game;
        private ISongCatalog songs;
        private IGameResources resources;
        private SongRecord[] visibleSongs = Array.Empty<SongRecord>();
        private RadioIslandMenuWorld islandWorld;
        private MenuIslandPanorama panorama;
        private PlayerJourney profile;
        private RadioArtAssets art;
        private CourierCatalog couriers;
        private CourierSelection courierSelection;
        private Canvas canvas;
        private TMP_FontAsset font;
        private RectTransform safeArea;
        private GameObject backdrop, home, navigation, hud, overlay;
        private readonly Dictionary<string, GameObject> screens = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private readonly Dictionary<string, TMP_Text> navLabels = new Dictionary<string, TMP_Text>();
        private readonly Dictionary<string, Graphic> navMarks = new Dictionary<string, Graphic>();
        private readonly List<WorkshopItem> workshopItems = new List<WorkshopItem>();
        private readonly List<UnityEngine.UI.Image> workshopTabs = new List<UnityEngine.UI.Image>();
        private RectTransform workshopContent;
        private ScrollRect workshopScroll;
        private TMP_Text workshopCaption;
        private int workshopCategory;
        private readonly List<SongRowView> songRows = new List<SongRowView>();
        private readonly List<TMP_Text> stationStates = new List<TMP_Text>();
        private readonly List<UnityEngine.UI.Image> stationCards = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Image> stationMarks = new List<UnityEngine.UI.Image>();
        private readonly List<GameObject> stationLocks = new List<GameObject>();
        private Button previousSong, nextSong;
        private TMP_Text songTitle, courierName, hudScore, hudCombo, hudProgress, modeLabel, modeHint, lapText;
        private TMP_Text overlayTitle, overlayDetail, overlayScore, overlayReward, runComparison, atlasSummary, catalogMessage;
        private Button normalTab, endlessTab, pauseControl;
        private GameObject lapBadge, readyHome;
        private int displayedLap;
        private TMP_Text soundValue, vibrationValue, effectsValue;
        private CloudSongProgress songProgress;
        private CloudComboFlash comboFlash;
        private UnityEngine.UI.Button resumeButton, nextButton, reviveButton;
        private TMP_Text reviveLabel;
        private GameObject readyPrompt;
        private ScrollRect songScroll, atlasScroll;
        private string view = "Play";
        private string modal;
        private RunPhase lastPhase = (RunPhase)(-1);
        private Rect lastSafeArea;
        private int lastWidth, lastHeight;
        private int lastScore = -1, lastStreak = -1;
        private int lastProgressPercent = -1;
        private string lastSongId;
        private bool initialized;
        private bool initializing;
        private int lastReviveSeconds = -1;

        private sealed class SongRowView
        {
            public RectTransform root;
            public TMP_Text title, detail, best, last;
            public UnityEngine.UI.Image accent;
            public GameObject padlock;
            public UnityEngine.UI.Button button;
            public int index = -1;
        }

        private sealed class WorkshopItem
        {
            public int heroIndex = -1;
            public CourierEquipmentDefinition equipment;
            public UnityEngine.UI.Image surface;
            public TMP_Text title,state,price;
            public GameObject priceBadge;
        }

        public Canvas UICanvas => canvas;
        public bool IsBlockingInput => !initialized || ads.IsShowing || starOffer.activeSelf || modal != null || game != null && game.Phase != RunPhase.Playing && game.Phase != RunPhase.Ready;
        public string CurrentView => modal ?? view;
        public IReadOnlyList<SongRecord> VisibleSongs => visibleSongs;
        public int WorkshopCategory => workshopCategory;

        [Inject]
        public void Construct(IslandRun controller, ISongCatalog songCatalog, PlayerJourney progression,
            RadioArtAssets presentationArt, CourierCatalog courierCatalog, CourierSelection selection, IGameResources resourceProvider)
        {
            game = controller ?? throw new ArgumentNullException(nameof(controller));
            songs = songCatalog ?? throw new ArgumentNullException(nameof(songCatalog));
            profile = progression ?? throw new ArgumentNullException(nameof(progression));
            art = presentationArt ?? throw new ArgumentNullException(nameof(presentationArt));
            couriers = courierCatalog ?? throw new ArgumentNullException(nameof(courierCatalog));
            courierSelection = selection ?? throw new ArgumentNullException(nameof(selection));
            resources = resourceProvider ?? throw new ArgumentNullException(nameof(resourceProvider));
        }

        public void Initialize()
        {
            if (initialized || initializing) throw new InvalidOperationException("The radio presentation is already initialized or initializing.");
            if (game == null) throw new InvalidOperationException("The presentation must be composed before initialization.");
            initializing = true;
            try
            {
                visibleSongs = RadioIslandMenuPolicy.VisibleSongs(songs.Songs);
                var content = resources.Load<RadioIslandMenuCatalog>(RadioIslandMenuCatalog.ResourcePath);
                if(content==null) throw new InvalidOperationException("The public island menu content has not been authored.");
                islandWorld = new RadioIslandMenuWorld(game, content);
                string initialId = game.Selected?.id;
                if(RadioIslandMenuPolicy.IndexOf(initialId)<0 && RadioIslandMenuPolicy.IndexOf(game.IslandStage?.Definition?.SongId)>=0)
                    initialId=game.IslandStage.Definition.SongId;
                var initial=RadioIslandMenuPolicy.ResolveSelection(visibleSongs,initialId,profile);
                if (game.OpeningOnMenu)
                {
                    if (!islandWorld.Preview(initial)) throw new InvalidOperationException("Missing initial island.");
                }
                else
                {
                    bool rebuild=game.Selected?.id!=initial.id || game.IslandStage?.Definition!=content.ForSong(initial.id).Definition;
                    islandWorld.BindDefinition(initial.id);
                    if(rebuild && !game.PreviewTrack(initial.catalogId)) throw new InvalidOperationException("The public island entry is unavailable.");
                }
                islandWorld.ApplyLighting(initial.id);
                BuildViews(content);
                ShowProfileNotice();
            }
            catch
            {
                initialized = false;
                ReleasePresentation();
                throw;
            }
            finally { initializing = false; }
        }

        private void BuildViews(RadioIslandMenuCatalog content)
        {
            CreateFont();
            BuildCanvas(content);
            BuildHome();
            ads=CreateAds();
            BuildNavigation();
            BuildAtlas();
            BuildWorkshop();
            BuildSongs();
            BuildSettings();
            navigation.transform.SetAsLastSibling();
            BuildHud();
            BuildSessionOverlay();
            BuildStoreOffer();
            game.Changed += Refresh;
            courierSelection.Changed += RefreshCouriers;
            RefreshCouriers();
            ApplySafeArea();
            initialized = true;
            Refresh();
        }

        private void CreateFont()
        {
            // The builder installs persistent package settings; runtime never creates or
            // patches TMP's global configuration or opens an import dialog.
            if (TMP_Settings.LoadDefaultSettings() == null)
                throw new InvalidOperationException("TextMesh Pro settings are missing. Run Radio Archipelago's interface asset builder before play.");
            Font source = art.font != null ? art.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font = TMP_FontAsset.CreateFontAsset(source, 48, 6,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            if (font == null) throw new InvalidOperationException("The interface font needs Include Font Data enabled in its import settings.");
            font.name = "RadioArchipelago_RuntimeCyrillic";
            font.isMultiAtlasTexturesEnabled = true;
            font.TryAddCharacters("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя0123456789—–·:.,!?+−/()%");
        }

        private void BuildCanvas(RadioIslandMenuCatalog content)
        {
            var root = new GameObject("RadioArchipelagoCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 1168);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            backdrop = Rect("SkyIslandsBackground", root.transform, Vector2.zero, Vector2.one).gameObject;
            var sky = (RectTransform)backdrop.transform;
            Panel("MenuPaper",sky,Vector2.zero,new Vector2(1,.45f),Cream);
            CloudSprite("OpenSea",sky,"Sky",0,.419f,1,1,false);
            var islands=Rect("IslandViews",sky,Vector2.zero,Vector2.one);
            panorama=new MenuIslandPanorama(islands,content,resources);
            CloudSprite("CloudBank",sky,"Clouds",0,0,1,.553f,false);
            safeArea=Rect("SafeArea",root.transform,Vector2.zero,Vector2.one);
        }

        private TMP_FontAsset displayFace;
        private readonly Dictionary<string,GameObject> navSelection=new Dictionary<string,GameObject>();
        private static readonly Color BerryInk=new Color32(32,44,86,255);

        private Image CloudSprite(string name,Transform parent,string asset,float x,float y,float right,float top,bool preserve=true)
        {
            var image=Panel(name,parent,new Vector2(x,y),new Vector2(right,top),Color.white);
            image.sprite=resources.Load<Sprite>("CloudBeat/"+asset);
            if(!image.sprite) throw new InvalidOperationException("Missing Cloud Beat sprite "+asset);
            image.preserveAspect=preserve;
            return image;
        }

        // Home artwork and hit areas are separate so a small glyph can still be tapped comfortably.
        private Button Tap(string name,Transform parent,float x,float y,float right,float top,Action click)
        {
            return Button(name,parent,"",16,BerryInk,new Vector2(x,y),new Vector2(right,top),Color.clear,click);
        }

        private void BuildHome()
        {
            home=Rect("Home",safeArea,Vector2.zero,Vector2.one).gameObject;
            var t=home.transform;
            var source=resources.Load<Font>("CloudBeat/Nunito");
            displayFace=TMP_FontAsset.CreateFontAsset(source,78,8,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic);
            displayFace.isMultiAtlasTexturesEnabled=true;
            displayFace.TryAddCharacters("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789- ");
            CloudSprite("BrandName",t,English ? "LogoEN" : "LogoRU",.13f,.817f,.87f,.996f);
            BuildHomeWallet(t);
            var mode=Button("HomeModeButton",t,"",17,BerryInk,new Vector2(.655f,.761f),new Vector2(.976f,.819f),Paper,
                ()=>Navigate("Songs"));
            Lift(mode.image,3);
            CloudSprite("Cup",mode.transform,"Cup",.027f,.137f,.286f,.883f);
            Display("ModeTitle",mode.transform,L("РЕЖИМ","MODE"),12,SeaGreen,.255f,.508f,.91f,.921f);
            modeLabel=Display("Mode",mode.transform,"",17,BerryInk,.212f,.08f,.951f,.606f);
            var gear=Tap("SettingsButton",t,.842f,.913f,.997f,1,()=>Navigate("Settings"));
            var disc=CloudSprite("Backdrop",gear.transform,"Mask",.18f,.18f,.82f,.82f);
            disc.color=Paper;
            disc.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(0,-3);
            CloudSprite("Cog",gear.transform,"Gear",.30f,.29f,.70f,.71f);

            CloudSprite("GoldenStage",t,"Stage",.202f,.47f,.798f,.574f,false);
            var previewRect=Rect("CourierHero",t,Vector2.zero,Vector2.one);
            var shadow=CloudSprite("CourierContactShadow",previewRect,"Mask",0,0,0,0,false);
            shadow.color=new Color(.025f,.17f,.20f,.30f);
            var preview=Rect("Preview",previewRect,Vector2.zero,Vector2.one);
            preview.gameObject.AddComponent<RawImage>().raycastTarget=false;
            homePreview=preview.gameObject.AddComponent<CourierMenuPreview>();
            homePreview.Initialize(courierSelection,(RectTransform)t,shadow.rectTransform);

            var song=Tap("SongLibraryButton",t,.194f,.375f,.806f,.457f,()=>Navigate("Songs"));
            CloudSprite("Record",song.transform,"Record",.023f,.18f,.189f,.82f);
            songTitle=Label("SelectedSongTitle",song.transform,"",43,BerryInk,new Vector2(.198f,.02f),new Vector2(.995f,.98f));
            songTitle.font=displayFace;
            songTitle.enableAutoSizing=true;
            songTitle.fontSizeMin=18;
            songTitle.fontSizeMax=45;
            songTitle.textWrappingMode=TextWrappingModes.NoWrap;
            previousSong=Tap("PreviousSongButton",t,.048f,.373f,.197f,.457f,()=>CycleSong(-1));
            nextSong=Tap("NextSongButton",t,.803f,.373f,.952f,.457f,()=>CycleSong(1));
            CloudSprite("Arrow",previousSong.transform,"Left",.15f,.14f,.85f,.86f);
            CloudSprite("Arrow",nextSong.transform,"Right",.15f,.14f,.85f,.86f);

            BuildCourierStrip(t);
            courierName=Label("SelectedCourierName",t,"",14,BerryInk,new Vector2(.30f,.221f),new Vector2(.70f,.242f));
            courierName.font=displayFace;
            var play=Tap("PlayButton",t,.044f,.113f,.956f,.226f,HomeAction);
            var red=CloudSprite("RedButton",play.transform,"Play",0,0,1,1,false);
            play.targetGraphic=red;
            playTriangle=CloudSprite("Triangle",play.transform,"Triangle",.227f,.32f,.326f,.743f).gameObject;
            var text=Label("PlayTitle",play.transform,L("ИГРАТЬ","PLAY"),53,Color.white,new Vector2(.334f,.06f),new Vector2(.799f,.98f));
            text.font=displayFace;
            text.enableAutoSizing=true;text.fontSizeMin=25;text.fontSizeMax=54;
            text.textWrappingMode=TextWrappingModes.NoWrap;
            text.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(0,-2);
            playCaption=text;
            unlockCaption=Rect("UnlockHero",play.transform,Vector2.zero,Vector2.one).gameObject;
            CloudSprite("Star",unlockCaption.transform,"Star",.083f,.19f,.299f,.81f);
            unlockPrice=Display("UnlockPrice",unlockCaption.transform,"",41,Color.white,.282f,.06f,.91f,.98f);
            unlockPrice.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(0,-2);
            unlockCaption.SetActive(false);
        }

        private void BuildNavigation()
        {
            navigation=Rect("Navigation",safeArea,Vector2.zero,new Vector2(1,.111f)).gameObject;
            Panel("NavigationSurface",navigation.transform,new Vector2(-.01f,-.4f),new Vector2(1.01f,.948f),new Color32(255,244,227,255),true);
            string[] keys={"Play","Atlas","Workshop"};
            string[] titles={L("Игра","Play"),L("Атлас","Atlas"),L("Образы","Outfits")};
            string[] assets={"Home","Map","Wardrobe"};
            for(int i=0;i<3;i++)
            {
                string key=keys[i];
                var button=Tap("Navigation_"+key,navigation.transform,i/3f,0,(i+1)/3f,1,()=>Navigate(key));
                var active=Panel("Active",button.transform,new Vector2(.102f,.06f),new Vector2(.898f,.39f),new Color32(133,232,206,255),true);
                navSelection.Add(key,active.gameObject);
                navMarks.Add(key,CloudSprite("Mark",button.transform,assets[i],.24f,.32f,.76f,.985f));
                var label=Label("Title",button.transform,titles[i],23,BerryInk,new Vector2(.015f,.04f),new Vector2(.985f,.394f));
                label.font=displayFace;label.enableAutoSizing=true;label.fontSizeMin=14;label.fontSizeMax=24;
                navLabels.Add(key,label);
            }
        }

        private static readonly Color Dusk=new Color32(67,82,117,255);
        private static readonly Color SeaGreen=new Color32(14,122,118,255);
        private static readonly Color Splash=new Color32(151,239,214,255);
        private Image sessionIcon;
        private Image rewardIcon;
        private TMP_Text wallet;
        private readonly List<Image> switchRails=new List<Image>();
        private readonly List<RectTransform> switchThumbs=new List<RectTransform>();

        private TMP_Text Display(string name,Transform root,string value,float size,Color color,float x,float y,float x2,float y2,
            TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var title=Label(name,root,value,size,color,new Vector2(x,y),new Vector2(x2,y2),align);
            title.font=displayFace;
            title.textWrappingMode=TextWrappingModes.NoWrap;
            title.enableAutoSizing=true;
            title.fontSizeMin=Mathf.Min(15,size*.63f);title.fontSizeMax=size;
            return title;
        }

        private void Lift(Graphic target,float amount=4)
        {
            var shadow=target.gameObject.AddComponent<Shadow>();
            shadow.effectDistance=new Vector2(0,-amount);
            shadow.effectColor=new Color32(119,59,46,46);
        }

        private Button ActionButton(string name,Transform root,string title,float size,float x,float y,float x2,float y2,Action callback)
        {
            var button=Button(name,root,"",size,Color.white,new Vector2(x,y),new Vector2(x2,y2),
                new Color32(246,55,59,255),callback);
            var caption=LabelInButton(button);
            caption.rectTransform.SetAsLastSibling();
            caption.font=displayFace;caption.color=Color.white;caption.text=title;
            caption.enableAutoSizing=true;caption.fontSizeMin=14;caption.fontSizeMax=size;
            caption.textWrappingMode=TextWrappingModes.NoWrap;
            SetAnchors(caption.rectTransform,new Vector2(.034f,.064f),new Vector2(.966f,1));
            return button;
        }

        private void CloseButton(string key,Transform root)
        {
            var close=Tap("ClosePanelButton_"+key,root,.832f,.888f,.997f,1,ClosePopup);
            Lift(CloudSprite("Pearl",close.transform,"Mask",.18f,.18f,.82f,.82f),3);
            CloudSprite("Cross",close.transform,"Close",.306f,.306f,.694f,.694f);
        }

        private GameObject CreateScreen(string key,string title,string subtitle)
        {
            var screen=Rect(key+"Screen",safeArea,new Vector2(0,.111f),new Vector2(1,1)).gameObject;
            var root=screen.transform;
            CloudSprite("Sky",root,"Sky",-.10f,.45f,1.10f,1.05f,false);
            CloudSprite("CreamClouds",root,"Clouds",-.045f,-.012f,1.045f,1.021f,false);
            string badge=key=="Atlas"?"Map":key=="Workshop"?"Wardrobe":key=="Settings"?"Gear":"Record";
            CloudSprite("Badge",root,badge,.055f,.892f,.193f,.992f);
            var heading=Display("Title",root,title,43,Color.white,.215f,.896f,.822f,.995f,TextAlignmentOptions.MidlineLeft);
            var outline=heading.gameObject.AddComponent<Outline>();
            outline.effectColor=BerryInk;outline.effectDistance=new Vector2(2,-2);
            if(!string.IsNullOrEmpty(subtitle))
                Display("Subtitle",root,subtitle,18,Dusk,.045f,.818f,.955f,.882f);
            screens.Add(key,screen);
            screen.SetActive(false);
            return screen;
        }

        // The viewport and its rows use relative anchors, including before the
        // first CanvasScaler update. Leave room for the scroll thumb and shadows.
        private ScrollRect TrackList(string name,Transform root,float bottom,float top)
        {
            var area=Rect(name,root,new Vector2(.048f,bottom),new Vector2(.967f,top));
            var list=area.gameObject.AddComponent<ScrollRect>();
            list.horizontal=false;
            list.movementType=ScrollRect.MovementType.Clamped;
            list.scrollSensitivity=32;
            var viewport=Panel("Viewport",area,Vector2.zero,new Vector2(.979f,1),Color.clear);
            viewport.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            list.viewport=viewport.rectTransform;
            list.content=Rect("Content",list.viewport,new Vector2(0,1-visibleSongs.Length/(float)RowsInView),Vector2.one);
            list.content.pivot=new Vector2(.5f,1);
            var rail=Panel("Rail",area,new Vector2(.988f,.01f),new Vector2(1,.99f),new Color(.14f,.22f,.36f,.11f),true);
            var thumb=Panel("Thumb",rail.transform,Vector2.zero,Vector2.one,Mint,true);
            rail.raycastTarget=thumb.raycastTarget=true;
            var bar=rail.gameObject.AddComponent<Scrollbar>();
            bar.direction=Scrollbar.Direction.BottomToTop;
            bar.handleRect=thumb.rectTransform;
            bar.targetGraphic=thumb;
            bar.navigation=new Navigation {mode=Navigation.Mode.None};
            list.verticalScrollbar=bar;
            return list;
        }

        private Button TrackCard(string name,ScrollRect list,int index,Action select)
        {
            float count=visibleSongs.Length;
            var card=Button(name,list.content,"",16,Ink,new Vector2(.005f,1-(index+.93f)/count),
                new Vector2(.995f,1-(index+.04f)/count),Paper,select);
            Lift(card.image,3);
            return card;
        }

        private void ShowSelection(ScrollRect list)
        {
            list.StopMovement();
            int first=RadioIslandMenuPolicy.IndexOf(game.Selected?.id)-(RowsInView-1)/2;
            list.verticalNormalizedPosition=1-Mathf.Clamp01(first/(float)Mathf.Max(1,visibleSongs.Length-RowsInView));
        }

        private void BuildAtlas()
        {
            var screen=CreateScreen("Atlas",L("Атлас","Atlas"),L("Выбери остров и его мелодию","Pick an island and its song"));
            atlasSummary=Display("AtlasSummary",screen.transform,"",21,SeaGreen,.08f,.755f,.92f,.822f);
            atlasScroll=TrackList("AtlasScroll",screen.transform,.128f,.75f);
            for(int i=0;i<visibleSongs.Length;i++)
            {
                int island=i;
                var card=TrackCard("Station_"+i,atlasScroll,i,()=>ChooseIsland(island,atlasSummary));
                stationCards.Add(card.image);
                var frame=Rect("Inset",card.transform,new Vector2(.015f,.03f),new Vector2(.255f,.97f));
                var islandIcon=Rect("Island",frame,Vector2.zero,Vector2.one);
                var raw=islandIcon.gameObject.AddComponent<RawImage>();
                raw.texture=panorama.Thumbnail(i);raw.raycastTarget=false;
                var ratio=islandIcon.gameObject.AddComponent<AspectRatioFitter>();
                ratio.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
                ratio.aspectRatio=(float)raw.texture.width/raw.texture.height;
                Display("Name",card.transform,RadioIslandMenuPolicy.IslandName(i,English ? "en" : "ru"),23,BerryInk,.264f,.475f,.863f,.954f,TextAlignmentOptions.MidlineLeft);
                Display("Description",card.transform,SongTitle(visibleSongs[i]),16,Dusk,.265f,.11f,.568f,.51f,TextAlignmentOptions.MidlineLeft);
                stationStates.Add(Display("Progress",card.transform,"",14,SeaGreen,.568f,.11f,.855f,.51f));
                stationMarks.Add(CloudSprite("Beacon",card.transform,"Right",.873f,.21f,.971f,.79f));
                stationLocks.Add(IslandLock(card.transform,.92f));
            }
            ActionButton("AtlasPlayButton",screen.transform,L("К ВЫБОРУ ГЕРОЯ","CHOOSE A HERO"),25,.135f,.015f,.865f,.112f,()=>Navigate("Play"));
        }

        private void BuildWorkshop()
        {
            var screen=CreateScreen("Workshop",L("Образы","Outfits"),L("Собери свой образ и отправляйся в эфир.","Pick an outfit and go on air."));
            var stage=Panel("OutfitStage",screen.transform,new Vector2(.06f,.535f),new Vector2(.94f,.813f),Color.white,true);
            Lift(stage);
            var view=Panel("View",stage.transform,Vector2.zero,Vector2.one,Color.white,true);
            view.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            CloudSprite("Sky",view.transform,"Sky",0,-.52f,1,1.20f,false);
            CloudSprite("Plinth",view.transform,"Stage",.27f,-.044f,.73f,.183f,false);
            wallet=Display("Wallet",stage.transform,"",18,BerryInk,.77f,.78f,.98f,.95f);
            var counter=CloudButtonFace.Add(Rect("Purse",stage.transform,new Vector2(.696f,.769f),new Vector2(.98f,.97f)),Paper);
            CloudSprite("Star",counter.transform,"Star",.019f,.088f,.474f,.912f);
            wallet.transform.SetAsLastSibling();
            SetAnchors(wallet.rectTransform,new Vector2(.828f,.774f),new Vector2(.97f,.965f));
            var portrait=Rect("OutfitPreview",stage.transform,new Vector2(.02f,.02f),new Vector2(.98f,.98f));
            portrait.gameObject.AddComponent<UnityEngine.UI.RawImage>().raycastTarget=true;
            var aspect=portrait.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio=1;
            var preview=portrait.gameObject.AddComponent<CourierMenuPreview>();
            preview.InitializePortrait(courierSelection);
            workshopCaption=Display("OutfitHeroName",screen.transform,"",20,BerryInk,.07f,.491f,.93f,.537f);
            string[] categories={L("Герои","Heroes"),L("Рюкзаки","Backpacks"),L("На голову","Headwear"),L("Шарфы","Scarves")};
            for(int i=0;i<categories.Length;i++)
            {
                int category=i; float x=.055f+i*.225f;
                var tab=Button("OutfitCategory_"+i,screen.transform,categories[i],15,Ink,new Vector2(x,.432f),new Vector2(x+.213f,.489f),Paper,() => ShowWorkshopCategory(category));
                var label=LabelInButton(tab);
                label.font=displayFace;
                label.enableAutoSizing=true;
                label.fontSizeMin=12;label.fontSizeMax=17;
                label.textWrappingMode=TextWrappingModes.NoWrap;
                SetAnchors(label.rectTransform,new Vector2(.025f,.075f),new Vector2(.975f,1));
                Lift(tab.image,2);
                workshopTabs.Add(tab.GetComponent<UnityEngine.UI.Image>());
            }
            var root=Rect("OutfitScroll",screen.transform,new Vector2(.06f,.012f),new Vector2(.94f,.417f));
            workshopScroll=root.gameObject.AddComponent<ScrollRect>();
            workshopScroll.horizontal=false; workshopScroll.vertical=true;
            workshopScroll.movementType=ScrollRect.MovementType.Clamped; workshopScroll.scrollSensitivity=35;
            var viewport=Rect("Viewport",root,Vector2.zero,Vector2.one);
            viewport.gameObject.AddComponent<UnityEngine.UI.Image>().color=Color.white;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            workshopContent=Rect("Content",viewport,new Vector2(0,1),Vector2.one);
            workshopContent.pivot=new Vector2(.5f,1);
            var layout=workshopContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing=8; layout.childControlWidth=true; layout.childControlHeight=true;
            layout.childForceExpandWidth=true; layout.childForceExpandHeight=false;
            var fitter=workshopContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit=ContentSizeFitter.FitMode.Unconstrained; fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            workshopScroll.viewport=viewport; workshopScroll.content=workshopContent;
            BuildStoreBonus(screen.transform);
            ShowWorkshopCategory(0);
        }

        public void ShowWorkshopCategory(int category)
        {
            if(category<0 || category>3) throw new ArgumentOutOfRangeException(nameof(category));
            workshopCategory=category;
            if(workshopContent==null) return;
            foreach(Transform child in workshopContent) {child.gameObject.SetActive(false);Destroy(child.gameObject);}
            workshopItems.Clear();
            if(category==0)
            {
                for(int i=0;i<couriers.entries.Length;i++) AddWorkshopItem(i,null);
            }
            else
            {
                var kind=(CourierEquipmentKind)(category-1);
                if(kind!=CourierEquipmentKind.Backpack) AddWorkshopItem(-1,null);
                string starterPack=courierSelection.SelectedDefinition.defaultBackpackId;
                foreach(var entry in couriers.equipment.Where(e=>e!=null && e.kind==kind)
                    .OrderBy(e=>e.id==starterPack ? -1 :
                        CourierPrices.PackOwner(e.id)!=null && !profile.HasItem(e.id) ? int.MaxValue : CourierPrices.Price(e.id)))
                    AddWorkshopItem(-1,entry);
            }
            foreach(var item in workshopTabs) item.color=Paper;
            if(workshopTabs.Count>category) workshopTabs[category].color=Splash;
            LayoutRebuilder.ForceRebuildLayoutImmediate(workshopContent);
            workshopScroll.StopMovement(); workshopScroll.verticalNormalizedPosition=1;
            RefreshWorkshopSelection();
        }

        private void AddWorkshopItem(int heroIndex, CourierEquipmentDefinition equipment)
        {
            var row=new WorkshopItem {heroIndex=heroIndex,equipment=equipment};
            string key=heroIndex>=0?"Hero_"+heroIndex:equipment!=null?equipment.id:"None";
            var button=Button("WorkshopItem_"+key,workshopContent,"",18,Ink,Vector2.zero,Vector2.one,Paper,()=>PickItem(row));
            Lift(button.image,2);
            var element=button.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight=96; element.minHeight=96; element.flexibleHeight=0;
            row.surface=button.GetComponent<UnityEngine.UI.Image>();
            Sprite sprite=heroIndex>=0?couriers.entries[heroIndex].icon:equipment?.icon;
            var icon=Panel("Portrait",button.transform,new Vector2(.015f,.045f),new Vector2(.22f,.955f),sprite!=null?Color.white:Color.clear);
            icon.sprite=sprite; icon.preserveAspect=true; icon.raycastTarget=false;
            if(sprite!=null)
            {
                var clip=CloudSprite("PortraitCircle",button.transform,"Mask",.026f,.055f,.211f,.945f);
                clip.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                icon.rectTransform.SetParent(clip.transform,false);
                SetAnchors(icon.rectTransform,Vector2.zero,Vector2.one);
            }
            string name=heroIndex>=0 ? HeroName(couriers.entries[heroIndex]) :
                equipment!=null ? GearName(equipment) : L("Без предмета","None");
            var nameLabel=Label("Name",button.transform,name,20,Ink,new Vector2(.245f,.41f),new Vector2(.95f,.91f),TextAlignmentOptions.MidlineLeft,FontStyles.Bold);
            nameLabel.font=displayFace;nameLabel.fontStyle=FontStyles.Normal;
            nameLabel.enableAutoSizing=true; nameLabel.fontSizeMin=13; nameLabel.fontSizeMax=20;
            row.state=Label("SelectionState",button.transform,"",13,Muted,new Vector2(.245f,.08f),new Vector2(.95f,.43f),TextAlignmentOptions.MidlineLeft);
            row.state.font=displayFace;
            var price=CloudButtonFace.Add(Rect("Cost",button.transform,new Vector2(.72f,.215f),new Vector2(.97f,.785f)),
                new Color32(255,226,146,255),CloudButtonFace.Shape.Tag);
            row.priceBadge=price.gameObject;
            CloudSprite("Currency",price.transform,"Star",.02f,.06f,.47f,.94f);
            row.price=Display("Amount",price.transform,"",18,BerryInk,.423f,.01f,.951f,.99f);
            nameLabel.textWrappingMode=TextWrappingModes.NoWrap;
            row.state.textWrappingMode=TextWrappingModes.NoWrap;
            row.state.enableAutoSizing=true;
            row.state.fontSizeMin=11;
            row.state.fontSizeMax=15;
            row.title=nameLabel;
            workshopItems.Add(row);
        }

        private void RefreshWorkshopSelection()
        {
            UpdateWallet();
            if(workshopCaption!=null) workshopCaption.text=HeroName(courierSelection.SelectedDefinition);
            var chosen=workshopCategory>0?courierSelection.SelectedEquipment((CourierEquipmentKind)(workshopCategory-1)):null;
            foreach(var row in workshopItems)
            {
                bool selected=row.heroIndex>=0?row.heroIndex==courierSelection.SelectedIndex:row.equipment==chosen;
                row.surface.color=selected?new Color(.83f,.94f,.87f):Paper;
                row.state.text=selected
                    ? (row.heroIndex>=0 ? L("В ЭФИРЕ","ON AIR") : L("НАДЕТО","EQUIPPED"))
                    : (row.heroIndex>=0 ? L("Выбрать героя","Choose hero") : L("Примерить","Try on"));
                row.state.color=selected?new Color(.13f,.44f,.32f):Muted;
                string id=row.heroIndex>=0 ? couriers.entries[row.heroIndex].id : row.equipment?.id;
                bool locked=id!=null && !profile.HasItem(id);
                bool included=CourierPrices.PackOwner(id)!=null;
                bool showPrice=locked && !included;
                row.priceBadge.SetActive(showPrice);
                var max=row.title.rectTransform.anchorMax;
                max.x=showPrice ? .71f : .958f;
                row.title.rectTransform.anchorMax=max;
                row.state.rectTransform.anchorMax=new Vector2(max.x,.43f);
                if(included && locked)
                {
                    row.state.text=L("Откроется вместе с героем","Unlocks with the hero");
                    row.state.color=Dusk;
                }
                else if(included && id==courierSelection.SelectedDefinition.defaultBackpackId)
                    row.state.text=selected ? L("НАДЕТО  ·  Базовый рюкзак","EQUIPPED  ·  Starter backpack") :
                        L("Базовый рюкзак","Starter backpack");
                else if(showPrice)
                {
                    int price=CourierPrices.Price(id);
                    row.price.text=price.ToString("N0");
                    row.state.text=price<0 ? L("Недоступно","Unavailable") : profile.Gold>=price ? L("Можно открыть","Ready to unlock") :
                        string.Format(L("Не хватает {0}","Need {0} more"),(price-profile.Gold).ToString("N0"));
                    row.state.color=price>=0 && profile.Gold>=price ? SeaGreen : Dusk;
                }
            }
        }


        private GameObject IslandLock(Transform card, float center)
        {
            var slot=Rect("LockSlot",card,new Vector2(center-.047f,.224f),new Vector2(center+.047f,.776f));
            var square=Rect("Icon",slot,Vector2.zero,Vector2.one);
            var fit=square.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio=1;
            return AddLock(square,0,0,1,1);
        }

        private static string ModeName(bool endless) => endless ? L("Бесконечный","Endless") : L("Обычный","Normal");
        private static string MultiplierHint => L("Каждые 8 точных подряд повышают множитель до ×4",
            "Every 8 perfect hits in a row boost points up to ×4");

        private void BuildSongs()
        {
            var screen=CreateScreen("Songs",L("Мелодии","Songs"),L("Выбери режим и песню","Choose a mode and a song"));
            CloseButton("Songs",screen.transform);
            var root=screen.transform;
            Button Tab(bool endless,float x,float right)
            {
                var button=Button(endless?"EndlessModeButton":"NormalModeButton",root,ModeName(endless),21,
                    BerryInk,new Vector2(x,.731f),new Vector2(right,.81f),Paper,()=>SelectMode(endless));
                var title=LabelInButton(button);
                title.font=displayFace; title.enableAutoSizing=true; title.fontSizeMin=14;title.fontSizeMax=21;
                title.textWrappingMode=TextWrappingModes.NoWrap;
                Lift(button.image,2);
                return button;
            }
            normalTab=Tab(false,.055f,.485f);
            endlessTab=Tab(true,.51f,.946f);
            modeHint=Display("ModeHint",root,"",16,SeaGreen,.047f,.669f,.953f,.72f);
            Display("RecordsHeading",root,L("Мои рекорды","My scores"),21,BerryInk,.112f,.606f,.505f,.667f,TextAlignmentOptions.MidlineLeft);
            Display("BestHeading",root,L("Рекорд","Best"),16,Dusk,.498f,.606f,.714f,.666f);
            Display("LastHeading",root,L("Последний","Last"),16,Dusk,.722f,.606f,.945f,.666f);
            catalogMessage=Display("CatalogMessage",root,"",17,SeaGreen,.04f,.003f,.96f,.063f);
            songScroll=TrackList("SongScroll",root,.066f,.605f);
            for(int i=0;i<visibleSongs.Length;i++)
            {
                var row=new SongRowView {index=i};
                row.button=TrackCard("SongRow_"+i,songScroll,i,()=>ChooseIsland(row.index,catalogMessage));
                row.root=(RectTransform)row.button.transform;
                row.accent=Panel("Accent",row.root,new Vector2(.025f,.18f),new Vector2(.04f,.82f),Mint,true);
                row.title=Display("Title",row.root,"",20,Ink,.066f,.456f,.487f,.939f,TextAlignmentOptions.MidlineLeft);
                row.detail=Display("Detail",row.root,"",14,Dusk,.066f,.082f,.487f,.49f,TextAlignmentOptions.MidlineLeft);
                row.best=Display("Best",row.root,"",20,SeaGreen,.495f,.106f,.744f,.932f);
                row.last=Display("Latest",row.root,"",18,Dusk,.748f,.106f,.977f,.932f);
                row.padlock=IslandLock(row.root,.902f);
                songRows.Add(row);
            }
        }

        private void SelectMode(bool endless)
        {
            if(game.Phase!=RunPhase.Menu || ads.IsShowing || starOffer.activeSelf) return;
            game.Endless=endless;
            RefreshMenu();
            catalogMessage.text=MultiplierHint;
            RefreshSongRows();
        }

        private void BuildSettings()
        {
            BuildLocalizedSettings();
        }

        private TMP_Text SettingButton(Transform parent,string name,string title,float bottom,Action action)
        {
            var button=Button(name,parent,"",18,Ink,new Vector2(.068f,bottom),new Vector2(.932f,bottom+.104f),Paper,action);
            Lift(button.image);
            var t=button.transform;
            var icon=new[]{"Note","Record","Star"}[switchRails.Count];
            CloudSprite("Symbol",t,icon,.032f,.13f,.181f,.87f);
            Display("Title",t,title,24,BerryInk,.20f,.16f,.66f,.84f,TextAlignmentOptions.MidlineLeft);
            var rail=Panel("Switch",t,new Vector2(.713f,.238f),new Vector2(.955f,.762f),Splash,true);
            switchRails.Add(rail);
            switchThumbs.Add(CloudSprite("Knob",rail.transform,"Mask",.58f,.087f,.97f,.913f).rectTransform);
            return Display("Value",rail.transform,"",15,Color.white,.06f,0,.60f,1);
        }

        private void BuildHud()
        {
            hud=Rect("PlayingHud",safeArea,Vector2.zero,Vector2.one).gameObject;
            BuildLapCloud(hud.transform);
            var top=Panel("ScoreSurface",hud.transform,new Vector2(.036f,.908f),new Vector2(.964f,.984f),new Color32(255,249,234,248),true);
            Lift(top);
            pauseControl=Tap("PauseButton",top.transform,0,0,.152f,1,()=>game.Pause());
            CloudSprite("Pause",pauseControl.transform,"Pause",.20f,.16f,.80f,.84f);
            readyHome=Tap("ReadyHomeButton",top.transform,0,0,.152f,1,GoHome).gameObject;
            CloudSprite("Home",readyHome.transform,"Home",.12f,.09f,.89f,.91f);
            hudScore=Display("Score",top.transform,"0",30,BerryInk,.159f,.30f,.65f,.998f,TextAlignmentOptions.MidlineLeft);
            hudCombo=Display("Combo",top.transform,"",15,SeaGreen,.16f,.03f,.74f,.416f,TextAlignmentOptions.MidlineLeft);
            CloudSprite("FinishCup",top.transform,"Cup",.722f,.178f,.842f,.822f);
            hudProgress=Display("Progress",top.transform,"0%",19,BerryInk,.836f,.13f,.959f,.87f,TextAlignmentOptions.MidlineRight);
            var track=Rect("ProgressTrack",hud.transform,new Vector2(.08f,.8865f),new Vector2(.92f,.896f));
            songProgress=track.gameObject.AddComponent<CloudSongProgress>();
            songProgress.raycastTarget=false;
            comboFlash=Rect("ComboFlash",hud.transform,Vector2.zero,Vector2.one).gameObject.AddComponent<CloudComboFlash>();
            comboFlash.Initialize(resources.Load<Texture2D>("CloudBeat/Combo"),English);
            BuildStarRunCounter();
            var badge=CloudButtonFace.Add(Rect("LapBadge",hud.transform,new Vector2(.405f,.811f),new Vector2(.96f,.877f)),Paper);
            Lift(badge,2);
            lapBadge=badge.gameObject;
            lapText=Display("Lap",badge.transform,"",20,BerryInk,.047f,.034f,.953f,.974f);
            readyPrompt=Rect("ReadyPrompt",hud.transform,new Vector2(.042f,.063f),new Vector2(.958f,.32f)).gameObject;
            var pad=Panel("Prompt",readyPrompt.transform,new Vector2(.02f,.06f),new Vector2(.98f,.79f),Paper,true);
            Lift(pad);
            CloudSprite("Note",readyPrompt.transform,"Note",.386f,.68f,.614f,1);
            Display("Hint",readyPrompt.transform,L("Веди героя в ритме мелодии","Guide your hero to the beat"),24,BerryInk,.04f,.406f,.96f,.689f);
            ActionButton("ReadyPlayButton",readyPrompt.transform,L("ИГРАТЬ","PLAY"),27,.19f,.095f,.81f,.42f,StartSelectedSong);
        }

        private void BuildSessionOverlay()
        {
            overlay=Rect("SessionOverlay",safeArea,Vector2.zero,Vector2.one).gameObject;
            var dim=Panel("Dim",overlay.transform,Vector2.zero,Vector2.one,new Color32(39,44,93,122));
            dim.raycastTarget=true;
            var card=Rect("SessionCard",overlay.transform,new Vector2(.05f,.11f),new Vector2(.95f,.89f));
            if(ads.SupportsBanner) SetAnchors(card,new Vector2(.05f,.128f),new Vector2(.95f,.879f));
            var cream=Panel("Paper",card,new Vector2(0,0),new Vector2(1,.838f),Paper,true);
            Lift(cream,7);
            var mask=Panel("Mask",card,new Vector2(0,0),new Vector2(1,.841f),Color.white,true);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            CloudSprite("Clouds",mask.transform,"Clouds",0,0,1,1.24f,false);
            sessionIcon=CloudSprite("Badge",card,"Cup",.255f,.735f,.745f,1);
            overlayTitle=Display("Title",card,"",41,BerryInk,.046f,.645f,.954f,.748f);
            overlayDetail=Display("Detail",card,"",22,SeaGreen,.07f,.589f,.93f,.657f);
            overlayScore=Display("Score",card,"",59,BerryInk,.08f,.448f,.92f,.596f);
            rewardIcon=CloudSprite("RewardStar",card,"Star",.08f,.357f,.227f,.453f);
            overlayReward=Display("Reward",card,"",18,Dusk,.215f,.353f,.926f,.456f);
            resumeButton=ActionButton("ResumeButton",card,L("ПРОДОЛЖИТЬ","RESUME"),27,.084f,.217f,.916f,.351f,()=>game.Resume());
            if(ads.SupportsReward(RewardPlacement.Revive))
            {
                reviveButton=ActionButton("ReviveButton",card,L("Вернуться в игру","Keep playing"),24,.084f,.217f,.916f,.351f,OfferRevive);
                reviveLabel=LabelInButton(reviveButton);
            }
            runComparison=Display("RecordNote",card,"",18,SeaGreen,.052f,.464f,.948f,.519f);
            nextButton=ActionButton("NextTrackButton",card,L("ДАЛЬШЕ","NEXT"),27,.084f,.217f,.916f,.351f,ContinueFromResults);
            if(ads.SupportsReward(RewardPlacement.DoubleStars))
            {
                doubleStars=Button("DoubleStarsButton",card,"",19,BerryInk,new Vector2(.084f,.291f),new Vector2(.916f,.375f),
                    new Color32(255,215,100,255),DoubleReward);
                LabelInButton(doubleStars).font=displayFace;
                SetAnchors(LabelInButton(doubleStars).rectTransform,new Vector2(.025f,.075f),new Vector2(.975f,1));
                Lift(doubleStars.image,2);
            }
            retryCloud=Button("RetryButton",card,L("Ещё раз","Try again"),23,BerryInk,new Vector2(.07f,.068f),new Vector2(.481f,.177f),Splash,()=>AfterBreak(Retry));
            var back=Button("HomeButton",card,L("В меню","Menu"),23,BerryInk,new Vector2(.519f,.068f),new Vector2(.93f,.177f),Paper,()=>AfterBreak(GoHome));
            Lift(retryCloud.image);Lift(back.image);
            LabelInButton(retryCloud).font=displayFace;
            SetAnchors(LabelInButton(retryCloud).rectTransform,new Vector2(.025f,.075f),new Vector2(.975f,1));
            LabelInButton(back).font=displayFace;
            SetAnchors(LabelInButton(back).rectTransform,new Vector2(.025f,.075f),new Vector2(.975f,1));
        }

        private Button retryCloud;
        partial void OnStartingSong(ref bool handled);
        partial void RefreshGuide();
        partial void UpdateGuide();

        public void StartSelectedSong()
        {
            if(!initialized || loadingStage || ads.IsShowing || starOffer.activeSelf) return;
            if(game.Phase!=RunPhase.Menu && game.Phase!=RunPhase.Ready) return;
            bool handled=false;
            OnStartingSong(ref handled);
            if(handled) return;
            ClosePopup();
            if(game.Phase==RunPhase.Menu || game.Phase==RunPhase.Ready)
            {
                if (game.PendingIslandAddress!=null && (Application.isMobilePlatform || game.OpeningOnMenu))
                {
                    StartCoroutine(LoadRun(game.PendingIslandAddress));
                    return;
                }
                BeginSelected();
            }
        }


        public bool SelectSong(int catalogId)
        {
            if(!initialized || loadingStage || ads.IsShowing || starOffer.activeSelf || game.Phase!=RunPhase.Menu && game.Phase!=RunPhase.Ready && game.Phase!=RunPhase.Results) return false;
            SongRecord song=null;
            for(int i=0;i<visibleSongs.Length;i++) if(visibleSongs[i].catalogId==catalogId) {song=visibleSongs[i];break;}
            if(song==null || !islandWorld.Preview(song)) return false;
            if(view!="Play" || modal!=null) { view="Play"; ClosePopup(); }
            return true;
        }

        private void CycleSong(int direction)
        {
            var next=RadioIslandMenuPolicy.Next(visibleSongs,game.Selected?.id,direction,profile.CanPlaySong);
            if(next!=null) SelectSong(next.catalogId);
        }

        internal SongRecord NextIsland => RadioIslandMenuPolicy.AfterRun(visibleSongs,game.Selected?.id,profile);

        public bool SelectNextSong()
        {
            var next=NextIsland;
            return next!=null && SelectSong(next.catalogId);
        }

        public void Navigate(string target)
        {
            if(!initialized || ads.IsShowing || starOffer.activeSelf) return;
            CommitMix();
            if(target=="Songs" || target=="Settings")
            {
                modal=target;
                if(target=="Songs") {catalogMessage.text=MultiplierHint;RefreshSongRows();}
                else RefreshSettings();
            }
            else
            {
                modal=null;
                view=target=="Atlas" || target=="Workshop" ? target : "Play";
            }
            ApplyScreens();
            if(target=="Songs") ShowSelection(songScroll);
            if(target=="Atlas") ShowSelection(atlasScroll);
            if(view=="Atlas") RefreshAtlas();
            if(view=="Workshop") RefreshWorkshopSelection();
        }

        public void OpenPanel(string name)
        {
            if(name=="MusicList_UIPanel" || name=="Songs") Navigate("Songs");
            else if(name=="Set_UIPanel" || name=="Settings") Navigate("Settings");
            else if(name=="NewRoleShop_UIPanel" || name=="Workshop") Navigate("Workshop");
            else Navigate("Atlas");
        }

        public void ClosePopup()
        {
            if(ads.IsShowing) return;
            if(modal=="About") { BackFromAbout(); return; }
            if(DismissProfileNotice()) return;
            CommitMix();
            if(starOffer.activeSelf) { HideOffer(); return; }
            modal=null;ApplyScreens();
        }

        internal void HandleBack()
        {
            if (loadingStage) return;
            if(ads.IsShowing) return;
            if(guideScreen && guideScreen.activeSelf) { CloseGuide(); return; }
            if(DismissProfileNotice()) return;
            if(starOffer.activeSelf || modal!=null) { ClosePopup(); return; }
            if(game.Phase==RunPhase.Results || game.Phase==RunPhase.Dead) AfterBreak(GoHome);
            else if(game.Phase==RunPhase.Menu)
            {
                if(view!="Play") Navigate("Play");
                else if (previewIndex>=0) ResetCourierStrip();
#if UNITY_ANDROID && !UNITY_EDITOR
                else
                {
                    using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                    activity.Call<bool>("moveTaskToBack",true);
                }
#endif
            }
            else GoHome();
        }

        private void Retry()
        {
            if(game.Phase==RunPhase.Dead) game.AcceptFailure();
            game.Retry(); modal=null; view="Play"; Refresh();
        }

        private void GoHome()
        {
            if(game.Phase==RunPhase.Dead) game.AcceptFailure();
            game.Home(); view="Play"; modal=null; Refresh();
        }

        private void Refresh()
        {
            if(!initialized) return;
            bool phaseChanged=lastPhase!=game.Phase;
            if(phaseChanged)
            {
                lastPhase=game.Phase;
                displayedLap=0;
                lastProgressPercent=-1;
                if(game.Phase!=RunPhase.Menu) modal=null;
                if(game.Phase==RunPhase.Menu) view="Play";
                ApplyScreens();
                if(game.Phase==RunPhase.Dead || game.Phase==RunPhase.Results || game.Phase==RunPhase.Paused) RefreshOverlay();
            }
            if(game.Phase==RunPhase.Menu || game.Phase==RunPhase.Ready)
            {
                UpdateWallet();
                RefreshMenu();
                if(view=="Workshop") RefreshWorkshopSelection();
                if(view=="Atlas") RefreshAtlas();
                if(modal=="Songs") RefreshSongRows();
                if(modal=="Settings") RefreshSettings();
            }
            UpdateRunCounter();
            RefreshGuide();
            if((game.Phase==RunPhase.Playing || game.Phase==RunPhase.Ready) && displayedLap!=game.LapNumber)
            {
                displayedLap=game.LapNumber;
                RefreshProgress();
                if(game.Endless) lapText.text=LapStatus();
                TickLapCloud();
            }
            if(game.Score!=lastScore) {lastScore=game.Score;hudScore.text=lastScore.ToString("N0");}
            if(phaseChanged || game.WinSequence || !profile.State.settings.postProcessing) comboFlash.enabled=false;
            else if(game.Phase==RunPhase.Playing && lastStreak>=0 && game.Streak!=lastStreak)
                comboFlash.OnStreak(game.Streak,game.ScoreMultiplier,game.Endless || runPurse.activeSelf);
            if(game.Streak!=lastStreak)
            {
                lastStreak=game.Streak;
                hudCombo.text=lastStreak>1 ? L("Серия ","Streak ")+lastStreak+L(" · Очки ×"," · Points ×")+game.ScoreMultiplier :
                    L("Слушай и веди","Follow the beat");
            }
        }

        private void ApplyScreens()
        {
            if(!initialized || canvas==null) return;
            bool isMenu=game.Phase==RunPhase.Menu;
            bool isReady=game.Phase==RunPhase.Ready;
            backdrop.SetActive(isMenu);
            home.SetActive(isMenu && view=="Play" && modal==null);
            navigation.SetActive(isMenu);
            if(!isMenu || modal!=null) HideOffer();
            foreach(var entry in screens) entry.Value.SetActive(isMenu && (modal!=null?entry.Key==modal:entry.Key==view));
            hud.SetActive(game.Phase==RunPhase.Playing || isReady);
            readyPrompt.SetActive(isReady);
            pauseControl.gameObject.SetActive(!isReady);
            readyHome.SetActive(isReady);
            overlay.SetActive(game.Phase==RunPhase.Paused || game.Phase==RunPhase.Dead || game.Phase==RunPhase.Results);
            if(ads.SupportsBanner) ads.SetBannerVisible(overlay.activeSelf);
            foreach(var pair in navSelection) pair.Value.SetActive(pair.Key==view);
        }

        private void RefreshMenu()
        {
            if(game.Selected==null) return;
            bool canCycle=profile.CanPlaySong(visibleSongs[1].id);
            previousSong.gameObject.SetActive(canCycle);
            nextSong.gameObject.SetActive(canCycle);
            if(lastSongId!=game.Selected.id)
            {
                lastSongId=game.Selected.id;
                panorama.Select(lastSongId);
                songTitle.text=SongTitle(game.Selected);
            }
            modeLabel.text=ModeName(game.Endless);
        }

        private void RefreshCouriers()
        {
            ResetCourierStrip();
            if(view=="Workshop") RefreshWorkshopSelection();
        }

        private void RefreshAtlas()
        {
            int completed=0;
            for(int i=0;i<visibleSongs.Length;i++) if(profile.SongProgress(visibleSongs[i].id)?.completions>0) completed++;
            atlasSummary.text=L("Пройдено островов  ","Islands cleared  ")+completed+" / "+visibleSongs.Length;
            for(int i=0;i<stationStates.Count;i++)
            {
                bool unlocked=profile.CanPlaySong(visibleSongs[i].id);
                stationCards[i].color=game.Selected.id==visibleSongs[i].id?Splash:Paper;
                stationMarks[i].gameObject.SetActive(unlocked);
                stationLocks[i].SetActive(!unlocked);
                bool cleared=profile.SongProgress(visibleSongs[i].id)?.completions>0;
                stationStates[i].color=unlocked?SeaGreen:Dusk;
                stationStates[i].text=!unlocked ? L("Закрыто","Locked") : cleared ? L("Пройдено","Cleared") : L("Открыто","Open");
            }
        }

        private void RefreshSongRows()
        {
            normalTab.image.color=game.Endless ? Paper : Splash;
            endlessTab.image.color=game.Endless ? Splash : Paper;
            modeHint.text=game.Endless ? L("Всё быстрее с каждым кругом. До первого промаха!","Each lap gets faster. One miss ends the run!") :
                RadioIslandMenuPolicy.FirstUnfinished(profile)==visibleSongs.Length
                    ? L("Все острова пройдены! Улучши свой рекорд.","All islands cleared! Beat your best score.")
                    : L("Пройди остров, чтобы открыть следующий","Clear an island to unlock the next one");
            foreach(var row in songRows)
            {
                var song=visibleSongs[row.index]; bool unlocked=profile.CanPlaySong(song.id);
                row.title.text=SongTitle(song);
                row.button.image.color=game.Selected.id==song.id?Splash:Paper;
                row.detail.text=unlocked ? (game.Selected.id==song.id ? L("Выбрано  ·  ","Selected  ·  ") : "")+Duration(song.audioLengthSeconds) :
                    string.Format(L("После «{0}»","After {0}"),SongTitle(visibleSongs[Math.Max(0,row.index-1)]));
                int best=profile.BestScore(song.id,game.Endless), last=profile.LastScore(song.id,game.Endless);
                int previous=profile.PreviousEditionBest(song.id,game.Endless);
                if (unlocked && previous>0) row.detail.text=Duration(song.audioLengthSeconds)+L(" · Прежний рекорд "," · Old best ")+previous.ToString("N0");
                row.best.text=best>0?best.ToString("N0"):"—";
                row.last.text=last>0?last.ToString("N0"):"—";
                row.last.color=last>0 && last==best ? SeaGreen : Dusk;
                row.best.gameObject.SetActive(unlocked);
                row.last.gameObject.SetActive(unlocked);
                row.accent.color=unlocked?Mint:LineColor;
                row.padlock.SetActive(!unlocked);
            }
        }

        private void ChooseIsland(int index,TMP_Text message)
        {
            int required=RadioIslandMenuPolicy.FirstUnfinished(profile);
            if(index>required)
            {
                message.text=string.Format(L("Сначала пройди остров «{0}»","Clear {0} first"),
                    RadioIslandMenuPolicy.IslandName(required,English ? "en" : "ru"));
                return;
            }
            SelectSong(visibleSongs[index].catalogId);
        }

        private void ChangeSetting(int index)
        {
            CommitMix();
            var settings=profile.State.settings;
            profile.SetSettings(index==0?!settings.sound:settings.sound,index==1?!settings.vibration:settings.vibration,
                index==2?!settings.postProcessing:settings.postProcessing,settings.language,settings.calibrationOffsetSeconds);
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            var settings=profile.State.settings;
            void Toggle(int i,TMP_Text value,bool on)
            {
                switchRails[i].color=on?new Color32(23,192,166,255):new Color32(138,147,170,255);
                SetAnchors(switchThumbs[i],new Vector2(on?.58f:.027f,.087f),new Vector2(on?.97f:.417f,.913f));
                SetAnchors(value.rectTransform,new Vector2(on?.025f:.41f,0),new Vector2(on?.58f:.99f,1));
                value.text=on ? L("ВКЛ","ON") : L("ВЫКЛ","OFF");
            }
            Toggle(0,soundValue,settings.sound);
            Toggle(1,vibrationValue,settings.vibration);
            Toggle(2,effectsValue,settings.postProcessing);
            RefreshMix();
        }

        private bool CampaignComplete => !game.Endless && game.WinSequence && game.Selected.id==visibleSongs[visibleSongs.Length-1].id &&
            RadioIslandMenuPolicy.FirstUnfinished(profile)==visibleSongs.Length;

        private void ContinueFromResults()
        {
            if(game.Phase!=RunPhase.Results) return;
            if(CampaignComplete) AfterBreak(()=>{ GoHome(); Navigate("Atlas"); });
            else if(game.Endless) AfterBreak(()=>{ GoHome(); Navigate("Songs"); });
            else if(game.WinSequence && NextIsland!=null) AfterBreak(()=>SelectNextSong());
        }

        private void RefreshOverlay(bool suppressBonus=false)
        {
            bool paused=game.Phase==RunPhase.Paused;
            bool dead=game.Phase==RunPhase.Dead;
            bool result=game.Phase==RunPhase.Results;
            bool record=result && game.IsNewRecord && (game.Endless || game.WinSequence);
            bool finale=result && CampaignComplete;
            sessionIcon.sprite=resources.Load<Sprite>("CloudBeat/"+(paused?"Pause":dead?"Record":"Cup"));
            rewardIcon.gameObject.SetActive(!paused&&!dead);
            string newRecord=L("Новый рекорд!","New record!");
            overlayTitle.text=paused ? L("Пауза","Paused") : dead ? L("Попробуем ещё?","Try again?") :
                finale ? L("Все острова пройдены!","All islands cleared!") : record ? newRecord :
                game.WinSequence ? L("Остров пройден!","Island complete!") :
                game.Endless ? L("Конец забега","End of run") : L("Результат","Results");
            overlayDetail.text=SongTitle(game.Selected)+(game.Endless ? "  ·  "+(result ? LapName(game.LapNumber) : LapStatus()) :
                record && !finale ? L("  ·  Остров пройден","  ·  Island complete") : "");
            overlayScore.text=L("Очки  ","Score  ")+game.Score.ToString("N0");
            var quote=game.CurrentReceipt;
            bool payout=!paused && !dead && game.WinSequence && quote!=null && quote.islandReward && quote.eligible;
            bool bonus=doubleStars && payout && !quote.doubled && !suppressBonus && ads.IsRewardReady(RewardPlacement.DoubleStars);
            if(doubleStars) doubleStars.gameObject.SetActive(bonus);
            int previous=game.PreviousBestScore;
            runComparison.gameObject.SetActive(result);
            runComparison.color=record?SeaGreen:Dusk;
            runComparison.text=record ? (previous>0
                    ? (finale ? newRecord+"  " : "")+L("Было ","Previous best ")+previous.ToString("N0")+"  ·  +"+(game.Score-previous).ToString("N0")
                    : finale ? newRecord : L("Первые очки в таблице рекордов","Your first score on the board!")) :
                previous>0 ? (game.Score==previous && (game.WinSequence || game.Endless) ?
                    L("Повтор рекорда  ·  ","Best score matched  ·  ") : L("Рекорд  ","Best  "))+previous.ToString("N0") :
                game.Endless ? L("Попробуй ещё раз!","Give it another try!") :
                    L("Дойди до финиша, чтобы поставить рекорд","Reach the finish to set a record");
            SetAnchors(overlayScore.rectTransform,new Vector2(.08f,result?.505f:.448f),new Vector2(.92f,.593f));
            SetAnchors(runComparison.rectTransform,new Vector2(.058f,.458f),new Vector2(.942f,.518f));
            SetAnchors(rewardIcon.rectTransform,new Vector2(.055f,.382f),new Vector2(.213f,.459f));
            SetAnchors(overlayReward.rectTransform,new Vector2(result?.211f:.055f,.371f),new Vector2(.94f,.464f));
            if(bonus)
                LabelInButton(doubleStars).text=L("Удвоить за рекламу  ·  +","Double stars with an ad  ·  +")+quote.collectedCoins;
            SetAnchors((RectTransform)nextButton.transform,new Vector2(.084f,bonus?.161f:.211f),new Vector2(.916f,bonus?.274f:.346f));
            overlayReward.text=paused ? L("Продолжим с того же места","Resume where you left off") :
                dead ? (game.CanRevive ? L("Ещё одна попытка за просмотр рекламы","Watch an ad for another chance") :
                    L("Можно повторить полёт с начала","You can start over")) :
                L("Звёзды +","Stars +")+(payout?quote.totalGold:game.RunStarCount)+L("   ·   Всего ","   ·   Total ")+profile.Gold.ToString("N0");
            resumeButton.gameObject.SetActive(paused);
            if(reviveButton) reviveButton.gameObject.SetActive(dead && game.CanRevive);
            lastReviveSeconds=-1;
            nextButton.gameObject.SetActive(result && (finale || game.Endless || game.WinSequence && NextIsland!=null));
            LabelInButton(nextButton).text=finale ? L("В АТЛАС","ATLAS") : game.Endless ? L("РЕКОРДЫ","RECORDS") : L("ДАЛЬШЕ","NEXT");
            bool primary=paused||(dead&&game.CanRevive)||nextButton.gameObject.activeSelf;
            var retry=(RectTransform)retryCloud.transform;
            var exit=(RectTransform)retry.parent.Find("HomeButton");
            if(!primary)
            {
                // A failed normal run has just two actions. Give retry the main row.
                SetAnchors(retry,new Vector2(.084f,.211f),new Vector2(.916f,.346f));
                SetAnchors(exit,new Vector2(.084f,.068f),new Vector2(.916f,.177f));
                return;
            }
            float low=bonus?.032f:.068f, high=bonus?.141f:.177f;
            SetAnchors(retry,new Vector2(.07f,low),new Vector2(.481f,high));
            SetAnchors(exit,new Vector2(.519f,low),new Vector2(.93f,high));
        }

        private void RefreshProgress()
        {
            float progress=Mathf.Clamp01(game.Progress);
            songProgress.SetProgress(progress);
            int percent=Mathf.FloorToInt(progress*100);
            if(percent!=lastProgressPercent) {lastProgressPercent=percent;hudProgress.text=percent+"%";}
        }

        private void Update()
        {
            if(!initialized || canvas==null || safeArea==null) return;
            if(Screen.width!=lastWidth || Screen.height!=lastHeight || Screen.safeArea!=lastSafeArea) ApplySafeArea();
#if UNITY_EDITOR || CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
            if(ads is CloudAdBreaks adBreaks) adBreaks.Tick();
#endif
            if(ads.IsShowing) return;
            if(mixPending && Time.unscaledTime>=nextMixCommit) CommitMix();
            if(dailyAd && game.Phase==RunPhase.Menu && view=="Workshop" && Time.unscaledTime>=nextGiftCheck)
                RefreshGiftDate();
            TickLapCloud();
            if(comboFlash.enabled)
            {
                if(game.WinSequence || game.LapCloud>.001f) comboFlash.enabled=false;
                else comboFlash.Tick(game.Endless || runPurse.activeSelf);
            }
            if(game.Phase==RunPhase.Playing || (guideScreen && guideScreen.activeSelf)) UpdateGuide();
            if(home.activeInHierarchy)
            {
                panorama.Tick(Time.unscaledDeltaTime);
                TickCourierStrip(Time.unscaledDeltaTime);
            }
            if(game.Phase==RunPhase.Playing || game.Phase==RunPhase.Ready)
                RefreshProgress();
            else if(game.Phase==RunPhase.Dead && reviveButton)
            {
                bool allowed=game.CanRevive;
                if(reviveButton.gameObject.activeSelf!=allowed) reviveButton.gameObject.SetActive(allowed);
                reviveButton.interactable=allowed;
                int seconds=Mathf.CeilToInt(game.ReviveSeconds);
                if(allowed && seconds!=lastReviveSeconds)
                {
                    lastReviveSeconds=seconds;
                    reviveLabel.text=string.Format(L("Вернуться за рекламу · {0} с","Watch an ad to return · {0}s"),seconds);
                }
            }
        }

        private void ApplySafeArea()
        {
            if(safeArea==null) return;
            lastWidth=Screen.width;lastHeight=Screen.height;lastSafeArea=Screen.safeArea;
            if(lastWidth<1 || lastHeight<1) return;
            var area=lastSafeArea.width>0 && lastSafeArea.height>0 ? lastSafeArea : new Rect(0,0,lastWidth,lastHeight);
            safeArea.anchorMin=new Vector2(area.xMin/lastWidth,area.yMin/lastHeight);
            safeArea.anchorMax=new Vector2(area.xMax/lastWidth,area.yMax/lastHeight);
            safeArea.offsetMin=Vector2.zero;safeArea.offsetMax=Vector2.zero;

            // CanvasScaler can still change canvas units after startup or a resize.
            // Anchor the square inside its tap area using only screen-space proportions.
            FitCourierStrip(area);
        }

        private static string Duration(double seconds)
        {
            int total=Math.Max(0,(int)Math.Round(seconds)); return (total/60)+":"+(total%60).ToString("00");
        }

        private RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var node=new GameObject(name,typeof(RectTransform));
            node.transform.SetParent(parent,false);
            var rect=(RectTransform)node.transform; SetAnchors(rect,min,max);return rect;
        }
        private static void SetAnchors(RectTransform rect,Vector2 min,Vector2 max)
        {rect.anchorMin=min;rect.anchorMax=max;rect.pivot=new Vector2(.5f,.5f);rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;}

        private UnityEngine.UI.Image Panel(string name,Transform parent,Vector2 min,Vector2 max,Color color,bool rounded=false)
        {
            var rect=Rect(name,parent,min,max);var image=rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color=color;image.raycastTarget=false;
            if(rounded && art.roundedPanel!=null) {image.sprite=art.roundedPanel;image.type=UnityEngine.UI.Image.Type.Sliced;}
            return image;
        }
        private TMP_Text Label(string name,Transform parent,string text,float size,Color color,Vector2 min,Vector2 max,
            TextAlignmentOptions alignment=TextAlignmentOptions.Center,FontStyles style=FontStyles.Normal)
        {
            var rect=Rect(name,parent,min,max);var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font=font;label.text=text;label.fontSize=size;label.color=color;label.alignment=alignment;label.fontStyle=style;
            label.raycastTarget=false;label.richText=false;label.textWrappingMode=TextWrappingModes.Normal;
            label.overflowMode=TextOverflowModes.Ellipsis;label.margin=new Vector4(2,0,2,0);return label;
        }
        private UnityEngine.UI.Button Button(string name,Transform parent,string text,float size,Color textColor,Vector2 min,Vector2 max,Color color,Action action)
        {
            Image image;
            if(color.a==0) image=Panel(name,parent,min,max,color);
            else
            {
                var style=name.StartsWith("OutfitCategory_",StringComparison.Ordinal) ? CloudButtonFace.Shape.Tab :
                    name.StartsWith("WorkshopItem_",StringComparison.Ordinal) || name.StartsWith("SongRow_",StringComparison.Ordinal) ||
                    name.StartsWith("Station_",StringComparison.Ordinal) || name.EndsWith("Toggle",StringComparison.Ordinal)
                        ? CloudButtonFace.Shape.Row : CloudButtonFace.Shape.Action;
                image=CloudButtonFace.Add(Rect(name,parent,min,max),color,style);
            }
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=image;
            var states=button.colors;states.normalColor=Color.white;states.highlightedColor=new Color(.97f,.97f,.97f);states.pressedColor=new Color(.87f,.89f,.88f);states.selectedColor=Color.white;states.fadeDuration=.08f;button.colors=states;
            button.navigation=new Navigation {mode=Navigation.Mode.None};
            if(action!=null) button.onClick.AddListener(() => { if(ads?.IsShowing!=true) action(); });
            Label("Label",button.transform,text,size,textColor,new Vector2(.035f,.03f),new Vector2(.965f,.97f));return button;
        }
        private static TMP_Text LabelInButton(UnityEngine.UI.Button button) => button.transform.Find("Label").GetComponent<TMP_Text>();
        private Graphic Icon(string name,Transform parent,Vector2 min,Vector2 max,RadioGlyph.Symbol symbol,Color color,Sprite sprite=null)
        {
            var rect=Rect(name,parent,min,max);
            if(sprite!=null) {var image=rect.gameObject.AddComponent<UnityEngine.UI.Image>();image.sprite=sprite;image.color=color;image.preserveAspect=true;image.raycastTarget=false;return image;}
            var mark=rect.gameObject.AddComponent<RadioGlyph>();mark.shape=symbol;mark.color=color;mark.raycastTarget=false;return mark;
        }
        private UnityEngine.UI.Button IconButton(string name,Transform parent,Vector2 min,Vector2 max,RadioGlyph.Symbol symbol,Sprite sprite,Action action,bool surface=true)
        {
            var button=Button(name,parent,"",12,Ink,min,max,surface?new Color(1,1,1,.17f):Color.clear,action);
            Icon("Icon",button.transform,new Vector2(.20f,.20f),new Vector2(.80f,.80f),symbol,Ink,sprite);return button;
        }

        private void OnDestroy()
        {
            initialized=false;
            ReleasePresentation();
        }

        private void ReleasePresentation()
        {
            ReleaseViews();
            islandWorld?.Dispose(); islandWorld=null;
        }

        private void ReleaseViews()
        {
            initialized=false;
            ads?.Dispose(); ads=null;
            dailyAd=doubleStars=reviveButton=null; reviveLabel=null;
            pendingId=null; applyPurchase=null; shownCoins=-1;
            guideScreen=rideTip=null; guideHand=guideDot=null;
            panorama?.Dispose(); panorama=null;
            if(game!=null) { game.SetCarouselMoving(false); game.Changed-=Refresh; }
            if(courierSelection!=null) courierSelection.Changed-=RefreshCouriers;
            if(canvas!=null)
            {
                canvas.gameObject.SetActive(false);
                Destroy(canvas.gameObject);
                canvas=null;
            }
            safeArea=null;
            lastPhase=(RunPhase)(-1);lastScore=lastStreak=lastProgressPercent=-1;lastSongId=null;
            screens.Clear(); switchRails.Clear();switchThumbs.Clear();navSelection.Clear();navLabels.Clear(); navMarks.Clear();
            portraitSlots=null; homePreview=null; swipeOwner=null; snapping=false; previewIndex=-1;
            workshopItems.Clear(); workshopTabs.Clear(); workshopContent=null; workshopScroll=null;
            songRows.Clear(); stationStates.Clear(); stationCards.Clear(); stationMarks.Clear(); stationLocks.Clear(); songScroll=atlasScroll=null;
            ReleaseFace(displayFace);displayFace=null;
            ReleaseFace(font);font=null;
        }

        private void ReleaseFace(TMP_FontAsset face)
        {
            if(face!=null)
            {
                var textures=face.atlasTextures;
                if(textures!=null) for(int i=0;i<textures.Length;i++) if(textures[i]!=null) Destroy(textures[i]);
                if(face.material!=null) Destroy(face.material);
                Destroy(face);
            }
        }
    }
}
