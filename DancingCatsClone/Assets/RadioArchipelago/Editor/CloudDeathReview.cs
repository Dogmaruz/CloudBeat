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
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Two unsteered Coral Oasis runs with the default ad-free presenter and real song clock.</summary>
    [InitializeOnLoad]
    public static class CloudDeathReview
    {
        const string Key = "RadioArchipelago.CloudDeathReview";
        const string ScenePath = "Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        const string Guide = "DancingCatsClone.v1.howToPlaySeen";
        const string Folder = "Library/RadioArchipelago/CloudDeathReview";
        const string Song = "TikoTa";
        const int OpeningBalance = 137, BestClear = 1275, LastClear = 925, BestEndless = 2400, LastEndless = 1600;

        [Serializable] sealed class SavedScene { public string path; public bool loaded, active; }
        [Serializable] sealed class SavedInt { public string key; public bool existed; public int value; }
        [Serializable] sealed class Backup
        {
            public bool hadProfile, simulateAds;
            public string profile, playScene, active;
            public SavedInt[] preferences;
            public SavedScene[] scenes;
            public string[] selection;
        }
        [Serializable] sealed class Report
        {
            public string state = "running", song, error, output;
            public string scope = "Temporary profile. Two unsteered TikoTa misses, UI button callbacks and real DSP playback. No simulated ads.";
            public int errors, firstScore, secondScore, firstStars, secondStars, wallet, screenWidth, screenHeight;
            public string[] firstActions, secondActions;
            public double firstDeath, secondDeath, pausedAt, resumedAt;
            public bool firstImmediateResults, secondImmediateResults, retry, firstFrameReset, paused, resumed, home;
            public bool noAds, priorResultsPreserved, profileRestored, preferencesRestored, scenesRestored, selectionRestored, adModeRestored;
        }

        static bool Active => SessionState.GetBool(Key,false);
        static Report report;
        static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        static CloudDeathReview()
        {
            EditorApplication.playModeStateChanged += OnMode;
            Application.logMessageReceived += OnLog;
            if (Active) Watch();
        }

        public static void Begin()
        {
            if (Active || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPaused)
                throw new InvalidOperationException("Run the death review from stable Edit Mode.");
            var scenes = EditorSceneManager.GetSceneManagerSetup();
            Require(scenes.Length > 0 && scenes.All(s=>!string.IsNullOrEmpty(s.path) &&
                (!s.isLoaded || !SceneManager.GetSceneByPath(s.path).isDirty)), "Save pending scene edits before reviewing.");
            var pilot = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Require(pilot != null, "Emerald Abyss pilot scene not found.");
            var keys = new List<string> { Guide, CourierSelection.PreferenceKey };
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            foreach (var hero in catalog.entries)
                foreach (CourierEquipmentKind kind in Enum.GetValues(typeof(CourierEquipmentKind)))
                    keys.Add("RadioArchipelago.v1.outfit."+hero.id+"."+kind);

            var saved = new Backup {
                simulateAds=SessionState.GetBool(RadioAdOverlay.SessionKey,false),
                scenes=scenes.Select(s=>new SavedScene { path=s.path, loaded=s.isLoaded, active=s.isActive }).ToArray(),
                playScene=AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                selection=Selection.objects.Select(Identity).ToArray(), active=Identity(Selection.activeObject),
                hadProfile=PlayerPrefs.HasKey(PlayerJourney.SaveKey),
                profile=PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                preferences=keys.Select(k=>new SavedInt { key=k, existed=PlayerPrefs.HasKey(k), value=PlayerPrefs.GetInt(k,0) }).ToArray()
            };
            report = new Report { output=Folder+"/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") };
            Directory.CreateDirectory(report.output);
            // Older runs only stored their JSON at the shared path.
            if (File.Exists(Folder+"/report.json")) File.Copy(Folder+"/report.json",report.output+"/previous-report.json");
            SaveReport();
            SessionState.SetString(Key+".backup",JsonUtility.ToJson(saved));
            SessionState.SetFloat(Key+".deadline",(float)EditorApplication.timeSinceStartup + 150f);
            SessionState.SetBool(Key+".started",false);
            SessionState.SetBool(Key+".stopping",false);
            SessionState.SetBool(Key,true);
            Watch();
            try
            {
                // Leave the edit scene setup untouched, including additive scene order.
                if (SceneManager.GetActiveScene().path!=ScenePath || EditorSceneManager.playModeStartScene!=null)
                    EditorSceneManager.playModeStartScene=pilot;
                SessionState.EraseBool(RadioAdOverlay.SessionKey);
                var testProfile = new JourneySnapshot {
                    gold=OpeningBalance, selectedSong="LumiLai",
                    ownedCosmetics=new List<string> { "sail", "backpack_Lumen" },
                    songs=new List<IslandResult> {
                        new IslandResult { id="LumiLai", completions=1, starts=1 },
                        new IslandResult { id=Song, completions=2, starts=3, normalScore=BestClear,
                            bestClearScore=BestClear, lastClearScore=LastClear, endlessScore=BestEndless, lastEndlessScore=LastEndless }
                    }
                };
                PlayerPrefs.SetString(PlayerJourney.SaveKey,JsonUtility.ToJson(testProfile));
                PlayerPrefs.SetInt(CourierSelection.PreferenceKey,CourierSelection.HeroToken(CourierPrices.Starter));
                PlayerPrefs.SetInt(Guide,1);
                PlayerPrefs.Save();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception ex) { Fail(ex.ToString()); Restore(); throw; }
        }

        static void Watch()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void OnMode(PlayModeStateChange mode)
        {
            if (!Active) return;
            if (mode==PlayModeStateChange.EnteredPlayMode) Watch();
            if (mode==PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
                try { RestorePreferences(Snapshot()); }
                catch(Exception e) { Fail(e.ToString()); }
            }
            if (mode==PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void OnLog(string message,string trace,LogType kind)
        {
            if (!Active || (kind!=LogType.Exception && kind!=LogType.Error && kind!=LogType.Assert)) return;
            var r=ReadReport();
            if (++r.errors==1) r.error=kind+" "+message+"\n"+trace;
            r.state="failed";
            SessionState.SetString(Key+".report",JsonUtility.ToJson(r));
        }

        static void Tick()
        {
            if (!Active || SessionState.GetBool(Key+".stopping",false)) return;
            try
            {
                if (ReadReport().errors>0) { Stop(false); return; }
                if (EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".deadline",0))
                    throw new TimeoutException("Timed out waiting for the TikoTa review or the Game View.");
                if (!EditorApplication.isPlaying || EditorApplication.isPaused || SessionState.GetBool(Key+".started",false)) return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if (game==null || game.Phase!=RunPhase.Menu || !(game.Presenter is RadioMenuPresenter menu) ||
                    menu.UICanvas==null || menu.VisibleSongs==null || menu.VisibleSongs.Count==0) return;
                SessionState.SetBool(Key+".started",true);
                menu.StartCoroutine(Guard(Run(game,menu)));
            }
            catch(Exception e) { Fail(e.ToString()); Stop(false); }
        }

        static IEnumerator Guard(IEnumerator run)
        {
            while (Active && !SessionState.GetBool(Key+".stopping",false))
            {
                bool more;
                try { more=run.MoveNext(); }
                catch(Exception e) { Fail(e.ToString()); Stop(false); yield break; }
                if (!more) { Stop(ReadReport().errors==0); yield break; }
                yield return run.Current;
            }
        }

        static IEnumerator Run(IslandRun game, RadioMenuPresenter menu)
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path==ScenePath,"Unexpected pilot scene.");
            CheckNoAds(menu);
            game.SetVolume(0);
            var song=menu.VisibleSongs.Single(s=>s.id==Song);
            Require(!game.Endless && game.Progression.Gold==OpeningBalance &&
                menu.SelectSong(song.catalogId) && game.Selected.id==Song,"Cannot select TikoTa on the temporary profile.");
            report.song=game.Selected.id;
            yield return null;
            Press(menu,"PlayButton");
            Require(game.Phase==RunPhase.Playing && game.Map.id==Song && game.IslandStage.Definition.SongId==Song,
                "The start button did not launch Coral Oasis.");

            // Stay in the centre and let the chart leave it. Inspect the first
            // non-playing frame before yielding again, so a revive screen or
            // delayed transition cannot slip through the test.
            while (game.Phase==RunPhase.Playing) yield return null;
            report.firstActions=CheckMiss(game,menu);
            report.firstImmediateResults=true;
            report.firstScore=game.Score;
            report.firstStars=game.RunStarCount;
            report.firstDeath=game.GameTime;
            yield return EndOfFrame;
            Capture("01-first-miss");

            Press(menu,"RetryButton");
            Require(game.Phase==RunPhase.Ready && game.Selected.id==Song && game.Score==0 &&
                game.Music.pitch==1f && game.PlaybackRate==1f,"Retry did not immediately reset TikoTa.");
            report.retry=true;
            CheckNoAds(menu);
            yield return EndOfFrame;
            Capture("02-ready");

            // Invoke between Update and the render, then inspect the same frame.
            yield return null;
            Press(menu,"ReadyPlayButton");
            CheckFirstFrame(game,menu);
            yield return EndOfFrame;
            CheckFirstFrame(game,menu);
            report.firstFrameReset=true;
            Capture("03-first-frame");

            while (game.Phase==RunPhase.Playing && game.Score==0) yield return null;
            Require(game.Phase==RunPhase.Playing && game.Score>0,"Retry missed the opening tile.");
            int points=game.Score, streak=game.Streak;
            report.pausedAt=game.GameTime;
            Press(menu,"PauseButton");
            Require(game.Phase==RunPhase.Paused && !game.Music.isPlaying,"Pause did not stop the music.");
            CheckNoAds(menu);
            yield return null;
            yield return EndOfFrame;
            Require(game.Phase==RunPhase.Paused && game.GameTime==report.pausedAt && game.Score==points &&
                game.Streak==streak && Buttons(menu,"ResumeButton").Single().IsInteractable(),"Pause changed progress.");
            report.paused=true;
            Capture("04-paused");

            Press(menu,"ResumeButton");
            Require(game.Phase==RunPhase.Playing && game.GameTime==report.pausedAt && game.Score==points &&
                game.Streak==streak && game.PlaybackRate==1f && game.Music.pitch==1f,"Resume restarted the attempt.");
            while (game.Phase==RunPhase.Playing && game.GameTime<report.pausedAt+.10) yield return null;
            Require(game.Phase==RunPhase.Playing && game.GameTime>report.pausedAt,"The real song clock did not resume.");
            report.resumedAt=game.GameTime;
            report.resumed=true;
            yield return EndOfFrame;
            Capture("05-resumed");

            while (game.Phase==RunPhase.Playing) yield return null;
            report.secondActions=CheckMiss(game,menu);
            report.secondImmediateResults=true;
            report.secondDeath=game.GameTime;
            report.secondScore=game.Score;
            report.secondStars=game.RunStarCount;
            yield return EndOfFrame;
            Capture("06-second-miss");

            Press(menu,"HomeButton");
            Require(game.Phase==RunPhase.Menu && menu.CurrentView=="Play" && Buttons(menu,"PlayButton").Any() &&
                !Buttons(menu,"RetryButton").Any(),"Home did not return directly to the playable menu.");
            yield return EndOfFrame;
            CheckNoAds(menu);
            report.noAds=true;
            report.home=true;
            var saved=JsonUtility.FromJson<JourneySnapshot>(PlayerPrefs.GetString(PlayerJourney.SaveKey));
            var previous=saved.songs.Single(s=>s.id==Song);
            report.wallet=saved.gold;
            Require(previous.starts==5 && previous.completions==2 &&
                previous.bestClearScore==BestClear && previous.lastClearScore==LastClear &&
                previous.endlessScore==BestEndless && previous.lastEndlessScore==LastEndless &&
                saved.gold==OpeningBalance+report.firstStars+report.secondStars &&
                game.Progression.Gold==saved.gold && saved.ownedCosmetics.Contains("sail") &&
                saved.ownedCosmetics.Contains("backpack_Lumen"),"Misses changed previous results, purchases or wallet.");
            report.priorResultsPreserved=true;
            Capture("07-home");
        }

        static void CheckNoAds(RadioMenuPresenter menu)
        {
            Require(!SessionState.GetBool(RadioAdOverlay.SessionKey,false) &&
                !Object.FindObjectsByType<RadioAdOverlay>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(),
                "The ad simulator was created in an ad-free run.");
            Require(!menu.UICanvas.GetComponentsInChildren<Transform>(true).Any(t=>
                t.name is "RadioAds" or "AdBanner" or "AdOverlay" or "AdSkip" or "AdComplete" or
                    "DailyStarsAd" or "DoubleStarsButton" or "ReviveButton"),"An advertising control was built.");
            Require(!menu.UICanvas.GetComponentsInChildren<TMP_Text>().Any(t=>
                !string.IsNullOrEmpty(t.text) && t.text.IndexOf("реклам",StringComparison.OrdinalIgnoreCase)>=0),
                "Visible advertising prompt.");
        }

        static void CheckFirstFrame(IslandRun game, RadioMenuPresenter menu)
        {
            Require(game.Phase==RunPhase.Playing && !game.Endless && game.Map.id==Song && game.LapNumber==1 &&
                game.Score==0 && game.Streak==0 && game.ScoreMultiplier==1 && game.RunStarCount==0 &&
                game.PlaybackRate==1f && game.Music.pitch==1f,"First frame carried data from the failed run.");
            var hud=menu.UICanvas.GetComponentsInChildren<Transform>().Single(t=>t.name=="ScoreSurface");
            Require(hud.Find("Score").GetComponent<TMP_Text>().text=="0" &&
                hud.Find("Progress").GetComponent<TMP_Text>().text=="0%" &&
                hud.Find("Combo").GetComponent<TMP_Text>().text=="Слушай и веди" &&
                Buttons(menu,"PauseButton").Single().IsInteractable(),"First frame showed the previous HUD.");
            CheckNoAds(menu);
        }

        static string[] CheckMiss(IslandRun game, RadioMenuPresenter menu)
        {
            Require(game.Phase==RunPhase.Results && !game.WinSequence && !game.Endless && !game.CanRevive &&
                game.Score>0 && !game.Music.isPlaying,"Expected immediate results after a genuine normal-mode miss.");
            CheckNoAds(menu);
            var card=menu.UICanvas.GetComponentsInChildren<Transform>().Single(t=>t.name=="SessionCard");
            var buttons=card.GetComponentsInChildren<Button>();
            var retry=buttons.Single(b=>b.name=="RetryButton");
            var home=buttons.Single(b=>b.name=="HomeButton");
            Require(buttons.Length==2 && retry.IsInteractable() && home.IsInteractable() &&
                retry.GetComponentInChildren<TMP_Text>().text=="Ещё раз" &&
                home.GetComponentInChildren<TMP_Text>().text=="В меню","Expected only retry and home on the result card.");
            var retryRow=(RectTransform)retry.transform;
            var homeRow=(RectTransform)home.transform;
            Require(retryRow.anchorMax.x-retryRow.anchorMin.x>.75f && homeRow.anchorMax.x-homeRow.anchorMin.x>.75f &&
                retryRow.anchorMin.y>homeRow.anchorMax.y,"Retry and home must occupy separate full rows.");
            Require(card.Find("Score").GetComponent<TMP_Text>().text=="Очки  "+game.Score.ToString("N0"),
                "Result score differs from the failed attempt.");
            return buttons.Select(button=>button.name).ToArray();
        }

        static IEnumerable<Button> Buttons(RadioMenuPresenter menu,string name) =>
            menu.UICanvas.GetComponentsInChildren<Button>(false).Where(b=>b.name==name && b.isActiveAndEnabled);

        static void Press(RadioMenuPresenter menu,string name)
        {
            var button=Buttons(menu,name).Single();
            Require(button.IsInteractable(),name+" is disabled.");
            button.onClick.Invoke();
        }

        static void Capture(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            Require(image!=null,"Missing Game View screenshot.");
            try
            {
                report.screenWidth=image.width;
                report.screenHeight=image.height;
                File.WriteAllBytes(report.output+"/"+name+".png",image.EncodeToPNG());
            }
            finally { Object.Destroy(image); }
            SaveReport();
        }

        static void Stop(bool success)
        {
            if (SessionState.GetBool(Key+".stopping",false)) return;
            SessionState.SetBool(Key+".stopping",true);
            if (success) ReadReport().state="completed";
            try { SaveReport(); }
            finally
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying=false;
                else Restore();
            }
        }

        static void Fail(string error)
        {
            var r=ReadReport();
            r.state="failed";
            r.error=string.IsNullOrEmpty(r.error) ? error : r.error+"\n"+error;
            SessionState.SetString(Key+".report",JsonUtility.ToJson(r));
        }

        static string Identity(Object obj) => obj==null ? "" : GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
        static Object Resolve(string id) => GlobalObjectId.TryParse(id,out var parsed)
            ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed) : null;
        static Backup Snapshot() => JsonUtility.FromJson<Backup>(SessionState.GetString(Key+".backup",""));
        static Report ReadReport() => report ??= JsonUtility.FromJson<Report>(SessionState.GetString(Key+".report",""));

        static void SaveReport()
        {
            string json=JsonUtility.ToJson(ReadReport(),true);
            SessionState.SetString(Key+".report",json);
            File.WriteAllText(Folder+"/report.json",json);
            File.WriteAllText(report.output+"/report.json",json);
        }

        static void RestorePreferences(Backup saved)
        {
            if (saved.simulateAds) SessionState.SetBool(RadioAdOverlay.SessionKey,true);
            else SessionState.EraseBool(RadioAdOverlay.SessionKey);
            if (saved.hadProfile) PlayerPrefs.SetString(PlayerJourney.SaveKey,saved.profile);
            else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            foreach (var p in saved.preferences)
                if (p.existed) PlayerPrefs.SetInt(p.key,p.value);
                else PlayerPrefs.DeleteKey(p.key);
            PlayerPrefs.Save();
            var r=ReadReport();
            r.adModeRestored=SessionState.GetBool(RadioAdOverlay.SessionKey,false)==saved.simulateAds;
            r.profileRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==saved.hadProfile &&
                (!saved.hadProfile || PlayerPrefs.GetString(PlayerJourney.SaveKey)==saved.profile);
            r.preferencesRestored=saved.preferences.All(p=>PlayerPrefs.HasKey(p.key)==p.existed &&
                (!p.existed || PlayerPrefs.GetInt(p.key)==p.value));
        }

        static bool SceneMatch(Backup saved)
        {
            var current=EditorSceneManager.GetSceneManagerSetup();
            return current.Length==saved.scenes.Length && current.Select((s,i)=>s.path==saved.scenes[i].path &&
                s.isLoaded==saved.scenes[i].loaded && s.isActive==saved.scenes[i].active).All(ok=>ok);
        }

        static void Restore()
        {
            EditorApplication.update -= Tick;
            var saved=Snapshot();
            var r=ReadReport();
            if (r.state=="running") Fail("Play Mode stopped before the review finished.");
            try { RestorePreferences(saved); }
            catch(Exception e) { Fail("Preferences: "+e); }
            try
            {
                EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(saved.playScene) ? null :
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(saved.playScene);
                if (!SceneMatch(saved))
                {
                    Require(!Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty),
                        "An open scene has unsaved changes. Automatic scene replacement was skipped.");
                    EditorSceneManager.RestoreSceneManagerSetup(saved.scenes.Select(s=>new SceneSetup {
                        path=s.path,isLoaded=s.loaded,isActive=s.active }).ToArray());
                }
                r.scenesRestored=SceneMatch(saved) && AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==saved.playScene;
            }
            catch(Exception e) { Fail("Scene setup: "+e); }
            try
            {
                if (!MatchesSelection(saved))
                {
                    Selection.objects=saved.selection.OrderByDescending(s=>s==saved.active).Select(Resolve).Where(o=>o!=null).ToArray();
                    if (Identity(Selection.activeObject)!=saved.active && !string.IsNullOrEmpty(saved.active))
                        Selection.activeObject=Resolve(saved.active);
                }
                r.selectionRestored=MatchesSelection(saved);
            }
            catch(Exception e) { Fail("Selection: "+e); }

            bool restored=r.profileRestored && r.preferencesRestored && r.scenesRestored && r.selectionRestored && r.adModeRestored;
            if (!restored)
                Fail("Pre-play state could not be fully restored.");
            if (r.state=="completed" && r.errors==0) r.state="passed";
            SessionState.SetBool(Key,false);
            if (restored)
                SessionState.EraseString(Key+".backup");
            SaveReport();
            Debug.Log("CLOUD_DEATH_REVIEW "+r.state+" "+Folder+"/report.json");
        }

        static bool MatchesSelection(Backup saved) => Identity(Selection.activeObject)==saved.active &&
            Selection.objects.Select(Identity).OrderBy(x=>x).SequenceEqual(saved.selection.OrderBy(x=>x));

        static void Require(bool valid,string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
