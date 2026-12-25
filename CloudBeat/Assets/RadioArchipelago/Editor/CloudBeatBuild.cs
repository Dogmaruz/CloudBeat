using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.UI;

namespace RadioArchipelago.Editor
{
    // Keep diagnostic, offline preview and distribution artifacts separate.
    public static class CloudBeatBuild
    {
        public const string MainScene="Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        public static void CheckCharacters()
        {
            var roster=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var wings=Resources.Load<Shader>("CloudBeat/AngelPlumes");
            var finish=Resources.Load<Shader>("CloudBeat/BackpackFinish");
            if(!finish || ShaderUtil.ShaderHasError(finish))
                throw new BuildFailedException("Missing backpack highlight shader or shader compilation failed.");
            if(!roster || roster.entries.Length!=10 || !wings || ShaderUtil.ShaderHasError(wings))
                throw new BuildFailedException("Missing courier roster or angel wing shader.");
            foreach(var hero in roster.entries)
                foreach(string line in new[]{"Name","Joy","Cheer"})
                {
                    var clip=Resources.Load<AudioClip>("CloudBeat/Voices/"+hero.id+"_"+line);
                    if(!clip || clip.length<.15f || clip.length>1.3f)
                        throw new BuildFailedException("Missing or invalid voice for "+hero.id+" / "+line);
                }
            Debug.Log("CLOUD_BEAT_CAST PASS: ten couriers, thirty voice cues, angel wing shader.");
        }

        public static void Check()
        {
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.Length!=1 || scenes[0]!=MainScene) throw new BuildFailedException("Expected the public archipelago startup scene.");
            RadioIslandMenuJobs.RunChecks();
            IslandReleasePreflight.Run();
            JumpPhysicsChecks.Run();
            CheckCharacters();
            ProfileUpgradeChecks.Run();
            SkyTrailChecks.Run();
            PikoSpringChecks.Run();
            IslandFinishPresentationChecks.RunChecks();
            var set=MusicLibrary.Load();
            if(set.Length!=11) throw new BuildFailedException("Unexpected track count.");
            var kit=Resources.Load<StageKit>("StageKit");
            CloudPadBaker.Validate();
            if(!kit || kit.prefabs.Any(p=>p.asset==null))
                throw new BuildFailedException("Stage kit dependencies are missing.");
            foreach(var cue in new[]{"Pearl","Twinkle","Tumble","Fanfare"})
                if(!Resources.Load<AudioClip>("CloudBeat/Sounds/"+cue))throw new BuildFailedException("Missing cue "+cue);
            Debug.Log("CLOUD_BEAT_CHECK passed: "+set.Length+" active tracks, "+kit.prefabs.Length+" stage prefabs.");
        }

        public static void TestAndroid() => BuildAndroid("Builds/CloudBeatQA","CloudBeat-test.apk");

        public static void PreviewAndroid()
        {
            PlayerSettings.Android.useCustomKeystore=false;
            BuildAndroid("Builds/CloudBeatPreview","CloudBeat-preview.apk");
        }

        public static void TestAdsAndroid()
        {
#if UNITY_ANDROID && CLOUDBEAT_YANDEX_DEMO
            if(!Application.isBatchMode || !File.Exists(".cloudbeat-v"+PlayerSettings.Android.bundleVersionCode) ||
               !File.Exists("Assets/Plugins/Android/yandex-ads-unity-plugin.aar"))
                throw new BuildFailedException("Use the isolated Yandex demo build.");
            PlayerSettings.Android.useCustomKeystore=false;
            BuildAndroid("Builds/CloudBeatTestAds","CloudBeat-test-ads.apk");
#else
            throw new BuildFailedException("Run Enable-YandexDemo.ps1 in the isolated copy first.");
#endif
        }

        static string Required(string name)
        {
            string value=Environment.GetEnvironmentVariable(name);
            if(string.IsNullOrWhiteSpace(value)) throw new BuildFailedException("Missing "+name);
            return value;
        }

        public static void ReleaseAndroid()
        {
#if UNITY_ANDROID && CLOUDBEAT_YANDEX_RELEASE && !CLOUDBEAT_YANDEX_DEMO
            if(!Application.isBatchMode || Required("CLOUDBEAT_ISOLATED_BUILD")!="1")
                throw new BuildFailedException("Run the release script in an isolated project copy.");
            var folder=Directory.GetParent(Application.dataPath);
            var marker=Path.Combine(folder.FullName,".cloudbeat-build");
            if(!File.Exists(marker) || folder.Name!="CloudBeatRelease-"+File.ReadAllText(marker) ||
               !File.Exists("Assets/Plugins/Android/yandex-ads-unity-plugin.aar"))
                throw new BuildFailedException("Missing release staging marker or Yandex Android bridge.");
            var source=Resources.Load<TextAsset>(CloudBeatPublisher.ResourcePath);
            var owner=source ? JsonUtility.FromJson<CloudBeatPublisher>(source.text) : null;
            if(owner==null || string.IsNullOrWhiteSpace(owner.publisher) ||
                (!string.IsNullOrEmpty(owner.privacyUrl) && !owner.TryGetPrivacyUri(out _)) ||
                string.IsNullOrWhiteSpace(owner.supportEmail) ||
                !System.Text.RegularExpressions.Regex.IsMatch(owner.supportEmail,@"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                throw new BuildFailedException("Invalid publisher, support email or optional HTTPS address.");
            if(!int.TryParse(Required("CLOUDBEAT_LAST_CODE"),out var last) || last<0 ||
                PlayerSettings.Android.bundleVersionCode<=last)
                throw new BuildFailedException("Increase the Android version code.");
            if(PreparingCandidate)
            {
                PlayerSettings.Android.useCustomKeystore=false;
                BuildAndroid("Builds/CloudBeatCandidate","CloudBeat-unsigned.apk");
                return;
            }
            string key=Path.GetFullPath(Required("CLOUDBEAT_KEYSTORE"));
            string alias=Required("CLOUDBEAT_ALIAS");
            if(!File.Exists(key) || Path.GetFileName(key).Equals("debug.keystore",StringComparison.OrdinalIgnoreCase) ||
                alias.Equals("androiddebugkey",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("A permanent release keystore is required.");
            try
            {
                PlayerSettings.Android.useCustomKeystore=true;
                PlayerSettings.Android.keystoreName=key;
                PlayerSettings.Android.keyaliasName=alias;
                PlayerSettings.Android.keystorePass=Required("CLOUDBEAT_STORE_PASSWORD");
                PlayerSettings.Android.keyaliasPass=Required("CLOUDBEAT_KEY_PASSWORD");
                Environment.SetEnvironmentVariable("CLOUDBEAT_STORE_PASSWORD",null);
                Environment.SetEnvironmentVariable("CLOUDBEAT_KEY_PASSWORD",null);
                BuildAndroid("Builds/CloudBeatRelease","CloudBeat-release.apk");
            }
            finally
            {
                PlayerSettings.Android.keystorePass="";
                PlayerSettings.Android.keyaliasPass="";
                PlayerSettings.Android.keyaliasName="";
                PlayerSettings.Android.keystoreName="";
                PlayerSettings.Android.useCustomKeystore=false;
            }
#else
            throw new BuildFailedException("Release requires the isolated production Yandex build.");
#endif
        }

        internal static bool PreparingCandidate => Application.isBatchMode &&
            Environment.GetEnvironmentVariable("CLOUDBEAT_ISOLATED_BUILD")=="1" &&
            Environment.GetEnvironmentVariable("CLOUDBEAT_PREPARE_SIGNING")=="1";

        static void BuildAndroid(string folder,string file)
        {
#if CLOUDBEAT_YANDEX_RELEASE
            if(PreparingCandidate ? folder!="Builds/CloudBeatCandidate" :
                folder!="Builds/CloudBeatRelease" || !PlayerSettings.Android.useCustomKeystore)
                throw new BuildFailedException("Production ad units require the release workflow.");
#elif CLOUDBEAT_YANDEX_DEMO
            if(folder!="Builds/CloudBeatTestAds")
                throw new BuildFailedException("Demo ads may only be packaged in TestAdsAndroid.");
#endif
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new BuildFailedException("Use -buildTarget Android.");
            if (PlayerSettings.SplashScreen.show) throw new BuildFailedException("Unity startup screen must be off.");
            Check();
            if(SessionState.GetBool(RadioAdOverlay.SessionKey,false) ||
                PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)!="com.dogmaruz.cloudbeat" ||
                PlayerSettings.Android.targetArchitectures!=AndroidArchitecture.ARM64 ||
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)!=ScriptingImplementation.IL2CPP)
                throw new BuildFailedException("Check the Android target and editor simulation mode.");
            string[] legal={"Publisher","Nunito","Manrope","DejaVuSerif","LiberationSans","Lucide","VContainer","UnityPackages","URP","RPcore","Burst","VisualScripting"};
            foreach(var name in legal)
            {
                var asset=Resources.Load<TextAsset>("CloudBeat/Legal/"+name);
                if(!asset || string.IsNullOrWhiteSpace(asset.text)) throw new BuildFailedException("Missing legal resource "+name);
            }
            Directory.CreateDirectory(folder);
            EditorUserBuildSettings.buildAppBundle=false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
            EditorUserBuildSettings.development=false;
            // Incremental Android builds can omit packedAssets after a Gradle-only retry.
            // Every checked APK needs a fresh inventory, including the release variant.
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{MainScene}, locationPathName=Path.GetFullPath(Path.Combine(folder,file)),
                target=BuildTarget.Android,options=BuildOptions.DetailedBuildReport | BuildOptions.CleanBuildCache });
            var sources=report.packedAssets.SelectMany(p=>p.contents).Select(p=>p.sourceAssetPath).Where(p=>!string.IsNullOrEmpty(p)).Distinct().OrderBy(p=>p).ToArray();
            File.WriteAllLines(folder+"/sources.txt",sources);
            int songs=sources.Count(p=>p.StartsWith("Assets/Resources/CustomAudio/Music/"));
            int remaining=sources.Count(CloudPadBaker.Retired);
            if(report.summary.result!=BuildResult.Succeeded || songs!=11 || remaining!=0 ||
                !legal.All(name=>sources.Contains("Assets/Resources/CloudBeat/Legal/"+name+(name=="Publisher"?".json":".txt"))) ||
                sources.Count(p=>p.StartsWith("Assets/Resources/RadioArchipelago/Playable/"))!=11 ||
                sources.Count(p=>p.StartsWith("Assets/Resources/CloudBeat/Voices/"))!=30 ||
                !sources.Contains("Assets/Resources/CloudBeat/AngelPlumes.shader") ||
                !sources.Contains("Assets/Resources/CloudBeat/BackpackFinish.shader") ||
                !sources.Contains("Assets/Resources/CloudBeat/House/Lantern.shader") ||
                !sources.Contains("Assets/Resources/CloudBeat/House/Ruins.png") ||
                !sources.Contains("Assets/Resources/CloudBeat/House/DejaVuSerif.ttf") ||
                sources.Any(p=>p.Contains("/OriginalAudio/") || p.Contains("GeneratorTest") || p.Contains("AlwaysRememberMeowCat")) ||
                !sources.Any(p=>p.EndsWith("CloudRegatta.skytrail",StringComparison.Ordinal)))
                throw new BuildFailedException("Android packaging or content checks failed.");
            Debug.Log($"CLOUD_BEAT_ANDROID passed: {songs} songs, {remaining} legacy dependencies, {report.summary.totalWarnings} warnings.");
        }
    }
}
