using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RadioArchipelago.Editor
{
    // Exercise the real Input System UI module, including button click cancellation.
    // Never invoke the carousel, purchase, or selection callbacks directly.
    [InitializeOnLoad]
    public static class CourierSwipeReview
    {
        const string Key = "RadioArchipelago.CourierSwipeReview";
        static string Folder => "Library/RadioArchipelago/" + (Purchase ? "CourierPurchase" : "CourierSwipe");
        static bool Purchase => SessionState.GetBool(Key+".purchase",false);
        internal static bool MobilePurchase => Active && Purchase;
        const string Pilot = "Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        const string Guide = "DancingCatsClone.v1.howToPlaySeen";
        const string CatalogPath = "Assets/RadioArchipelago/Content/CourierCatalog.asset";
        const string Strip = "HomeCourierStrip", Podium = "HomeHeroSwipe", Middle = "CourierButton_1";
        const int Stars = 200, Fps = 30;
        static readonly WaitForEndOfFrame End = new();

        [Serializable] sealed class Preference { public string key; public bool exists; public int value; }
        [Serializable] sealed class Backup
        {
            public bool hadProfile;
            public string profile;
            public Preference[] keys;
            public float delta;
        }
        [Serializable] sealed class Report
        {
            public string state = "running", error, output, step;
            public string scope = "Game View, virtual touchscreen and mouse, actual InputSystemUIInputModule. Temporary profile with three unlocked heroes.";
            public int fps = Fps, frames, touchSwipes, mouseSwipes, preferencesChecked, modelChecks, dragMismatches;
            public bool stripMotion, podiumMotion, wraparound, shortDrag, lockedPreview, offerCancelled, tap, doubleStep, resized;
            public bool preferencesRestored, inputRestored, viewRestored, sceneClean;
            public List<string> screenshots = new();
        }
        static bool Active => SessionState.GetBool(Key, false);
        static Report report;
        static Report Current => report ??= JsonUtility.FromJson<Report>(SessionState.GetString(Key+".report",""));
        static Backup Saved => JsonUtility.FromJson<Backup>(SessionState.GetString(Key+".backup",""));
        static InputSettings previousSettings, settings;
        static Touchscreen previousTouch, touch;
        static Mouse previousMouse, mouse;
        static readonly List<InputDevice> Disabled = new();
        static int finger;
        static bool recording;

        static CourierSwipeReview()
        {
            EditorApplication.playModeStateChanged += OnMode;
            EditorApplication.quitting += OnQuit;
            Application.logMessageReceived += OnLog;
            if (Active) EditorApplication.update += Tick;
        }

        [MenuItem("Radio Archipelago/Review courier swipes")]
        public static void Begin() => Begin(false);
        public static void BeginPurchase() => Begin(true);
        static void Begin(bool purchase)
        {
            Require(!Active && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && !EditorApplication.isPaused && CleanPilot() &&
                !SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),"Start from the saved, idle public pilot scene.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var keys = catalog.entries.SelectMany(h => Enum.GetNames(typeof(CourierEquipmentKind))
                .Select(kind => "RadioArchipelago.v1.outfit."+h.id+"."+kind)).Append(Guide)
                .Append(CourierSelection.PreferenceKey).Append(RadioMenuPresenter.LanguageKey);
            SessionState.SetBool(Key+".purchase",purchase);
            var backup = new Backup
            {
                hadProfile = PlayerPrefs.HasKey(PlayerJourney.SaveKey),
                profile = PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                keys = keys.Distinct().Select(k => new Preference { key=k, exists=PlayerPrefs.HasKey(k), value=PlayerPrefs.GetInt(k) }).ToArray(),
                delta = Time.captureDeltaTime
            };
            report = new Report { output = Folder+"/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"), step = "initialization" };
            if(purchase) report.scope="Deferred Android menu, touch purchase, swipe and actual podium mesh before Play.";
            Directory.CreateDirectory(report.output+"/Frames");
            Persist();
            SessionState.SetString(Key+".backup",JsonUtility.ToJson(backup));
            SessionState.SetFloat(Key+".deadline",(float)EditorApplication.timeSinceStartup+180);
            SessionState.SetBool(Key+".started",false);
            SessionState.SetBool(Key,true);
            EditorApplication.update += Tick;
            try
            {
                RadioEditorValidation.SelectGameViewSize(494,876);
                var profile = new JourneySnapshot { gold=Stars, selectedSong=RadioIslandMenuPolicy.SongId(0) };
                profile.ownedCosmetics.AddRange(new[] { catalog.entries[0].id, catalog.entries[1].id, catalog.entries.Last().id });
                if(purchase)
                {
                    profile.gold=1500;
                    profile.ownedCosmetics.AddRange(new[]{"miro","backpack_Miro","rumi","backpack_Rumi","soli","backpack_Soli"});
                }
                foreach(var entry in backup.keys) PlayerPrefs.DeleteKey(entry.key);
                PlayerPrefs.SetString(PlayerJourney.SaveKey,JsonUtility.ToJson(profile));
                PlayerPrefs.SetInt(CourierSelection.PreferenceKey,CourierSelection.HeroToken(catalog.entries[0].id));
                PlayerPrefs.SetInt(Guide,1);
                PlayerPrefs.Save();
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e) { Fail(e.ToString()); Restore(); throw; }
        }

        static bool CleanPilot() => SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==Pilot &&
            !SceneManager.GetActiveScene().isDirty && (EditorSceneManager.playModeStartScene==null ||
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==Pilot);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PrepareMobileMenu()
        {
            if(!MobilePurchase || !Application.isPlaying) return;
            var stage=Object.FindAnyObjectByType<World.IslandStagePresentation>(FindObjectsInactive.Include);
            if(stage && stage.gameObject.scene.path==Pilot && stage.Definition && !EditorUtility.IsPersistent(stage))
                MobileMenuScene.DetachStage(stage);
        }

        static void OnMode(PlayModeStateChange mode)
        {
            if(!Active) return;
            if(mode==PlayModeStateChange.EnteredPlayMode) PrepareMobileMenu();
            if(mode==PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
                Time.captureDeltaTime = Saved.delta;
                try { RestoreInput(); } catch(Exception e) { Fail(e.ToString()); }
                RestorePreferences(Saved);
            }
            if(mode==PlayModeStateChange.EnteredEditMode) Restore();
        }
        static void OnQuit() { if(Active) RestorePreferences(Saved); }
        static void OnLog(string message,string stack,LogType type)
        {
            if(Active && type is LogType.Error or LogType.Exception or LogType.Assert) Fail(message+"\n"+stack);
        }

        static void Tick()
        {
            if(!Active) return;
            try
            {
                if(!string.IsNullOrEmpty(Current.error)) { Stop();return; }
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".deadline",0))
                    throw new TimeoutException("Courier swipe review timed out during "+Current.step);
                if(!EditorApplication.isPlaying || SessionState.GetBool(Key+".started",false)) return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if(game==null || game.Phase!=RunPhase.Menu || game.Presenter is not RadioMenuPresenter menu || !menu.UICanvas) return;
                SessionState.SetBool(Key+".started",true);
                previousSettings=InputSystem.settings;
                previousMouse=Mouse.current;
                previousTouch=Touchscreen.current;
                settings=Object.Instantiate(previousSettings);
                settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings=settings;
                foreach(var device in InputSystem.devices.ToArray())
                    if(device.native && device.enabled && (device is Mouse || device is Touchscreen))
                    { Disabled.Add(device); InputSystem.DisableDevice(device); }
                mouse=InputSystem.AddDevice<Mouse>("Courier carousel mouse");
                touch=InputSystem.AddDevice<Touchscreen>("Courier carousel touch");
                recording=false;
                Time.captureFramerate=Fps;
                menu.StartCoroutine(Guard(Run(game,menu)));
            }
            catch(Exception e) { Fail(e.ToString()); Stop(); }
        }

        static IEnumerator Guard(IEnumerator run)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            while (Active)
            {
                object next;
                try
                {
                    if(!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        if(stack.Count!=0)continue;
                        Current.state="completed"; Stop(); yield break;
                    }
                    next=stack.Peek().Current;
                    if(next is IEnumerator sequence) { stack.Push(sequence);continue; }
                }
                catch(Exception e) { Fail(e.ToString()); Stop(); yield break; }
                yield return next;
                if(!recording) continue;
                try { Capture(); }
                catch(Exception e) { Fail(e.ToString()); Stop(); yield break; }
            }
        }

        static IEnumerator Run(IslandRun game, RadioMenuPresenter menu)
        {
            var canvas = menu.UICanvas;
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var heroes=catalog.entries;
            int last=heroes.Length-1;
            RectTransform Rect(string name) => canvas.GetComponentsInChildren<RectTransform>().Single(t=>t.name==name);
            bool Visible(string name) => canvas.GetComponentsInChildren<RectTransform>().Any(t=>t.name==name);
            Vector2 Center(string name)
            {
                var rect=Rect(name);
                return RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                    rect.TransformPoint(rect.rect.center));
            }
            void PodiumModel(int shown, bool dragging=false)
            {
                var preview=canvas.GetComponentsInChildren<CourierMenuPreview>().Single();
                var camera=preview.PreviewCamera;
                var actual=camera.transform.parent.GetComponentsInChildren<CourierMotion>().Single();
                var portrait=Rect(Middle).GetComponentsInChildren<Image>().Single(image=>image.name=="Portrait");
                Require(portrait.sprite==heroes[shown].icon,"Wrong centre portrait for "+heroes[shown].id);
                Require(camera.isActiveAndEnabled && camera.targetTexture==preview.Texture && preview.Texture.IsCreated() &&
                    preview.GetComponent<RawImage>().texture==preview.Texture,"Podium camera disconnected.");
                if(dragging && actual.name!="Preview_"+heroes[shown].id) Current.dragMismatches++;
                else Require(actual.name=="Preview_"+heroes[shown].id &&
                        actual.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.enabled && r.isVisible),
                    $"Expected {heroes[shown].id}, got {actual.name} on the podium.");
                Current.modelChecks++;
            }
            void State(int shown, int selected)
            {
                PodiumModel(shown);
                var label=Rect("SelectedCourierName").GetComponent<TMP_Text>().text;
                var slot=Rect(Middle);
                var icon=slot.GetComponentsInChildren<Image>().Single(image=>image.name=="Portrait");
                int saved=CourierSelection.IndexForSavedHero(catalog,PlayerPrefs.GetInt(CourierSelection.PreferenceKey));
                Require(shown==Array.FindIndex(heroes,h=>h.icon==icon.sprite) && label==heroes[shown].displayName &&
                    saved==selected && Mathf.Abs(Center(Middle).x-Screen.safeArea.center.x)<1.1f,
                    $"Expected {heroes[shown].id}, equipped {heroes[selected].id}. Got {label}, equipped index {saved}, x={Center(Middle).x}.");
                Require(game.Progression.Gold==Stars && !game.Progression.HasItem(heroes[2].id) &&
                    !Visible("StarOffer") && game.Phase==RunPhase.Menu && game.Selected.id==RadioIslandMenuPolicy.SongId(0),
                    "Gesture changed the song, spent stars, started play or opened an offer.");
                Require(Visible("UnlockHero")==!game.Progression.HasItem(heroes[shown].id),"Wrong action for the centred portrait.");
            }
            IEnumerator Gesture(string area, float steps, bool useTouch, int frames=14)
            {
                var from=Center(area);
                float stride=steps==0 ? 1 : Center("NextCourierButton").x-Center(Middle).x;
                Require(stride>0,"No horizontal portrait spacing.");
                if(Mathf.Abs(steps)>1)from.x+=Mathf.Sign(steps)*stride;
                var to=from-Vector2.right*(steps*stride);
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=from},hits);
                var hit=hits.FirstOrDefault().gameObject;
                Require(hit!=null && (steps==0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit)?.name==area :
                    ExecuteEvents.GetEventHandler<IDragHandler>(hit)?.name==(area==Podium ? Podium : Strip)),
                    $"Gesture raycast at {from} over {area} found {hit?.name}.");
                if(useTouch) finger++;
                else { Send(false,from,Phase.Ended);yield return End; }
                Send(useTouch,from,Phase.Began);
                yield return End;
                if(steps!=0)
                {
                    float startX=Center(Middle).x;
                    for(int j=1;j<=frames;++j)
                    {
                        Send(useTouch,Vector2.Lerp(from,to,j/(float)frames),Phase.Moved);
                        yield return End;
                        if(j==frames/3 && Mathf.Abs(steps)>.5f && Mathf.Abs(steps)<=1)
                        {
                            float delta=(startX-Center(Middle).x)*Mathf.Sign(steps);
                            Require(delta>stride*.04f && delta<stride*.65f,$"Portraits did not track the drag ({delta}px).");
                            if(area==Podium) Current.podiumMotion=true;
                            else if(!Current.stripMotion) {Current.stripMotion=true;Capture("02-dragging");}
                        }
                    }
                    if(useTouch) Current.touchSwipes++; else Current.mouseSwipes++;
                    yield return Wait(3);
                    if(Purchase)
                    {
                        var sprite=Rect(Middle).GetComponentsInChildren<Image>().Single(image=>image.name=="Portrait").sprite;
                        Require(Application.targetFrameRate==60,"The mobile carousel stayed at the idle frame cap during a swipe.");
                        if(Current.step=="after purchase") Capture("04-during");
                        PodiumModel(Array.FindIndex(heroes,h=>h.icon==sprite),true);
                    }
                }
                Send(useTouch,to,Phase.Ended);
                yield return Wait(14);
                if(Purchase && steps!=0 && game.Phase==RunPhase.Menu)
                    Require(Application.targetFrameRate==30,"The settled mobile carousel kept the higher frame rate.");
            }

            game.SetVolume(0);
            yield return Wait(12);
            Require(Screen.width==494 && Screen.height==876 && EventSystem.current.currentInputModule is InputSystemUIInputModule,
                "Expected 494x876 and the real Input System UI module.");
            if(Purchase)
            {
                Require(game.Map==null && !game.Actor.gameObject.activeInHierarchy,"Expected a deferred mobile start.");
                PodiumModel(0);
                Capture("01-start");
                Current.step="open workshop";
                yield return Gesture("Navigation_Workshop",0,true);
                var list=Rect("OutfitScroll").GetComponent<ScrollRect>();
                list.verticalNormalizedPosition=.25f;
                yield return Wait(5);
                Current.step="buy Boro";
                yield return Gesture("WorkshopItem_Hero_6",0,true);
                yield return Gesture("BuyForStars",0,true);
                int balance=1500-CourierPrices.Price("boro");
                Require(game.Progression.HasItem("boro") && game.Progression.Gold==balance,"Purchase failed.");
                Capture("02-owned");
                yield return Gesture("Navigation_Play",0,true);
                Capture("03-home");
                PodiumModel(6);
                Current.step="after purchase";
                yield return Gesture(Middle,1,true);
                yield return Wait(Fps);
                Capture("05-settled");
                PodiumModel(7);
                Current.step="both directions";
                yield return Gesture(Podium,-1,true);
                PodiumModel(6);
                yield return Gesture(Middle,-1,true);
                PodiumModel(5);
                yield return Gesture(Middle,-1,true);
                PodiumModel(4);
                Capture("06-miro");
                Require(game.Progression.Gold==balance,"Swiping changed the wallet.");
                Current.step="start selected";
                yield return Gesture("PlayButton",0,true);
                while(game.Phase==RunPhase.Menu)yield return End;
                var runner=game.IslandStage.GetComponentInChildren<CourierLightingRig>();
                Require(game.Phase==RunPhase.Playing && runner && runner.transform.parent.GetComponentInChildren<CourierMotion>().name=="miro",
                    "Wrong courier entered the run.");
                Capture("07-start");
                Require(Application.targetFrameRate==60 && game.IslandStage.Camera.cullingMask!=0,
                    "Gameplay did not restore the world camera.");
                game.Pause();
                yield return End;
                Require(Application.targetFrameRate==30,"Pause still renders at gameplay speed.");
                game.Resume();
                Require(Application.targetFrameRate==60,"Resume did not restore the gameplay rate.");
                game.Home();
                yield return Wait(8);
                Require(Application.targetFrameRate==30 && game.IslandStage.Camera.cullingMask==0,
                    "The hidden island is still rendered behind the menu.");
                yield return Gesture(Middle,1,true);
                PodiumModel(5);
                Capture("08-return");
                yield return Gesture(Middle,1,true);
                PodiumModel(6);
                Capture("09-boro");
                yield return Gesture("PlayButton",0,true);
                while(game.Phase==RunPhase.Menu)yield return End;
                Require(game.IslandStage.Camera.cullingMask!=0 && Application.targetFrameRate==60,"Re-entry hid the island.");
                var second=game.IslandStage.GetComponentInChildren<CourierLightingRig>();
                Require(second && second.transform.parent.GetComponentInChildren<CourierMotion>().name=="boro",
                    "Purchased courier not applied on second run.");
                Require(Current.dragMismatches==0,"Displayed a stale hero during the drag.");
                Current.step="complete";
                yield break;
            }
            State(0,0);
            Capture("01-start");
            recording=true;
            yield return Wait(12);
            Current.step="touch left";
            yield return Gesture(Middle,.91f,true);
            State(1,1);
            Capture("03-selected");
            Current.step="locked preview";
            yield return Gesture(Middle,.91f,true);
            State(2,1);
            Current.lockedPreview=true;
            Capture("04-locked");
            Current.step="tap locked";
            yield return Gesture(Middle,0,true);
            Require(Visible("StarOffer") && Visible("BuyForStars") && game.Progression.Gold==Stars,"Locked tap did not offer purchase.");
            Capture("05-offer");
            Current.step="cancel offer";
            yield return Gesture("CancelStarPurchase",0,true);
            State(1,1);
            Current.offerCancelled=true;
            Current.step="podium swipe";
            yield return Gesture(Podium,-.91f,true);
            State(0,0);
            Capture("06-podium");
            Current.step="mouse right, wrap";
            yield return Gesture(Middle,-.91f,false);
            State(last,last);
            Capture("07-wrapped");
            Current.step="touch left, wrap";
            yield return Gesture(Middle,.91f,true);
            State(0,0);
            Current.wraparound=true;
            yield return Wait(10);
            recording=false;
            Current.step="short drag";
            yield return Gesture(Middle,.12f,false);
            State(0,0);
            Current.shortDrag=true;
            Current.step="side tap";
            yield return Gesture("NextCourierButton",0,false);
            State(1,1);
            Current.tap=true;
            Current.step="two places in one drag";
            yield return Gesture(Podium,-1.94f,true,26);
            State(last,last);
            Current.doubleStep=true;
            Current.step="tall phone";
            RadioEditorValidation.SelectGameViewSize(390,844);
            for(int i=0;i<60 && (Screen.width!=390 || Screen.height!=844);i++) yield return End;
            yield return Wait(6);
            Require(Screen.width==390 && Screen.height==844,"Failed to select the 390x844 Game View.");
            State(last,last);
            yield return Gesture(Middle,.91f,false);
            State(0,0);
            yield return Gesture(Podium,.91f,true);
            State(1,1);
            Capture("08-tall");
            Current.resized=true;
            Current.step="complete";
        }

        static IEnumerator Wait(int frames)
        {
            for(int i=0;i<frames;i++) yield return End;
        }

        static void Send(bool asTouch, Vector2 point, Phase phase)
        {
            bool held=phase!=Phase.Ended;
            if(asTouch)
                InputSystem.QueueStateEvent(touch,new TouchState { touchId=finger, phase=phase, position=point, pressure=held ? 1 : 0 });
            else
            {
                var state=new MouseState { position=point };
                InputSystem.QueueStateEvent(mouse,held ? state.WithButton(MouseButton.Left) : state);
            }
        }

        static void Capture(string label=null)
        {
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Require(frame && frame.width==Screen.width && frame.height==Screen.height,"Game View capture failed.");
                if(label==null)
                    File.WriteAllBytes($"{Current.output}/Frames/{Current.frames++:D4}.jpg",frame.EncodeToJPG(94));
                else
                {
                    File.WriteAllBytes(Current.output+"/"+label+".png",frame.EncodeToPNG());
                    Current.screenshots.Add(label+".png");
                    Persist();
                }
            }
            finally { if(frame) Object.Destroy(frame); }
        }

        static void RestoreInput()
        {
            if(touch!=null && touch.added) InputSystem.RemoveDevice(touch);
            if(mouse!=null && mouse.added) InputSystem.RemoveDevice(mouse);
            foreach(var device in Disabled)
                if(device.added && !device.enabled) InputSystem.EnableDevice(device);
            Disabled.Clear();
            if(previousTouch!=null && previousTouch.added)previousTouch.MakeCurrent();
            if(previousMouse!=null && previousMouse.added)previousMouse.MakeCurrent();
            if(previousSettings!=null)InputSystem.settings=previousSettings;
            if(settings!=null && settings!=previousSettings)Object.DestroyImmediate(settings);
            Current.inputRestored=InputSystem.settings==previousSettings && Mouse.current==previousMouse && Touchscreen.current==previousTouch;
            touch=previousTouch=null;
            mouse=previousMouse=null;
            settings=previousSettings=null;
            recording=false;
            Persist();
        }

        static void Stop()
        {
            EditorApplication.update-=Tick;
            try { Persist(); }
            finally
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.isPlaying=false;
                else Restore();
            }
        }

        static void RestorePreferences(Backup saved)
        {
            if(saved.hadProfile)PlayerPrefs.SetString(PlayerJourney.SaveKey,saved.profile);
            else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            foreach(var p in saved.keys)
                if(p.exists)PlayerPrefs.SetInt(p.key,p.value);else PlayerPrefs.DeleteKey(p.key);
            PlayerPrefs.Save();
            Current.preferencesChecked=saved.keys.Length+1;
            Current.preferencesRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==saved.hadProfile &&
                PlayerPrefs.GetString(PlayerJourney.SaveKey,"")==saved.profile &&
                saved.keys.All(p=>PlayerPrefs.HasKey(p.key)==p.exists && PlayerPrefs.GetInt(p.key)==p.value);
        }

        static void Restore()
        {
            EditorApplication.update-=Tick;
            try {RestorePreferences(Saved);}
            catch(Exception e) {Fail(e.ToString());}
            try {RadioEditorValidation.RestoreGameView();Current.viewRestored=true;}
            catch(Exception e) {Fail(e.ToString());}
            Current.sceneClean=CleanPilot();
            Current.state=Current.state=="completed" && string.IsNullOrEmpty(Current.error) &&
                Current.inputRestored && Current.preferencesRestored && Current.viewRestored && Current.sceneClean ? "passed" : "failed";
            SessionState.SetBool(Key,false);
            if(Current.preferencesRestored)SessionState.EraseString(Key+".backup");
            Persist();
        }

        static void Fail(string message)
        {
            if(string.IsNullOrEmpty(Current.error))Current.error=Current.step+" — "+message;
            SessionState.SetString(Key+".report",JsonUtility.ToJson(Current));
        }
        static void Persist()
        {
            string json=JsonUtility.ToJson(Current,true);
            SessionState.SetString(Key+".report",json);
            File.WriteAllText(Folder+"/report.json",json);
        }
        static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }
    }
}
