using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace CloudBeat.Game.Editor
{
    // Author the masks once, in the Editor. All pads share these materials.
    internal static class CloudChimeFactory
    {
        private static Material notes, ripple, sparkle;

        internal static void Prepare(string folder)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/CloudBeat/Shaders/Chime.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("The Cloud Beat chime shader is unavailable.");
            notes = Bake(folder, shader, "CloudBeatNotes", 2, Note);
            ripple = Bake(folder, shader, "CloudBeatRipple", 1, Ripple);
            sparkle = Bake(folder, shader, "CloudBeatSpark", 1, Spark);
        }

        private static Material Bake(string folder, Shader shader, string name, int frames, Func<Vector2,int,Color> sample)
        {
            const int size = 128;
            string path = folder.TrimEnd('/') + "/" + name;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".asset");
            if (!texture)
            {
                texture = new Texture2D(size * frames, size, TextureFormat.RGBA32, true, true) { name = name };
                AssetDatabase.CreateAsset(texture, path + ".asset");
            }
            if (texture.width != size * frames || texture.height != size)
                throw new InvalidOperationException("Unexpected mask dimensions for " + path);
            var pixels = new Color32[texture.width * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < texture.width; x++)
                {
                    var p = new Vector2((x % size + .5f) * 2 / size - 1, (y + .5f) * 2 / size - 1);
                    pixels[y * texture.width + x] = sample(p, x / size);
                }
            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.Apply(true, false);
            EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssetIfDirty(texture);

            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path + ".mat");
            }
            material.shader = shader;
            material.SetTexture("_MainTex", texture);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        // Distances expressed in half a sprite width. The narrow dark teal keyline
        // keeps the white glyph readable on both the glacier and the turquoise river.
        private static float Stroke(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 v = b - a;
            return (p - a - v * Clamp01(Vector2.Dot(p - a, v) / v.sqrMagnitude)).magnitude - radius;
        }

        private static float Bowl(Vector2 p)
            => new Vector2(p.x, (p.y - p.x * .33f) * 1.37f).magnitude - .235f;

        private static Color Note(Vector2 p, int frame)
        {
            bool pair = frame == 1;
            var foot = new Vector2(pair ? -.205f : -.035f, pair ? -.46f : -.39f);
            var crown = new Vector2(foot.x, pair ? .43f : .665f);
            float d = Min(Bowl(p - foot + Vector2.right * .17f), Stroke(p, foot, crown, .067f));
            if (pair)
            {
                var offset = new Vector2(.728f, .198f);
                d = Min(d, Bowl(p - foot - offset + Vector2.right * .17f));
                d = Min(d, Stroke(p, foot + offset, crown + offset, .067f));
                d = Min(d, Stroke(p, crown, crown + offset, .102f));
            }
            else
            {
                Vector2 prev = crown;
                for (int i = 1; i <= 12; i++)
                {
                    float t = i / 12f;
                    var tip = crown + new Vector2(.59f * Sin(1.86f * t), -.58f * t + .05f * Sin(PI * t * 2));
                    d = Min(d, Stroke(p, prev, tip, Lerp(.104f, .027f, t * t)));
                    prev = tip;
                }
            }
            float border = SmoothStep(1, 0, InverseLerp(.021f, .079f, d));
            float core = SmoothStep(1, 0, InverseLerp(-.018f, .018f, d));
            float bleed = Exp(-10 * Max(d, 0)) * Clamp01((1 - Max(Abs(p.x), Abs(p.y))) * 9);
            var halo = new Color(.035f, .90f, .94f, .30f) * bleed;
            return Color.Lerp(Color.Lerp(halo, new Color(.006f, .28f, .36f, .89f), border), Color.white, core);
        }

        private static Color Ripple(Vector2 p, int frame)
        {
            float r = p.magnitude;
            float d = Abs(r - .795f);
            float silk = Exp(-22 * d) * Clamp01((1 - r) * 12);
            float thin = Exp(-85 * Abs(.655f - r));
            float stripe = SmoothStep(1, 0, InverseLerp(.006f, .041f, d));
            return new Color(.09f, .83f, .76f, .22f) * (silk + .42f * thin)
                + new Color(.76f, .96f, 1, .53f) * stripe;
        }

        private static Color Spark(Vector2 p, int frame)
        {
            float cusp = Sqrt(Abs(p.x) * 1.4f) + Sqrt(Abs(p.y));
            float ray = SmoothStep(1, 0, InverseLerp(.73f, .98f, cusp));
            float glow = Exp(-6 * p.sqrMagnitude) * Clamp01((1 - p.magnitude) * 6);
            return new Color(1, .54f, .083f, .26f) * glow + Color.white * ray;
        }

        internal static void Attach(GameObject root, string key)
        {
            if (!notes || !ripple || !sparkle) throw new InvalidOperationException("Prepare chime materials before baking pads.");
            if (key == "Environment1") return;
            if (key == "EndPlatform1")
            {
                foreach (var target in root.GetComponentsInChildren<Collider>(true))
                {
                    if (!target.name.StartsWith("Pickable", StringComparison.Ordinal)) continue;
                    Transform hit = Branch(target.transform, "Chime");
                    hit.localPosition = target.transform.Find("Art").localPosition + Vector3.up * .12f;
                    Sparks(hit, 6, .24f);
                }
                return;
            }

            Transform chime = Branch(root.transform, "Chime");
            bool marker = key == "FollowMid" || key == "Hold_Light";
            if (marker)
            {
                var body = root.transform.Find(key == "FollowMid" ? "Sphere" : "Point");
                if (!body) throw new InvalidOperationException("Missing pickup marker on " + key);
                // The pearl itself is the checkpoint. A separate rising speck
                // appears as a second target on small screens.
                chime.localPosition = body.localPosition;
            }
            if (key == "MidShotItem") { Sparks(chime, 3, .1f); return; }
            Melody(chime, marker);
            if (!marker) Ring(chime);
            if (key == "Jump1" || key == "Jump2" || key == "FollowEnd")
                Sparks(Branch(root.transform, "Encore"), 5, .52f);
        }

        private static Transform Branch(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }

        private static ParticleSystem Emitter(Transform parent, string name, Material material,
            short count, float height, float lifetime, float diameter)
        {
            var node = Branch(parent, name);
            node.localPosition = Vector3.up * height;
            var system = node.gameObject.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = main.loop = false;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = 0;
            main.startSize = diameter;
            main.startColor = Color.white;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var renderer = node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var emission = system.emission;
            emission.rateOverTime = emission.rateOverDistance = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, count) });
            var shape = system.shape;
            shape.enabled = false;

            var colors = system.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.76f, 0), new GradientAlphaKey(1, .12f),
                        new GradientAlphaKey(.92f, .58f), new GradientAlphaKey(0, 1) });
            colors.color = fade;
            return system;
        }

        private static void Lift(ParticleSystem system, float radius, float speed, float rise)
        {
            var main = system.main;
            main.startSpeed = speed;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.radiusThickness = 0;
            shape.radius = radius;
            // Separate pairs flank the courier instead of overlapping its head.
            shape.arcMode = main.maxParticles > 1 ? ParticleSystemShapeMultiModeValue.BurstSpread
                : ParticleSystemShapeMultiModeValue.Random;
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = rise;
        }

        private static void Melody(Transform parent, bool pickup)
        {
            var ps = Emitter(parent, pickup ? "Grace" : "Duet", notes, (short)(pickup ? 1 : 2),
                .20f, pickup ? .38f : .52f, pickup ? .33f : .405f);
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.25f, .25f);
            main.gravityModifier = .16f;
            Lift(ps, pickup ? .28f : .43f, pickup ? .84f : 1.02f, pickup ? 1.87f : 2.19f);
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 1;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0, .999f);
            sheet.frameOverTime = 0;
        }

        private static void Ring(Transform parent)
        {
            var ps = Emitter(parent, "Ripple", ripple, 1, .055f, .30f, 2.78f);
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .43f, 1, 1), new Keyframe(.54f, .87f, .48f, .48f), new Keyframe(1, 1, 0, 0)));
        }

        private static void Sparks(Transform parent, short count, float radius)
        {
            var ps = Emitter(parent, "Sunbeads", sparkle, count, .16f, .39f, .23f);
            Lift(ps, radius, 1.28f, 1.57f);
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(.16f, .30f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.23f, .39f);
            main.gravityModifier = .46f;
        }

    }
}
