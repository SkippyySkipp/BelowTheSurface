using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace BelowTheSurface.Editor
{
    public static class CoopBuild
    {
        private const string Ocean = "Assets/BelowTheSurface/Scenes/OceanTest.unity";

        [MenuItem("Below The Surface/Co-op/Build Linux server")]
        public static void LinuxServer()
        {
            Build(BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server,
                Path.GetFullPath("CoopHost/Build/BelowTheSurfaceServer"));
        }

        [MenuItem("Below The Surface/Co-op/Build Windows client")]
        public static void WindowsClient()
        {
            Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player,
                Path.GetFullPath("Builds/CoopClient/BelowTheSurface.exe"));
        }

        // Only the isolated desktop QA project can produce the local campaign player.
        // This symbol is never added to PlayerSettings or to either shipping build.
        public static void WindowsCampaignStudy()
        {
            if (!UnityEngine.Application.isBatchMode || PlayerSettings.companyName != "UnchartedPlayerQA")
                throw new BuildFailedException("Campaign studies require a separate UnchartedPlayerQA batch project.");
            Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player,
                Path.GetFullPath("Builds/CampaignStudy/BelowTheSurface.exe"),
                study: true);
        }

        internal static void Build(BuildTarget target, StandaloneBuildSubtarget subtarget, string output,
            BuildOptions extra = BuildOptions.None, bool study = false)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException($"Install Unity Build Support for {target} before building.");
            string destination = Path.GetDirectoryName(output) ?? throw new InvalidOperationException(output);
            Directory.CreateDirectory(destination);
            var scenes = subtarget == StandaloneBuildSubtarget.Server ? new[] { Ocean }
                : new[] { "Assets/Scenes/LoadingScreen.unity", Ocean };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, target = target,
                extraScriptingDefines = study ? new[] { "BTS_LOCAL_CAMPAIGN_STUDY" } : Array.Empty<string>(),
                subtarget = (int)subtarget, locationPathName = output, options = BuildOptions.StrictMode | extra });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Co-op build failed: {report.summary.result}.");
            File.Copy("Assets/CreditsNProof/Credits.txt", Path.Combine(destination, "Credits.txt"), true);
        }
    }
}
