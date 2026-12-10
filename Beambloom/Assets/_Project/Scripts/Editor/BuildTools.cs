using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Beambloom.EditorTools
{
    /// <summary>Menu: Beambloom ▸ Build. A windowed EXE in phone proportions for testing on PC, and an Android APK.</summary>
    public static class BuildTools
    {
        const string WindowsOutput = "../Builds/Windows/Beambloom.exe";
        const string AndroidOutput = "../Builds/Android/Beambloom.apk";
        static readonly string[] Scenes = { "Assets/_Project/Scenes/Splash.unity", "Assets/_Project/Scenes/Game.unity" };

        /// <summary>
        /// An APK to install directly on an Android phone for testing (release build, no PC test tools,
        /// signed with Unity's debug key). From the command line:
        /// Unity -batchmode -quit -executeMethod Beambloom.EditorTools.BuildTools.BuildAndroid
        /// </summary>
        [MenuItem("Beambloom/Build/Android (Test APK)")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            string path = Path.GetFullPath(AndroidOutput);
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log($"[Beambloom] Android build ready: {path}");
            else
                Debug.LogError($"[Beambloom] Android build failed: {report.summary.result}");
        }

        [MenuItem("Beambloom/Build/Windows (PC Test EXE)")]
        public static void BuildWindows()
        {
            // Phone-proportioned (9:19.5) window, resizable.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 1170;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;

            string path = Path.GetFullPath(WindowsOutput);
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log($"[Beambloom] Windows build ready: {path}");
            else
                Debug.LogError($"[Beambloom] Windows build failed: {report.summary.result}");
        }
    }
}
