using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // One fixed camera. Actors use their actual motion and per-hero equipment prefabs.
    public static class CourierOutfitReel
    {
        public static void Render()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run the reel in Edit Mode.");
            const int w=1600,h=880;
            const string folder="Library/CourierFit20261216/Reel/";
            Directory.CreateDirectory(folder);
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var scene=EditorSceneManager.NewPreviewScene();
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
            var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
            var actors=new CourierWardrobeRig[10];
            var bakes=new CourierPreviewSkinBake[10];
            var discMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            discMat.SetColor("_BaseColor",new Color32(131,220,218,255));
            try
            {
                GameObject Node(string name)
                {
                    var item=new GameObject(name);
                    SceneManager.MoveGameObjectToScene(item,scene);
                    return item;
                }
                var cam=Node("Wardrobe camera").AddComponent<Camera>();
                cam.scene=scene; cam.enabled=false; cam.orthographic=true;
                cam.orthographicSize=4.16f; cam.nearClipPlane=.1f; cam.farClipPlane=35;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color32(244,242,230,255);
                cam.transform.position=new Vector3(0,4.27f,18);
                cam.transform.LookAt(new Vector3(0,1.77f,0));
                cam.targetTexture=target;
                void LightAt(Vector3 rotation,float value,Color tint)
                {
                    var light=Node("Softbox").AddComponent<Light>();
                    light.type=LightType.Directional;light.transform.eulerAngles=rotation;
                    light.intensity=value;light.color=tint;
                }
                LightAt(new Vector3(31,143,0),1.48f,new Color(1,.96f,.9f));
                LightAt(new Vector3(24,-23,0),1.12f,new Color(.84f,.92f,1));
                LightAt(new Vector3(-12,225,0),.37f,Color.white);
                for(int i=0;i<10;i++)
                {
                    var actor=Object.Instantiate(catalog.entries[i].prefab);
                    SceneManager.MoveGameObjectToScene(actor,scene);
                    actor.transform.position=new Vector3((2-i%5)*2.92f,i<5?2.02f:-2.02f,0);
                    var platform=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    SceneManager.MoveGameObjectToScene(platform,scene);
                    platform.GetComponent<Renderer>().sharedMaterial=discMat;
                    platform.transform.position=actor.transform.position-Vector3.up*.067f;
                    platform.transform.localScale=new Vector3(1.85f,.065f,1.85f);
                    var rig=actors[i]=actor.GetComponent<CourierWardrobeRig>();
                    rig.motion.ManualSimulation=true;rig.motion.ResetMotion();
                    var pack=catalog.FindEquipment(catalog.entries[i].defaultBackpackId,CourierEquipmentKind.Backpack);
                    var scarf=catalog.FindEquipment("scarf_"+new[]{"Mint","Lilac","Honey"}[i%3],CourierEquipmentKind.Scarf);
                    var hats=new[]{"CloudReindeer","CloudKitten","CloudFrog","CloudSanta","CloudBerry","CloudBear","CloudReindeer","CloudFrog","CloudSanta","CloudKitten"};
                    rig.Apply(pack,catalog.FindEquipment("hat_"+hats[i],CourierEquipmentKind.Hat),scarf);
                    rig.motion.ResetMotion();rig.motion.PlayIdle();
                    bakes[i]=new CourierPreviewSkinBake(actor);
                }
                for(int frame=0;frame<240;frame++)
                {
                    for(int i=0;i<10;i++)
                    {
                        var rig=actors[i];
                        float t=frame/30f;
                        float turn=Mathf.SmoothStep(0,1,(t-1.6f-i%5*.07f)/3.45f);
                        rig.transform.rotation=Quaternion.Euler(0,turn*360,0);
                        rig.motion.SimulateSprings(1/60f);rig.motion.SimulateSprings(1/60f);
                        bakes[i].Refresh();
                    }
                    cam.Render();RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    File.WriteAllBytes(folder+frame.ToString("D4")+".jpg",pixels.EncodeToJPG(94));
                }
                cam.targetTexture=null;
            }
            finally
            {
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
                foreach(var bake in bakes) bake?.Dispose();
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(discMat);
            }
        }
    }
}
