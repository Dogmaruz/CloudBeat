using CloudBeat.Game;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // One UI mesh for all parts of a flash. See Tools/CloudBeatArt/ComboAtlas.cjs.
    [AddComponentMenu(""), RequireComponent(typeof(CanvasRenderer))]
    public sealed class CloudComboFlash : MaskableGraphic
    {
        const float Duration = .69f;
        static readonly Rect Burst = new(0, 720, 384, 80);
        static readonly Rect Gold = new(288, 656, 48, 48);
        static readonly Rect White = new(336, 656, 48, 48);
        Texture2D atlas;
        int tier;
        bool english;
        float started, badgeOffset;

        public override Texture mainTexture => atlas;

        public void Initialize(Texture2D sheet, bool inEnglish)
        {
            enabled = false;
            raycastTarget = false;
            atlas = sheet;
            english = inEnglish;
        }

        public void OnStreak(int streak, int multiplier, bool hasBadges)
        {
            if (streak == 0) { enabled = false; return; }
            // Only the first hit at a new multiplier counts, including at the cap.
            if (streak != 2 && (multiplier <= 1 || streak != (multiplier - 1) * ComboScore.ChainLength))
                return;
            if (!atlas) return;
            tier = multiplier;
            badgeOffset = hasBadges ? 1f : 0f;
            started = Time.unscaledTime;
            enabled = true;
            SetVerticesDirty();
        }

        public void Tick(bool hasBadges)
        {
            if (!enabled) return;
            if (Time.unscaledTime - started >= Duration) { enabled = false; return; }
            // The first collected star can bring the purse into view halfway through a flash.
            if (hasBadges) badgeOffset = Mathf.MoveTowards(badgeOffset, 1f, 6f * Time.unscaledDeltaTime);
            SetVerticesDirty();
        }

        static float Ease(float t)
        {
            float u = 1 - Mathf.Clamp01(t);
            return 1 - u * u * u;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!atlas || tier == 0) return;

            float t = Time.unscaledTime - started;
            float fade = Mathf.Clamp01((t - .49f) / .2f);
            float alpha = Mathf.Clamp01((t + .015f) / .06f) * (1 - fade * fade);
            if (alpha <= 0) return;
            Rect box = rectTransform.rect;
            float unit = Mathf.Min(box.width / 590f, box.height / 1120f);
            float margin = Mathf.SmoothStep(.116f, .20f, badgeOffset);
            float rise = 18 * (1 - Ease(t / .18f)) - 12 * t - 24 * fade * fade;
            Vector2 origin = new(box.center.x, box.yMax - box.height * margin - (99 + rise) * unit);

            // Local drawing coordinates use the top-left origin of the atlas.
            void Draw(Rect uv, float x, float y, float width, float height, float angle, float opacity = 1)
            {
                if (width <= 0 || opacity <= 0) return;
                Vector2 centre = origin + new Vector2(x, -y) * unit;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                Vector2 dx = new Vector2(c, -s) * (.5f * unit * width);
                Vector2 dy = new Vector2(s, c) * (.5f * unit * height);
                float l = uv.xMin / 384, r = uv.xMax / 384, top = 1 - uv.yMin / 800, bottom = 1 - uv.yMax / 800;
                Color32 tint = new(255, 255, 255, (byte)(255 * alpha * opacity));
                int start = mesh.currentVertCount;
                mesh.AddVert(centre - dx - dy, tint, new Vector2(l, bottom));
                mesh.AddVert(centre - dx + dy, tint, new Vector2(l, top));
                mesh.AddVert(centre + dx + dy, tint, new Vector2(r, top));
                mesh.AddVert(centre + dx - dy, tint, new Vector2(r, bottom));
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }

            float spread = .2f + .8f * Ease(t / .26f);
            Draw(Burst, 0, 0, 515 * spread, 195 * spread, 0, Mathf.Clamp01((.32f - t) / .26f));
            float life = Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Clamp01((t + .02f) / .64f))), .45f)
                * Mathf.Clamp01((.62f - t) / .22f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.399f;
                float travel = Ease((t + .03f - (i % 3) * .035f) / .39f);
                float w = tier == 4 ? 168.5f : 150;
                float x = i < 6 ? w + 16 + Mathf.Sin(a) * 13 : w * (.17f + .27f * (i % 3));
                float y = i < 6 ? (i - 2.5f) * 16 : (i % 3 == 0 ? -1 : 1) * (41 + 7 * (i % 4));
                float size = (i < 2 ? 13 : i % 3 == 0 ? 10 : 5.7f) * life * (.81f + .19f * Mathf.Sin(20 * t + i));
                Draw(i % 3 == 1 ? White : Gold, (i % 2 == 0 ? -x : x) * (.65f + .55f * travel),
                    y * (.62f + .52f * travel) - 19 * t, 3 * size, 3 * size, .4f * Mathf.Sin(a + 7 * t));
            }

            float scale = (t < .115f ? .42f + .7f * Ease(t / .115f) : 1 + .12f * (1 - Ease((t - .115f) / .15f)))
                * (1 - .09f * fade);
            float tilt = -.035f + .055f * (1 - Ease(t / .13f));
            int row = (english ? 4 : 0) + tier - 1;
            Draw(new Rect(0, row * 80, 384, 80), 0, (tier == 1 ? 4 : -7) * scale, 384 * scale, 80 * scale, tilt);
            if (tier > 1)
            {
                float pop = Mathf.Clamp01((t - .035f) / .106f);
                float size = scale * (.6f + .4f * Ease(pop));
                Draw(new Rect(96 * (tier - 2), 640, 96, 80), 0, 45 * scale, 96 * size, 80 * size, tilt, pop);
                Draw(White, -65 * size, 40 * scale, 21 * size, 21 * size, -.08f, pop);
                Draw(White, 65 * size, 40 * scale, 21 * size, 21 * size, .08f, pop);
            }
            float glint = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .39f));
            float diameter = 30 * glint * glint * scale;
            Draw(White, (-95 + 60 * t) * scale, (tier == 1 ? -19 : -29) * scale, diameter, diameter, .24f);
        }
    }
}
