using System;
using System.IO;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;

namespace BelowTheSurface.Editor
{
    // Covers scripted QA copies and standard Build Settings. An older copy
    // can silently strip the Lit DOTS variants even with occlusion enabled.
    internal sealed class VesselShaderCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 ||
                report.summary.GetSubtarget<StandaloneBuildSubtarget>() == StandaloneBuildSubtarget.Server) return;
            if (EditorGraphicsSettings.batchRendererGroupShaderStrippingMode != BatchRendererGroupStrippingMode.KeepAll)
                throw new BuildFailedException("GPU Resident Drawer needs BatchRendererGroup Variants set to Keep All. Sync ProjectSettings/GraphicsSettings.asset from the game project.");
        }
    }

    public static class CoopBuild
    {
        private const string Ocean = "Assets/BelowTheSurface/Scenes/OceanTest.unity";

        // Stamp both Unity's regular Build window and our scripted client/server builds.
        // Always restore the serialized settings, including if the build fails or is canceled.
        [InitializeOnLoadMethod]
        static void RegisterVersionedBuild()
        {
            BuildPlayerWindow.RegisterBuildPlayerHandler(options =>
                WithVersion(() => BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options)));
        }

        static void WithVersion(Action build)
        {
            string original = PlayerSettings.bundleVersion;
            string stamped = BuildDisplayVersion.StampedVersion(original);
            if (stamped == original)
                UnityEngine.Debug.LogWarning("No complete Git revision available; using configured version " + original);
            try
            {
                PlayerSettings.bundleVersion = stamped;
                build();
            }
            finally { PlayerSettings.bundleVersion = original; }
        }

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
            BuildReport report = null;
            WithVersion(() => report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, target = target,
                extraScriptingDefines = study ? new[] { "BTS_LOCAL_CAMPAIGN_STUDY" } : Array.Empty<string>(),
                subtarget = (int)subtarget, locationPathName = output, options = BuildOptions.StrictMode | extra }));
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Co-op build failed: {report.summary.result}.");
            File.Copy("Assets/CreditsNProof/Credits.txt", Path.Combine(destination, "Credits.txt"), true);
        }
    }
}
