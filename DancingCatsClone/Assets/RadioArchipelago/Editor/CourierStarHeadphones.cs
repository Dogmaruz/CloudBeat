using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>A separate wardrobe entry using the fitted Boom headbands and cup positions.</summary>
    public static class CourierStarHeadphones
    {
        const string Key = "hat_CloudStar";
        const string Content = "Assets/RadioArchipelago/Content/";
        const string Folder = Content + "Modular/Headphones/Star";

        [MenuItem("Radio Archipelago/Modular couriers/Build star headphones")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit mode.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(Content + "CourierCatalog.asset");
            if (!catalog) throw new InvalidDataException("Missing courier catalog.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Content + "Modular/Headphones", "Star");
            var palette = new[] {
                Finish("Teal", 0x073C48, .18f), Finish("Turquoise", 0x14CBC4, .44f),
                Finish("Coral", 0xF84958, .36f), Finish("Amber", 0xFF9B32, .51f, .29f),
                Finish("Gold", 0xFFDB57, .47f, .24f)
            };
            var item = catalog.FindEquipment(Key,CourierEquipmentKind.Hat)
                ?? new CourierEquipmentDefinition {id=Key, kind=CourierEquipmentKind.Hat};
            item.displayName="Звёздные наушники";
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var hero in catalog.entries)
                {
                    string name="CloudStar_"+hero.assetId;
                    string path=Folder+"/"+name;
                    var mesh=CourierHeadphones20261216.StarShell(hero.assetId);
                    mesh.name=name;
                    mesh=CourierHeadphones20261216.Save(mesh,path+".asset");
                    var pair=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer),typeof(CourierEquipmentRig));
                    SceneManager.MoveGameObjectToScene(pair,scene);
                    pair.GetComponent<MeshFilter>().sharedMesh=mesh;
                    pair.GetComponent<MeshRenderer>().sharedMaterials=palette;
                    var rig=pair.GetComponent<CourierEquipmentRig>();
                    rig.boundsMin=mesh.bounds.min;
                    rig.boundsMax=mesh.bounds.max;
                    var prefab=PrefabUtility.SaveAsPrefabAsset(pair,path+".prefab");
                    if (!prefab) throw new IOException(path);
                    if (hero.assetId=="Boro")
                    {
                        item.prefab=prefab;
                        // Show the near star face-on enough to read in a small shop slot.
                        // This rotation is applied only to the disposable icon model.
                        pair.transform.rotation=Quaternion.Euler(0,-31,0);
                        item.icon=Capture(pair);
                    }
                    Object.DestroyImmediate(pair);
                    Mount(hero,prefab);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (!item.prefab || !item.icon) throw new InvalidDataException("Missing star headphone preview.");
            if (catalog.FindEquipment(Key,CourierEquipmentKind.Hat)==null)
            {
                var equipment=new List<CourierEquipmentDefinition>(catalog.equipment) {item};
                catalog.equipment=equipment.ToArray();
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        static Material Finish(string name,int rgb,float gloss,float metal=0)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name="CloudStar_"+name};
            material.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            material.SetFloat("_Smoothness",gloss);
            material.SetFloat("_Metallic",metal);
            return CourierHeadphones20261216.Save(material,Folder+"/"+material.name+".mat");
        }

        static Sprite Capture(GameObject pair)
        {
            bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                return ModularCourierAssetBuilder.IconForPrefab(pair,"Hats_CloudStar");
            }
            finally { ShaderUtil.allowAsyncCompilation=async; }
        }

        static void Mount(CourierDefinition hero,GameObject prefab)
        {
            string path=AssetDatabase.GetAssetPath(hero.prefab);
            var actor=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var profile=actor.GetComponent<CourierWardrobeRig>().profile;
                var fit=profile.FindFit(Key);
                if (fit==null)
                {
                    var source=profile.FindFit("hat_Boom");
                    if (source==null) throw new InvalidDataException("Missing Boom fit on "+hero.assetId);
                    fit=new CourierEquipmentFit();
                    EditorUtility.CopySerializedManagedFieldsOnly(source,fit);
                    fit.equipmentId=Key;
                    var poses=new List<CourierEquipmentFit>(profile.equipmentFits) {fit};
                    profile.equipmentFits=poses.ToArray();
                }
                if (fit.prefabOverride==prefab) return;
                fit.prefabOverride=prefab;
                PrefabUtility.SaveAsPrefabAsset(actor,path,out bool saved);
                if (!saved) throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(actor); }
        }

        internal static void Badge(Func<float,float,float,Vector3> onCup,List<Vector3> vertices,List<int>[] groups)
        {
            // Round each point and valley with a short quadratic arc. The first
            // section is buried in the curved shell, the last bevel rises to a dome.
            Vector2 Point(int index)
            {
                float a=index*Mathf.PI/5;
                return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*((index&1)==0 ? 1 : .508f);
            }
            const int count=30;
            var outline=new Vector2[count];
            for(int i=0;i<10;i++)
            {
                var tip=Point(i);
                var a=Vector2.Lerp(tip,Point(i-1),.115f);
                var b=Vector2.Lerp(tip,Point(i+1),.115f);
                outline[i*3]=a;
                outline[i*3+1]=(a+tip*2+b)*.25f;
                outline[i*3+2]=b;
            }
            var rings=new (float height,float radius,int material)[] {
                (.845f,.750f,0), (.965f,.750f,0), (.991f,.712f,0),
                (.996f,.686f,3), (1.041f,.675f,3), (1.094f,.563f,4)
            };
            int first=vertices.Count;
            for(int row=0; row<rings.Length; row++)
            {
                var ring=rings[row];
                var triangles=groups[ring.material];
                for(int j=0;j<count;j++)
                {
                    var v=outline[j]*ring.radius;
                    vertices.Add(onCup(ring.height,v.x,v.y));
                    if(row==0) continue;
                    int a=first+(row-1)*count+j, b=first+(row-1)*count+(j+1)%count;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a+count);
                    triangles.Add(b); triangles.Add(b+count); triangles.Add(a+count);
                }
            }
            int centre=vertices.Count;
            vertices.Add(onCup(1.163f,0,0));
            for(int j=0;j<count;j++)
            {
                groups[4].Add(centre);
                groups[4].Add(centre-count+j);
                groups[4].Add(centre-count+(j+1)%count);
            }
        }
    }
}
