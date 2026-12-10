using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HaulBots.Editor
{
    public static class HaulBotsBuild
    {
        // Debug APK for quick tests on a phone (Unity's debug key, not for the store).
        [MenuItem("Haul Bots/Build Android APK (test)")]
        public static void BuildTestApk() => Build("Builds/HaulBots-test.apk", appBundle: false, signed: false);

        // Store-ready release: the signed APK that installs on phones and the signed AAB for the store.
        [MenuItem("Haul Bots/Build signed release (APK + AAB)")]
        public static void BuildRelease()
        {
            CheckKeystore();
            Build("Builds/HaulBots.apk", appBundle: false, signed: true);
            Build("Builds/HaulBots.aab", appBundle: true, signed: true);
        }

        // The keystore path is kept in Player Settings > Publishing Settings; the passwords are typed
        // there each editor session and are never saved to the project, so nothing secret reaches Git.
        static void CheckKeystore()
        {
            if (!PlayerSettings.Android.useCustomKeystore)
                throw new InvalidOperationException(
                    "Turn on Custom Keystore in Player Settings > Android > Publishing Settings.");

            string keystore = Path.GetFullPath(PlayerSettings.Android.keystoreName);
            if (!File.Exists(keystore))
                throw new FileNotFoundException("Keystore not found: " + keystore);

            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (keystore.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "Keep the keystore outside the project folder: the repository is public.");

            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName) ||
                string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new InvalidOperationException(
                    "Enter the keystore password, the alias and its password in Publishing Settings.");
        }

        static void Build(string relativePath, bool appBundle, bool signed)
        {
            var path = Path.GetFullPath(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || Array.TrueForAll(scenes, scene => !scene.enabled))
                throw new InvalidOperationException("Add a scene to Build Profiles before building.");

            bool savedBundle = EditorUserBuildSettings.buildAppBundle;
            bool savedKeystore = PlayerSettings.Android.useCustomKeystore;
            try
            {
                EditorUserBuildSettings.buildAppBundle = appBundle;
                PlayerSettings.Android.useCustomKeystore = signed;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = Array.ConvertAll(Array.FindAll(scenes, scene => scene.enabled), scene => scene.path),
                    locationPathName = path,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new Exception("Android build failed: " + report.summary.result);
                Debug.Log((signed ? "Signed " : "Test ") + (appBundle ? "AAB: " : "APK: ") + path);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = savedBundle;
                PlayerSettings.Android.useCustomKeystore = savedKeystore;
            }
        }
    }
}
