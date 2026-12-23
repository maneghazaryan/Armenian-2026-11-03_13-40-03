using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Aib.Editor
{
    /// <summary>
    /// Android App Bundle (.aab) for Google Play.
    /// Menu: Ayb → Build Android (Google Play), or from the command line:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Aib.Editor.AndroidBuild.Build
    /// Output: Build/Android/Ayb-&lt;version&gt;-&lt;code&gt;.aab and its native debug symbols (…symbols.zip).
    ///
    /// Every build raises the version code by one, because Play refuses a code it has seen.
    /// The upload key is never stored in the project. It is read from ~/.ayb/keystore.properties:
    ///   keystore=/Users/…/.ayb/ayb-upload.keystore
    ///   storePassword=…
    ///   alias=ayb
    ///   keyPassword=…
    /// or from the same names in environment variables AYB_KEYSTORE, AYB_STORE_PASSWORD,
    /// AYB_KEY_ALIAS, AYB_KEY_PASSWORD. Keep a copy of the keystore and passwords somewhere safe.
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidBuild
    {
        // Unity never saves keystore passwords, so fill them in every time the editor loads:
        // Player Settings → Publishing Settings then shows the key ready, and any build can sign.
        static AndroidBuild() => EditorApplication.delayCall += () => ApplySigning();

        const string Output = "Build/Android";

        /// <summary>Google Play requires a recent target API level; 36 is Android 16.</summary>
        const AndroidSdkVersions TargetSdk = (AndroidSdkVersions)36;

        static string PropertiesPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ayb", "keystore.properties");

        [MenuItem("Ayb/Build Android (Google Play)")]
        public static void Build()
        {
            if (!ApplySigning())
            {
                Fail(MissingKeyMessage);
                return;
            }
            ApplySettings();

            int code = PlayerSettings.Android.bundleVersionCode + 1;
            PlayerSettings.Android.bundleVersionCode = code;
            Directory.CreateDirectory(Output);
            var path = $"{Output}/Ayb-{PlayerSettings.bundleVersion}-{code}.aab";

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                PlayerSettings.Android.bundleVersionCode = code - 1; // the code was not used
                AssetDatabase.SaveAssets();
                Fail($"Android build: {summary.result}, {summary.totalErrors} errors");
                return;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Android build: {summary.result}, {summary.totalSize / (1024 * 1024)} MB → {path} (version {PlayerSettings.bundleVersion}, code {code})");
        }

        /// <summary>What Google Play asks of a new app; set on every build so they cannot drift.</summary>
        static void ApplySettings()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            // Play requires 64-bit; 32-bit ARM keeps older phones. The bundle gives each phone only its own.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = TargetSdk;
            PlayerSettings.Android.androidIsGame = false; // a learning app, not a game in the launcher
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Minimal);

            AppIcon.ApplyAndroid();

            EditorUserBuildSettings.buildAppBundle = true;
            // Play shows crash stack traces with these symbols instead of raw addresses.
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
            EditorUserBuildSettings.development = false;
        }

        internal static bool ApplySigning()
        {
            var props = ReadProperties();
            string Get(string key, string env) =>
                Environment.GetEnvironmentVariable(env) is string e && e.Length > 0 ? e
                : props.TryGetValue(key, out var v) ? v : null;

            var keystore = Get("keystore", "AYB_KEYSTORE");
            var storePass = Get("storePassword", "AYB_STORE_PASSWORD");
            var alias = Get("alias", "AYB_KEY_ALIAS");
            var keyPass = Get("keyPassword", "AYB_KEY_PASSWORD") ?? storePass;
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias))
                return false;

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;
            return true;
        }

        internal static string MissingKeyMessage =>
            $"No upload key: create {PropertiesPath} (see AndroidBuild.cs) or set AYB_KEYSTORE and the passwords.";

        static Dictionary<string, string> ReadProperties()
        {
            var result = new Dictionary<string, string>();
            if (!File.Exists(PropertiesPath)) return result;
            foreach (var raw in File.ReadAllLines(PropertiesPath))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || eq <= 0) continue;
                result[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return result;
        }

        static void Fail(string message)
        {
            Debug.LogError(message);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// Also for builds started from Build Profiles: a release build for Android is signed with the
    /// upload key, never with Unity's debug key, which Google Play refuses.
    /// </summary>
    class AndroidSigningCheck : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            if ((report.summary.options & BuildOptions.Development) != 0) return; // test builds may use the debug key
            if (!AndroidBuild.ApplySigning())
                throw new UnityEditor.Build.BuildFailedException(AndroidBuild.MissingKeyMessage);
        }
    }
}
