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
        static readonly Color Ink = new Color32(11, 28, 52, 255);
        static readonly Color Gold = new Color32(255, 216, 139, 255);
        static readonly Color Aqua = new Color32(97, 234, 232, 255);
        static readonly Color Frost = new Color32(217, 234, 255, 255);

        RectTransform safeArea, content, fill;
        TMP_FontAsset font;
        TMP_Text timer;
        RawImage art;
        Sprite corners;
        Action<bool> completed;
        bool english, rewarded, paused, unfocused, disposed;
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

        public void Show(bool rewarded, Action<bool> onFinished)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SorcererHouseAd));
            if (IsShowing) throw new InvalidOperationException("The house ad is already visible.");
            if (onFinished == null) throw new ArgumentNullException(nameof(onFinished));
            if (!content) Build();
            this.rewarded = rewarded;
            completed = onFinished;
            elapsed = 0;
            previousSecond = -1;
            skipFrame = Time.frameCount;
            paused = unfocused = false;
            IsShowing = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Fit();
            PaintTime();
        }

        public void CloseEarly() => Finish(false);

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
            if (elapsed >= Duration) { Finish(true); return; }
            PaintTime();
        }

        void PaintTime()
        {
            fill.anchorMax = new Vector2(1f - elapsed / Duration, 1);
            int seconds = Mathf.CeilToInt(Duration - elapsed);
            if (seconds == previousSecond) return;
            previousSecond = seconds;
            timer.text = english
                ? (rewarded ? $"Revive in {seconds}s" : $"Continuing in {seconds}s")
                : (rewarded ? $"До возрождения {seconds} с" : $"Продолжим через {seconds} с");
        }

        void Fit()
        {
            if (content.anchorMin != safeArea.anchorMin) content.anchorMin = safeArea.anchorMin;
            if (content.anchorMax != safeArea.anchorMax) content.anchorMax = safeArea.anchorMax;
            var size = art.rectTransform.rect.size;
            if (size == lastSize || size.x < 1 || size.y < 1) return;
            lastSize = size;
            // Keep the hero on the bank in frame without stretching the landscape.
            float ratio = size.x * art.texture.height / (size.y * art.texture.width);
            float width = Mathf.Min(1, ratio), height = Mathf.Min(1, 1 / ratio);
            art.uvRect = new Rect(Mathf.Clamp(.65f - width * .5f, 0, 1 - width), (1 - height) * .5f, width, height);
        }

        void Build()
        {
            var landscape = Resources.Load<Texture2D>("CloudBeat/House/Ruins");
            var seal = Resources.Load<Texture2D>("CloudBeat/House/AzureSeal");
            var disc = Resources.Load<Sprite>("CloudBeat/Mask");
            if (!landscape || !seal || !disc) throw new InvalidOperationException("Missing house ad artwork.");
            var shade = gameObject.AddComponent<Image>();
            shade.color = new Color32(6, 16, 33, 255);
            shade.raycastTarget = true;
            content = Box("HouseAdSafeArea", transform, 0, 0, 1, 1);

            var badge = Box("Disclosure", content, .052f, .904f, english ? .236f : .355f, .966f);
            CloudButtonFace.Add(badge, Gold);
            Label("HouseAdLabel", badge, english ? "Ad" : "Реклама", 25, Ink, .055f, .04f, .945f, 1);

            var close = Box("HouseAdClose", content, .574f, .891f, .948f, .98f);
            var face = CloudButtonFace.Add(close, Frost);
            face.raycastTarget = true;
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(CloseEarly);
            Label("CloseLabel", close, english ? "Close" : "Закрыть", 25, Ink, .075f, .04f, .70f, 1);
            var cross = Box("Cross", close, .684f, .19f, .94f, .84f).gameObject.AddComponent<RadioGlyph>();
            cross.shape = RadioGlyph.Symbol.Close;
            cross.color = Ink;
            cross.raycastTarget = false;

            // Slice the existing round UI mask into small fixed-radius corners.
            float border = disc.rect.width * .47f;
            corners = Sprite.Create(disc.texture, disc.rect, Vector2.one * .5f, 100f * border / 32f,
                0, SpriteMeshType.FullRect, Vector4.one * border);
            var frame = Box("HouseAdFrame", content, .05f, .061f, .95f, .865f);
            Round(frame, new Color32(65, 106, 137, 255));
            var card = Box("HouseAdCard", frame, 0, 0, 1, 1);
            card.offsetMin = Vector2.one * 2;
            card.offsetMax = -card.offsetMin;
            Round(card, Ink);
            card.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            art = Picture("HouseAdArt", card, landscape, 0, .487f, 1, 1);
            Bar("GoldLine", card, Gold, 0, .484f, 1, .487f);

            var slot = Box("SealSlot", card, .373f, .408f, .627f, .568f);
            var emblem = Box("Medallion", slot, 0, 0, 1, 1);
            var fit = emblem.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1;
            var rim = Bar("Rim", emblem, Gold, 0, 0, 1, 1);
            rim.sprite = disc;
            var cut = Bar("Crop", emblem, Color.white, .026f, .026f, .974f, .974f);
            cut.sprite = disc;
            cut.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Picture("HouseAdSeal", cut.transform, seal, 0, 0, 1, 1);

            Label("HouseAdTitle", card, english ? "Sorcerer" : "Чародей", 49, Gold, .05f, .311f, .95f, .409f);
            Label("HouseAdSubtitle", card, english ? "of the Drowned Ruins" : "затопленных руин",
                34, Color.white, .04f, .253f, .96f, .329f);
            Label("HouseAdDescription", card, english ? "Explore the flooded ruins\nand unlock four seals."
                : "Исследуй древние руины\nи раскрой четыре печати.", 25, Frost, .04f, .139f, .96f, .244f);
            timer = Label("HouseAdTimer", card, "", 24, Aqua, .05f, .059f, .95f, .137f);
            var track = Box("CountdownTrack", card, .105f, .04f, .895f, .053f);
            CloudButtonFace.Add(track, new Color32(43, 74, 102, 255));
            fill = Box("HouseAdProgress", track, 0, 0, 1, 1);
            CloudButtonFace.Add(fill, Aqua);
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

        static RawImage Picture(string name, Transform parent, Texture2D texture, float x, float y, float right, float top)
        {
            var image = Box(name, parent, x, y, right, top).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        TMP_Text Label(string name, Transform parent, string text, float size, Color color,
            float x, float y, float right, float top)
        {
            var label = Box(name, parent, x, y, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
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
        }
    }
}
