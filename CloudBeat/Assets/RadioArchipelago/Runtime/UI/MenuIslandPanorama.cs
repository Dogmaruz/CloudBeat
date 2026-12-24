using RhythmGame.Services;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // One cached view per island. Only the island in focus needs a fresh draw.
    internal sealed class MenuIslandPanorama : System.IDisposable
    {
        private readonly RectTransform root;
        private readonly RawImage[] images;
        private readonly IslandTurntable turntable;

        private float wave;

        private int selected = -1;
        private float start, position, destination, elapsed, duration;
        private Vector2 lastSize;
        private int nearest = -1;

        public MenuIslandPanorama(RectTransform parent, RadioIslandMenuCatalog catalog, IGameResources resources)
        {
            root = parent;
            images = new RawImage[catalog.Islands.Length];
            var geometry = new Mesh[images.Length];
            var maps = new Texture2D[images.Length];
            var yaws = new float[images.Length];
            for (int i = 0; i < images.Length; i++)
            {
                string stage = catalog.Islands[i].StageName;
                string path = "RadioArchipelago/MenuIslands/" + stage;
                maps[i] = resources.Load<Texture2D>(path);
                geometry[i] = resources.Load<Mesh>(path + "_Model");
                yaws[i] = stage switch
                {
                    "EmeraldAbyss"=>61, "CoralOasis"=>177, "MoonResonance"=>284,
                    "AmberWinds"=>240, "Firebloom"=>92, "SingingCliffs"=>78, "DrumValley"=>32,
                    "StarGrove"=>65, "SnowChimes"=>296, "SunHarbor"=>128, "CloudRegatta"=>50, _=>0
                };
            }
            turntable = new IslandTurntable(geometry,maps,yaws);
            for(int i=0;i<images.Length;i++)
                images[i]=Layer("MenuIsland_"+catalog.Islands[i].SongId,turntable.TextureAt(i));
        }

        private RawImage Layer(string name, Texture texture)
        {
            if (texture == null) throw new System.InvalidOperationException("Missing island art for " + name);
            var node = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var image = node.GetComponent<RawImage>();
            image.rectTransform.SetParent(root, false);
            image.raycastTarget = false;
            image.texture = texture;
            return image;
        }

        // Knots in screen space, ordered by depth. Z is the apparent width.
        // The extra endpoints sit below the dock and beyond the last cloud.
        private static readonly Vector3[] Route =
        {
            new(.37f, .045f, 1.12f), new(.500f, .690f, .870f),
            new(.894f, .652f, .175f), new(.909f, .739f, .145f),
            new(.818f, .792f, .125f), new(.688f, .806f, .108f),
            new(.568f, .811f, .096f), new(.425f, .808f, .093f),
            new(.296f, .804f, .090f), new(.176f, .785f, .088f),
            new(.082f, .733f, .086f), new(.061f, .632f, .082f),
            new(.054f, .912f, .05f)
        };

        private static Vector3 Sample(float depth)
        {
            if (depth < 0) return Vector3.Lerp(Route[1],Route[0],-depth);
            int i = Mathf.Min(Mathf.FloorToInt(depth),Route.Length-4)+1;
            float t = depth-(i-1);
            if (t>1) return Vector3.Lerp(Route[^2],Route[^1],(t-1)*1.9f);
            var a=Route[i-1]; var b=Route[i]; var c=Route[i+1]; var d=Route[i+2];
            Vector3 p = b + .5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(-a+3*b-3*c+d)));
            // A monotone depth scale keeps the approaching island growing through each turn.
            p.z = Mathf.Exp(Mathf.Lerp(Mathf.Log(b.z),Mathf.Log(c.z),t));
            return p;
        }

        public void Select(string songId)
        {
            int index=RadioIslandMenuPolicy.IndexOf(songId);
            if (index<0 || index==selected) return;
            if (selected<0) start=position=destination=index;
            else
            {
                int delta=index-selected;
                if (delta>images.Length/2) delta-=images.Length;
                if (delta<-images.Length/2) delta+=images.Length;
                start=position;
                destination+=delta;
                duration=Mathf.Lerp(.68f,.9f,Mathf.Abs(destination-start)-1);
            }
            selected=index;
            elapsed=0;
            Apply();
        }

        public void Tick(float dt)
        {
            if (selected<0) return;
            turntable.Tick(selected,dt);
            wave=Mathf.Repeat(wave+Mathf.Min(.05f,dt)*1.25f,Mathf.PI*2);
            if (elapsed>=duration && lastSize==root.rect.size)
            {
                Hover();
                return;
            }
            elapsed=Mathf.Min(duration,elapsed+Mathf.Min(.05f,dt));
            position=elapsed>=duration ? destination : Mathf.SmoothStep(start,destination,elapsed/duration);
            Apply();
        }

        public Texture Thumbnail(int island) => images[island].texture;

        public void Dispose() => turntable.Dispose();

        private void Apply()
        {
            bool resized = lastSize != root.rect.size;
            lastSize=root.rect.size;
            int n=images.Length;
            // Recycling is only allowed where the island is already invisible, never across the sky.
            int first=Mathf.CeilToInt(position-.56f);
            for (int rank=n-1;rank>=0;rank--)
            {
                int index=((first+rank)%n+n)%n;
                var image=images[index];
                if (nearest!=first) image.transform.SetSiblingIndex(n-1-rank);
                float depth=first+rank-position;
                float u=depth<=1 ? depth : 1+(Route.Length-4)*(depth-1)/(n-2);
                Vector3 p=Sample(u);
                float aspect=image.texture.height/(float)image.texture.width;
                var rect=image.rectTransform;
                rect.anchorMin=rect.anchorMax=new Vector2(p.x,p.y);
                if (resized) rect.sizeDelta=new Vector2(1,aspect)*Mathf.Min(lastSize.x,lastSize.y*.59f);
                rect.localScale=Vector3.one*p.z;
                float visibility=Mathf.InverseLerp(-.54f,-.19f,depth)*Mathf.InverseLerp(n-.58f,n-1,depth);
                float haze=Mathf.Clamp01(u/5);
                image.color=new Color(1-.12f*haze,1-.045f*haze,1,visibility*(1-.39f*haze));
            }
            nearest=first;
            Hover();
        }

        private void Hover()
        {
            int n=images.Length;

            for(int i=0;i<n;i++)
            {
                float depth=Mathf.Repeat(i-position+.56f,n)-.56f;
                float amount=Mathf.Clamp01(depth);
                images[i].rectTransform.anchoredPosition=Vector2.up*(lastSize.y*.0054f*amount*Mathf.Sin(wave+i*2.3f));
            }
        }
    }
}
