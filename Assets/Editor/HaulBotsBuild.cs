using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HaulBots.Editor
{
    public static class HaulBotsBuild
    {
        // Debug APK for quick tests on a phone (Unity's debug key, not for the store).
        // It also shows the FPS readout (Assets/Scripts/Build/FpsOverlay.cs) for the performance table.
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

            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string keystore = ResolveKeystore(PlayerSettings.Android.keystoreName, project);
            if (keystore == null)
                throw new FileNotFoundException("Keystore not found: " + PlayerSettings.Android.keystoreName);

            if (keystore.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "Keep the keystore outside the project folder: the repository is public.");

            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName) ||
                string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new InvalidOperationException(
                    "Enter the keystore password, the alias and its password in Publishing Settings.");
        }

        // Keystore Manager stores a keystore made "in dedicated location" relative to the user's home
        // folder (e.g. "Desktop/haulbot.keystore"), so a relative path is tried there as well as in the project.
        static string ResolveKeystore(string stored, string project)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates = Path.IsPathRooted(stored)
                ? new[] { stored }
                : new[] { Path.Combine(home, stored), Path.Combine(project, stored) };
            foreach (var candidate in candidates)
            {
                string full = Path.GetFullPath(candidate);
                if (File.Exists(full)) return full;
            }
            return null;
        }

        // Use the sizes declared by the installed Android module, including round launchers.
        [MenuItem("Haul Bots/Apply Android launcher icons")]
        public static void ApplyLauncherIcons()
        {
            Texture2D Load(string suffix)
            {
                string path = "Assets/AppIcon" + suffix + ".png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture == null) throw new InvalidOperationException("Missing launcher texture: " + path);
                return texture;
            }

            var flat = Load("");
            var foreground = Load("Foreground");
            var background = Load("Background");
            var target = NamedBuildTarget.Android;
            int adaptive = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var icon in icons)
                {
                    if (icon.maxLayerCount >= 2 && icon.minLayerCount <= 2)
                    {
                        // Android adaptive layers are ordered back to front.
                        icon.SetTextures(background, foreground);
                        adaptive++;
                    }
                    else if (icon.maxLayerCount == 1)
                        icon.SetTexture(flat);
                }
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
            if (adaptive == 0)
                throw new InvalidOperationException("No adaptive launcher icons found. Check Android Build Support.");
            Debug.Log($"Haul Bots: configured {adaptive} adaptive Android icon sizes.");
        }

        static void Build(string relativePath, bool appBundle, bool signed)
        {
            var path = Path.GetFullPath(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || Array.TrueForAll(scenes, scene => !scene.enabled))
                throw new InvalidOperationException("Add a scene to Build Profiles before building.");

            ApplyLauncherIcons();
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
                    extraScriptingDefines = signed ? null : new[] { "HAULBOTS_FPS" },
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
