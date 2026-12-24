using System;
using System.Collections.Generic;
using System.IO;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Native scenery and matching camera projections, with no game, HUD or recording session.</summary>
    public static class SingingCliffsSurvey
    {
        const string Folder = "Library/SingingCliffsSurvey";
        const int Layer = 29, LastStation = 750;

        [Serializable] sealed class PathData { public Vector3[] points = null; }
        [Serializable] sealed class Survey
        {
            public string pixelOrigin="top-left";
            public float startDistance, distanceScale;
            public int step=1, lastStation=LastStation;
            public List<Shot> shots=new List<Shot>();
        }
        [Serializable] sealed class Shot
        {
            public string id,file;
            public int width,height;
            public bool orthographic;
            public Vector3 eye,target;
            public float verticalFov,orthographicSize;
            public Pixel[] points=new Pixel[LastStation+1];
        }
        [Serializable] struct Pixel
        {
            public float x,y,z;
            public bool inside;
        }

        [MenuItem("Ритм облаков/Поющие утёсы/Снять панорамы и карту")]
        public static void Capture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Capture the scenery in Edit Mode after compilation.");
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(SingingCliffsJobs.DefinitionPath);
            var sky=AssetDatabase.LoadAssetAtPath<Material>(SingingCliffsJobs.SkyPath);
            if (!stage || !stage.Prefab || !stage.RouteJson || !stage.ElevationJson || !sky)
                throw new InvalidDataException("Singing Cliffs scenery, sky or route data are missing.");
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline) throw new InvalidOperationException("Singing Cliffs requires the project's URP renderer.");
            var route=new IslandRoute(JsonUtility.FromJson<PathData>(stage.RouteJson.text).points,
                IslandElevationProfile.FromJson(stage.ElevationJson.text));
            var report=new Survey {startDistance=stage.StartDistance,distanceScale=stage.DistanceScale};
            var active=SceneManager.GetActiveScene();
            bool dirty=active.isDirty;
            Directory.CreateDirectory(Folder);
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                using (var settings=new CaptureSettings(pipeline))
                {
                    settings.Prepare(stage.FinishTheme);
                    Shoot(scene,stage.Prefab,sky,route,report,pipeline);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (active!=SceneManager.GetActiveScene() || dirty!=active.isDirty)
                throw new InvalidOperationException("The user's active scene changed during the island survey.");
            File.WriteAllText(Folder+"/survey.json",JsonUtility.ToJson(report));
            Debug.Log("Singing Cliffs survey captured "+report.shots.Count+" views in "+Folder);
        }

        static void Shoot(Scene scene, GameObject prefab, Material sky, IslandRoute route, Survey report,
            UniversalRenderPipelineAsset pipeline)
        {
            GameObject Node(string name)
            {
                var node=new GameObject(name) { hideFlags=HideFlags.DontSave, layer=Layer };
                SceneManager.MoveGameObjectToScene(node,scene);
                return node;
            }
            var island=Object.Instantiate(prefab,Node("Scenery").transform,false);
            foreach(var node in island.GetComponentsInChildren<Transform>(true)) node.gameObject.layer=Layer;
            foreach(var mill in island.GetComponentsInChildren<SingingWindmill>(true))
            {
                var rotor=mill.rotor ? mill.rotor : mill.transform.Find("Sails");
                if(rotor) rotor.localRotation=Quaternion.AngleAxis(mill.startingAngle,Vector3.forward);
            }
            var camera=Node("Survey camera").AddComponent<Camera>();
            camera.scene=scene;
            camera.enabled=false;
            camera.cullingMask=1<<Layer;
            camera.nearClipPlane=.35f;
            camera.useOcclusionCulling=false;
            camera.allowHDR=false;
            camera.allowMSAA=true;
            camera.clearFlags=CameraClearFlags.Skybox;
            camera.backgroundColor=new Color(.63f,.88f,1f);
            var skybox=camera.gameObject.AddComponent<Skybox>();
            skybox.material=sky;
            var data=camera.GetUniversalAdditionalCameraData();
            data.renderShadows=true;
            data.renderPostProcessing=false;
            data.allowXRRendering=false;
            var sun=Node("Survey sunlight").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.cullingMask=camera.cullingMask;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.76f;
            sun.shadowBias=.28f;
            sun.shadowNormalBias=.36f;

            // Camera and aim are in the station frame (right, altitude, forward).
            // The falls on the bridge reaches alternate banks. Look across the
            // ravines from the open side to see both the water and suspension cables.
            void View(string id,float station,Vector3 offset,Vector3 focus,float fov,float lightYaw,bool warm)
            {
                var frame=route.Evaluate(station);
                var eye=frame.Position+frame.Rotation*offset;
                var aim=frame.Position+frame.Rotation*focus;
                float distance=Vector3.Distance(eye,aim);
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,Vector3.up));
                camera.fieldOfView=fov;
                camera.farClipPlane=distance+410;
                pipeline.shadowDistance=Mathf.Min(315,distance+110);
                sun.transform.rotation=Quaternion.Euler(warm?28f:51f,lightYaw,0);
                sun.intensity=warm?1.80f:1.54f;
                sun.color=warm?new Color(1,.834f,.652f):new Color(1,.953f,.85f);
                RenderSettings.fog=true;
                RenderSettings.fogMode=FogMode.Linear;
                RenderSettings.fogStartDistance=distance*.94f;
                RenderSettings.fogEndDistance=camera.farClipPlane-32;
                RenderSettings.fogColor=warm?new Color(.98f,.827f,.685f):new Color(.64f,.857f,.96f);
                report.shots.Add(Render(camera,route,id,aim,1920,1080));
            }
            View("bells",114,new Vector3(22.5f,25,-36),new Vector3(-1.5f,-1,-3),46,-77,false);
            View("harp",327,new Vector3(4.5f,13.6f,-34.5f),new Vector3(-.5f,-1,-5),56,134,false);
            View("sun",557,new Vector3(35,10.5f,-7),new Vector3(-3,.5f,1),50,-63,true);
            View("hairpin",398,new Vector3(60,53,-47),new Vector3(-22,-10,9),45,-48,false);
            View("highlands",283,new Vector3(-72,76,-15),new Vector3(41,-2,22),49,57,true);

            // Fit both axes of the entire island including rock overhangs. Exclude
            // view-facing steam and lens particles from the map silhouette and fit.
            Bounds bounds=default;
            bool found=false;
            foreach(var r in island.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled || !r.sharedMaterial) continue;
                if(r.sharedMaterial.renderQueue>=3000) { r.enabled=false; continue; }
                if(!found) {bounds=r.bounds;found=true;} else bounds.Encapsulate(r.bounds);
            }
            if(!found || bounds.size.z<1) throw new InvalidDataException("Empty map silhouette.");
            const int mapWidth=1200,mapHeight=2700;
            RenderSettings.fog=false;
            skybox.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;
            camera.orthographic=true;
            camera.orthographicSize=1.058f*Mathf.Max(bounds.extents.z,bounds.extents.x*mapHeight/mapWidth);
            camera.farClipPlane=bounds.size.y+180;
            camera.transform.SetPositionAndRotation(bounds.center+Vector3.up*(bounds.extents.y+90),Quaternion.Euler(90,0,0));
            sun.transform.rotation=Quaternion.Euler(54,35,0);
            sun.color=new Color(1,.954f,.84f);
            sun.intensity=1.56f;
            pipeline.shadowDistance=camera.farClipPlane;
            report.shots.Add(Render(camera,route,"map",bounds.center,mapWidth,mapHeight));
        }

        static Shot Render(Camera camera,IslandRoute route,string id,Vector3 target,int width,int height)
        {
            var result=new Shot {id=id,file=id+".png",eye=camera.transform.position,target=target,
                width=width,height=height,orthographic=camera.orthographic,
                verticalFov=camera.orthographic?0:camera.fieldOfView,
                orthographicSize=camera.orthographic?camera.orthographicSize:0};
            var prior=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=rt;
                camera.aspect=width/(float)height;
                // Populate the URP opaque and shadow passes before reading the
                // first image. A cold scene can otherwise draw only sky and water.
                if (id=="bells") camera.Render();
                camera.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                image.Apply(false);
                // Keep off-frame points so a segment intersecting an edge can be
                // clipped by the viewer. 'inside' tests the frustum, not occlusion.
                for(int i=0;i<result.points.Length;i++)
                {
                    var p=camera.WorldToViewportPoint(route.Evaluate(i).Position);
                    result.points[i]=new Pixel { x=p.x*width,y=(1-p.y)*height,z=p.z,
                        inside=p.z>=camera.nearClipPlane && p.z<=camera.farClipPlane &&
                            p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1 };
                }
                File.WriteAllBytes(Path.Combine(Folder,result.file),image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=prior;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
            }
            return result;
        }

        sealed class CaptureSettings : IDisposable
        {
            readonly UniversalRenderPipelineAsset pipeline;
            readonly int resolution,cascades;
            readonly float distance;
            readonly bool async=ShaderUtil.allowAsyncCompilation;
            readonly bool fog=RenderSettings.fog;
            readonly Color fogColor=RenderSettings.fogColor;
            readonly FogMode mode=RenderSettings.fogMode;
            readonly float start=RenderSettings.fogStartDistance,end=RenderSettings.fogEndDistance;
            readonly AmbientMode ambient=RenderSettings.ambientMode;
            readonly Color sky=RenderSettings.ambientSkyColor,equator=RenderSettings.ambientEquatorColor,
                floor=RenderSettings.ambientGroundColor;
            readonly Texture clouds=Shader.GetGlobalTexture("_RA_CloudSea"),weather=Shader.GetGlobalTexture("_RA_WeatherMap");
            readonly Dictionary<string,Vector4> vectors=new Dictionary<string,Vector4>();
            public CaptureSettings(UniversalRenderPipelineAsset pipeline)
            {
                this.pipeline=pipeline;
                resolution=pipeline.mainLightShadowmapResolution;
                cascades=pipeline.shadowCascadeCount;
                distance=pipeline.shadowDistance;
                foreach(var key in new[]{"_RA_WeatherParams","_RA_GardenUV","_RA_ClearViewCamera","_RA_CourierPosition","_RA_LandingPulse"})
                    vectors.Add(key,Shader.GetGlobalVector(key));
            }
            public void Prepare(IslandFinishTheme theme)
            {
                ShaderUtil.allowAsyncCompilation=false;
                pipeline.shadowCascadeCount=1;
                pipeline.mainLightShadowmapResolution=Mathf.Min(SystemInfo.maxTextureSize,4096);
                RenderSettings.ambientMode=AmbientMode.Trilight;
                RenderSettings.ambientSkyColor=new Color(.60f,.735f,.90f);
                RenderSettings.ambientEquatorColor=new Color(.49f,.57f,.65f);
                RenderSettings.ambientGroundColor=new Color(.39f,.342f,.299f);
                foreach(var pair in vectors) Shader.SetGlobalVector(pair.Key,Vector4.zero);
                Shader.SetGlobalTexture("_RA_WeatherMap",Resources.Load<Texture2D>("RadioArchipelago/WeatherField"));
                Shader.SetGlobalTexture("_RA_CloudSea",Resources.Load<Texture2D>("RadioArchipelago/CloudSea"));
                Shader.SetGlobalVector("_RA_WeatherParams",new Vector4(1,(int)theme,22.4f,0));
            }
            public void Dispose()
            {
                ShaderUtil.allowAsyncCompilation=async;
                pipeline.shadowCascadeCount=cascades;
                pipeline.mainLightShadowmapResolution=resolution;
                pipeline.shadowDistance=distance;
                RenderSettings.fog=fog;
                RenderSettings.fogColor=fogColor;
                RenderSettings.fogMode=mode;
                RenderSettings.fogStartDistance=start;
                RenderSettings.fogEndDistance=end;
                RenderSettings.ambientSkyColor=sky;
                RenderSettings.ambientEquatorColor=equator;
                RenderSettings.ambientGroundColor=floor;
                RenderSettings.ambientMode=ambient;
                Shader.SetGlobalTexture("_RA_CloudSea",clouds);
                Shader.SetGlobalTexture("_RA_WeatherMap",weather);
                foreach(var pair in vectors) Shader.SetGlobalVector(pair.Key,pair.Value);
            }
        }
    }
}
