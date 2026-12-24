using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private Slider musicSlider, soundsSlider;
        private TMP_Text musicPercent, soundsPercent;
        private bool mixPending;
        private float nextMixCommit;
        private GameObject profileNotice;

        private void BuildLocalizedSettings()
        {
            var root=CreateScreen("Settings",L("Настройки","Settings"),null).transform;
            CloseButton("Settings",root);
            BuildLanguageSwitch(root);
            soundValue=SettingButton(root,"SoundToggle",L("Весь звук","Sound"),.702f,()=>ChangeSetting(0));
            musicSlider=BuildChannel(root,"MusicVolume",L("Музыка","Music"),.561f,out musicPercent);
            soundsSlider=BuildChannel(root,"EffectVolume",L("Звуки игры","Sound effects"),.420f,out soundsPercent);
            vibrationValue=SettingButton(root,"VibrationToggle",L("Вибрация","Vibration"),.300f,()=>ChangeSetting(1));
            effectsValue=SettingButton(root,"EffectsToggle",L("Эффекты","Visual effects"),.180f,()=>ChangeSetting(2));
            BuildSettingsFooter(root);
        }

        private void BuildSettingsFooter(Transform root)
        {
            var guide=Button("HowToPlayButton",root,L("Как играть","How to play"),21,BerryInk,new Vector2(.068f,.061f),
                new Vector2(.487f,.157f),Splash,RepeatGuide);
            var about=Button("AboutButton",root,L("Об игре","About"),21,BerryInk,new Vector2(.513f,.061f),
                new Vector2(.932f,.157f),Paper,OpenAbout);
            LabelInButton(guide).font=LabelInButton(about).font=displayFace;
            Display("OfflineNote",root,L("Прогресс хранится на этом устройстве","Progress is saved on this device"),
                15,Dusk,.04f,.003f,.96f,.053f);
        }

        private Slider BuildChannel(Transform root,string key,string title,float y,out TMP_Text readout)
        {
            var band=Rect(key+"Panel",root,new Vector2(.068f,y),new Vector2(.932f,y+.125f));
            Lift(CloudButtonFace.Add(band,Paper,CloudButtonFace.Shape.Row),3);
            Display("Title",band,title,22,BerryInk,.057f,.44f,.72f,.955f,TextAlignmentOptions.MidlineLeft);
            readout=Display("Percent",band,"",20,SeaGreen,.72f,.44f,.938f,.955f,TextAlignmentOptions.MidlineRight);
            var hit=Panel(key,band,new Vector2(.028f,.018f),new Vector2(.972f,.61f),Color.clear);
            hit.raycastTarget=true;
            var slider=hit.gameObject.AddComponent<Slider>();
            slider.navigation=new Navigation {mode=Navigation.Mode.None};
            slider.transition=Selectable.Transition.None;
            slider.maxValue=100;
            slider.wholeNumbers=true;
            var rail=Rect("Track",hit.transform,new Vector2(.059f,.37f),new Vector2(.941f,.63f));
            CloudButtonFace.Add(rail,new Color32(206,220,224,255));
            var fill=CloudButtonFace.Add(Rect("Level",rail,Vector2.zero,Vector2.one),Mint);
            var travel=Rect("ThumbPath",hit.transform,new Vector2(.059f,0),new Vector2(.941f,1));
            var handle=CloudSprite("Knob",travel,"Mask",0,.14f,0,.86f);
            handle.rectTransform.sizeDelta=new Vector2(49,0);
            handle.color=SeaGreen;
            Lift(handle,2);
            CloudSprite("Pearl",handle.transform,"Mask",.092f,.092f,.908f,.908f);
            slider.fillRect=fill.rectTransform;
            slider.handleRect=handle.rectTransform;
            slider.onValueChanged.AddListener(_=>PreviewChannels());
            return slider;
        }

        private void RefreshMix()
        {
            var s=profile.State.settings;
            if(!mixPending)
            {
                musicSlider.SetValueWithoutNotify(Mathf.RoundToInt(s.musicVolume*100));
                soundsSlider.SetValueWithoutNotify(Mathf.RoundToInt(s.effectsVolume*100));
            }
            musicSlider.interactable=soundsSlider.interactable=s.sound;
            foreach(var channel in new[] { musicSlider,soundsSlider })
                channel.fillRect.GetComponent<Image>().color=s.sound?Mint:Muted;
            musicPercent.color=soundsPercent.color=s.sound?SeaGreen:Muted;
            ShowLevels();
        }

        private void ShowLevels()
        {
            musicPercent.text=musicSlider.value.ToString("0")+"%";
            soundsPercent.text=soundsSlider.value.ToString("0")+"%";
        }

        private void PreviewChannels()
        {
            if(!initialized || modal!="Settings") return;
            mixPending=true;
            nextMixCommit=Time.unscaledTime+.26f;
            game.PreviewMix(musicSlider.value*.01f,soundsSlider.value*.01f);
            ShowLevels();
        }

        // Keep dragging responsive without serialising the profile on every pixel.
        private void CommitMix(bool sample=true)
        {
            if(!mixPending || !initialized) return;
            mixPending=false;
            var s=profile.State.settings;
            bool changed=Mathf.RoundToInt(s.effectsVolume*100)!=(int)soundsSlider.value;
            profile.SetMix(musicSlider.value*.01f,soundsSlider.value*.01f);
            if(sample && changed && !ads.IsShowing) game.PreviewPickup();
        }

        private void OnApplicationPause(bool paused)
        {
            if(paused) CommitMix(false);
            else nextGiftCheck=0;
        }

        private void OnApplicationFocus(bool focused)
        {
            if(!focused) CommitMix(false);
            else nextGiftCheck=0;
        }

        private void ShowProfileNotice()
        {
            if(!profile.RecoveredFromCorruptSave && !profile.IsTemporarySession) return;
            profileNotice=Rect("ProfileNotice",safeArea,Vector2.zero,Vector2.one).gameObject;
            Panel("Shade",profileNotice.transform,Vector2.zero,Vector2.one,new Color32(22,31,66,169)).raycastTarget=true;
            var card=CloudButtonFace.Add(Rect("Notice",profileNotice.transform,new Vector2(.065f,.323f),
                new Vector2(.935f,.677f)),Paper,CloudButtonFace.Shape.Tab);
            Display("Heading",card.transform,L("Сохранение","Saved game"),32,BerryInk,.08f,.75f,.92f,.947f);
            var message=Display("Message",card.transform,profile.IsTemporarySession?
                L("Не удалось открыть сохранение. Сейчас игра идёт без сохранения.",
                    "We couldn't open your saved game. Progress won't be saved this session."):
                L("Не удалось прочитать прогресс. Мы сохранили копию и начали игру заново.",
                    "We couldn't read your saved game. We kept a copy and started a new game."),
                21,Dusk,.09f,.354f,.91f,.747f);
            message.textWrappingMode=TextWrappingModes.Normal;
            ActionButton("DismissProfileNotice",card.transform,L("ПОНЯТНО","GOT IT"),21,.143f,.09f,.857f,.32f,
                ()=>DismissProfileNotice());
        }

        private bool DismissProfileNotice()
        {
            if(!profileNotice || !profileNotice.activeSelf) return false;
            profileNotice.SetActive(false);
            return true;
        }
    }
}
