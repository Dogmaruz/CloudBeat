#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;

namespace RadioArchipelago.Editor
{
    // Android selects the launcher's label independently of the in-game UI.
    public sealed class CloudBeatAndroid : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        const string Tools = "http://schemas.android.com/tools";
        static readonly Encoding Utf8 = new UTF8Encoding(false);

        // Our RuStore APK includes every island and audio file. Keep Unity's
        // built-in no-pack path and avoid querying another store on startup.
        static void ConfigureEmbeddedAssets(string module)
        {
            if(UnityEditor.EditorUserBuildSettings.buildAppBundle ||
               UnityEditor.PlayerSettings.Android.splitApplicationBinary) return;

            var script=Path.Combine(UnityEngine.Application.dataPath,
                "RadioArchipelago","Editor","EmbeddedAssets.gradle.txt");
            var launcher=Path.GetFullPath(Path.Combine(module,"..","launcher","build.gradle"));
            var rules=File.ReadAllText(script);
            if(!File.ReadAllText(launcher).Contains(rules))
                File.AppendAllText(launcher,"\n"+rules+"\n",Utf8);
#if CLOUDBEAT_YANDEX_RELEASE
            // A candidate goes straight to the publisher's signer. Never use
            // Unity's default debug identity with live placements.
            // AGP adds "-unsigned" to the name. Unity's MoveFinalPackage task
            // expects launcher-release.apk regardless of the signing settings.
            const string unsigned=@"android.buildTypes.release.signingConfig = null
def cloudBeatApks = layout.buildDirectory.dir('outputs/apk/release')
tasks.configureEach { t ->
    if (t.name == 'assembleRelease') {
        t.doLast {
            def apks = cloudBeatApks.get()
            java.nio.file.Files.copy(apks.file('launcher-release-unsigned.apk').asFile.toPath(),
                apks.file('launcher-release.apk').asFile.toPath(), java.nio.file.StandardCopyOption.REPLACE_EXISTING)
        }
    }
}";
            if(CloudBeatBuild.PreparingCandidate && !File.ReadAllText(launcher).Contains(unsigned))
                File.AppendAllText(launcher,"\n"+unsigned+"\n",Utf8);
#endif
        }

        // A 108 dp adaptive layer shows only its central 72 dp at rest.
        // Keep the entire headset and feet inside the launcher mask. Match the
        // blue border of the artwork when parallax reveals the background.
        const string AdaptiveIcon = @"<?xml version=""1.0"" encoding=""utf-8""?>
<adaptive-icon xmlns:android=""http://schemas.android.com/apk/res/android"">
    <background>
        <shape android:shape=""rectangle"">
            <solid android:color=""#41BAFC"" />
        </shape>
    </background>
    <foreground>
        <inset android:drawable=""@mipmap/ic_launcher_foreground""
               android:insetLeft=""16%"" android:insetTop=""16%""
               android:insetRight=""16%"" android:insetBottom=""16%"" />
    </foreground>
</adaptive-icon>
";

        public int callbackOrder => 800;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // Unity supplies the unityLibrary module, alongside launcher.
            if(string.IsNullOrEmpty(path) || !Directory.Exists(path))
                throw new BuildFailedException("Android Gradle project directory is missing.");
            var main=Path.GetFullPath(Path.Combine(path,"..","launcher","src","main"));
            var launcher=Path.Combine(main,"res");
            var manifest=Path.Combine(main,"AndroidManifest.xml");
            if(!Directory.Exists(launcher) || !File.Exists(manifest))
                throw new BuildFailedException("Missing launcher resources or manifest under "+main);
            if(!Directory.EnumerateDirectories(launcher,"mipmap*").Any(dir =>
                File.Exists(Path.Combine(dir,"ic_launcher_foreground.png")) ||
                File.Exists(Path.Combine(dir,"ic_launcher_foreground.webp")) ||
                File.Exists(Path.Combine(dir,"ic_launcher_foreground.xml"))))
                throw new BuildFailedException("Missing @mipmap/ic_launcher_foreground. Check the Tiko adaptive icon in Android Player Settings.");
            // Progress is local. Opt out of Android's default cloud backup as well.
            var document=new XmlDocument { PreserveWhitespace=true, XmlResolver=null };
            document.Load(manifest);
            if(!(document.SelectSingleNode("/manifest/application") is XmlElement application))
                throw new BuildFailedException("Missing launcher application in AndroidManifest.xml.");
            application.SetAttribute("allowBackup",Android,"false");
            // Both advertising variants set the age flag before SDK startup.
            var root=document.DocumentElement;
            root.SetAttribute("xmlns:tools",Tools);
            ConfigureEmbeddedAssets(path);
#if CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
            foreach(var key in new[]{"com.yandex.mobile.ads.AUTOMATIC_SDK_INITIALIZATION",
                "@string/yandex_mobileads_age_restricted_user"})
            {
                var meta=application.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>
                    n.Name=="meta-data" && n.GetAttribute("name",Android)==key);
                if(meta==null)
                {
                    meta=document.CreateElement("meta-data");
                    meta.SetAttribute("name",Android,key);
                    application.AppendChild(meta);
                }
                meta.SetAttribute("value",Android,key.StartsWith("@") ? "true" : "false");
            }
#endif
            foreach(var permission in new[]{
#if !CLOUDBEAT_YANDEX_DEMO && !CLOUDBEAT_YANDEX_RELEASE
                "android.permission.INTERNET","android.permission.ACCESS_NETWORK_STATE",
#endif
                "com.google.android.finsky.permission.BIND_GET_INSTALL_REFERRER_SERVICE",
                "com.google.android.gms.permission.AD_ID","android.permission.ACCESS_COARSE_LOCATION",
                "android.permission.ACCESS_FINE_LOCATION","android.permission.ACCESS_BACKGROUND_LOCATION"})
            {
                var item=root.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.Name=="uses-permission" &&
                    n.GetAttribute("name",Android)==permission);
                if(item==null)
                {
                    item=document.CreateElement("uses-permission");
                    item.SetAttribute("name",Android,permission);
                    root.InsertBefore(item,application);
                }
                item.SetAttribute("node",Tools,"remove");
            }
            application.SetAttribute("icon",Android,"@mipmap/app_icon");
            application.SetAttribute("roundIcon",Android,"@mipmap/app_icon_round");
            application.SetAttribute("label",Android,"@string/cloud_beat_store_title");
            document.Save(manifest);
            var icons=Path.Combine(launcher,"mipmap-anydpi-v26");
            Directory.CreateDirectory(icons);
            File.WriteAllText(Path.Combine(icons,"app_icon.xml"),AdaptiveIcon,Utf8);
            File.WriteAllText(Path.Combine(icons,"app_icon_round.xml"),AdaptiveIcon,Utf8);
            var folder=Path.Combine(launcher,"values-ru");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"cloud_beat.xml"),
                "<resources><string name=\"app_name\">Cloud Beat</string><string name=\"cloud_beat_store_title\">Cloud Beat</string></resources>\n",Utf8);
            Directory.CreateDirectory(Path.Combine(launcher,"values"));
            File.WriteAllText(Path.Combine(launcher,"values","cloud_beat.xml"),
                "<resources><string name=\"cloud_beat_store_title\">Cloud Beat</string></resources>\n",Utf8);
        }
    }
}
#endif
