using System;
using CloudBeat.Game;
using UnityEngine;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        // Available before the mobile loading curtain. The language is a
        // device preference, independent of the player's progress snapshot.
        public const string LanguageKey = "CloudBeat.language.en";
        private static bool English => PlayerPrefs.GetInt(LanguageKey,0)==1;
        private static string L(string ru,string en) => English ? en : ru;

        private void ChooseLanguage(bool english)
        {
            if(!initialized || modal!="Settings" || game.Phase!=RunPhase.Menu) return;
            if(English==english) return;
            CommitMix(false);
            PlayerPrefs.SetInt(LanguageKey,english ? 1 : 0);
            PlayerPrefs.Save();

            // Recreate both static captions and cached rows in one frame,
            // preserving the existing island, audio clock and game session.
            var content=resources.Load<RadioIslandMenuCatalog>(RadioIslandMenuCatalog.ResourcePath);
            ReleaseViews();
            BuildViews(content);
            Navigate("Settings");
        }

        private static string SongTitle(SongRecord song)
        {
            if(song==null) return "";
            if(!English) return song.title;
            return song.id switch {
                "TikoTa"=>"Tiko-Ta", "NoriNo"=>"Nori-No", "RadioTrio"=>"Radio Trio",
                _=>song.title
            };
        }

        private static string HeroName(CourierDefinition hero) =>
            English && !string.IsNullOrEmpty(hero.assetId) ? hero.assetId : hero.displayName;

        private static string GearName(CourierEquipmentDefinition item)
        {
            if(!English) return item.displayName;
            if(item.kind==CourierEquipmentKind.Backpack && item.id.StartsWith("backpack_",StringComparison.Ordinal))
            {
                var name=item.id.Substring("backpack_".Length);
                int suffix=name.IndexOf('_');
                return suffix<0 ? name+" · Classic" : name.Substring(0,suffix)+" · Expedition";
            }
            return item.id switch {
                "hat_AmberBeret"=>"Amber Beret", "hat_AviatorCap"=>"Aviator Helmet",
                "hat_ExplorerHat"=>"Explorer Hat", "hat_NavigatorCap"=>"Navigator Cap",
                "hat_ObservatoryCap"=>"Observatory Cap", "hat_SailorBeret"=>"Sailor Beret",
                "hat_SignalBeanie"=>"Radio Beanie", "hat_Boom"=>"Boom Headphones",
                "hat_CloudReindeer"=>"Reindeer Ears", "hat_CloudSanta"=>"Santa Hat",
                "hat_CloudFrog"=>"Little Frog", "hat_CloudKitten"=>"Kitten",
                "hat_CloudBerry"=>"Strawberry", "hat_CloudBear"=>"Bear Cub",
                "hat_CloudStar"=>"Star Headphones", "scarf_NoriBlue"=>"Sky Blue Scarf",
                "scarf_TikoCoral"=>"Coral Scarf", "scarf_Mint"=>"Mint Scarf",
                "scarf_Honey"=>"Honey Scarf", "scarf_Lilac"=>"Lilac Scarf",
                _=>item.displayName
            };
        }
    }
}
