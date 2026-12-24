using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static IEnumerator CheckLighting(IslandRun game,RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            R.menuOnly=R.detached && game.Map==null;
            Require(R.menuOnly,"Expected the mobile startup path.");
            var roster=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            foreach(var hero in roster.entries)
            {
                game.Progression.State.ownedCosmetics.Add(hero.id);
                game.Progression.State.ownedCosmetics.Add(hero.defaultBackpackId);
            }
            RadioIslandMenuLiveChecks.CompletePredecessors(game,menu.VisibleSongs.Last().id);
            var field=typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance);
            var steer=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
            var clock=new Clock{DspTime=AudioSettings.dspTime};
            field.SetValue(game,clock);
            game.SetVolume(0);
            File.WriteAllText(Folder+"/portraits.csv","view,pixels,meanLuma,veryBrightFraction,lights,layerMask\n");
            File.WriteAllText(Folder+"/rigs.csv","song,hero,bodyHeight,lampRange,probeWidth\n");
            string frames=Folder+"/Frames";
            Directory.CreateDirectory(frames);
            int frame=0;
            foreach(var shot in new[]{("PikoSela","miro",new[]{1,2,4,6,17}),("VelaPela","miro",new[]{2,5}),
                ("SoliSuni","miro",new[]{2,4}),("LumiLai","fira",new[]{2,4}),
                ("PikoSela","fira",new[]{2,4,6,17}),("RumiNeli","vela",new[]{2,4})})
            {
                var (song,hero,steps)=shot;
                menu.SelectCourier(Array.FindIndex(roster.entries,e=>e.id==hero));
                Require(menu.SelectSong(menu.VisibleSongs.Single(t=>t.id==song).catalogId),"Cannot select "+song);
                yield return end;
                menu.StartSelectedSong();
                if(song=="PikoSela" && hero=="miro") R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
                while(game.Phase==RunPhase.Menu)yield return end;
                R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor(song);
                Require(R.asyncLoad && R.worldReady,"Cannot play "+song);
                game.Music.Stop();
                var rig=game.IslandStage.GetComponentInChildren<CourierLightingRig>();
                var actor=rig ? rig.transform.parent.GetComponentInChildren<CourierMotion>() : null;
                Require(actor && actor.name==hero,"Missing stage rig for "+hero);
                CheckRenderers(actor,false);
                var pack=actor.GetComponent<CourierWardrobeRig>().Equipped(CourierEquipmentKind.Backpack);
                Require(pack && pack.GetComponentsInChildren<Renderer>().Any(r=>r.sharedMaterial &&
                    r.sharedMaterial.shader.name=="CloudBeat/Backpack Finish"),"Missing highlight material on "+hero);
                var height=CourierVisualBounds.MeasureBody(actor.GetComponentsInChildren<Renderer>(true)).size.y;
                var range=rig.GetComponentsInChildren<Light>().Max(l=>l.range);
                var size=rig.GetComponentInChildren<ReflectionProbe>().size.x;
                File.AppendAllText(Folder+"/rigs.csv",FormattableString.Invariant($"{song},{hero},{height:F3},{range:F3},{size:F3}\n"));
                Require(height>.5f && Mathf.Abs(range/height-3.8f)<.3f && Mathf.Abs(size/height-5f)<.4f,
                    "The mobile studio was sized without the actual body: "+hero);
                foreach(int percent in steps)
                {
                    while(game.Progress<percent*.01f)
                    {
                        var target=game.Tiles.First(t=>!t.consumed && t.element.id!=7 && t.element.id!=8 &&
                            t.element.id!=10 && t.initialZ>game.Actor.position.z-.1f);
                        float x=game.Support && game.Support.element.id!=4 ? game.Support.CenterX : target.ContactPosition.x;
                        steer.SetValue(game,x);
                        clock.DspTime+=1d/45;
                        yield return end;
                        Require(game.Phase==RunPhase.Playing,"Miss at "+game.GameTime+" on "+song);
                        if(song=="PikoSela" && hero=="miro" && percent<=6)
                        {
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes($"{frames}/{frame++:D4}.jpg",image.EncodeToJPG(94)); }
                            finally { Object.Destroy(image); }
                        }
                    }
                    Shot(song+"-"+hero+"-"+percent);
                    if(song=="PikoSela" && percent==17)
                    {
                        var lamps=rig.GetComponentsInChildren<Light>();
                        foreach(var lamp in lamps)lamp.enabled=false;
                        yield return end;
                        Shot("PikoSela-"+hero+"-17-diffuse");
                        foreach(var lamp in lamps)lamp.enabled=true;
                    }
                }
                game.Home();
                // Match the capped panorama clock and wait for its 0.9s slide.
                for(float elapsed=0;elapsed<1f;elapsed+=Mathf.Min(.05f,Time.unscaledDeltaTime)) yield return end;
                CapturePortrait(menu,song+"-"+hero+"-menu",hero);
                if(song=="PikoSela" || song=="VelaPela")
                {
                    var preview=menu.UICanvas.GetComponentsInChildren<CourierMenuPreview>().Single();
                    var studio=preview.PreviewCamera.transform.parent.GetComponentsInChildren<Light>();
                    foreach(var light in studio)light.enabled=false;
                    yield return end;
                    CapturePortrait(menu,song+"-"+hero+"-diffuse",hero,false);
                    foreach(var light in studio)light.enabled=true;
                    yield return end;
                }
                if(song=="PikoSela")
                {
                    menu.Navigate("Workshop");
                    yield return end;
                    yield return end;
                    CapturePortrait(menu,"Workshop-"+hero,hero);
                    menu.Navigate("Play");
                    yield return end;
                }
            }
            for(int i=0;i<roster.entries.Length;i++)
            {
                menu.SelectCourier(i);
                yield return end;
                yield return end;
                CapturePortrait(menu,"hero-"+roster.entries[i].id,roster.entries[i].id);
            }
        }

        static void CheckRenderers(CourierMotion model,bool portrait)
        {
            foreach(var part in model.GetComponentsInChildren<Renderer>())
            {
                if(!(part is SkinnedMeshRenderer || part is MeshRenderer)) continue;
                uint mask=part.renderingLayerMask;
                Require(part.lightProbeUsage==LightProbeUsage.CustomProvided && part.HasPropertyBlock() &&
                    (mask & CourierLightingRig.RenderingLayer)!=0 &&
                    (portrait ? mask==CourierLightingRig.RenderingLayer : (mask & 1u)!=0),
                    "Incorrect diffuse light or sun layer on "+part.name);
            }
        }

        static void CapturePortrait(RadioMenuPresenter menu,string name,string id,bool withLights=true)
        {
            var preview=menu.UICanvas.GetComponentsInChildren<CourierMenuPreview>().Single();
            var root=preview.PreviewCamera.transform.parent;
            var model=root.GetComponentInChildren<CourierMotion>();
            Require(model && model.name=="Preview_"+id,"Wrong portrait "+name);
            CheckRenderers(model,true);
            var lights=root.GetComponentsInChildren<Light>().Count(l=>l.enabled);
            var layer=model.GetComponentInChildren<SkinnedMeshRenderer>().renderingLayerMask;
            Shot(name);
            var src=preview.Texture;
            var prev=RenderTexture.active;
            var pixels=new Texture2D(src.width,src.height,TextureFormat.RGBA32,false);
            try
            {
                RenderTexture.active=src;
                pixels.ReadPixels(new Rect(0,0,src.width,src.height),0,0);
                pixels.Apply();
                int count=0,bright=0;
                double sum=0;
                foreach(var c in pixels.GetPixels32())
                {
                    if(c.a<245)continue;
                    double y=.2126*c.r+.7152*c.g+.0722*c.b;
                    count++; sum+=y;
                    if(y>248)bright++;
                }
                Require(count>4000 && lights==(withLights?3:0),"Missing model or unexpected lighting in "+name);
                File.AppendAllText(Folder+"/portraits.csv",string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2:F2},{3:F5},{4},{5}\n",name,count,sum/count,(double)bright/count,lights,layer));
                Require(sum/count>70 && (double)bright/count<.02,"Portrait too dark or washed out: "+name);
            }
            finally {RenderTexture.active=prev;Object.Destroy(pixels);}
        }
    }
}
