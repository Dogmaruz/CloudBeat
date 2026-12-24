using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Verify the existing catalog sprites without reauthoring any wardrobe prefabs or materials.</summary>
    public static class CourierIconAudit
    {
        const string Content="Assets/RadioArchipelago/Content/";
        const string Folder=Content+"Modular/Icons/";
        const string Evidence="Library/RadioArchipelago/CourierIcons";
        // Less than half a percent of a 256-square thumbnail. Even a narrow
        // headset accounts for over 8,000 visible pixels at the catalog framing.
        internal const int MinimumSubject=300;

        internal static int Foreground(Texture2D image)
        {
            var pixels=image.GetPixels32();
            var bg=pixels[0];
            int visible=0;
            foreach(var p in pixels)
            {
                if(p.a<20 || (p.r>245 && p.g<15 && p.b>245)) continue;
                if(Mathf.Abs(p.r-bg.r)+Mathf.Abs(p.g-bg.g)+Mathf.Abs(p.b-bg.b)>48) visible++;
            }
            return visible;
        }

        [Serializable] sealed class Entry
        {
            public string id,path,guid;
            public long spriteId;
            public int before,after;
            public bool repaired;
            [NonSerialized] public GameObject prefab;
        }

        [Serializable] sealed class Report
        {
            public int heroes,equipment,repaired;
            public List<Entry> icons=new List<Entry>();
        }

        [MenuItem("Radio Archipelago/Modular couriers/Repair blank wardrobe icons")]
        public static void RepairBlank()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run the icon audit in Edit Mode.");
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(Content+"CourierCatalog.asset");
            if(!catalog) throw new FileNotFoundException("Missing courier catalog.");
            var result=new Report {heroes=catalog.entries.Length,equipment=catalog.equipment.Length};
            var image=new Texture2D(2,2);
            try
            {
                int Read(string path)
                {
                    if(!image.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException("Invalid icon PNG: "+path);
                    return Foreground(image);
                }
                void Scan(string id,GameObject prefab,Sprite sprite)
                {
                    if(!sprite || !prefab ||
                        !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite,out string guid,out long fileId))
                        throw new InvalidDataException("Missing workshop sprite or model for "+id);
                    string path=AssetDatabase.GetAssetPath(sprite);
                    if(path!=Folder+Path.GetFileName(path) || !path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Unexpected workshop icon path: "+path);
                    int count=Read(path);
                    result.icons.Add(new Entry {id=id,prefab=prefab,path=path,guid=guid,spriteId=fileId,before=count,after=count});
                }

                // Finish the full read-only scan before changing the first blank image.
                foreach(var hero in catalog.entries) Scan(hero.id,hero.prefab,hero.icon);
                foreach(var item in catalog.equipment) Scan(item.id,item.prefab,item.icon);
                foreach(var row in result.icons)
                {
                    if(row.before>=MinimumSubject) continue;
                    var sprite=ModularCourierAssetBuilder.IconForPrefab(row.prefab,Path.GetFileNameWithoutExtension(row.path));
                    if(!sprite || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite,out string guid,out long fileId)
                        || guid!=row.guid || fileId!=row.spriteId)
                        throw new InvalidDataException("Workshop sprite reference changed: "+row.path);
                    row.after=Read(row.path);
                    if(row.after<MinimumSubject) throw new InvalidDataException("Preview is still empty: "+row.path);
                    row.repaired=true;
                    result.repaired++;
                }
            }
            finally { Object.DestroyImmediate(image); }
            Directory.CreateDirectory(Evidence);
            File.WriteAllText(Evidence+"/repair.json",JsonUtility.ToJson(result,true));
            Debug.Log($"Workshop icon audit passed. Checked {result.heroes} heroes and {result.equipment} items, repaired {result.repaired} previews.");
        }
    }
}
