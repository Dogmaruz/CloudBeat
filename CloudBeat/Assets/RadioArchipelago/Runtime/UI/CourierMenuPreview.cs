using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RadioArchipelago.UI
{
    /// <summary>A self-contained preview rig. Its camera and texture live with its view.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CourierMenuPreview : MonoBehaviour
    {
        public static Vector2 LandingPadAnchor => new Vector2(.5f, .533f);
        private const float BodyHeight = 2.1f, ViewHalfHeight = 2.6f, FootViewportY = .12f, ImageWidthFraction = 1.035f;
        private CourierSelection selection;
        private UnityEngine.UI.RawImage image;
        private GameObject rig, actor;
        private Camera previewCamera;
        // Only the podium keeps fitted models. Inactive ones share the same camera and
        // render target, with no animation, lighting or rendering work while hidden.
        private sealed class FittedModel
        {
            public GameObject actor, lighting;
            public Transform left, right;
            public Vector3 leftSole, rightSole, rest;
            public float heightLimit;
            public bool owned;

            public void Show(bool visible)
            {
                actor.SetActive(visible);
                lighting.SetActive(visible);
            }

            public void Release()
            {
                Show(false);
                Destroy(actor);
                Destroy(lighting);
            }
        }

        private readonly Dictionary<CourierDefinition,FittedModel> models = new();
        private FittedModel current;
        private CourierDefinition lastSelected;
        private float nextWarmup;
        private RenderTexture texture;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool initialized;
        private bool rebuildPending;
        private RectTransform background, contactShadow;
        private Transform leftFoot, rightFoot;
        private Vector3 leftSole, rightSole;
        private bool portraitLayout;
        private CourierDefinition requested, displayed;
        private float heightLimit=.485f;
        private float previewYaw = -24;

        public RenderTexture Texture => texture;
        public Camera PreviewCamera => previewCamera;
        public float PreviewYaw => previewYaw;

        public void Initialize(CourierSelection courierSelection, RectTransform backgroundRect, RectTransform shadowRect)
            => InitializeView(courierSelection, backgroundRect, shadowRect, false);

        public void InitializePortrait(CourierSelection courierSelection)
            => InitializeView(courierSelection, null, null, true);

        public void RotatePreview(float degrees)
        {
            previewYaw = Mathf.Repeat(previewYaw + degrees + 180, 360) - 180;
            restRotation = Quaternion.Euler(0, previewYaw, 0);
        }

        private void InitializeView(CourierSelection courierSelection, RectTransform backgroundRect, RectTransform shadowRect, bool portrait)
        {
            if (initialized) throw new InvalidOperationException("The courier preview is already initialized.");
            initialized = true;
            selection = courierSelection ?? throw new ArgumentNullException(nameof(courierSelection));
            portraitLayout = portrait;
            background = portrait ? null : backgroundRect != null ? backgroundRect : throw new ArgumentNullException(nameof(backgroundRect));
            contactShadow = shadowRect;
            image = GetComponent<UnityEngine.UI.RawImage>();
            if (image == null) throw new InvalidOperationException("Courier preview requires its own RawImage.");
            rig = new GameObject("CourierPreviewRig");
            // A Canvas changes scale after layout. Its scale must not reach a world-space camera.
            SceneManager.MoveGameObjectToScene(rig, gameObject.scene);
            // World-space preview objects are isolated from gameplay by both position and layer.
            rig.transform.position = new Vector3(portrait ? 1200 : 1000, 1000, 1000);
            var cameraObject = new GameObject("CourierPreviewCamera", typeof(Camera));
            cameraObject.transform.SetParent(rig.transform, false);
            previewCamera = cameraObject.GetComponent<Camera>();
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = ViewHalfHeight;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = Color.clear;
            previewCamera.cullingMask = 1 << 12;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = true;
            previewCamera.nearClipPlane = .1f;
            previewCamera.farClipPlane = 25;
            cameraObject.transform.localPosition = new Vector3(0, ViewHalfHeight * (1 - 2 * FootViewportY), 8);
            cameraObject.transform.localRotation = Quaternion.Euler(0,180,0);
            texture = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32) {name="RadioCourierPreview", antiAliasing=2};
            // Both the home and wardrobe camera must have a valid target
            // before Unity enables the rig, even on a hidden menu page.
            texture.Create();
            previewCamera.targetTexture = texture;
            image.texture = texture;
            image.raycastTarget = portrait;
            if (portrait)
            {
                var orbit = GetComponent<CourierPreviewOrbitGesture>();
                if (orbit == null) orbit = gameObject.AddComponent<CourierPreviewOrbitGesture>();
                orbit.Initialize(this);
            }
            if (!portrait)
            {
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                image.rectTransform.pivot = new Vector2(.5f, FootViewportY);
            }
            UpdatePresentationRect();
            selection.Changed += SelectionChanged;
            SelectionChanged();
            previewCamera.enabled = isActiveAndEnabled;
            rig.SetActive(isActiveAndEnabled);
        }

        private FittedModel Fit(CourierDefinition definition)
        {
            var actor = Instantiate(definition.prefab, rig.transform, false);
            selection.ApplyTo(actor, definition);
            actor.name = "Preview_" + definition.id;
            actor.transform.localRotation = Quaternion.Euler(0,previewYaw,0);
            foreach (var node in actor.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 12;
            foreach (var source in actor.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic=true; body.detectCollisions=false; }
            var renderers = actor.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Empty preview: " + definition.id);
            var motion = actor.GetComponentInChildren<CourierMotion>();
            if (motion != null) motion.ResetMotion();
            Bounds bodyBounds = CourierVisualBounds.MeasureBody(renderers);
            actor.transform.localScale *= BodyHeight / Mathf.Max(.01f, bodyBounds.size.y);
            bodyBounds = CourierVisualBounds.MeasureBody(renderers);
            Transform footL = null, footR = null;
            foreach (var node in actor.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "foot.L") footL = node;
                else if (node.name == "foot.R") footR = node;
            }
            var feet = footL != null && footR != null ? (footL.position + footR.position) * .5f : bodyBounds.center;
            actor.transform.position += rig.transform.position - new Vector3(feet.x, bodyBounds.min.y, feet.z);
            var model = new FittedModel { actor = actor, left = footL, right = footR,
                rest = actor.transform.localPosition, owned = selection.CanEquip(definition) };

            if (footL != null && footR != null)
            {
                var leftContact = footL.position; leftContact.y = rig.transform.position.y;
                var rightContact = footR.position; rightContact.y = rig.transform.position.y;
                model.leftSole = footL.InverseTransformPoint(leftContact);
                model.rightSole = footR.InverseTransformPoint(rightContact);
            }
            if (!portraitLayout)
            {
                // Fit tall antennae and winter hats below the logotype. Recalculate
                // on outfit changes only, never by sampling a skinned mesh per frame.
                float height=CourierVisualBounds.Measure(renderers).max.y-rig.transform.position.y;
                model.heightLimit=Mathf.Min(.485f,.279f*(2*ViewHalfHeight)/Mathf.Max(BodyHeight,height));
            }
            if (portraitLayout)
            {
                Bounds full = CourierVisualBounds.Measure(renderers);
                previewCamera.orthographicSize = Mathf.Max(1.45f, Mathf.Max(full.size.y, full.size.x) * .57f);
                var cameraPosition = previewCamera.transform.localPosition;
                cameraPosition.y = full.center.y - rig.transform.position.y;
                previewCamera.transform.localPosition = cameraPosition;
            }
            model.lighting = new GameObject("Courier lighting");
            model.lighting.transform.SetParent(rig.transform, false);
            model.lighting.AddComponent<CourierLightingRig>().Initialize(selection.Lighting, actor, Vector3.forward, 1 << 12, portrait:true);
            return model;
        }

        private void Rebuild()
        {
            rebuildPending = false;
            var definition = requested ?? selection.SelectedDefinition;
            if (definition == null || !definition.prefab) return;
            if (current != null)
            {
                if (portraitLayout) current.Release();
                else current.Show(false);
            }
            if (portraitLayout || !models.TryGetValue(definition, out current))
            {
                current = Fit(definition);
                if (!portraitLayout) models.Add(definition, current);
            }
            else current.Show(true);

            actor = current.actor;
            restPosition = current.rest;
            restRotation = Quaternion.Euler(0,previewYaw,0);
            actor.transform.SetLocalPositionAndRotation(restPosition, restRotation);
            leftFoot = current.left; rightFoot = current.right;
            leftSole = current.leftSole; rightSole = current.rightSole;
            heightLimit = current.heightLimit;
            displayed = definition;
            nextWarmup = Time.unscaledTime + .12f;
        }

        // Fill the two nearest slots first, at most one fit per idle frame.
        internal void WarmNeighbour()
        {
            var entries = selection.Catalog.entries;
            if (portraitLayout || !isActiveAndEnabled || !actor || models.Count >= entries.Length ||
                Time.unscaledTime < nextWarmup) return;
            int centre = Array.IndexOf(entries, displayed);
            for (int step=1; step<entries.Length; step++)
            {
                int offset = (step % 2 == 1) ? (step+1)/2 : -step/2;
                var definition = entries[(centre + offset + entries.Length) % entries.Length];
                if (models.ContainsKey(definition)) continue;
                var model = Fit(definition);
                model.Show(false);
                models.Add(definition, model);
                nextWarmup = Time.unscaledTime + .08f;
                return;
            }
        }

        private void SelectionChanged()
        {
            var next = selection.SelectedDefinition;
            // A purchase or equipment change invalidates just this outfit, including
            // changes made while the podium is hidden behind the workshop.
            bool outfitChanged = lastSelected == next;
            lastSelected = next;
            if (models.TryGetValue(next, out var saved) &&
                (outfitChanged || saved.owned != selection.CanEquip(next)))
            {
                models.Remove(next);
                if (current == saved) { current = null; actor = null; }
                saved.Release();
            }
            RequestModel(next, outfitChanged);
        }

        internal void ShowPortrait(CourierDefinition definition)
        {
            if (!portraitLayout) RequestModel(definition, false);
        }

        private void RequestModel(CourierDefinition definition, bool refreshOutfit)
        {
            requested = definition;
            rebuildPending |= refreshOutfit || !actor || displayed != definition;
            if (isActiveAndEnabled && rebuildPending) Rebuild();
        }

        private void RestoreCamera()
        {
            if (!initialized || !previewCamera || !texture) return;
            if (!texture.IsCreated()) texture.Create();
            if (previewCamera.targetTexture != texture) previewCamera.targetTexture = texture;
            if (image.texture != texture) image.texture = texture;
            previewCamera.enabled = true;
        }

        private void Update()
        {
            if (actor == null) return;
            float t=Time.unscaledTime;
            actor.transform.localPosition = restPosition;
            actor.transform.localRotation = restRotation * CourierMotion.MenuSway(t);
        }

        private void LateUpdate()
        {
            // Keep one foot on the landing pad while the existing idle pose shifts weight.
            // Two bone transforms replace any need to bake geometry in a gameplay frame.
            if (actor != null && leftFoot != null && rightFoot != null)
            {
                float lowest = Mathf.Min(leftFoot.TransformPoint(leftSole).y, rightFoot.TransformPoint(rightSole).y);
                var position = actor.transform.position;
                position.y += rig.transform.position.y - lowest;
                actor.transform.position = position;
            }
            UpdatePresentationRect();
        }

        private void UpdatePresentationRect()
        {
            if (background == null || image == null) return;
            var rect = background.rect;
            var anchor = LandingPadAnchor;
            var support = background.TransformPoint(new Vector3(Mathf.Lerp(rect.xMin, rect.xMax, anchor.x), Mathf.Lerp(rect.yMin, rect.yMax, anchor.y), 0));
            float size = Mathf.Min(rect.width * ImageWidthFraction, rect.height * heightLimit);
            var dimensions = new Vector2(size, size);
            if (image.rectTransform.sizeDelta != dimensions) image.rectTransform.sizeDelta = dimensions;
            if (image.rectTransform.position != support) image.rectTransform.position = support;
            if (contactShadow != null)
            {
                var shadowSize = new Vector2(rect.width * .125f, rect.width * .023f);
                if (contactShadow.position != support) contactShadow.position = support;
                if (contactShadow.sizeDelta != shadowSize) contactShadow.sizeDelta = shadowSize;
            }
        }

        private void OnEnable()
        {
            if(rig != null) rig.SetActive(true);
            if(!initialized) return;
            RestoreCamera();
            RequestModel(requested ?? selection.SelectedDefinition, false);
        }
        private void OnApplicationFocus(bool focused) { if(focused && isActiveAndEnabled) RestoreCamera(); }
        private void OnDisable()
        {
            if(rig != null) rig.SetActive(false);
            if(previewCamera != null) previewCamera.enabled=false;
        }
        private void OnDestroy()
        {
            if(selection != null) selection.Changed -= SelectionChanged;
            if(previewCamera != null) previewCamera.targetTexture=null;
            if(texture != null) { texture.Release(); Destroy(texture); }
            if(rig != null) Destroy(rig);
        }
    }
}
