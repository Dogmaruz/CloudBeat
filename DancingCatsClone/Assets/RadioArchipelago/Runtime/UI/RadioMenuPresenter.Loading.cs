using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private bool loadingStage;

        // Only the Android player starts without a scene-bound 3D world.
        // Paint a lightweight game frame before resolving fonts and previews.
        public void OpenMobileMenu() => StartCoroutine(OpenMenu());

        IEnumerator OpenMenu()
        {
            var curtain=CreateCurtain(transform);
            yield return null;
            try
            {
                Initialize();
                Canvas.ForceUpdateCanvases();
                Debug.Log($"CLOUD_BEAT_MENU_VISIBLE {Time.realtimeSinceStartup:F2}s");
            }
            finally
            {
                curtain.SetActive(false);
                Destroy(curtain);
            }
        }

        GameObject CreateCurtain(Transform parent)
        {
            var node=new GameObject("Cloud Beat loading",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            node.transform.SetParent(parent,false);
            var cover=node.GetComponent<Canvas>();
            cover.renderMode=RenderMode.ScreenSpaceOverlay;
            cover.sortingOrder=100;
            var t=node.transform;
            Panel("Paper",t,Vector2.zero,Vector2.one,Cream).raycastTarget=true;
            CloudSprite("Sky",t,"Sky",0,.23f,1,1,false);
            CloudSprite("Clouds",t,"Clouds",0,-.045f,1,.48f,false);
            CloudSprite("Logo",t,English ? "LogoEN" : "LogoRU",.12f,.46f,.88f,.78f);
            CloudSprite("Note",t,"Note",.40f,.25f,.60f,.39f);
            return node;
        }

        void BeginSelected()
        {
            islandWorld.ApplyLighting(game.Selected.id);
            game.BeginRun();
        }

        IEnumerator LoadRun(string address)
        {
            loadingStage=true;
            var cover=CreateCurtain(transform);
            try
            {
                yield return null;
                var note=cover.transform.Find("Note");
                var request=Resources.LoadAsync<IslandStageLink>(address);
                while (!request.isDone)
                {
                    note.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*6)*13);
                    yield return null;
                }
                if (!game || game.PendingIslandAddress!=address) yield break;
                var reference=request.asset as IslandStageLink;
                if (!reference || !reference.stage || reference.stage.SongId!=game.Selected.id)
                {
                    Debug.LogError("Missing selected island: "+address);
                    Navigate("Songs");
                    catalogMessage.text=L("Остров не загрузился. Выбери песню ещё раз.","Couldn’t load the island. Pick the song again.");
                    yield break;
                }
                BeginSelected();
                Debug.Log("CLOUD_BEAT_ISLAND_READY "+game.Selected.id);
            }
            finally
            {
                loadingStage=false;
                if (cover) { cover.SetActive(false); Destroy(cover); }
            }
        }
    }
}
