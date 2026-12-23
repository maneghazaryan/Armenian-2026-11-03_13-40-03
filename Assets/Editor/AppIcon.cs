using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Aib.Editor
{
    /// <summary>
    /// Sets Assets/Art/AppIcon.png (made by Tools/gen_icon.py) as the default icon for all platforms.
    /// Menu: Ayb → Apply App Icon, or from the command line:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Aib.Editor.AppIcon.Apply
    /// It is also applied once automatically when the editor loads and no default icon is set yet.
    /// Android also gets an adaptive icon from AppIcon_bg.png and AppIcon_fg.png, so launchers that
    /// cut icons into circles or squircles show the full red background instead of a shrunk square.
    /// The web favicon is a plain file in Assets/WebGLTemplates/Ayb and needs no step here.
    /// </summary>
    [InitializeOnLoad]
    public static class AppIcon
    {
        const string Path = "Assets/Art/AppIcon.png";
        const string Background = "Assets/Art/AppIcon_bg.png";
        const string Foreground = "Assets/Art/AppIcon_fg.png";

        static AppIcon()
        {
            EditorApplication.delayCall += () =>
            {
                var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
                if ((icons.Length == 0 || icons[0] == null) && System.IO.File.Exists(Path)) Apply();
            };
        }

        [MenuItem("Ayb/Apply App Icon")]
        public static void Apply()
        {
            AssetDatabase.ImportAsset(Path);
            var icon = Load(Path);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            ApplyAndroid();
            AssetDatabase.SaveAssets();
            Debug.Log("App icon set: " + Path);
        }

        /// <summary>The Android adaptive icon from its two layers; the Android build calls this too.</summary>
        public static void ApplyAndroid()
        {
            if (System.IO.File.Exists(Background) && System.IO.File.Exists(Foreground))
            {
                var layers = new[] { Load(Background), Load(Foreground) };
                // Looked up by name so this compiles without the Android module's editor assembly.
                foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
                {
                    if (kind.ToString() != "Adaptive") continue;
                    var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                    foreach (var slot in icons) slot.SetTextures(layers);
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                }
            }
        }

        static Texture2D Load(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
