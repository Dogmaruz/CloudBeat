using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // The layout stream plants every tree before we decorate it. Only use
        // the private stream below, so new shoots never move a mill or a fall.
        private void Laurel(Vector3 root, float size, Vector3 inward, bool hill, ref GroveNoise noise)
        {
            float phase = noise.Range(0, 2 * PI);
            var wind = Radial(phase);
            var lean = inward * noise.Range(.05f, .11f) + wind * noise.Range(.055f, .12f);
            float radius = size * noise.Range(.062f, .082f);
            var colours = LaurelColours[(int)noise.Range(0, LaurelColours.Length - .001f)];
            Color shade = C(colours.heart), green = C(colours.mid), sun = C(colours.rim);
            bool flowering = green.r > green.g;

            var foot = root - Up * (hill ? .68f : .31f);
            var knee = root + size * (.50f * Up - wind * .165f + inward * .085f);
            var top = root + size * (Up * noise.Range(.97f, 1.12f) + lean);
            Bough(foot, knee, top, radius * 1.46f, radius * .14f, hill ? 4 : 9, hill ? 6 : 12);
            if (!hill)
            {
                var origin = Bend(foot, knee, top, .21f);
                for (int i = 0; i < 5; i++)
                {
                    var ray = Radial(phase + 1.25664f * i + noise.Range(-.3f, .3f));
                    Bough(origin, root + ray * radius, root + ray * radius * noise.Range(2, 3.2f) - Up * .14f * size,
                        radius * .68f, .02f, 4, 6);
                }
            }

            float spread = noise.Range(.85f, 1.08f);
            float aspect = noise.Range(.51f, .72f);
            int limbs = hill ? 4 : 6;
            for (int i = 0; i < limbs; i++)
            {
                float t = i / (limbs - 1f);
                float angle = phase + 2.39996f * i + noise.Range(-.23f, .23f);
                var radial = Radial(angle);
                var side = Vector3.Cross(Up, radial);
                var fork = Bend(foot, knee, top, .37f + .38f * t);
                float reach = (.36f - .11f * t) * spread * noise.Range(.9f, 1.14f);
                var end = top + size * (radial * reach - Up * (.37f * (1 - t) + noise.Range(-.045f, .055f)));
                var elbow = Vector3.Lerp(fork, end, .59f) + size * (side * noise.Range(-.12f, .12f) - Up * .12f);
                Bough(fork, elbow, end, radius * (.61f - .29f * t), radius * .075f, hill ? 2 : 5, hill ? 4 : 7);

                float width = size * noise.Range(.193f, .267f) * spread;
                var light = Color.Lerp(green, sun, .16f + .6f * t);
                var dark = Color.Lerp(shade, green, .33f * t);
                if (!hill)
                {
                    // A second tip lower down the outer fork opens a window
                    // through the crown and carries a short overhanging spray.
                    var start = Bend(fork, elbow, end, .55f);
                    var twig = end + width * (side * .62f + radial * .35f - Up * .45f);
                    Bough(start, twig - Up * width * .59f, twig, radius * .26f, radius * .052f, 3, 5);
                    Crown(twig, new Vector3(1, aspect, 1) * (width * .53f), dark, light, angle, 8, 4);
                    for (int k = 0; k < 4; k++)
                    {
                        var ray = Radial(angle - .68f + (k - 2) * 1.05f);
                        LeafFan(twig + ray * width * .42f, ray, width * .5f, -.44f,
                            dark, Color.Lerp(green, light, .5f), ref noise);
                    }
                    Billboard(end + Up * width * aspect, light);
                }
                LaurelSpray(end, width, aspect, angle, dark, light, sun, flowering, hill, ref noise);
            }
            float cap = .261f * size;
            LaurelSpray(top + Up * .095f * size, cap, aspect + .09f, phase,
                Color.Lerp(shade, green, .48f), sun, sun, flowering, hill, ref noise);
            if (!hill)
            {
                Billboard(top + Up * cap, sun);
                Billboard(top + wind * cap, green);
            }
        }

        private void LaurelSpray(Vector3 centre, float width, float aspect, float angle,
            Color dark, Color light, Color sun, bool flowering, bool hill, ref GroveNoise noise)
        {
            int sides = hill ? 10 : 16;
            int rings = hill ? 4 : 6;
            int start = foliage.vertices.Count;
            Crown(centre, new Vector3(1, aspect, .98f) * width, dark, light, angle, sides, rings);

            // Stagger the lobes along the sunlit shoulders. Their deep folds
            // share the cool interior colour even on upward-facing surfaces.
            for (int ring = 0; ring < rings; ring++)
            for (int j = 0; j < sides; j++)
            {
                int vertex = start + ring * sides + j;
                var p = foliage.vertices[vertex] - centre;
                float a = angle + 2 * PI * j / sides;
                float flute = Sin(a * 4 + ring * .63f) + .55f * Sin(a * 6 - angle + ring * .95f);
                var offset = new Vector3(p.x, 0, p.z) * (.11f * flute);
                offset.y = width * (.055f * flute + .075f * Cos(a + angle)) + p.y * .04f * flute;
                foliage.vertices[vertex] += offset;
                foliage.colors[vertex] = Color.Lerp(foliage.colors[vertex], dark, Clamp01(-flute * .41f));
            }

            // The sprigs spiral across the whole crown. Their tips bend down
            // on the trailing edge and turn upward near the top.
            int count = hill ? 7 : 21;
            for (int i = 0; i < count; i++)
            {
                int ring = hill ? 1 + i % 2 : 1 + i % 5;
                int around = i * 7 % sides;
                var p = foliage.vertices[start + ring * sides + around];
                var ray = p - centre;
                ray.y = 0;
                ray.Normalize();
                float length = width * noise.Range(.47f, .71f);
                var tint = Color.Lerp(dark, light, (ring + 1f) / rings);
                if (hill)
                {
                    Blade(foliage, p, (ray + Up * noise.Range(-.5f, .5f)) * length * .78f,
                        Vector3.Cross(Up, ray) * length * .46f, tint, light);
                    continue;
                }
                var highlight = Color.Lerp(tint, sun, noise.Range(.15f, .42f));
                LeafFan(p, ray, length, (ring - 3) * .23f + noise.Range(-.40f, .15f),
                    tint, highlight, ref noise);
                if (flowering && i % 6 == 1)
                {
                    // Small cups of pale petals nest among the pink and lilac leaves.
                    var side = Vector3.Cross(ray, Up);
                    var up = (Up - .37f * ray).normalized;
                    var axis = Vector3.Cross(up, side);
                    for (int j = 0; j < 5; j++)
                    {
                        float a = j * 2 * PI / 5 + angle;
                        var dir = up * Sin(a) + side * Cos(a);
                        Blade(foliage, p, (dir + axis * .56f) * length * .52f, Vector3.Cross(axis, dir) * length * .18f,
                            light, Color.Lerp(sun, C(0xfff1de), .72f));
                    }
                }
            }
        }

        // Broad leaves with a raised central vein, arched shoulders and a
        // tapered tip. The leaves share the opaque two-sided sector material.
        private void LeafFan(Vector3 origin, Vector3 ray, float length, float pitch,
            Color baseTint, Color tipTint, ref GroveNoise noise)
        {
            var side = Vector3.Cross(Up, ray);
            for (int i = 0; i < 2; i++)
            {
                var dir = (ray + side * (.81f * i - .41f) + Up * (pitch + noise.Range(-.23f, .23f))).normalized;
                var across = Vector3.Cross(Up, dir).normalized;
                var normal = Vector3.Cross(dir, across);
                float scale = length * (i == 0 ? 1 : noise.Range(.64f, .94f));
                var half = across * (scale * noise.Range(.32f, .43f));
                var belly = origin + dir * (.38f * scale) + normal * (.11f * scale);
                var shoulder = origin + dir * (.72f * scale) + normal * (.075f * scale);
                var tint = Color.Lerp(baseTint, tipTint, noise.Range(.29f, .7f));
                int k = foliage.Vertex(origin, baseTint * .68f);
                foliage.Vertex(belly - half, tint * .91f);
                foliage.Vertex(shoulder - half * .8f, tipTint);
                foliage.Vertex(origin + dir * scale, tipTint * 1.1f);
                foliage.Vertex(shoulder + half * .8f, tint);
                foliage.Vertex(belly + half, tint * .82f);
                foliage.Vertex(belly + normal * (.094f * scale), tipTint);
                for (int j = 0; j < 6; j++) foliage.Tri(k + 6, k + j, k + (j + 1) % 6);
            }
        }

        private void Cypress(Vector3 root, float size, Vector3 wind)
        {
            // Keep the original two scalar draws and two per vertex of the
            // old 17 x 13 shell, including for the trees inside the gorges.
            var noise = DetailStream(2 + 2 * 17 * 13);
            float phase = noise.Range(0, 2 * PI);
            var lean = wind * noise.Range(.16f, .48f);
            Color shade = C(0x144850), green = C(0x357952), tip = C(0xb7d969);
            Bough(root - Up * .25f, root + Up * size * .5f, root + Up * size * .87f + lean * .76f,
                size * .047f, size * .009f, 5, 7);
            for (int tier = 0; tier < 6; tier++)
            {
                float t = tier / 5f;
                float height = .27f + t * .61f;
                var p = root + Up * (size * height) + lean * height * height;
                float width = size * (.13f - .083f * t * t) * noise.Range(.92f, 1.07f);
                float rise = size * (.176f - .055f * t);
                var light = Color.Lerp(green, tip, .08f + .86f * t * t);
                var dark = Color.Lerp(shade, green, t * .71f);
                Crown(p, new Vector3(width, rise, width), dark, light, phase, 10, 5);
                int count = 10 - tier;
                for (int i = 0; i < count; i++)
                {
                    var ray = Radial(phase + i * 2 * PI / count);
                    var anchor = p + ray * (.74f * width) - Up * (.3f * rise);
                    var side = Vector3.Cross(ray, Up);
                    for (int j = -1; j <= 1; j++)
                    {
                        var skirt = (ray + side * (.44f * j)) * (width * noise.Range(.4f, .73f));
                        Blade(grass, anchor, skirt + Up * (rise * noise.Range(.57f, 1.11f)),
                            side * width * .27f, dark, Color.Lerp(light, tip, noise.Range(.02f, .23f)));
                    }
                }
                phase += 2.39996f;
            }
        }
    }
}
