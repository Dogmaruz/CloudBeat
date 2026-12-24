using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        // Use the real controls on the transient Android-style scene. A language
        // change can rebuild the entire canvas, so never cache controls across taps.
        static IEnumerator CheckLanguages(IslandRun game, RadioMenuPresenter menu)
        {
            var end = new WaitForEndOfFrame();
            yield return end;
            var profile = game.Progression;
            game.SetVolume(0);
            const string song = "TikoTa";
            const int record = 350;
            const string languageKey = RadioMenuPresenter.LanguageKey;

            T Find<T>(string id) where T : Component
            {
                var found = menu.UICanvas.GetComponentsInChildren<T>().Where(t => t.name == id).ToArray();
                Require(found.Length == 1, $"{menu.CurrentView}: expected one {id}, found {found.Length}.");
                return found[0];
            }
            void Press(string id)
            {
                var button = Find<Button>(id);
                Require(button.isActiveAndEnabled && button.IsInteractable(), "Disabled control " + id);
                if (id.StartsWith("Language", StringComparison.Ordinal) || id.EndsWith("Toggle", StringComparison.Ordinal))
                {
                    // Verify taps on the actual language segments and switch tracks.
                    var rect = (RectTransform)button.transform;
                    if (id.EndsWith("Toggle", StringComparison.Ordinal))
                        rect = (RectTransform)rect.Find("Switch");
                    var position = RectTransformUtility.WorldToScreenPoint(menu.UICanvas.worldCamera,
                        rect.TransformPoint(rect.rect.center));
                    var tap = new PointerEventData(EventSystem.current) { position = position };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(tap, hits);
                    var target = hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                    Require(target == button.gameObject, $"{id} at {position} intercepted by {target}.");
                    ExecuteEvents.Execute(target, tap, ExecuteEvents.pointerClickHandler);
                    return;
                }
                button.onClick.Invoke();
            }
            void Expect(string id, string value)
            {
                var text = Find<TMP_Text>(id).text;
                Require(text == value, $"{id}: expected '{value}', got '{text}'.");
            }
            void Page(string name, bool english)
            {
                // Preserve the actual failing layout when a check below rejects it.
                Shot(name);
                Require(PlayerPrefs.GetInt(languageKey, 0) == (english ? 1 : 0), "Language mismatch on " + name);
                foreach (var label in menu.UICanvas.GetComponentsInChildren<TMP_Text>())
                {
                    if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text)) continue;
                    // Legal documents and publisher names retain the original spelling.
                    if (english && menu.CurrentView != "About")
                        Require(!label.text.Any(c => c >= '\u0400' && c <= '\u04ff'),
                            $"{name}: untranslated {label.transform.parent.name}/{label.name}: {label.text}");

                    if (label.canvasRenderer.cull || label.canvasRenderer.GetInheritedAlpha() < .01f) continue;
                    Require(!label.isTextTruncated, $"{name}: truncated {label.transform.parent.name}/{label.name}: {label.text}");
                    // A scroll viewport intentionally clips rows and long license text.
                    // Check each visible row's own TMP truncation above, not its screen bounds.
                    if (label.GetComponentInParent<ScrollRect>() || label.textInfo.characterCount == 0) continue;
                    var bounds = label.textBounds;
                    var lo = label.transform.TransformPoint(bounds.min);
                    var hi = label.transform.TransformPoint(bounds.max);
                    Require(lo.x >= -2 && lo.y >= -2 && hi.x <= Screen.width + 2 && hi.y <= Screen.height + 2,
                        $"{name}: {label.transform.parent.name}/{label.name} outside Game View ({lo}, {hi}).");
                }
            }
            void CheckSwitch(bool english)
            {
                var screen = Find<RectTransform>("SettingsScreen");
                var group = Find<RectTransform>("LanguageSwitch");
                Require(group.parent == screen && group.anchorMax.y <= .896f && group.anchorMin.y >= .806f,
                    "Language switch overlaps the heading or the sound row.");
                foreach (bool en in new[] { false, true })
                {
                    var row = Find<Button>(en ? "LanguageEnglish" : "LanguageRussian");
                    var selection = row.transform.Find("Selection");
                    Require(row.transform.parent == group && row.GetComponentInChildren<TMP_Text>().text == (en ? "ENG" : "RU") &&
                            (selection && selection.gameObject.activeInHierarchy) == (english == en),
                        "Incorrect switch state on " + row.name);
                }
                foreach (var (id, height) in new[] { ("SoundToggle", .104f), ("VibrationToggle", .104f),
                             ("EffectsToggle", .104f), ("MusicVolumePanel", .125f), ("EffectVolumePanel", .125f) })
                {
                    var rect = Find<RectTransform>(id);
                    Require(rect.parent == screen && Mathf.Abs(rect.rect.height / screen.rect.height - height) < .001f,
                        "Settings row changed height on " + id);
                }
            }

            R.menuOnly = R.detached && game.Phase == RunPhase.Menu && game.Map == null &&
                         game.Tiles.Count == 0 && game.IslandStage && !game.IslandStage.Definition;
            Require(R.menuOnly, "Expected the deferred mobile menu.");
            Require(!menu.UICanvas.GetComponentInChildren<RadioAdOverlay>(true), "Offline review requires simulated ads off.");
            if (LanguageWidth == 320)
            {
                Expect("PlayTitle", "PLAY");
                Require(Find<Image>("BrandName").sprite.name.StartsWith("LogoEN", StringComparison.Ordinal),
                    "Saved language was not applied at startup.");
                Page("EN-Startup", true);
                Press("SettingsButton");
                yield return end;
                CheckSwitch(true);
                Press("LanguageRussian");
                yield return end;
                Press("ClosePanelButton_Settings");
                yield return end;
            }
            else Require(!PlayerPrefs.HasKey(languageKey), "First launch must use the default locale.");
            Expect("PlayTitle", "ИГРАТЬ");
            // A non-default song, balance and score expose accidental profile resets.
            profile.SaveAttempt("LumiLai", 3, record, false, true, DateTime.Today);
            profile.DepositStars(137);
            int balance = profile.Gold;
            Press("SongLibraryButton");
            yield return end;
            Press("SongRow_1");
            yield return end;
            Expect("SelectedSongTitle", "Тико-та");
            Page("RU-Home", false);
            var menuClip = game.Music.clip;
            var hero = PlayerPrefs.GetInt(CourierSelection.PreferenceKey);

            void CheckProfile()
            {
                var saved = JsonUtility.FromJson<JourneySnapshot>(PlayerPrefs.GetString(PlayerJourney.SaveKey));
                Require(game.Progression == profile && game.Selected.id == song && saved.selectedSong == song &&
                        profile.Gold == balance && saved.gold == balance && profile.BestScore("LumiLai", false) == record &&
                        saved.songs.Single(s => s.id == "LumiLai").bestClearScore == record &&
                        PlayerPrefs.GetInt(CourierSelection.PreferenceKey) == hero, "Language change reset selection, stars or record.");
                Require(Mathf.Abs(saved.settings.musicVolume - .37f) < .001f && Mathf.Abs(saved.settings.effectsVolume - .68f) < .001f &&
                        Find<Slider>("MusicVolume").value == 37 && Find<Slider>("EffectVolume").value == 68,
                    "Volume changed during language switch.");
            }

            Press("SettingsButton");
            yield return end;
            CheckSwitch(false);
            Page("RU-Default", false);
            Press("LanguageRussian");
            yield return end;
            CheckSwitch(false);
            menu.ClosePopup();
            yield return end;
            Require(menu.CurrentView == "Play", "Closing Settings should take one tap.");
            Press("SettingsButton");
            yield return end;
            Find<Slider>("MusicVolume").value = 37;
            Find<Slider>("EffectVolume").value = 68;
            yield return end;
            Page("RU-Settings", false);

            // Switch immediately, before the delayed volume save.
            foreach (var (en, page) in new[] { (true, "EN-Settings"), (false, "RU-SettingsAgain"), (true, "EN-SettingsAgain") })
            {
                CheckSwitch(!en);
                Press(en ? "LanguageEnglish" : "LanguageRussian");
                yield return end;
                CheckSwitch(en);
                Require(menu.CurrentView == "Settings" && game.Phase == RunPhase.Menu &&
                        game.Map == null && game.Music.clip == menuClip, "Switch restarted the menu or loaded a world.");
                CheckProfile();
                Expect("OfflineNote", en ? "Progress is saved on this device" : "Прогресс хранится на этом устройстве");
                Page(page, en);
            }

            var toggles = new[] { "SoundToggle", "VibrationToggle", "EffectsToggle" };
            foreach (var id in toggles) Press(id);
            yield return end;
            foreach (var id in toggles)
                Require(Find<Button>(id).transform.Find("Switch/Value").GetComponent<TMP_Text>().text == "OFF",
                    "Switch did not turn off: " + id);
            Page("EN-Off", true);
            Press("LanguageRussian");
            yield return end;
            CheckSwitch(false);
            CheckProfile();
            foreach (var id in toggles)
                Require(Find<Button>(id).transform.Find("Switch/Value").GetComponent<TMP_Text>().text == "ВЫКЛ",
                    "Switch did not stay off: " + id);
            Page("RU-Off", false);
            foreach (var id in toggles) Press(id);
            yield return end;
            Press("LanguageEnglish");
            yield return end;
            CheckSwitch(true);
            CheckProfile();
            foreach (var id in toggles)
                Require(Find<Button>(id).transform.Find("Switch/Value").GetComponent<TMP_Text>().text == "ON",
                    "Switch did not stay on: " + id);

            Press("AboutButton");
            yield return end;
            Require(menu.CurrentView == "About" && Find<TMP_Text>("AboutVersion").text.Contains("Cloud Beat") &&
                    Find<TMP_Text>("AboutVersion").text.Contains(Application.version), "Missing English version.");
            Page("EN-About", true);
            foreach (var section in new[] { "Support", "Privacy", "Licenses" })
            {
                Press("About" + section + "Button");
                yield return end;
                var heading = section == "Licenses" ? "Fonts and icons" : section == "Privacy" ? "Privacy policy" : "Support";
                Require(Find<ScrollRect>("AboutScroll").content.GetComponentsInChildren<TMP_Text>()
                    .Any(t => t.name == "Section" && t.text == heading), "Missing English heading " + heading);
                Page("EN-" + section, true);
                if (section == "Licenses")
                {
                    Press("AboutLicense_Manrope");
                    yield return end;
                    var scroll = Find<ScrollRect>("AboutScroll");
                    Require(scroll.content.GetComponentsInChildren<TMP_Text>()
                        .Any(t => t.name == "AboutLicenseText" && t.text.Contains("Manrope")), "Missing Manrope notice.");
                    Page("EN-LicenseText", true);
                    scroll.verticalNormalizedPosition = 0;
                    yield return end;
                    Require(scroll.content.rect.height > scroll.viewport.rect.height && scroll.verticalNormalizedPosition < .02f,
                        "Cannot scroll to the end of the license.");
                    Press("AboutBackButton");
                    yield return end;
                }
                Press("AboutBackButton");
                yield return end;
            }
            Press("AboutBackButton");
            yield return end;
            Press("HowToPlayButton");
            yield return end;
            Expect("GuideTitle", "How to play");
            Page("EN-Guide", true);
            Press("AcceptGuide");
            yield return end;
            Require(game.Phase == RunPhase.Menu, "Replaying the guide started the song.");
            Expect("PlayTitle", "PLAY");
            Expect("SelectedSongTitle", "Tiko-Ta");
            Expect("StarBalance", balance.ToString("N0"));
            Require(Find<Image>("BrandName").sprite.name.StartsWith("LogoEN", StringComparison.Ordinal), "Wrong English logo.");
            Page("EN-Home", true);

            Press("Navigation_Atlas");
            yield return end;
            Require(menu.CurrentView == "Atlas" && Find<Button>("Station_1").transform.Find("Name").GetComponent<TMP_Text>().text == "Coral Oasis",
                "Island title in the atlas was not translated.");
            Page("EN-Atlas", true);
            Press("Station_2");
            yield return end;
            Expect("AtlasSummary", "Clear Coral Oasis first");
            Page("EN-LockedIsland", true);
            Press("Navigation_Workshop");
            yield return end;
            Expect("OutfitHeroName", "Tiko");
            Page("EN-Heroes", true);
            foreach (var category in new[] { 1, 2, 3 })
            {
                Press("OutfitCategory_" + category);
                yield return end;
                Page("EN-" + new[] { "", "Backpacks", "Hats", "Scarves" }[category], true);
                if (category == 2)
                {
                    Press("WorkshopItem_hat_AmberBeret");
                    yield return end;
                    Require(Find<Button>("BuyForStars").GetComponentInChildren<TMP_Text>().text.StartsWith("Buy for "),
                        "Missing English purchase prompt.");
                    Page("EN-Offer", true);
                    Press("CancelStarPurchase");
                    yield return end;
                }
            }
            Press("Navigation_Play");
            yield return end;
            Press("HomeModeButton");
            yield return end;
            Press("NormalModeButton");
            yield return end;
            Require(!game.Endless && Find<Button>("SongRow_0").transform.Find("Best").GetComponent<TMP_Text>().text == record.ToString("N0"),
                "Normal record missing.");
            Page("EN-Normal", true);
            Press("EndlessModeButton");
            yield return end;
            Require(game.Endless, "Endless mode not selected.");
            Page("EN-Endless", true);
            Press("ClosePanelButton_Songs");
            yield return end;
            Expect("Mode", "Endless");

            var field = typeof(IslandRun).GetField("_songClock", BindingFlags.NonPublic | BindingFlags.Instance);
            var steer = typeof(IslandRun).GetField("_steeringX", BindingFlags.NonPublic | BindingFlags.Instance);
            var originalClock = field.GetValue(game);
            var clock = new Clock { DspTime = AudioSettings.dspTime };
            field.SetValue(game, clock);
            try
            {
                Press("PlayButton");
                R.asyncLoad = game.Phase == RunPhase.Menu && game.Map == null && game.Tiles.Count == 0;
                Require(R.asyncLoad, "Language change broke deferred loading.");
                Save();
                while (game.Phase == RunPhase.Menu) yield return end;
                R.worldReady = game.Phase == RunPhase.Playing && game.Map?.id == song && game.IslandStage.IsActiveFor(song);
                Require(R.worldReady, "Wrong island after changing languages.");
                game.Music.Stop();
                Expect("Lap", "Lap 1 · Tempo ×1");
                for (int i = 0; i < 120 && game.Score == 0; i++)
                {
                    clock.DspTime += 1d / 60;
                    yield return end;
                }
                int score = game.Score;
                Require(score == 50, "Expected one centered landing.");
                Page("EN-Run", true);
                Press("PauseButton");
                yield return end;
                Require(game.Phase == RunPhase.Paused, "Pause failed.");
                Expect("Title", "Paused");
                Expect("Score", "Score  " + score.ToString("N0"));
                Page("EN-Pause", true);
                Press("ResumeButton");
                game.Music.Stop();
                yield return end;
                Require(game.Phase == RunPhase.Playing && game.Score == score, "Resume changed the score.");
                for (int i = 0; i < 120 && game.Phase == RunPhase.Playing; i++)
                {
                    steer.SetValue(game, -1.5f);
                    clock.DspTime += 1d / 60;
                    yield return end;
                }
                Require(game.Phase == RunPhase.Results && !game.WinSequence && game.Score == score &&
                        profile.LastScore(song, true) == score, "Miss did not preserve the endless score.");
                Expect("Detail", "Tiko-Ta  ·  Lap 1");
                Expect("Score", "Score  " + score.ToString("N0"));
                Page("EN-Miss", true);
                Press("HomeButton");
                yield return end;
            }
            finally { if (game) field.SetValue(game, originalClock); }

            Press("SettingsButton");
            yield return end;
            CheckSwitch(true);
            Press("LanguageRussian");
            yield return end;
            CheckProfile();
            Require(profile.LastScore(song, true) == 50 && game.Endless, "Lost the run after returning to Russian.");
            Press("ClosePanelButton_Settings");
            yield return end;
            Expect("SelectedSongTitle", "Тико-та");
            Expect("PlayTitle", "ИГРАТЬ");
            Expect("Mode", "Бесконечный");
            Expect("StarBalance", balance.ToString("N0"));
            Require(Find<Image>("BrandName").sprite.name.StartsWith("LogoRU", StringComparison.Ordinal), "Wrong Russian logo.");
            Page("RU-Return", false);
        }
    }
}
