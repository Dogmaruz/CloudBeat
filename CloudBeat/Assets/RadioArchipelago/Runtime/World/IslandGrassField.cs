using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>Visual-only grass. Anchors are fixed to the island surface, only blade tips deform.</summary>
    internal sealed class IslandGrassField : IDisposable
    {
        private static readonly int Courier = Shader.PropertyToID("_RA_GrassCourier");
        private static readonly int Landings = Shader.PropertyToID("_RA_GrassLandings");
        private readonly Vector4[] impacts = new Vector4[3];
        private readonly List<MeshRenderer> patches = new();
        private readonly List<Mesh> meshes = new();
        private readonly Transform root;
        private readonly Material material;
        private readonly float range = Application.isMobilePlatform ? 36 : 52;
        private int next;
        private bool landed;

        internal IslandGrassField(Transform parent, IslandStageDefinition definition, IslandRoute route)
        {
            // The four original islands directly reference this shader in their grass materials.
            var shader = Shader.Find("RadioArchipelago/Island Grass");
            if (shader == null) throw new InvalidOperationException("The shared island grass shader is missing.");
            material = new Material(shader) {name="Windblown banks",hideFlags=HideFlags.DontSave};
            material.SetFloat("_WindStrength",.205f);
            material.SetFloat("_Smoothness",.09f);
            root = new GameObject("Windblown banks").transform;
            root.SetParent(parent,false);
            var theme = definition.FinishTheme;
            var random = new System.Random(8143 + 311*(int)theme);
            var variants = new Mesh[5];
            var group = new List<CombineInstance>(192);
            int sector = -1;
            int blades = Application.isMobilePlatform ? 18 : 30;
            float Random(float low,float high) => Mathf.Lerp(low,high,(float)random.NextDouble());
            void Plant(int region,Vector3 position,float scale)
            {
                if (group.Count>0 && (region!=sector || group.Count>=240))
                {
                    Flush(group);
                    group.Clear();
                }
                sector=region;
                int kind=random.Next(variants.Length);
                var size=new Vector3(scale,scale*Random(.8f,1.22f),scale);
                group.Add(new CombineInstance {mesh=variants[kind],
                    transform=Matrix4x4.TRS(position,Quaternion.Euler(0,Random(0,360),0),size)});
            }
            try
            {
                for(int i=0;i<variants.Length;i++) variants[i]=Tuft(theme,i,blades,random);
                if(theme==IslandFinishTheme.Firebloom || theme==IslandFinishTheme.SingingCliffs) PlantBanks(definition.Prefab,Plant,random);
                else PlantGardens(definition,route,Plant);
                if(group.Count>0) Flush(group);
            }
            finally { foreach(var mesh in variants) Release(mesh); }
            for(int i=0;i<impacts.Length;i++) impacts[i].w=2;
        }

        // The imported FBXs are not CPU-readable. Reuse the garden survey's exact terrain
        // contacts, which already exclude bridges, water, buildings and steep faces.
        private static void PlantGardens(IslandStageDefinition definition,IslandRoute route,Action<int,Vector3,float> plant)
        {
            var file=Resources.Load<TextAsset>("RadioArchipelago/"+definition.Prefab.name+"Gardens");
            if(file==null) return;
            using var stream=new MemoryStream(file.bytes,false);
            using var reader=new BinaryReader(stream);
            if(reader.ReadInt32()!=1 || Mathf.Abs(reader.ReadSingle()-route.Length)>.05f) return;
            int count=reader.ReadInt32();
            if(count<1 || stream.Length!=12+21L*count) return;
            // A Follow platform can travel farther than the authored landing lanes.
            float lane=Mathf.Max(definition.LateralLimit,CloudBeat.Game.JumpPhysics.HorizontalLimit)
                *definition.LateralScale + IslandSupportSpacing.NativeJumpRadius;
            for(int i=0;i<count;i++)
            {
                float station=reader.ReadSingle();
                var p=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                float size=reader.ReadSingle();
                bool groundCover=reader.ReadByte()==4;
                var frame=route.Evaluate(station);
                float room=Mathf.Abs(Vector3.Dot(p-frame.Position,frame.Right))-lane;
                // Keep the complete lane sweep clear, even with the maximum tip travel
                // (.205 * 1.96 m) on the inside edge of a tuft (.72 m at full scale).
                if(room<.72f) continue;
                float scale=Mathf.Min(Mathf.Min(groundCover ? .79f : 1.22f,.49f+size*.68f),(room-.46f)/.72f);
                plant(Mathf.FloorToInt(station/21),p,scale);
            }
        }

        // Firebloom's bank mesh has two nine-point cross-sections per row, baked
        // by FirebloomImporter.Banks. The wet lip is at index 1 and stays clear.
        private static void PlantBanks(GameObject model,Action<int,Vector3,float> plant,System.Random random)
        {
            const int stride=18;
            var vertices=new List<Vector3>(65*stride);
            int section=0;
            foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                if(mesh==null || !mesh.name.StartsWith("Terrace ",StringComparison.Ordinal) ||
                    !mesh.name.EndsWith("Bloom_Terrain",StringComparison.Ordinal) || !mesh.isReadable) continue;
                mesh.GetVertices(vertices);
                for(int row=0; row+stride<vertices.Count; row+=stride)
                {
                    for(int side=0;side<2;side++)
                    {
                        int j=row+side*9;
                        plant(section,vertices[j+2],.80f+.34f*(float)random.NextDouble());
                        if(random.Next(5)==0) continue;
                        var p=Vector3.Lerp(vertices[j+3],vertices[j+3+stride],.25f+.5f*(float)random.NextDouble());
                        plant(section,p,.95f+.33f*(float)random.NextDouble());
                    }
                    if(row==stride*31) section++;
                }
                section++;
            }
        }

        private static Mesh Tuft(IslandFinishTheme theme,int variant,int count,System.Random random)
        {
            var (dark,light)=theme switch {
                IslandFinishTheme.CoralShore => (0x4c8b51,0xd7e569),
                IslandFinishTheme.MoonCrystalGarden => (0x745aaa,0xffbbf5),
                IslandFinishTheme.AmberAutumn => (0xa16828,0xffdf6a),
                IslandFinishTheme.Firebloom => (0x637737,0xffc947),
                IslandFinishTheme.SingingCliffs => (0x207659,0xb0ec60),
                _ => (0x367b46,0xcaea65)
            };
            Color Tint(int rgb) => ((Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255)).linear;
            var low=Tint(dark);
            var high=Color.Lerp(low,Tint(light),.54f+variant*.102f);
            float R(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
            var vertices=new Vector3[count*5];
            var colors=new Color32[count*5];
            var triangles=new int[count*9];
            var normals=new Vector3[count*5];
            for(int blade=0;blade<count;blade++)
            {
                float a=blade*2.39996f, r=Mathf.Sqrt((blade+.5f)/count);
                Vector3 ray=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var origin=ray*(r*.39f)-Vector3.up*(.055f+r*.126f);
                var width=Vector3.Cross(Vector3.up,ray)*R(.025f,.049f);
                float h=R(.56f,.90f)*(1-.26f*r);
                Vector3 middle=origin+Vector3.up*(h*.55f)+ray*.067f;
                Vector3 tip=origin+Vector3.up*h+ray*R(.12f,.28f)+width*R(-1,1);
                int n=blade*5, t=blade*9;
                vertices[n]=origin-width; vertices[n+1]=origin+width;
                vertices[n+2]=middle-width*.68f; vertices[n+3]=middle+width*.68f;
                vertices[n+4]=tip;
                var baseColor=low*R(.61f,.9f); baseColor.a=0;
                var upper=Color.Lerp(low,high,R(.62f,1)); upper.a=1;
                colors[n]=colors[n+1]=baseColor;
                colors[n+2]=colors[n+3]=Color.Lerp(baseColor,upper,.52f);
                colors[n+4]=upper;
                var normal=(Vector3.up*.18f+ray).normalized;
                for(int j=0;j<5;j++) normals[n+j]=normal;
                triangles[t]=n; triangles[t+1]=n+1; triangles[t+2]=n+2;
                triangles[t+3]=n+2; triangles[t+4]=n+1; triangles[t+5]=n+3;
                triangles[t+6]=n+2; triangles[t+7]=n+3; triangles[t+8]=n+4;
            }
            return new Mesh {vertices=vertices,triangles=triangles,colors32=colors,normals=normals};
        }

        private void Flush(List<CombineInstance> group)
        {
            var mesh=new Mesh {name="Rooted grass", hideFlags=HideFlags.DontSave};
            mesh.CombineMeshes(group.ToArray());
            var bounds=mesh.bounds;
            bounds.Expand(1.4f);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            var node=new GameObject("Meadow patch",typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(root,false);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled=false;
            meshes.Add(mesh); patches.Add(renderer);
        }

        internal void Land() => landed=true;

        internal void Tick(Vector3 feet,float dt)
        {
            for(int i=0;i<impacts.Length;i++) impacts[i].w=Mathf.Min(2,impacts[i].w+dt);
            if(landed)
            {
                impacts[next]=new Vector4(feet.x,feet.y,feet.z,0);
                next=(next+1)%impacts.Length;
                landed=false;
            }
            Shader.SetGlobalVector(Courier,new Vector4(feet.x,feet.y,feet.z,1));
            Shader.SetGlobalVectorArray(Landings,impacts);
            for(int i=0;i<patches.Count;i++)
            {
                var patch=patches[i];
                float distance=range+(patch.enabled ? 5 : 0);
                bool visible=meshes[i].bounds.SqrDistance(feet)<distance*distance;
                if(patch.enabled!=visible) patch.enabled=visible;
            }
        }

        public void Dispose()
        {
            Shader.SetGlobalVector(Courier,Vector4.zero);
            if(root!=null) Release(root.gameObject);
            foreach(var mesh in meshes) Release(mesh);
            Release(material);
            patches.Clear();
            meshes.Clear();
        }

        private static void Release(Object item)
        {
            if(item==null) return;
            if(Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
