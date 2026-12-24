using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static IEnumerator CheckClearance(IslandRun game, RadioMenuPresenter menu)
        {
            var end = new WaitForEndOfFrame();
            yield return end;
            var roster = AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            game.Progression.State.ownedCosmetics.Add("miro");
            game.Progression.State.ownedCosmetics.Add("backpack_Miro");
            menu.SelectCourier(Array.FindIndex(roster.entries,h=>h.id=="miro"));
            RadioIslandMenuLiveChecks.CompletePredecessors(game,menu.VisibleSongs.Last().id);
            R.menuOnly=R.detached && game.Map==null;
            var field=typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance);
            var steer=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
            var clock=new Clock{DspTime=AudioSettings.dspTime};
            field.SetValue(game,clock);
            game.SetVolume(0);
            File.WriteAllText(Folder+"/islands.csv","song,pads,samples,plantMeshes,triangles,overlaps\n");
            File.WriteAllText(Folder+"/hits.csv","song,index,mesh,material,x,y,z,peak\n");
            int checkedSongs=0, overlaps=0;
            foreach(var song in menu.VisibleSongs.OrderByDescending(s=>s.id=="NoriNo"))
            {
                Require(menu.SelectSong(song.catalogId),"Selection failed for "+song.id);
                yield return end;
                menu.StartSelectedSong();
                if(checkedSongs==0) R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
                while(game.Phase==RunPhase.Menu)yield return end;
                game.Music.Stop();
                yield return end;
                R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor(song.id);
                Require(R.worldReady,"No stage for "+song.id);
                overlaps+=new PlantSurvey().Inspect(game);
                checkedSongs++;
                if(song.id=="NoriNo" || song.id=="RadioTrio")
                {
                    bool moon=song.id=="NoriNo";
                    var start=game.Tiles.Single(t=>t.element.sourceIndex==(moon?53:280) && t.element.id==0);
                    var suspect=game.Tiles.Single(t=>t.element.sourceIndex==(moon?56:285) && t.element.id==0);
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
                    game.IslandStage.UpdatePresentation(game.Actor.position,true);
                    int next=0;
                    var shots=moon
                        ? new[]{(-.55,"Approach"),(-.16,"Landing"),(.02,"Impact"),(.12,"Departure"),(.25,"Behind")}
                        : new[]{(-1.28,"AmberEarly"),(-.32,"AmberApproach"),(.08,"AmberImpact"),(.51,"AmberHold")};
                    for(int i=0;i<200 && next<shots.Length;i++)
                    {
                        var target=game.Tiles.First(t=>!t.consumed && t.element.id<=4 && t.initialZ>game.Actor.position.z-.1f);
                        steer.SetValue(game,game.Support && game.Support.element.id!=4 ? game.Support.CenterX : target.ContactPosition.x);
                        clock.DspTime+=1d/45;
                        yield return end;
                        Require(game.Phase==RunPhase.Playing,"Miss before the sample at "+game.GameTime);
                        if(game.GameTime<suspect.element.gameTime+shots[next].Item1)continue;
                        Shot(shots[next++].Item2);
                    }
                    Require(next==shots.Length && suspect.consumed,"Could not replay the landing.");
                }
                game.Home();
                yield return end;
            }
            Require(checkedSongs==RadioIslandMenuPolicy.IslandCount,"Incomplete coverage.");
            Require(overlaps==0,"Plants intersect pads. See hits.csv: "+overlaps);
        }

        // Test the live meshes, including non-readable FBX geometry and procedural
        // gardens. Index the small number of pad positions instead of the world.
        sealed class PlantSurvey
        {
            readonly struct Sample
            {
                public readonly int index;
                public readonly Vector3 pos;
                public readonly float radius;
                public readonly bool nearFinish;
                public Sample(int id, Vector3 p, float r, bool finish) { index=id; pos=p; radius=r; nearFinish=finish; }
            }
            const float Cell=2f;
            readonly Dictionary<Vector2Int,List<Sample>> grid=new();
            readonly HashSet<(int,MeshFilter,int)> hits=new();
            int samples;
            static int Bin(float v)=>Mathf.FloorToInt(v/Cell);
            void Add(int index,Vector3 centre,float radius,bool nearFinish)
            {
                samples++;
                // Include one extra metre in the search bins for wind displacement.
                for(int x=Bin(centre.x-radius-1);x<=Bin(centre.x+radius+1);x++)
                for(int z=Bin(centre.z-radius-1);z<=Bin(centre.z+radius+1);z++)
                {
                    var key=new Vector2Int(x,z);
                    if(!grid.TryGetValue(key,out var bin))grid.Add(key,bin=new List<Sample>());
                    bin.Add(new Sample(index,centre,radius,nearFinish));
                }
            }

            void Trace(IslandStagePresentation stage,RhythmPad tile)
            {
                var e=tile.element;
                var d=stage.Definition;
                float from=e.pos.z,to=from;
                bool hold=stage.TryGetHoldSupportRange(tile,out _,out float stop,out float width);
                bool follow=e.id==4 && e.updateType==2;
                if(hold)to=stop;
                if(follow)to+=Mathf.Max(0,e.mfendPos);
                float left=follow ? -JumpPhysics.HorizontalLimit : e.updateType==3 ? -1 : e.updateType==1 ? e.mstartPos.x : e.pos.x;
                float right=follow ? JumpPhysics.HorizontalLimit : e.updateType==3 ? 1 : e.pos.x;
                int along=Mathf.CeilToInt((to-from)*d.DistanceScale/.25f);
                int across=Mathf.CeilToInt(Mathf.Abs(right-left)*d.LateralScale/.25f);
                for(int j=0;j<=along;j++)
                {
                    float t=along==0 ? 0 : (float)j/along;
                    var frame=stage.EvaluatePresentationFrame(d.StartDistance+Mathf.Lerp(from,to,t)*d.DistanceScale);
                    var centre=frame.Position;
                    if(hold)centre.y=Mathf.Lerp(stage.GetPresentationSurfaceY(from),stage.GetPresentationSurfaceY(to),t)-d.TileElevation;
                    for(int i=0;i<=across;i++)
                    {
                        float f=across==0 ? 1 : (float)i/across;
                        float y=e.updateType==1 ? Mathf.Lerp(e.mstartPos.y,e.pos.y,f) : e.pos.y;
                        var pos=centre+frame.Right*(Mathf.Lerp(left,right,f)*d.LateralScale)+Vector3.up*(d.TileElevation+y);
                        bool nearFinish=stage.GroundFinishPath!=null && stage.GroundFinishPath.ShouldPresentGlade(
                            Mathf.Lerp(from,to,t)+d.VisibleBehind/d.DistanceScale,d.VisibleAhead);
                        Add(e.sourceIndex,pos,(hold ? width : IslandSupportSpacing.NativeJumpRadius)+.03f,nearFinish);
                    }
                }
            }

            static bool Plant(string name)
            {
                string s=name.ToLowerInvariant();
                return s.Contains("grass") || s.Contains("foliage") || s.Contains("flower") ||
                    s.Contains("reed") || s.Contains("garden") || s.Contains("leaf") ||
                    s.Contains("leaves") || s.Contains("shrub") || s.Contains("tuft") || s.Contains("bush");
            }

            public int Inspect(IslandRun game)
            {
                var stage=game.IslandStage;
                int pads=0,meshes=0,triangles=0;
                foreach(var tile in game.Tiles)
                    if(tile.element.id>=0 && tile.element.id<=4){Trace(stage,tile);pads++;}
                foreach(var filter in stage.transform.Find("Island stage world view").GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh=filter.sharedMesh;
                    if(!mesh || !filter.TryGetComponent<MeshRenderer>(out var renderer))continue;
                    var mats=renderer.sharedMaterials;
                    if(!Plant(mesh.name) && !Plant(filter.name) && !mats.Any(m=>m&&Plant(m.name))) continue;
                    bool glade=filter.GetComponentInParent<IslandFinishGlade>(true);
                    meshes++;
                    using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                    var d=data[0];
                    using var buffer=new NativeArray<Vector3>(d.vertexCount,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
                    var pts=buffer;
                    d.GetVertices(pts);
                    var matrix=filter.transform.localToWorldMatrix;
                    for(int i=0;i<pts.Length;i++)pts[i]=matrix.MultiplyPoint3x4(pts[i]);
                    for(int sub=0;sub<d.subMeshCount;sub++)
                    {
                        var desc=d.GetSubMesh(sub);
                        if(desc.topology!=MeshTopology.Triangles)continue;
                        string mat=sub<mats.Length && mats[sub] ? mats[sub].name : "";
                        if(!Plant(mat) && !Plant(mesh.name) && !Plant(filter.name)) continue;
                        float wind=sub<mats.Length && mats[sub] && mats[sub].HasProperty("_WindStrength")
                            ? Mathf.Min(1f,1.96f*mats[sub].GetFloat("_WindStrength")) : 0;
                        using var ids=new NativeArray<int>(desc.indexCount,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
                        d.GetIndices(ids,sub);
                        triangles+=ids.Length/3;
                        for(int i=0;i<ids.Length;i+=3)
                        {
                            var a=pts[ids[i]]; var b=pts[ids[i+1]]; var c=pts[ids[i+2]];
                            var lo=Vector3.Min(Vector3.Min(a,b),c);
                            var hi=Vector3.Max(Vector3.Max(a,b),c);
                            for(int x=Bin(lo.x);x<=Bin(hi.x);x++)
                            for(int z=Bin(lo.z);z<=Bin(hi.z);z++)
                            {
                                if(!grid.TryGetValue(new Vector2Int(x,z),out var bin))continue;
                                foreach(var p in bin)
                                {
                                    if(glade && !p.nearFinish)continue;
                                    float radius=p.radius+wind;
                                    if(hi.y<p.pos.y-.17f || lo.y>p.pos.y+.45f ||
                                       lo.x>p.pos.x+radius || hi.x<p.pos.x-radius ||
                                       lo.z>p.pos.z+radius || hi.z<p.pos.z-radius)continue;
                                    if(!Touches(p,radius,a,b,c) || !hits.Add((p.index,filter,sub)))continue;
                                    File.AppendAllText(Folder+"/hits.csv",FormattableString.Invariant(
                                        $"{game.Selected.id},{p.index},{filter.name},{mat},{p.pos.x:F3},{p.pos.y:F3},{p.pos.z:F3},{hi.y:F3}\n"));
                                }
                            }
                        }
                    }
                }
                Require(meshes>0 && triangles>0 && pads>0,"Nothing inspected on "+game.Selected.id);
                File.AppendAllText(Folder+"/islands.csv",$"{game.Selected.id},{pads},{samples},{meshes},{triangles},{hits.Count}\n");
                return hits.Count;
            }

            static bool Touches(Sample p,float radius,Vector3 a,Vector3 b,Vector3 c)
            {
                a-=p.pos;b-=p.pos;c-=p.pos;
                a.y=b.y=c.y=0;
                float r=radius*radius;
                bool Near(Vector3 u,Vector3 v)
                {
                    var d=v-u;
                    float t=Mathf.Clamp01(-Vector3.Dot(u,d)/Mathf.Max(1e-10f,d.sqrMagnitude));
                    return (u+d*t).sqrMagnitude<=r;
                }
                if(Near(a,b)||Near(b,c)||Near(c,a))return true;
                float ab=a.x*b.z-a.z*b.x,bc=b.x*c.z-b.z*c.x,ca=c.x*a.z-c.z*a.x;
                return (ab>0 && bc>0 && ca>0)||(ab<0 && bc<0 && ca<0);
            }
        }
    }
}
