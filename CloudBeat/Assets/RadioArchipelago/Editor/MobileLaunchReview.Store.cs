using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static IEnumerator CheckStore(IslandRun game, RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            game.SetVolume(0);
            R.menuOnly=R.detached && game.Map==null;
            Require(R.menuOnly && Screen.width==StoreWidth,"Unexpected startup or Game View.");
            var canvas=menu.UICanvas;
            void Press(string id)
            {
                var button=canvas.GetComponentsInChildren<Button>().Single(b=>b.name==id);
                Require(button.IsInteractable(),"Disabled "+id);
                button.onClick.Invoke();
            }
            void Offline()
            {
                Require(!canvas.GetComponentInChildren<RadioAdOverlay>(true) &&
                    !canvas.GetComponentsInChildren<Button>(true).Any(b=>b.name is "DailyStarsAd" or "DoubleStarsButton"
                        or "ReviveButton" or "AdSkip" or "AdComplete"),"Ad controls in offline build");
            }
            void Capture(string name)
            {
                Offline();
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                try { File.WriteAllBytes(Path.Combine(Folder,name+".jpg"),image.EncodeToJPG(96)); }
                finally { Object.Destroy(image); }
            }
            Offline();
            Press("SettingsButton");
            yield return end;
            Capture("Settings");
            Press("AboutButton");
            yield return end;
            Require(menu.CurrentView=="About" && canvas.GetComponentsInChildren<TMP_Text>()
                .Any(t=>t.name=="AboutVersion" && t.text.Contains(Application.version)),"Missing app version");
            var scroll=canvas.GetComponentsInChildren<ScrollRect>().Single(t=>t.name=="AboutScroll");
            Capture("About");
            foreach(var section in new[]{"Privacy","Support","Licenses"})
            {
                Press("About"+section+"Button");
                yield return end;
                Capture(section);
                if(section=="Licenses")
                {
                    var names=scroll.content.GetComponentsInChildren<Button>().Select(b=>b.name).ToArray();
                    Require(names.Length==11 && names.Contains("AboutLicense_DejaVuSerif"),"Unexpected license list: "+string.Join(", ",names));
                    foreach(var name in names)
                    {
                        Press(name);
                        yield return end;
                        var blocks=scroll.content.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="AboutLicenseText").ToArray();
                        Require(blocks.Length>0 && blocks.All(b=>!b.isTextTruncated && b.text.Length>0),"Unreadable "+name);
                        if(name=="AboutLicense_Manrope") Capture("LicenseText");
                        scroll.verticalNormalizedPosition=0;
                        yield return end;
                        Require(scroll.content.rect.height>scroll.viewport.rect.height &&
                            scroll.verticalNormalizedPosition<.02f,"Cannot scroll "+name);
                        Press("AboutBackButton");
                        yield return end;
                    }
                }
                Press("AboutBackButton");
                yield return end;
            }
            Press("AboutBackButton");
            yield return end;
            Require(menu.CurrentView=="Settings","About did not return to settings");
            menu.ClosePopup();
            Press("Navigation_Workshop");
            yield return end;
            Capture("Wardrobe");
            Press("Navigation_Play");
            yield return end;
            if(StoreWidth==320) yield break;

            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            foreach(var hero in catalog.entries)
            {
                game.Progression.State.ownedCosmetics.Add(hero.id);
                game.Progression.State.ownedCosmetics.Add(hero.defaultBackpackId);
            }
            RadioIslandMenuLiveChecks.CompletePredecessors(game,menu.VisibleSongs.Last().id);
            var clock=new Clock{DspTime=AudioSettings.dspTime};
            typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(game,clock);
            var steer=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach(var pair in new[]{("LumiLai","signal"),("PikoSela","fira"),("VelaPela","vela"),
                ("SoliSuni","miro"),("TikoTa","orbit")})
            {
                var (song,hero)=pair;
                game.Endless=song=="SoliSuni";
                menu.SelectCourier(Array.FindIndex(catalog.entries,x=>x.id==hero));
                Require(menu.SelectSong(menu.VisibleSongs.Single(t=>t.id==song).catalogId),"Cannot select "+song);
                for(float t=0;t<1;t+=Mathf.Min(.05f,Time.unscaledDeltaTime)) yield return end;
                Capture(song+"-Home");
                if(song=="PikoSela")
                {
                    Press("Navigation_Atlas"); yield return end;
                    Capture("Atlas");
                    Press("Navigation_Workshop"); yield return end;
                    Capture("Heroes");
                    Press("OutfitCategory_2"); yield return end;
                    Capture("Hats");
                    Press("Navigation_Play"); yield return end;
                }
                Press("PlayButton");
                if(song=="LumiLai") R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
                while(game.Phase==RunPhase.Menu)yield return end;
                R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor(song);
                Require(R.asyncLoad && R.worldReady,"No playable stage for "+song);
                game.Music.Stop();
                if(song=="LumiLai")
                {
                    Press("PauseButton"); yield return end;
                    Capture("Pause");
                    Press("ResumeButton"); game.Music.Stop();
                }
                if(song is "VelaPela" or "SoliSuni" or "TikoTa")
                {
                    var finish=game.Tiles.Single(t=>t.element.kind=="FinishJump");
                    var start=song=="VelaPela" ? game.Tiles.Where(t=>t.element.id<=1 && t.element.kind=="Jump")
                        .OrderByDescending(t=>t.element.jumpDistance).First() :
                        game.Tiles.Last(t=>t.element.id<=1 && t.element.jumpDistance>0 &&
                            t.initialZ<=finish.initialZ-2*game.Map.forwardSpeed);
                    clock.DspTime+=start.element.gameTime-game.GameTime;
                    typeof(IslandRun).GetProperty(nameof(game.GameTime)).SetValue(game,start.element.gameTime);
                    foreach(var tile in game.Tiles)
                    {
                        if(tile.initialZ<start.initialZ) tile.MarkConsumed();
                        tile.Tick(start.initialZ);
                    }
                    game.Actor.position=start.ContactPosition+Vector3.up*JumpPhysics.GroundOffset;
                    Physics.SyncTransforms();
                    game.HitPad(start);
                    Require(start.consumed,"Could not seek "+song);
                    game.IslandStage.UpdatePresentation(game.Actor.position,true);
                }
                var frames=Path.Combine(Folder,"Frames",song);
                Directory.CreateDirectory(frames);
                int captured=0;
                bool wings=false,ride=false,lap=false,dance=false;
                for(int f=0;f<600;f++)
                {
                    float x=0;
                    if(game.Support && game.Support.element.id!=4) x=game.Support.CenterX;
                    else foreach(var tile in game.Tiles)
                        if(!tile.consumed && tile.element.id!=7 && tile.element.id!=8 && tile.element.id!=10 &&
                            tile.initialZ>game.Actor.position.z-.1f){ x=tile.ContactPosition.x; break; }
                    steer.SetValue(game,x);
                    clock.DspTime+=1d/30;
                    yield return end;
                    Require(game.Phase==RunPhase.Playing || game.WinSequence,"Lost "+song+" at "+game.GameTime);
                    if(song=="LumiLai" && (f==9 || f==92 || f==147)) Capture("Forest-"+f);
                    if(song=="PikoSela" && (f==86 || f==177 || f==308))Capture("Grove-"+f);
                    if(!wings && game.IslandStage.AngelWingsVisible && game.JumpPercent>.41f)
                    { wings=true; Capture(song+"-Wings"); }
                    if(!ride && game.Support && game.Support.GlideStars!=null)
                    { ride=true; Capture(song+"-Ride"); }
                    if(!lap && game.LapNumber==2 && game.GameTime>.65)
                    { lap=true; Capture("Faster"); }
                    if(!dance && game.WinSequence && game.IslandStage.Celebration.Elapsed>1.45f &&
                        game.Phase==RunPhase.Playing)
                    { dance=true; Capture("Dance"); }
                    if(song=="TikoTa" && game.Phase==RunPhase.Results)
                    { Capture("Win"); break; }
                    if(song!="PikoSela" || f>=235)
                    {
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        try { File.WriteAllBytes($"{frames}/{captured++:D4}.jpg",image.EncodeToJPG(93)); }
                        finally { Object.Destroy(image); }
                    }
                    if((song=="LumiLai" && f>=172) || (song=="PikoSela" && f>=389) ||
                        (song=="VelaPela" && f>=124) || (song=="SoliSuni" && lap && game.GameTime>2.7)) break;
                }
                Require(song!="TikoTa" || (dance && game.Phase==RunPhase.Results && game.RunStarCount>0),"No victory");
                Require(song!="PikoSela" || ride,"No ride");
                Require(song!="SoliSuni" || lap,"No lap");
                game.Home();
                yield return end;
            }
        }
    }
}
