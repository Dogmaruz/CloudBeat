using TMPro;
using UnityEngine;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private void BuildLanguageSwitch(Transform root)
        {
            // Reserve the subtitle band for two touch targets. Only the visible
            // track is inset, so the sound cards keep their full height.
            var group=Rect("LanguageSwitch",root,new Vector2(.32f,.807f),new Vector2(.68f,.893f));
            var rail=Rect("Track",group,new Vector2(0,.15f),new Vector2(1,.85f));
            Lift(CloudButtonFace.Add(rail,Paper),2);
            bool current=English;
            AddOption(false,"LanguageRussian","RU");
            AddOption(true,"LanguageEnglish","ENG");

            void AddOption(bool english,string id,string title)
            {
                bool selected=english==current;
                var button=Button(id,group,title,21,selected ? Color.white : BerryInk,
                    new Vector2(english ? .5f : 0,0),new Vector2(english ? 1 : .5f,1),
                    Color.clear,()=>ChooseLanguage(english));
                var label=LabelInButton(button);
                label.font=displayFace;
                label.textWrappingMode=TextWrappingModes.NoWrap;
                if(selected)
                {
                    var thumb=Rect("Selection",button.transform,new Vector2(.045f,.21f),new Vector2(.955f,.79f));
                    button.targetGraphic=CloudButtonFace.Add(thumb,new Color32(14,167,147,255));
                    thumb.SetAsFirstSibling();
                }
                else button.targetGraphic=label;
            }
        }
    }
}
