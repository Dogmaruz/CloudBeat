using CloudBeat.Game;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RadioArchipelago.Editor
{
    // Strip the authoring preview only from Unity's build copy. Keep the
    // scene, lighting and stage component ready to receive the chosen island.
    public sealed class MobileMenuScene : IProcessSceneWithReport
    {
        public int callbackOrder => 200;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            bool android=report!=null && report.summary.platform==BuildTarget.Android;
            bool review=report==null && EditorApplication.isPlayingOrWillChangePlaymode &&
                (SessionState.GetBool("CloudBeat.MobileLaunch",false) || CourierSwipeReview.MobilePurchase);
            if((!android && !review) || scene.path!=CloudBeatBuild.MainScene) return;
            foreach(var root in scene.GetRootGameObjects())
            {
                var stage=root.GetComponentInChildren<IslandStagePresentation>(true);
                if(!stage) continue;
                DetachStage(stage);
                Debug.Log("CLOUD_BEAT_MENU_ONLY: deferred Android island binding.");
                return;
            }
            throw new BuildFailedException("Missing public island stage.");
        }

        internal static void DetachStage(IslandStagePresentation stage)
        {
            var binding=new SerializedObject(stage);
            binding.FindProperty("definition").objectReferenceValue=null;
            binding.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void DisableEngineSplash()
        {
            PlayerSettings.SplashScreen.showUnityLogo=false;
            PlayerSettings.SplashScreen.show=false;
            Debug.Log("CLOUD_BEAT_SPLASH disabled="+!PlayerSettings.SplashScreen.show);
        }
    }
}
