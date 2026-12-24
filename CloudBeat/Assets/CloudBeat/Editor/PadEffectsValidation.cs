using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    public static class PadEffectsValidation
    {
        static void Check(bool ok,string reason)
        {
            if (!ok) throw new InvalidOperationException("Pad effects: "+reason);
        }

        public static void Run()
        {
            var kit=Resources.Load<StageKit>("StageKit");
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject Spawn(string key) => (GameObject)PrefabUtility.InstantiatePrefab(kit.Prefab(key),scene);
                bool Live(GameObject pad,string branch)
                {
                    var emitters=pad.transform.Find(branch).GetComponentsInChildren<ParticleSystem>(true);
                    Check(emitters.Length>0,branch+" emitters missing");
                    return Array.TrueForAll(emitters,system=>system.isPlaying);
                }
                foreach (string key in new[]{"Jump1","Jump2","Follow","FollowMid","FollowEnd"})
                {
                    var tile=Spawn(key);
                    var box=tile.GetComponent<Collider>();
                    PadEffects.Configure(tile,new PadNote {id=key=="FollowMid"?5:0},null);
                    Check(!Live(tile,"Chime"),key+" sounded before contact");
                    PadEffects.OnHit(tile,false,key=="Follow",0);
                    Check(Live(tile,"Chime") && box.enabled,key+" missed a contact");
                    PadEffects.RestartLap(tile);
                    Check(!Live(tile,"Chime"),key+" retained an earlier burst");
                    if (key=="FollowMid") Check(tile.transform.Find("Sphere").gameObject.activeSelf,"missing glide pickup");
                    if (!tile.transform.Find("Encore")) continue;
                    PadEffects.OnHit(tile,true,false,ComboScore.ChainLength-1);
                    Check(!Live(tile,"Encore"),"gold before the first multiplier");
                    PadEffects.OnHit(tile,true,false,ComboScore.ChainLength);
                    Check(Live(tile,"Encore"),"no gold after a perfect streak");
                }
                var hold=Spawn("Hold");
                hold.transform.position=new Vector3(1,0,9);
                var phrase=new BeatPhrase {z=9,endZ=15};
                PadEffects.SetHoldMarker(hold,kit.Prefab("Hold_Light"));
                PadEffects.Configure(hold,new PadNote { id=2, se=new Vector2(0,-6) },phrase);
                Transform ribbon=hold.transform.Find("Hold_Light");
                Check(!ribbon.gameObject.activeSelf,"inlay appeared before landing");
                var exit=PadEffects.GetHoldExitCollider(hold);
                Check(exit && Mathf.Abs(exit.transform.position.z-15)<.0002f,"hold takeoff");
                var point=PadEffects.CreateHoldMarker(hold,new Vector3(1,0,11));
                PadEffects.OnHit(hold,true,true,6);
                PadEffects.OnHit(point,true,false,7);
                Check(!point.transform.Find("Point").gameObject.activeSelf && Live(point,"Chime"),"pearl collection");
                foreach (var progress in new[] { .3f,.7f,.95f,1f,1.3f })
                {
                    PadEffects.UpdateHoldFill(hold,9+progress*6);
                    Check(ribbon.gameObject.activeSelf && Mathf.Abs(ribbon.localScale.z-6*Mathf.Min(progress,1))<.0002f,"inlay progress");
                }
                PadEffects.ResetHoldFill(hold,12);
                Check(Mathf.Abs(ribbon.localScale.z-3)<.0002f,"revive on a hold");
                PadEffects.RestartLap(hold);
                PadEffects.RestartLap(point);
                Check(!ribbon.gameObject.activeSelf && point.transform.Find("Point").gameObject.activeSelf,"lap reset");
                Check(exit.enabled && Mathf.Abs(exit.transform.position.z-15)<.0002f,"animation moved exit");
                Debug.Log("CLOUD_BEAT_FX PASS: contacts, perfect streak, hold, pearls, revive, lap reset.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
