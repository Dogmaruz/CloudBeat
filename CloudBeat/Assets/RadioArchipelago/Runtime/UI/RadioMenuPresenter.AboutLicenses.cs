using System;
using UnityEngine;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private void ShowLicenses()
        {
            void Document(string id,string name) =>
                AboutLink("AboutLicense_"+id,name,()=>ShowAboutPage(AboutPage.Document,id,name));

            AboutHeading(L("Шрифты и значки","Fonts and icons"));
            Document("Nunito","Nunito");
            Document("Manrope","Manrope");
            Document("DejaVuSerif","DejaVu Serif");
            Document("LiberationSans","Liberation Sans");
            Document("Lucide",L("Lucide и Feather","Lucide and Feather"));
            AboutHeading(L("Библиотеки и компоненты","Libraries and components"));
            Document("VContainer","VContainer");
            Document("UnityPackages",L("Пакеты Unity","Unity packages"));
            Document("URP","Universal Render Pipeline");
            Document("RPcore","Render Pipeline Core");
            Document("Burst","Burst");
            Document("VisualScripting","Visual Scripting");
        }

        private void ShowLicense(string id,string title)
        {
            AboutHeading(title);
            var source=resources.Load<TextAsset>("CloudBeat/Legal/"+id);
            if(!source || string.IsNullOrWhiteSpace(source.text))
            {
                AboutText(L("Не удалось открыть текст лицензии.","Could not open the license text."));
                return;
            }

            // A single TMP mesh has a vertex limit. Keep longer notices in
            // separate blocks and leave URLs, markup and credits as plain text.
            const int limit=8000;
            string value=source.text;
            for(int start=0; start<value.Length;)
            {
                int end=Math.Min(start+limit,value.Length);
                if(end<value.Length)
                {
                    int line=value.LastIndexOf('\n',end-1,end-start);
                    if(line>start) end=line+1;
                }
                AboutText(value.Substring(start,end-start),"AboutLicenseText",19);
                start=end;
            }
        }
    }
}
