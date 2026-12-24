using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RadioArchipelago.World
{
    /// <summary>Camera-facing trails on a stage behind the dancing courier. One transparent draw.</summary>
    internal sealed class IslandFinishFireworks : IDisposable
    {
        private readonly struct Burst
        {
            public readonly float time, side, height, radius;
            public readonly Color color;
            public Burst(float time, float side, float height, float radius, Color color)
            { this.time = time; this.side = side; this.height = height; this.radius = radius; this.color = color; }
        }

        private static readonly Burst[] Show =
        {
            new Burst(.81f,-.33f,.50f,.132f,new Color(1,.14f,.18f)),
            new Burst(1.11f,.33f,.555f,.125f,new Color(.035f,.82f,1)),
            new Burst(1.53f,-.10f,.625f,.159f,new Color(1,.49f,.025f)),
            new Burst(1.94f,.31f,.43f,.12f,new Color(1,.15f,.65f)),
            new Burst(2.23f,-.34f,.47f,.125f,new Color(.09f,1,.69f)),
            new Burst(2.77f,.27f,.60f,.154f,new Color(1,.33f,.065f)),
            new Burst(2.92f,-.26f,.58f,.14f,new Color(1,.71f,.08f))
        };

        private readonly MeshRenderer renderer;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly List<Vector3> vertices = new List<Vector3>(5200);
        private readonly List<Vector2> uv = new List<Vector2>(5200);
        private readonly List<Color32> colors = new List<Color32>(5200);
        private readonly List<int> indices = new List<int>(7800);
        private readonly float width;

        public int VisibleBursts { get; private set; }
        public bool Visible => renderer != null && renderer.enabled && renderer.isVisible && VisibleBursts > 0;
        public Vector3 Center => renderer.transform.TransformPoint(Vector3.up * .52f);

        public IslandFinishFireworks(Transform parent, Vector3 ground, Quaternion heading, float height, float aspect)
        {
            width = Mathf.Min(.82f,aspect * 1.38f);
            var stage = new GameObject("Fireworks behind the finish",typeof(MeshFilter),typeof(MeshRenderer));
            stage.transform.SetParent(parent,false);
            stage.transform.SetPositionAndRotation(ground + heading * Vector3.forward * (height * .53f), heading);
            stage.transform.localScale = Vector3.one * height;
            mesh = new Mesh {name="Celebration trails"};
            mesh.MarkDynamic();
            stage.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = stage.GetComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("RadioArchipelago/FinishFireworks")) {name="Twinkling ribbons"};
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        public void Tick(float time)
        {
            if (time >= IslandFinishCelebration.Duration) { renderer.enabled=false; VisibleBursts=0; return; }
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear(); VisibleBursts = 0;
            foreach (var burst in Show)
            {
                float age=time-burst.time;
                if (age < -.32f || age > 1.04f) continue;
                var center = new Vector3(burst.side*width,burst.height,0);
                if (age < 0)
                {
                    float launch = 1 - age*age/(.32f*.32f);
                    var head = center*launch;
                    Quad(head-Vector3.up*.06f,Vector3.up*.063f,.006f,Color.yellow);
                    Quad(head,Vector3.up*.009f,.009f,Color.white);
                    continue;
                }
                VisibleBursts++;
                float flash = Mathf.Max(0,1-age*5);
                if (flash>0) Quad(center,Vector3.up*.074f,.074f,new Color(1,.81f,.32f,flash));
                for (int i=0; i<42; i++)
                {
                    float seed = i*2.399963f+burst.time;
                    float radius=burst.radius*(.65f+.35f*Mathf.Sin(i*13.8f+burst.time));
                    var ray=new Vector3(Mathf.Cos(seed), Mathf.Sin(seed), Mathf.Cos(i*1.3f)*.6f) * radius;
                    float life = .77f + .26f*Mathf.Abs(Mathf.Sin(seed*1.84f));
                    if(age>=life) continue;
                    Color c = i%4==0 ? new Color(1,.77f,.24f) : burst.color;
                    float fade = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,life,age));
                    float sparkle = .8f + .2f*Mathf.Sin(i*3+48*age);
                    Vector3 tip=Flight(center,ray,age);
                    Vector3 prior=tip;
                    for (int segment=1; segment<=6; segment++)
                    {
                        float t=Mathf.Max(0,age-segment*.029f);
                        var next = Flight(center,ray,t);
                        float weight=1-segment/7f;
                        c.a=fade*weight;
                        Quad((prior+next)*.5f,(prior-next)*.64f,.0057f*weight,c);
                        prior=next;
                        if (t<=0) break;
                    }
                    float core = (.005f+.004f*sparkle)*fade;
                    c.a=fade;
                    Quad(tip,Vector3.up*core*2.1f,core*2.1f,c);
                    Quad(tip,Vector3.up*core,core,new Color(1,.99f,.82f,fade));
                }
            }
            renderer.enabled = vertices.Count!=0;
            if (!renderer.enabled) return;
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
        }

        private static Vector3 Flight(Vector3 center,Vector3 velocity,float t) =>
            center + velocity*(1.45f*(1-Mathf.Exp(-4.4f*t))) - Vector3.up*(.185f*t*t);

        private void Quad(Vector3 center,Vector3 along,float width,Color32 color)
        {
            var across = new Vector3(-along.y,along.x,0).normalized * width;
            int v = vertices.Count;
            vertices.Add(center-along-across); vertices.Add(center-along+across);
            vertices.Add(center+along+across); vertices.Add(center+along-across);
            uv.Add(new Vector2(-1,-1));uv.Add(new Vector2(1,-1));uv.Add(Vector2.one);uv.Add(new Vector2(-1,1));
            for(int i=0;i<4;i++) colors.Add(color);
            indices.Add(v);indices.Add(v+1);indices.Add(v+2);indices.Add(v);indices.Add(v+2);indices.Add(v+3);
        }

        public void Dispose()
        {
            if(renderer!=null) { renderer.enabled=false; Release(renderer.gameObject); }
            Release(material); Release(mesh);
        }
        private static void Release(UnityEngine.Object value)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
