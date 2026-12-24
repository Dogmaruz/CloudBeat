using System;
#if UNITY_EDITOR
using CloudBeat.Game;
using RhythmGame.Services;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#endif

namespace RadioArchipelago.UI
{
    public enum RewardPlacement { DailyStars, DoubleStars, Revive }

    public interface IRadioAds : IDisposable
    {
        bool IsShowing { get; }
        bool SupportsBanner { get; }
        bool SupportsReward(RewardPlacement placement);
        bool IsRewardReady(RewardPlacement placement);
        // A rejected request never invokes the callback. Once accepted, finish on the
        // main thread after closing, with true only for a confirmed reward.
        bool TryShowRewarded(RewardPlacement placement, Action<bool> finished);
        bool TryShowInterstitial(Action finished);
        void SetBannerVisible(bool visible);
    }

    internal sealed class NoRadioAds : IRadioAds
    {
        public static readonly NoRadioAds Instance = new();
        public bool IsShowing => false;
        public bool SupportsBanner => false;
        public bool SupportsReward(RewardPlacement placement) => false;
        public bool IsRewardReady(RewardPlacement placement) => false;
        public bool TryShowRewarded(RewardPlacement placement, Action<bool> finished) => false;
        public bool TryShowInterstitial(Action finished) => false;
        public void SetBannerVisible(bool visible) { }
        public void Dispose() { }
    }

#if UNITY_EDITOR
    /// <summary>Local-only preview. No SDK, external navigation, ad IDs or network requests.</summary>
    [DisallowMultipleComponent]
    public sealed class RadioAdOverlay : MonoBehaviour, IRadioAds
    {
        public const string SessionKey = "CloudBeat.QA.SimulateAds";
        public const int Duration = 5, SkipAfter = 2, InterstitialCooldown = 31;
        private static readonly Color Ink = new Color32(32,44,86,255);
        private static readonly Color Cream = new Color32(255,249,235,255);
        private static readonly Color Mint = new Color32(137,237,212,255);
        private static readonly Color Sun = new Color32(255,208,85,255);

        private IslandRun game;
        private RectTransform safeArea, adSafe, progress;
        private CanvasGroup behind;
        private Image screen, banner, badge, fill;
        private TMP_Text format, caption, status, completeText, skipText;
        private Button complete, skip;
        private Sprite star, record;
        private TMP_FontAsset font;
        private RadioArtAssets art;
        private Action<bool> callback;
        private bool rewarded, disposed, wantsBanner, suspended, previousAudioPause, previousInput, previousRaycasts;
        private float previousScale, elapsed;
        private int previousSecond = -1;
        private double nextInterstitial;
        public bool IsShowing { get; private set; }

        public static RadioAdOverlay Create(Canvas canvas, RectTransform safeArea, TMP_FontAsset displayFace,
            RadioArtAssets art, IGameResources resources, IslandRun game)
        {
            var root = Rect("RadioAds",canvas.transform,0,0,1,1);
            var ads = root.gameObject.AddComponent<RadioAdOverlay>();
            ads.game = game;
            ads.font = displayFace;
            ads.art = art;
            ads.safeArea = safeArea;
            if (!safeArea.TryGetComponent(out ads.behind))
                ads.behind = safeArea.gameObject.AddComponent<CanvasGroup>();
            ads.star = resources.Load<Sprite>("CloudBeat/Star");
            ads.record = resources.Load<Sprite>("CloudBeat/Record");
            ads.Build();
            return ads;
        }

        public void SetBannerVisible(bool visible)
        {
            wantsBanner = visible;
            if (!banner) return;
            bool show = visible && !IsShowing && !disposed && game && game.Phase != RunPhase.Playing;
            if (show) banner.transform.SetAsLastSibling();
            banner.gameObject.SetActive(show);
        }

        public bool SupportsBanner => true;
        public bool SupportsReward(RewardPlacement placement) => true;
        public bool IsRewardReady(RewardPlacement placement) => Ready;

        public bool TryShowRewarded(RewardPlacement placement, Action<bool> finished)
        {
            if (finished == null || !IsRewardReady(placement)) return false;
            string reward = placement switch
            {
                RewardPlacement.DailyStars => "Ежедневный подарок · +" + PlayerJourney.ShopGift + " звёзд",
                RewardPlacement.DoubleStars => "Ещё " + game.CurrentReceipt?.collectedCoins + " звёзд за этот забег",
                RewardPlacement.Revive => "Продолжить с последней плитки",
                _ => null
            };
            if (reward == null) return false;
            Show(true,reward,finished);
            return true;
        }

        public bool TryShowInterstitial(Action finished)
        {
            if (!Ready || Time.realtimeSinceStartupAsDouble < nextInterstitial ||
                game.Phase is not (RunPhase.Dead or RunPhase.Results or RunPhase.Paused)) return false;
            Show(false,"Переход между уровнями",_ => finished?.Invoke());
            return true;
        }

        private bool Ready => !disposed && isActiveAndEnabled && !IsShowing && game &&
            game.Phase != RunPhase.Playing && screen && safeArea;

        private void Show(bool withReward, string message, Action<bool> done)
        {
            rewarded = withReward;
            callback = done;
            elapsed = 0;
            previousSecond = -1;
            IsShowing = true;
            if (!rewarded) nextInterstitial = Time.realtimeSinceStartupAsDouble + InterstitialCooldown;
            previousScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            previousInput = behind.interactable;
            previousRaycasts = behind.blocksRaycasts;
            game.SetAdPause(true);
            Time.timeScale = 0;
            AudioListener.pause = true;
            behind.interactable = behind.blocksRaycasts = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            transform.SetAsLastSibling();
            SetBannerVisible(wantsBanner);
            screen.color = rewarded ? new Color32(61,42,110,255) : new Color32(14,79,107,255);
            badge.sprite = rewarded ? star : record;
            fill.color = rewarded ? Sun : Mint;
            format.text = rewarded ? "Реклама за награду" : "Межуровневая реклама";
            caption.text = message;
            complete.gameObject.SetActive(rewarded);
            // In the interstitial the skip control occupies the main action slot.
            var skipRect = (RectTransform)skip.transform;
            skipRect.anchorMin = rewarded ? new Vector2(.11f,.039f) : new Vector2(.155f,.207f);
            skipRect.anchorMax = rewarded ? new Vector2(.89f,.130f) : new Vector2(.845f,.310f);
            skip.image.color = rewarded ? new Color(1,1,1,.13f) : Mint;
            skipText.color = rewarded ? Color.white : Ink;
            screen.gameObject.SetActive(true);
            Refresh();
        }

        private void Update()
        {
            if (!IsShowing || suspended) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime,.25f);
            if (!rewarded && elapsed >= Duration) { Close(false); return; }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true && (rewarded || elapsed >= SkipAfter))
            { Close(false); return; }
            Refresh();
        }

        private void Refresh()
        {
            adSafe.anchorMin = safeArea.anchorMin;
            adSafe.anchorMax = safeArea.anchorMax;
            float t = Mathf.Clamp01(elapsed / Duration);
            progress.anchorMax = new Vector2(t,1);
            badge.rectTransform.localRotation = Quaternion.Euler(0,0,rewarded ? 7*Mathf.Sin(5*elapsed) : -65*elapsed);
            int seconds = Mathf.CeilToInt(Duration - Mathf.Min(elapsed,Duration));
            if (previousSecond == seconds) return;
            previousSecond = seconds;
            complete.interactable = rewarded && elapsed >= Duration;
            skip.interactable = rewarded || elapsed >= SkipAfter;
            status.text = rewarded ? seconds > 0 ? $"До награды {seconds} с" : "Просмотр завершён"
                : $"Продолжим через {seconds} с";
            completeText.text = complete.interactable ? "ПОЛУЧИТЬ НАГРАДУ" : "ИДЁТ ПРОСМОТР";
            skipText.text = rewarded ? "Закрыть без награды" : skip.interactable ? "Пропустить" :
                $"Пропустить через {Mathf.CeilToInt(SkipAfter-elapsed)} с";
        }

        private void Close(bool earned, bool notify = true)
        {
            if (!IsShowing || earned && (!rewarded || elapsed < Duration)) return;
            var finished = callback;
            callback = null;
            IsShowing = false;
            // A voluntary viewing should not be followed by a forced break.
            if (rewarded) nextInterstitial = Time.realtimeSinceStartupAsDouble + InterstitialCooldown;
            if (screen) screen.gameObject.SetActive(false);
            if (behind)
            {
                behind.interactable = previousInput;
                behind.blocksRaycasts = previousRaycasts;
            }
            Time.timeScale = previousScale;
            AudioListener.pause = previousAudioPause;
            if (game) game.SetAdPause(false);
            SetBannerVisible(wantsBanner);
            if (notify) finished?.Invoke(earned);
        }

        private void OnApplicationPause(bool paused) => suspended = paused;
        private void OnDisable() => Close(false,false);
        private void OnDestroy()
        {
            if (!disposed && banner) Destroy(banner.gameObject);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Close(false,false);
            if (banner) Destroy(banner.gameObject);
            if (this) Destroy(gameObject);
        }

        private void Build()
        {
            banner = Panel("AdBanner",safeArea,.045f,.020f,.955f,.102f,Ink,true);
            Icon("BannerRecord",banner.transform,.035f,.12f,.165f,.88f,record);
            Text("Mark",banner.transform,"S-реклама",.175f,.13f,.486f,.87f,23,Mint);
            Text("Format",banner.transform,"Баннер · заглушка",.50f,.13f,.963f,.87f,19,Cream);
            banner.gameObject.SetActive(false);

            screen = Panel("AdOverlay",transform,0,0,1,1,Ink);
            screen.raycastTarget = true;
            adSafe = Rect("AdSafeArea",screen.transform,0,0,1,1);
            Text("Mark",adSafe,"S-реклама",.06f,.868f,.94f,.953f,42,Cream);
            Text("Stub",adSafe,"ЗАГЛУШКА",.1f,.821f,.9f,.867f,19,Mint);
            var card = Panel("AdCard",adSafe,.068f,.166f,.932f,.704f,Cream,true).transform;
            badge = Icon("Badge",card,.22f,.833f,.78f,1.187f,star);
            format = Text("AdFormat",card,"",.05f,.705f,.95f,.816f,30,Ink);
            caption = Text("AdCaption",card,"",.07f,.503f,.93f,.706f,26,new Color32(4,111,102,255));
            var track = Panel("Track",card,.09f,.425f,.91f,.456f,new Color32(222,221,219,255),true);
            fill = Panel("Progress",track.transform,0,0,0,1,Mint,true);
            progress = fill.rectTransform;
            status = Text("AdStatus",card,"",.08f,.303f,.92f,.418f,21,Ink);
            complete = Control("AdComplete",card,.10f,.076f,.90f,.268f,Sun,Ink,out completeText);
            complete.onClick.AddListener(()=>Close(true));
            skip = Control("AdSkip",adSafe,.11f,.039f,.89f,.130f,new Color(1,1,1,.13f),Color.white,out skipText);
            skip.onClick.AddListener(()=>{if(rewarded || elapsed>=SkipAfter) Close(false);});
            screen.gameObject.SetActive(false);
        }

        private static RectTransform Rect(string name,Transform parent,float x,float y,float right,float top)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchorMin = new Vector2(x,y); rect.anchorMax = new Vector2(right,top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Image Panel(string name,Transform parent,float x,float y,float right,float top,Color color,bool rounded=false)
        {
            var image = Rect(name,parent,x,y,right,top).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            if (rounded && art.roundedPanel) { image.sprite=art.roundedPanel; image.type=Image.Type.Sliced; }
            return image;
        }

        private Image Icon(string name,Transform parent,float x,float y,float right,float top,Sprite sprite)
        {
            var icon = Panel(name,parent,x,y,right,top,Color.white);
            icon.preserveAspect = true;
            icon.sprite = sprite;
            return icon;
        }

        private TMP_Text Text(string name,Transform parent,string value,float x,float y,float right,float top,float size,Color color)
        {
            var label = Rect(name,parent,x,y,right,top).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=font; label.color=color; label.text=value; label.raycastTarget=false; label.richText=false;
            label.alignment=TextAlignmentOptions.Center; label.enableAutoSizing=true;
            label.fontSizeMin=12; label.fontSizeMax=size; label.fontSize=size;
            label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }

        private Button Control(string name,Transform parent,float x,float y,float right,float top,
            Color background,Color foreground,out TMP_Text label)
        {
            var surface = CloudButtonFace.Add(Rect(name,parent,x,y,right,top), background);
            surface.raycastTarget=true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic=surface;
            button.navigation=new Navigation {mode=Navigation.Mode.None};
            label=Text("Label",surface.transform,"",.035f,.05f,.965f,.95f,24,foreground);
            return button;
        }
    }
#endif
}
