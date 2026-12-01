using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HaulBots.Editor
{
    public static class HaulBotsBuild
    {
        [MenuItem("Haul Bots/Build Android APK")]
        public static void BuildAndroid()
        {
            var path = Path.GetFullPath("Builds/HaulBots.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || Array.TrueForAll(scenes, scene => !scene.enabled))
                throw new InvalidOperationException("Add a scene to Build Profiles before building.");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(scenes, scene => scene.enabled), scene => scene.path),
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Android build failed: " + report.summary.result);
            Debug.Log("Android APK: " + path);
        }
    }
}
