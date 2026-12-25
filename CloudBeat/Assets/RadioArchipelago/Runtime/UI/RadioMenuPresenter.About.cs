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
                L("Cloud Beat  ·  Версия ","Cloud Beat  ·  Version ")+Application.version).transform;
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
                AboutText(L("После публикации игры взрослый сможет оставить отзыв в RuStore на странице Cloud Beat.",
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
#if CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
            AboutText(L("В Cloud Beat можно играть без интернета и регистрации. Игра бесплатная, в ней есть реклама. Покупок за деньги нет.",
                "You can play Cloud Beat offline without an account. The game is free and includes ads. There are no real-money purchases."));
#if CLOUDBEAT_YANDEX_DEMO
            AboutHeading(L("Тестовая реклама","Test ads"));
#else
            AboutHeading(L("Реклама в игре","In-game ads"));
#endif
            AboutText(L("После победы при выходе с экрана результатов может появиться реклама. После падения в обычном режиме можно один раз за забег посмотреть рекламу, чтобы продолжить игру. После поражения можно начать заново без просмотра.",
                "An ad may appear when leaving the results screen after a win. In normal mode you can watch an ad to revive once per run. After a loss you can restart without watching."));
            AboutText(L("После победы можно по желанию посмотреть рекламу и один раз удвоить звёзды за этот забег. Если закрыть рекламу до получения награды, собранные звёзды сохранятся.",
                "After a win you can watch an ad to double the stars from that run once. If you close the ad before earning the bonus, you keep the stars you collected."));
            AboutText(L("Игра может заранее загружать рекламу Яндекса, в том числе в меню. Если нет сети или объявление недоступно, игра может показать встроенную рекламу «Чародея затопленных руин».",
                "The game may preload Yandex ads, including in the menu. If offline or an ad is unavailable, you may see a built-in promotion for Sorcerer of the Drowned Ruins."));
            AboutHeading(L("Данные рекламы","Advertising data"));
            AboutText(L("Для загрузки рекламы, учёта показов и оценки их эффективности Яндекс может получать через Yandex Mobile Ads и компоненты AppMetrica IP-адрес, технические сведения об устройстве, игре и подключении, данные о запросах, показах и нажатиях.",
                "To deliver ads and measure their performance, Yandex may receive your IP address, technical details about the device, app and connection, and data about requests, views and taps through Yandex Mobile Ads and AppMetrica components."));
            AboutText(L("Игра включает детский режим рекламной библиотеки и передаёт признак отсутствия согласия на персонализацию. Она не запрашивает разрешений Android на доступ к геопозиции и рекламному идентификатору.",
                "The game enables the SDK’s child-directed settings and signals no consent to personalization. It does not request Android location or advertising ID permissions."));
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
