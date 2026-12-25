using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // One untextured mesh keeps the caps circular even on very tall screens.
    [AddComponentMenu(""), RequireComponent(typeof(CanvasRenderer))]
    public sealed class CloudSongProgress : MaskableGraphic
    {
        static readonly Vector2[] Cap = MakeCap();
        static readonly Vector2[] Spark = {
            new(0,1.08f), new(.13f,.99f), new(.34f,.48f), new(.48f,.34f),
            new(.94f,.13f), new(1,0), new(.94f,-.13f), new(.48f,-.34f),
            new(.34f,-.48f), new(.13f,-.99f), new(0,-1.08f), new(-.13f,-.99f),
            new(-.34f,-.48f), new(-.48f,-.34f), new(-.94f,-.13f), new(-1,0),
            new(-.94f,.13f), new(-.48f,.34f), new(-.34f,.48f), new(-.13f,.99f)
        };

        public float Progress { get; private set; }

        public void SetProgress(float value)
        {
            value = Mathf.Clamp01(value);
            if (value == Progress) return;
            Progress = value;
            SetVerticesDirty();
        }

        static Vector2[] MakeCap()
        {
            const int steps = 12;
            var points = new Vector2[2 * (steps + 1)];
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * (.5f - i / (float)steps);
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points[i + steps + 1] = -points[i];
            }
            return points;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect box = rectTransform.rect;
            float radius = Mathf.Min(box.width, box.height) * .5f;
            if (radius <= 0) return;

            float pixel = 1f / Mathf.Max(.1f, canvas ? canvas.scaleFactor : 1f);
            float aa = Mathf.Min(pixel, radius * .25f);
            float left = box.xMin + radius, right = box.xMax - radius;
            float x = Mathf.Lerp(left, right, Progress);
            float y = box.center.y;
            Color32 cream = new(255,249,230,255);
            Color32 shadow = new(22,52,84,86);
            Layer(mesh, Cap, left, right, y - radius * .19f, radius + aa, aa, shadow, shadow);
            Layer(mesh, Cap, left, right, y, radius, aa, new Color32(228,225,199,255), cream);
            float inner = radius * .77f;
            if (Progress > 0)
                Layer(mesh, Cap, left, x, y, inner, aa, new Color32(0,168,156,255), new Color32(58,245,206,255));

            // The marker covers the round end of the fill and travels between the cap centres.
            float size = radius * 2.25f;
            Layer(mesh, Spark, x, x, y - radius * .24f, size + aa, aa, shadow, shadow);
            Layer(mesh, Spark, x, x, y, size, aa, cream, Color.white);
            Layer(mesh, Spark, x, x, y, size * .82f, aa, new Color32(231,112,12,255), new Color32(255,186,20,255));
            Layer(mesh, Spark, x, x, y + radius * .08f, size * .62f, aa, new Color32(255,178,0,255), new Color32(255,250,134,255));
        }

        // A one-pixel transparent fringe softens the silhouette without MSAA.
        static void Layer(VertexHelper mesh, Vector2[] outline, float left, float right,
            float y, float radius, float aa, Color32 bottom, Color32 top)
        {
            int centre = mesh.currentVertCount;
            mesh.AddVert(new Vector3((left + right) * .5f, y), Color32.Lerp(bottom, top, .5f), Vector2.zero);
            for (int i = 0; i < outline.Length; ++i)
            {
                Vector2 v = outline[i];
                float origin = i < outline.Length / 2 ? right : left;
                Color32 tint = Color32.Lerp(bottom, top, .5f + .5f * v.y);
                float r = radius - aa * .5f;
                mesh.AddVert(new Vector3(origin + v.x * r, y + v.y * r), tint, Vector2.zero);
                tint.a = 0;
                r += aa;
                mesh.AddVert(new Vector3(origin + v.x * r, y + v.y * r), tint, Vector2.zero);
            }
            for (int i = 0; i < outline.Length; ++i)
            {
                int a = centre + 1 + 2 * i;
                int b = i + 1 == outline.Length ? centre + 1 : a + 2;
                mesh.AddTriangle(centre, a, b);
                mesh.AddTriangle(a, a + 1, b + 1);
                mesh.AddTriangle(a, b + 1, b);
            }
        }
    }
}
