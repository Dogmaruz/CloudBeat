using System;
using System.IO;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Review the same moving models at close range. Uses an isolated editor
    // scene, never sets the machine date and never changes the player's profile.
    public static class WinterGuestPortraits
    {
        const string Folder="Library/RadioArchipelago/WinterPortraits";
        [Serializable] sealed class RouteData { public Vector3[] points=null; }
        const int Size=720;

        public static void Capture(bool movie)
        {
            IslandReliefJobs.RequireEditMode();
            var def=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(FinaleIslandJobs.DefinitionPath("SnowChimes"));
            var route=new IslandRoute(JsonUtility.FromJson<RouteData>(def.RouteJson.text).points,
                IslandElevationProfile.FromJson(def.ElevationJson.text));
            var shader=Resources.Load<Shader>("RadioArchipelago/WinterCloth");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("Winter clothing shader missing or invalid.");
            Directory.CreateDirectory(Folder);
            var scene=EditorSceneManager.NewPreviewScene();
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(Size,Size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var image=new Texture2D(Size,Size,TextureFormat.RGB24,false);
            var sky=Shader.GetGlobalVector("_RA_SkyTime");
            try
            {
                var stage=new GameObject("Winter greetings");
                SceneManager.MoveGameObjectToScene(stage,scene);
                Object.Instantiate(def.Prefab,stage.transform,false);
                var camNode=new GameObject("Portrait camera");
                camNode.transform.SetParent(stage.transform,false);
                var cam=camNode.AddComponent<Camera>();
                cam.enabled=false;
                cam.scene=scene;
                cam.targetTexture=target;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.69f,.8f,.96f);
                cam.fieldOfView=39;
                cam.farClipPlane=48;
                cam.nearClipPlane=.1f;
                var lamp=new GameObject("Soft sun");
                lamp.transform.SetParent(stage.transform,false);
                lamp.transform.rotation=Quaternion.Euler(51,35,0);
                var sun=lamp.AddComponent<Light>();
                sun.type=LightType.Directional;
                sun.intensity=1.05f;
                using var company=new WinterGuests(stage.transform,route);
                foreach(var (label,mark,aim,zoom) in new[] {
                    ("Elf",344,1.56f,5.63f), ("Snowman",90,1.94f,6.75f), ("Fawn",-125,1.51f,5.84f),
                    ("Puff",197,1.77f,6.29f), ("Frost",-564,1.97f,6.97f)})
                {
                    if(movie) Directory.CreateDirectory(Folder+"/"+label);
                    int n=movie ? 96 : 1;
                    for(int i=0;i<n;++i)
                    {
                        float t=movie ? i/24f : 2;
                        float clock=Mathf.Abs(mark)/7.8f+t-1.6f;
                        float gap=label=="Fawn" ? 20-t*7.8f : 16-t*4.25f;
                        gap=Mathf.Max(-5,gap);
                        company.Tick(Mathf.Abs(mark)-gap,clock);
                        if (!company.ActiveGuest) throw new InvalidDataException("No actor in "+label);
                        var root=company.ActiveGuest;
                        var frame=route.Evaluate(Mathf.Abs(mark)-gap+company.Ahead);
                        float yaw=(label=="Fawn" ? 42-7*t : 28-4*t)*Mathf.Sign(mark);
                        var direction=Quaternion.AngleAxis(yaw,Vector3.up)*-frame.Tangent;
                        var centre=root.position+Vector3.up*aim;
                        cam.transform.position=centre+zoom*(direction*.972f+Vector3.up*.235f);
                        cam.transform.LookAt(centre,Vector3.up);
                        Shader.SetGlobalVector("_RA_SkyTime",new Vector4(clock,clock*128/60f,0,0));
                        cam.Render();
                        RenderTexture.active=target;
                        image.ReadPixels(new Rect(0,0,Size,Size),0,0,false);
                        image.Apply(false);
                        if(movie) File.WriteAllBytes($"{Folder}/{label}/{i:D3}.jpg",image.EncodeToJPG(95));
                        if(!movie || i==48) File.WriteAllBytes($"{Folder}/{label}.png",image.EncodeToPNG());
                    }
                }
            }
            finally
            {
                Shader.SetGlobalVector("_RA_SkyTime",sky);
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
