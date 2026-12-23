using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aib.Editor
{
    /// <summary>
    /// After every Android release build, checks which key actually signed the .aab / .apk.
    /// Unity's debug key ("androiddebugkey") leaves META-INF/ANDROIDD.RSA in the bundle, and Google Play refuses it.
    /// If that happens the file is renamed to *.DEBUG-SIGNED-DO-NOT-UPLOAD.* so it cannot be uploaded by mistake,
    /// and an error (plus a dialog outside batch mode) explains what to fix.
    /// Development builds are skipped: they may use the debug key.
    /// </summary>
    public sealed class AndroidSignatureCheck : IPostprocessBuildWithReport
    {
        private const string DebugSignatureName = "ANDROIDD";
        private const string DebugMarker = ".DEBUG-SIGNED-DO-NOT-UPLOAD";

        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            var summary = report.summary;
            if (summary.platform != BuildTarget.Android)
                return;
            if ((summary.options & BuildOptions.Development) != 0)
                return;

            string path = summary.outputPath;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if ((extension != ".aab" && extension != ".apk") || !File.Exists(path))
                return; // an exported Gradle project or a failed build: nothing to check

            string signer;
            try
            {
                signer = ReadSigner(path);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Signing] Could not read the signature of {path}: {exception.Message}");
                return;
            }

            if (signer == null)
            {
                Report(path, $"{Path.GetFileName(path)} is not signed at all. Google Play will refuse it.");
                return;
            }
            if (signer.Equals(DebugSignatureName, StringComparison.OrdinalIgnoreCase))
            {
                Report(path, $"{Path.GetFileName(path)} is signed with Unity's DEBUG key. Google Play will refuse it. " +
                             "Check the upload key settings (.properties file and keystore), then build again.");
                return;
            }

            Debug.Log($"[Signing] OK: {Path.GetFileName(path)} is signed with the upload key '{signer.ToLowerInvariant()}'.");
        }

        /// <summary>Name of the signature block in META-INF (the key alias, upper-cased), or null when unsigned.</summary>
        private static string ReadSigner(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var block = archive.Entries
                    .Select(entry => entry.FullName)
                    .FirstOrDefault(name => name.StartsWith("META-INF/", StringComparison.Ordinal)
                                            && name.IndexOf('/', "META-INF/".Length) < 0
                                            && (name.EndsWith(".RSA", StringComparison.OrdinalIgnoreCase)
                                                || name.EndsWith(".EC", StringComparison.OrdinalIgnoreCase)
                                                || name.EndsWith(".DSA", StringComparison.OrdinalIgnoreCase)));
                return block == null ? null : Path.GetFileNameWithoutExtension(block);
            }
        }

        private static void Report(string path, string problem)
        {
            string renamed = Path.Combine(Path.GetDirectoryName(path) ?? "",
                Path.GetFileNameWithoutExtension(path) + DebugMarker + Path.GetExtension(path));
            try
            {
                if (File.Exists(renamed))
                    File.Delete(renamed);
                File.Move(path, renamed);
                problem += $"\nThe file was renamed to {Path.GetFileName(renamed)} so it is not uploaded by mistake.";
            }
            catch (Exception exception)
            {
                problem += $"\n(Could not rename the file: {exception.Message}) DO NOT UPLOAD {path}.";
            }

            Debug.LogError("[Signing] " + problem);
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Android build NOT ready for Google Play", problem, "OK");
        }
    }
}
