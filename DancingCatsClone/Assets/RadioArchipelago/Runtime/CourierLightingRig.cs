using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RadioArchipelago.World;

namespace RadioArchipelago
{
    /// <summary>Per-courier diffuse light, three studio lights and a shared static reflection map.</summary>
    [DisallowMultipleComponent]
    public sealed class CourierLightingRig : MonoBehaviour
    {
        public const uint RenderingLayer = 1u << 7;
        private const float PortraitLampScale = .07f;
        private bool initialized;
        private CourierLightingProfile studio;
        private Light key, fill, rim;
        private ReflectionProbe probe;
        private float heightAtUnitScale;
        private bool portrait;
        private Renderer[] parts;
        private bool[] packParts;
        private float lightHeight;
        private SphericalHarmonicsL2 baseDiffuse;
        private readonly SphericalHarmonicsL2[] bodyLight = new SphericalHarmonicsL2[1];
        private readonly SphericalHarmonicsL2[] packLight = new SphericalHarmonicsL2[1];
        private MaterialPropertyBlock block;
        private Vector3 previousDirection;
        private Material packFinish;

        public void Initialize(CourierLightingProfile profile, GameObject subject, Vector3 frontDirection, int cullingMask,
            bool portrait = false)
        {
            if (initialized) throw new InvalidOperationException("Courier lighting is already initialized.");
            if (profile == null || profile.reflections == null || subject == null)
                throw new ArgumentException("Courier lighting requires its profile, studio reflections and model.");
            initialized = true;
            this.portrait = portrait;
            var renderers = subject.GetComponentsInChildren<Renderer>(true);
            var body = CourierVisualBounds.MeasureBody(renderers);
            float height = Mathf.Max(.1f, body.size.y);
            transform.position = new Vector3(body.center.x, body.min.y, body.center.z);
            frontDirection.y = 0;
            transform.rotation = Quaternion.LookRotation(frontDirection.sqrMagnitude > .001f ? frontDirection.normalized : Vector3.forward);
            studio = profile;
            heightAtUnitScale = height / Mathf.Max(.001f, subject.transform.localScale.y);
            key = AddLight("Warm key", profile.keyColor, cullingMask);
            fill = AddLight("Sky fill", profile.fillColor, cullingMask);
            rim = AddLight("Soft rim", profile.rimColor, cullingMask);

            var node = new GameObject("Studio reflections", typeof(ReflectionProbe));
            node.transform.SetParent(transform, false);
            probe = node.GetComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.customBakedTexture = profile.reflections;
            SetPresentation(subject.transform.localScale.y, null);
            probe.importance = 100;
            probe.boxProjection = false;
            BindLighting(renderers, subject);
        }

        private void BindLighting(Renderer[] renderers, GameObject subject)
        {
            // Replace the island's ambient probe on the model only. The broad
            // fill is evaluated by URP Lit even without additional pixel lights.
            // The preview camera sits on +Z. In play, sky fill stays above the
            // courier through turns and the original sun still casts shadows.
            var diffuse = new SphericalHarmonicsL2();
            diffuse.AddAmbientLight(portrait ? new Color(.29f, .33f, .41f) : new Color(.40f, .42f, .46f));
            if (portrait)
            {
                // Match the high side light in the selection icons. The main
                // shape and highlights must read even on the mobile light budget.
                diffuse.AddDirectionalLight(new Vector3(-.67f,.48f,.57f).normalized, Color.white, .74f);
                diffuse.AddDirectionalLight(new Vector3(.65f,.2f,.74f).normalized, studio.fillColor, .11f);
            }
            else
                diffuse.AddDirectionalLight(Vector3.up, studio.fillColor, .20f);
            baseDiffuse = diffuse;
            var wardrobe = subject.GetComponent<CourierWardrobeRig>();
            var pack = wardrobe ? wardrobe.Equipped(CourierEquipmentKind.Backpack) : null;
            var straps = wardrobe ? wardrobe.BodyHarness : null;
            parts = renderers;
            packParts = new bool[parts.Length];
            block = new MaterialPropertyBlock();
            // The body, straps and wings keep their original finish. Only
            // the backpack's case and moving parts share a coated material.
            Material packSource = null;
            var coating = !portrait && pack ? Resources.Load<Shader>("CloudBeat/BackpackFinish") : null;
            for (int i = 0; i < parts.Length; ++i)
            {
                var renderer = parts[i];
                renderer.renderingLayerMask = portrait ? RenderingLayer : renderer.renderingLayerMask | RenderingLayer;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                renderer.probeAnchor = transform;
                if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
                renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
                bool onPack = pack && renderer.transform.IsChildOf(pack.transform);
                packParts[i] = onPack ||
                    (straps && renderer.transform.IsChildOf(straps.transform));
                if (!onPack || !coating || !coating.isSupported) continue;
                var source = renderer.sharedMaterial;
                if (!source || !source.IsKeywordEnabled("_METALLICSPECGLOSSMAP") ||
                    !source.IsKeywordEnabled("_NORMALMAP")) continue;
                if (!packFinish)
                {
                    packSource = source;
                    packFinish = new Material(coating) { name = source.name + " (local highlights)", hideFlags = HideFlags.DontSave };
                    packFinish.CopyPropertiesFromMaterial(source);
                }
                if (source == packSource) renderer.sharedMaterial = packFinish;
            }
            ApplyDiffuse(baseDiffuse, baseDiffuse);
        }

        private void OnDestroy()
        {
            if (packFinish) Destroy(packFinish);
        }

        private void ApplyDiffuse(SphericalHarmonicsL2 body, SphericalHarmonicsL2 pack)
        {
            bodyLight[0] = body;
            packLight[0] = pack;
            for (int i = 0; i < parts.Length; ++i)
            {
                var renderer = parts[i];
                if (!renderer || !(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
                renderer.GetPropertyBlock(block);
                block.CopySHCoefficientArraysFrom(packParts[i] ? packLight : bodyLight);
                renderer.SetPropertyBlock(block);
            }
        }

        // A broad softbox on the viewer's side follows the actual camera, even
        // when the body spins in flight. Its diffuse light exists on these
        // renderers only, without an extra scene light or a shadow map.
        internal void AimAtViewer(Transform cameraTransform)
        {
            if (portrait || !initialized) return;
            var centre = transform.position + Vector3.up * lightHeight;
            var toCamera = (cameraTransform.position - centre).normalized;
            var direction = (toCamera - .32f * cameraTransform.right + .08f * cameraTransform.up).normalized;
            // Avoid re-uploading the probes for sub-degree camera movement.
            if (Vector3.Dot(previousDirection,direction) > .9994f) return;
            previousDirection = direction;
            var body = baseDiffuse;
            var pack = baseDiffuse;
            body.AddDirectionalLight(direction, studio.keyColor, .29f);
            pack.AddDirectionalLight(direction, studio.keyColor, .76f);
            ApplyDiffuse(body, pack);
        }

        // The first actor is created before a song is selected. Refit the
        // lights when it changes scale and let outdoor light supply the key.
        public void SetPresentation(float subjectScale, IslandFinishTheme? island)
        {
            float height = Mathf.Max(.1f, subjectScale * heightAtUnitScale);
            lightHeight = height * .58f;
            float scale = height / Mathf.Max(.1f, studio.referenceHeight);
            float power = scale * scale;
            // The portrait already has a soft key. Reserve the point lights for highlights.
            if (portrait) power *= PortraitLampScale;
            bool outside = island.HasValue;
            bool moon = island == IslandFinishTheme.MoonCrystalGarden;
            Place(key, studio.keyPosition, height, 3.8f, studio.keyIntensity * power * (outside ? moon ? .42f : .27f : 1f));
            Place(fill, studio.fillPosition, height, 3.8f, studio.fillIntensity * power * (outside ? moon ? .56f : .40f : 1f));
            Place(rim, studio.rimPosition, height, 3.4f, studio.rimIntensity * power * (outside ? moon ? .33f : .20f : 1f));
            probe.intensity = studio.reflectionIntensity * (outside ? .66f : 1f);
            probe.size = Vector3.one * height * 5;
            probe.center = Vector3.up * height * .75f;
            probe.blendDistance = height * .15f;
        }

        private static void Place(Light light, Vector3 position, float height, float range, float intensity)
        {
            light.transform.localPosition = position * height;
            light.range = range * height;
            light.intensity = intensity;
        }

        private Light AddLight(string name, Color color, int mask)
        {
            var node = new GameObject(name, typeof(Light));
            node.transform.SetParent(transform, false);
            var light = node.GetComponent<Light>();
            light.type = LightType.Point; light.color = color;
            light.shadows = LightShadows.None; light.cullingMask = mask;
            light.GetUniversalAdditionalLightData().renderingLayers = RenderingLayer;
            return light;
        }
    }
}
