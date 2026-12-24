using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    [Serializable]
    public sealed class CloudBeatPublisher
    {
        public const string ResourcePath="CloudBeat/Legal/Publisher";
        public string publisher="", supportEmail="", privacyUrl="";

        public bool TryGetPrivacyUri(out Uri uri)
        {
            uri=null;
            if(!Uri.TryCreate(privacyUrl,UriKind.Absolute,out var candidate) ||
                !candidate.IsWellFormedOriginalString() || candidate.Scheme!=Uri.UriSchemeHttps ||
                candidate.HostNameType!=UriHostNameType.Dns || !candidate.Host.Contains(".") ||
                candidate.IsLoopback || !candidate.IsDefaultPort || candidate.UserInfo.Length!=0) return false;
            uri=candidate;
            return true;
        }
    }

    public sealed partial class RadioMenuPresenter
    {
        private enum AboutPage { Overview, Privacy, Support, Licenses, Document, Adults, Confirm }
        private AboutPage aboutPage;
        private CloudBeatPublisher aboutPublisher;
        private ScrollRect aboutScroll;
        private TMP_Text aboutBack;

        private void OpenAbout()
        {
            if(modal!="Settings") return;
            CommitMix(false);
            if(!screens.ContainsKey("About")) BuildAbout();
            modal="About";
            ApplyScreens();
            ShowAboutPage(AboutPage.Overview);
        }

        // Keep the text assets and scroll view out of the first menu frame.
        private void BuildAbout()
        {
            var source=resources.Load<TextAsset>(CloudBeatPublisher.ResourcePath);
            aboutPublisher=source ? JsonUtility.FromJson<CloudBeatPublisher>(source.text) : new CloudBeatPublisher();
            var root=CreateScreen("About",L("Об игре","About"),
                L("Ритм облаков  ·  Версия ","Cloud Beat  ·  Version ")+Application.version).transform;
            root.SetSiblingIndex(navigation.transform.GetSiblingIndex());
            root.Find("Subtitle").name="AboutVersion";
            var paper=Panel("AboutPaper",root,new Vector2(.045f,.138f),new Vector2(.955f,.808f),Paper,true);
            Lift(paper,4);
            aboutScroll=TrackList("AboutScroll",paper.transform,.033f,.967f);
            aboutScroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            var content=aboutScroll.content;
            content.anchorMin=Vector2.up;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth=layout.childControlHeight=true;
            layout.childForceExpandWidth=true;
            layout.childForceExpandHeight=false;
            layout.padding=new RectOffset(4,8,6,10);
            layout.spacing=16;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var back=Button("AboutBackButton",root,"",24,BerryInk,new Vector2(.143f,.019f),
                new Vector2(.857f,.119f),Splash,BackFromAbout);
            CloudSprite("Arrow",back.transform,"Left",.051f,.256f,.18f,.82f);
            aboutBack=LabelInButton(back);
            aboutBack.font=displayFace;
            SetAnchors(aboutBack.rectTransform,new Vector2(.16f,.06f),new Vector2(.934f,1));
        }

        private void BackFromAbout()
        {
            if(modal!="About") return;
            switch(aboutPage)
            {
                case AboutPage.Overview: Navigate("Settings"); break;
                case AboutPage.Document: ShowAboutPage(AboutPage.Licenses); break;
                case AboutPage.Adults:
                case AboutPage.Confirm: ShowAboutPage(AboutPage.Privacy); break;
                default: ShowAboutPage(AboutPage.Overview); break;
            }
        }

        private void ShowAboutPage(AboutPage page,string document=null,string title=null)
        {
            aboutPage=page;
            aboutBack.text=page==AboutPage.Overview ? L("К настройкам","Back to settings") : L("Назад","Back");
            var content=aboutScroll.content;
            foreach(Transform row in content)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            switch(page)
            {
                case AboutPage.Overview:
                    AboutHeading(L("Твой прогресс","Your progress"));
                    AboutText(L("Открытые острова, звёзды, образы и рекорды хранятся на этом устройстве. Для игры не нужен аккаунт.",
                        "This device stores your unlocked islands, stars, outfits and high scores. You can play without an account."));
                    AboutText(L("Облачной копии нет. Если удалить игру или очистить её данные, прогресс можно потерять.",
                        "There is no cloud backup. If you uninstall the game or clear its data, you may lose your progress."));
                    AboutLink("AboutPrivacyButton",L("Конфиденциальность","Privacy"),()=>ShowAboutPage(AboutPage.Privacy));
                    AboutLink("AboutSupportButton",L("Поддержка","Support"),()=>ShowAboutPage(AboutPage.Support));
                    AboutLink("AboutLicensesButton",L("Лицензии","Licenses"),()=>ShowAboutPage(AboutPage.Licenses));
                    break;
                case AboutPage.Privacy: ShowPrivacy(); break;
                case AboutPage.Support: ShowSupport(); break;
                case AboutPage.Licenses: ShowLicenses(); break;
                case AboutPage.Document: ShowLicense(document,title); break;
                case AboutPage.Adults: ShowParentQuestion(); break;
                case AboutPage.Confirm: ShowBrowserPrompt(); break;
            }
            aboutScroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            content.anchoredPosition=Vector2.zero;
        }

        private void AboutHeading(string value)
        {
            var heading=Label("Section",aboutScroll.content,value,27,SeaGreen,Vector2.zero,Vector2.one,TextAlignmentOptions.TopLeft);
            heading.font=displayFace;
            heading.overflowMode=TextOverflowModes.Overflow;
        }

        private void AboutText(string value,string name="Paragraph",float size=22)
        {
            var text=Label(name,aboutScroll.content,value,size,BerryInk,Vector2.zero,Vector2.one,TextAlignmentOptions.TopLeft);
            text.overflowMode=TextOverflowModes.Overflow;
            text.lineSpacing=3;
        }

        private void AboutLink(string name,string title,Action click)
        {
            var button=Button(name,aboutScroll.content,title,22,BerryInk,Vector2.zero,Vector2.one,Splash,click);
            button.gameObject.AddComponent<LayoutElement>().preferredHeight=72;
            var caption=LabelInButton(button);
            caption.font=displayFace;
            caption.enableAutoSizing=true;
            caption.fontSizeMin=16;
            caption.fontSizeMax=22;
            caption.textWrappingMode=TextWrappingModes.NoWrap;
            SetAnchors(caption.rectTransform,new Vector2(.045f,.07f),new Vector2(.87f,1));
            CloudSprite("Arrow",button.transform,"Right",.876f,.26f,.96f,.80f);
        }

        private void ShowSupport()
        {
            AboutHeading(L("Поддержка","Support"));
            if(!string.IsNullOrWhiteSpace(aboutPublisher.publisher))
                AboutText(L("Издатель — ","Published by ")+aboutPublisher.publisher);
            if(!string.IsNullOrWhiteSpace(aboutPublisher.supportEmail))
                AboutText(L("Напишите нам по адресу\n","Email us at\n")+aboutPublisher.supportEmail,"SupportEmail");
            else
                AboutText(L("После публикации игры взрослый сможет оставить отзыв в RuStore на странице «Ритм облаков».",
                    "Once the game is available on RuStore, an adult can leave a review on the Cloud Beat page."));
            AboutHeading(L("Как сообщить об ошибке","How to report a problem"));
            AboutText(L("Укажите версию игры, модель устройства и название острова. Опишите, что произошло и как повторить ошибку.",
                "Include the game version, device model and island name. Tell us what happened and how to reproduce the problem."));
            AboutText(L("Не указывайте имя ребёнка, телефон, адрес или другие личные данные. Отзывы в магазине видны другим людям.",
                "Do not include a child's name, phone number, address or other personal details. Store reviews are public."));
        }

        private void ShowPrivacy()
        {
            AboutHeading(L("Политика конфиденциальности","Privacy policy"));
            if(!string.IsNullOrWhiteSpace(aboutPublisher.publisher))
                AboutText(L("Издатель — ","Published by ")+aboutPublisher.publisher);
#if CLOUDBEAT_YANDEX_DEMO
            AboutText(L("Игра не требует регистрации. Покупок за деньги нет. В этой версии показывается тестовая реклама Яндекса между островами и по выбору игрока для возрождения. Без сети или доступного объявления показывается наша реклама другой игры.",
                "No account or real-money purchases. This build shows Yandex test ads between islands and for optional revives. When an ad or network is unavailable, you may see a promotion for our other game."));
            AboutHeading(L("Тестовая реклама","Test ads"));
            AboutText(L("Для загрузки и показа рекламы используются Yandex Mobile Ads и компоненты AppMetrica. Сервисы могут получать технические сведения о приложении, устройстве, подключении и событиях показа. Включён детский режим. Доступ к местоположению и рекламному идентификатору отключён.",
                "Yandex Mobile Ads and AppMetrica components may process technical app, device, connection and ad event data. Age restrictions are enabled. Location and advertising ID access are disabled."));
#else
            AboutText(L("Для игры не нужны регистрация, имя, дата рождения или адрес электронной почты. В этой версии нет рекламы и покупок за деньги.",
                "You can play without registering or giving your name, date of birth or email address. This version has no ads or real-money purchases."));
#endif
            AboutHeading(L("Что хранится на устройстве","What this device stores"));
            AboutText(L("Игра запоминает выбранную песню, героя, вещи, настройки и прохождение обучения. В профиле сохраняются попытки, результаты, открытые острова, звёзды и записи о наградах.",
                "The game remembers your song, hero, items, settings and whether you finished the tutorial. Your profile stores attempts, scores, unlocked islands, stars and reward history."));
            AboutText(L("Эти сведения нужны, чтобы продолжить игру и не выдать одну награду дважды. На устройстве хранится запасная копия профиля. При ошибке чтения игра может сохранить повреждённые данные отдельно.",
                "This lets you continue playing and prevents duplicate rewards. The game keeps a backup of your profile on this device. If it cannot read the data, it may save the damaged copy separately."));
            AboutHeading(L("Хранение и удаление","Storage and deletion"));
            AboutText(L("Облачной синхронизации нет. Данные остаются на устройстве между запусками. Чтобы удалить локальный профиль и копии, взрослый может очистить данные приложения в настройках Android. Прогресс будет потерян.",
                "Your data stays on this device between sessions. There is no cloud sync. An adult can delete the local profile and backups by clearing the app's data in Android settings. This will erase your progress."));
            AboutHeading(L("Технические сведения","Technical information"));
            AboutText(L("Игра работает без подключения к сети. Android, магазин приложений и компоненты движка Unity могут обрабатывать технические сведения об устройстве и сбоях в соответствии со своими настройками и правилами.",
                "The game works offline. Android, the app store and Unity engine components may process technical information about the device and crashes according to their own settings and policies."));
            AboutHeading(L("Для взрослых","For adults"));
            AboutText(L("Обращайтесь в поддержку от имени взрослого. Не отправляйте личные данные ребёнка. Сведения из обращения нужны для ответа и разбора ошибки.",
                "An adult should contact support. Please leave out any personal information about the child. We use the details in your message to reply and investigate the issue."));
            if(!string.IsNullOrWhiteSpace(aboutPublisher.supportEmail))
                AboutText(aboutPublisher.supportEmail,"PrivacyContact");
            else
                AboutText(L("После публикации игры оставить отзыв можно будет на её странице в RuStore. Отзывы доступны другим пользователям.",
                    "Once the game is available on RuStore, you can leave a review on its page. Other users can read these reviews."));
            if(aboutPublisher.TryGetPrivacyUri(out _))
                AboutLink("AboutWebsiteButton",L("Политика на сайте","Privacy policy online"),()=>ShowAboutPage(AboutPage.Adults));
        }

        private void ShowParentQuestion()
        {
            AboutHeading(L("Для взрослых","For adults"));
            AboutText(L("Попроси взрослого помочь с переходом на сайт.","Ask an adult to help you open the website."));
            // An independent draw keeps the game's random sequence intact.
            var draw=new System.Random();
            int first=draw.Next(6,10), second=draw.Next(4,10), index=draw.Next(3), step=draw.Next(2,6);
            AboutHeading(L($"Сколько будет {first} × {second}?",$"What is {first} × {second}?"));
            for(int i=0;i<3;i++)
            {
                bool correct=i==index;
                int answer=first*second+(i-index)*step;
                AboutLink("AboutAnswer"+i,answer.ToString(),
                    ()=>ShowAboutPage(correct ? AboutPage.Confirm : AboutPage.Privacy));
            }
        }

        private void ShowBrowserPrompt()
        {
            AboutHeading(L("Для взрослых","For adults"));
            if(!aboutPublisher.TryGetPrivacyUri(out var address)) return;
            AboutText(L("Открыть политику конфиденциальности в браузере?","Open the privacy policy in your browser?"));
            AboutText(address.IdnHost,"PrivacyDomain");
            AboutText(L("Браузер подключится к сайту издателя. Сайт получит технические данные соединения, в том числе IP-адрес. Игровой профиль не прикрепляется.",
                "Your browser will connect to the publisher's website. The site will receive connection details, including your IP address. Your game profile will stay on this device."));
            AboutLink("AboutOpenBrowserButton",L("Открыть в браузере","Open in browser"),()=>Application.OpenURL(address.AbsoluteUri));
        }
    }
}
