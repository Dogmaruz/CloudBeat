using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // One local, silent placement. The caller owns Back, gameplay pause and reward settlement.
    [DisallowMultipleComponent]
    public sealed class SorcererHouseAd : MonoBehaviour, IDisposable
    {
        const float Duration = 5f;
        static readonly Color Shade = new Color32(3, 15, 23, 201);
        static readonly Color Pale = new Color32(255, 238, 199, 255);
        static readonly Color Gold = new Color32(235, 182, 104, 255);

        RectTransform safeArea, content;
        TMP_FontAsset font, titleFace;
        TMP_Text timer;
        Material painting;
        Sprite corners;
        Action<bool> completed;
        RewardPlacement? reward;
        bool english, paused, unfocused, disposed;
        int previousSecond, skipFrame;
        float elapsed;
        Vector2 lastSize;

        public bool IsShowing { get; private set; }

        public static SorcererHouseAd Create(Canvas canvas, RectTransform safeArea, TMP_FontAsset font, bool english)
        {
            if (!canvas || !safeArea || !font) throw new ArgumentException("Missing house ad canvas, safe area or font.");
            // A sibling of the paused game UI keeps the close button interactive.
            var root = Box("SorcererHouseAd", canvas.transform, 0, 0, 1, 1);
            root.gameObject.SetActive(false);
            var view = root.gameObject.AddComponent<SorcererHouseAd>();
            view.safeArea = safeArea;
            view.font = font;
            view.english = english;
            return view;
        }

        public void Show(RewardPlacement? placement, Action<bool> onFinished)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SorcererHouseAd));
            if (IsShowing) throw new InvalidOperationException("The house ad is already visible.");
            if (onFinished == null) throw new ArgumentNullException(nameof(onFinished));
            if (!content) Build();
            reward = placement;
            completed = onFinished;
            elapsed = 0;
            previousSecond = -1;
            skipFrame = Time.frameCount;
            paused = unfocused = false;
            IsShowing = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Fit();
            painting.SetFloat("_Phase", 0);
            PaintTime();
        }

        public void CloseEarly() => Finish(false);

        internal void HandleBack()
        {
            // Back may have just opened the card from the results screen.
            if (Time.frameCount != skipFrame) CloseEarly();
        }

        void Finish(bool watched)
        {
            if (!IsShowing) return;
            IsShowing = false;
            var callback = completed;
            completed = null;
            if (gameObject.activeInHierarchy) gameObject.SetActive(false);
            callback?.Invoke(watched);
        }

        void OnApplicationPause(bool value) { paused = value; skipFrame = Time.frameCount; }
        void OnApplicationFocus(bool value) { unfocused = !value; skipFrame = Time.frameCount; }
        void OnDisable() => CloseEarly();

        void Update()
        {
            if (!IsShowing || paused || unfocused || Time.frameCount == skipFrame) return;
            Fit();
            elapsed += Mathf.Min(.25f, Time.unscaledDeltaTime);
            painting.SetFloat("_Phase", elapsed);
            if (elapsed >= Duration) { Finish(true); return; }
            PaintTime();
        }

        void PaintTime()
        {
            int seconds = Mathf.CeilToInt(Duration - elapsed);
            if (seconds == previousSecond) return;
            previousSecond = seconds;
            timer.text = reward switch
            {
                RewardPlacement.DoubleStars => english ? $"Double stars in {seconds}s" : $"До удвоения {seconds} с",
                RewardPlacement.Revive => english ? $"Revive in {seconds}s" : $"До возрождения {seconds} с",
                _ => english ? $"Return in {seconds}s" : $"Возврат через {seconds} с"
            };
        }

        void Fit()
        {
            content.anchorMin = safeArea.anchorMin;
            content.anchorMax = safeArea.anchorMax;
            var size = ((RectTransform)transform).rect.size;
            if (size == lastSize || size.x < 1 || size.y < 1) return;
            lastSize = size;
            // Keep both the staff light and the hood in view, even on a tall Samsung.
            float span = Mathf.Clamp(size.x / size.y * (720f / 1280f) / .795f, .32f, 1f);
            float left = Mathf.Max(0, .33f - span * .5f);
            float height = span * (1280f / 720f) * size.y / size.x;
            painting.SetVector("_Window", new Vector4(left, 0, span, height));
        }

        void Build()
        {
            var landscape = Resources.Load<Texture2D>("CloudBeat/House/Ruins");
            var shader = Resources.Load<Shader>("CloudBeat/House/Lantern");
            var source = Resources.Load<Font>("CloudBeat/House/DejaVuSerif");
            var disc = Resources.Load<Sprite>("CloudBeat/Mask");
            if (!landscape || !disc || !source || !shader || !shader.isSupported)
                throw new InvalidOperationException("Missing house ad artwork.");
            titleFace = TMP_FontAsset.CreateFontAsset(source, 96, 8,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            painting = new Material(shader);
            var art = gameObject.AddComponent<RawImage>();
            art.texture = landscape;
            art.material = painting;
            art.raycastTarget = true;
            content = Box("HouseAdSafeArea", transform, 0, 0, 1, 1);

            // The disclosure and the time share a single noninteractive caption.
            var badge = Box("Disclosure", content, .05f, 1, .05f, 1);
            badge.pivot = new Vector2(0, .5f);
            badge.anchoredPosition = new Vector2(0, -48);
            badge.sizeDelta = new Vector2(english ? 213 : 317, 43);
            const float radius = 21.5f;
            float border = disc.rect.width * .47f;
            corners = Sprite.Create(disc.texture, disc.rect, Vector2.one * .5f, 100f * border / radius,
                0, SpriteMeshType.FullRect, Vector4.one * border);
            Round(badge, Shade);
            float split = english ? .245f : .344f;
            Label("HouseAdLabel", badge, english ? "Ad" : "Реклама", 17, Gold, .036f, 0, split - .02f, 1);
            Bar("Separator", badge, new Color32(205, 231, 236, 112), split, .30f, split+.004f, .70f);
            timer = Label("HouseAdTimer", badge, "", 17, Color.white, split + .023f, 0, .96f, 1);

            // The hit area is larger than the visible circle. Both diagonals share its center.
            var close = Box("HouseAdClose", content, .95f, 1, .95f, 1);
            close.sizeDelta = Vector2.one * 76;
            close.anchoredPosition = new Vector2(-24, -48);
            var hit = close.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var face = Bar("CloseDisc", close, Shade, .18f, .18f, .82f, .82f);
            face.sprite = disc;
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(CloseEarly);
            foreach (int angle in new[] { -45, 45 })
            {
                var stroke = Bar("Cross", close, Color.white, .34f, .48f, .66f, .52f);
                stroke.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            }

            // The same serif face as the Sorcerer title menu. The rest uses Cloud Beat's Manrope.
            var title = Label("HouseAdTitle", content, english ? "SORCERER" : "ЧАРОДЕЙ", 77, Color.white,
                .05f, .315f, .95f, .417f, titleFace);
            title.characterSpacing = 3;
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(Pale, Pale, Gold, Gold);
            var subtitle = Label("HouseAdSubtitle", content, english ? "OF THE DROWNED RUINS" : "ЗАТОПЛЕННЫХ РУИН",
                30, Pale, .06f, .272f, .94f, .327f, titleFace);
            subtitle.characterSpacing = 5;
            Ornament();
            Label("HouseAdDescription", content, english ? "Descend eight floors.\nUncover the secret of the four seals."
                : "Пройди восемь этажей руин\nи раскрой тайну четырёх печатей.",
                25, new Color32(229, 239, 244, 255), .04f, .124f, .96f, .215f);
            var store = Label("Store", content, english ? "Coming soon to RuStore" : "Скоро в RuStore",
                22, new Color32(116, 225, 228, 255), .08f, .045f, .92f, .103f);
            store.characterSpacing = 2;
        }

        void Ornament()
        {
            var line = Box("SealDivider", content, .5f, .246f, .5f, .246f);
            line.sizeDelta = new Vector2(262, 20);
            var bronze = new Color32(209, 157, 85, 180);
            Bar("Left", line, bronze, 0, .47f, .403f, .53f);
            Bar("Right", line, bronze, .597f, .47f, 1, .53f);
            void Diamond(float x, float width, Color color)
            {
                var gem = Bar("Diamond", line, color, x, .5f, x, .5f).rectTransform;
                gem.sizeDelta = Vector2.one * width;
                gem.localRotation = Quaternion.Euler(0, 0, 45);
            }
            Diamond(.423f, 4, Gold);
            Diamond(.577f, 4, Gold);
            Diamond(.5f, 14, Gold);
            Diamond(.5f, 11, new Color32(9, 44, 54, 255));
            Diamond(.5f, 6, new Color32(118, 236, 238, 255));
        }

        static RectTransform Box(string name, Transform parent, float x, float y, float right, float top)
        {
            var t = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            t.SetParent(parent, false);
            t.anchorMin = new Vector2(x, y);
            t.anchorMax = new Vector2(right, top);
            t.offsetMin = t.offsetMax = Vector2.zero;
            return t;
        }

        void Round(RectTransform t, Color color)
        {
            var image = t.gameObject.AddComponent<Image>();
            image.sprite = corners;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        static Image Bar(string name, Transform parent, Color color, float x, float y, float right, float top)
        {
            var image = Box(name, parent, x, y, right, top).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        TMP_Text Label(string name, Transform parent, string text, float size, Color color,
            float x, float y, float right, float top, TMP_FontAsset face = null)
        {
            var label = Box(name, parent, x, y, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.font = face ? face : font;
            label.text = text;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = size;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseEarly();
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (corners) Destroy(corners);
            if (painting) Destroy(painting);
            if (!titleFace) return;
            foreach (var atlas in titleFace.atlasTextures)
                if (atlas) Destroy(atlas);
            if (titleFace.material) Destroy(titleFace.material);
            Destroy(titleFace);
        }
    }
}
