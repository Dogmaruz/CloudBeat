using CloudBeat.Game;
using TMPro;
using UnityEngine;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private CanvasGroup lapCloud;
        private RectTransform lapPuffs;
        private TMP_Text lapCall, lapTempo;
        private int announcedLap;

        private static string TempoText(float rate) => L("Темп ×","Tempo ×")+
            (rate==1f ? "1" : rate.ToString("0.00",System.Globalization.CultureInfo.GetCultureInfo(English ? "en-US" : "ru-RU")));

        private static string LapName(int lap) => L("Круг ","Lap ")+lap;
        private string LapStatus() => LapName(game.LapNumber)+" · "+TempoText(game.PlaybackRate);

        private void BuildLapCloud(Transform hudRoot)
        {
            // Cover the cut between two points on an open island trail.
            // Keep the HUD and pause button above this non-interactive layer.
            var root=Rect("LapCloud",hudRoot,Vector2.zero,Vector2.one);
            lapCloud=root.gameObject.AddComponent<CanvasGroup>();
            lapCloud.blocksRaycasts=lapCloud.interactable=false;
            Panel("Mist",root,new Vector2(-1,-1),new Vector2(2,2),new Color32(143,216,248,255));
            lapPuffs=CloudSprite("Puffs",root,"Clouds",-.32f,-.45f,1.32f,.78f,false).rectTransform;
            CloudSprite("Music",root,"Note",.33f,.54f,.67f,.71f);
            lapCall=Display("LapNumber",root,"",45,BerryInk,.08f,.417f,.92f,.525f);
            lapTempo=Display("LapTempo",root,"",36,SeaGreen,.08f,.332f,.92f,.426f);
            announcedLap=-1;
            root.gameObject.SetActive(false);
        }

        private void TickLapCloud()
        {
            float opacity=game.LapCloud;
            bool visible=opacity>.001f;
            // The cloud previews the upcoming lap just before the audio loops.
            // Hide the outgoing tempo so the two speeds never compete on screen.
            bool upcoming=visible && game.GameTime>1;
            bool showBadge=game.Endless && game.Phase==RunPhase.Playing && !upcoming;
            if(lapBadge.activeSelf!=showBadge) lapBadge.SetActive(showBadge);
            if(lapCloud.gameObject.activeSelf!=visible) lapCloud.gameObject.SetActive(visible);
            if(!visible)return;
            int next=upcoming && game.LapNumber<int.MaxValue ? game.LapNumber+1 : game.LapNumber;
            if(announcedLap!=next)
            {
                announcedLap=next;
                lapCall.text=LapName(next);
                lapTempo.text=TempoText(IslandRun.RateForLap(next-1));
            }
            lapCloud.alpha=opacity;
            lapPuffs.localScale=Vector3.one*Mathf.Lerp(.82f,1.08f,opacity);
        }
    }
}
