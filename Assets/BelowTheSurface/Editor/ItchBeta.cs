using System;
using System.IO;
using System.Text.RegularExpressions;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace BelowTheSurface.Editor
{
    public sealed class ItchBeta : EditorWindow
    {
        const string Menu = "Below The Surface/Private Beta/";
        const string TargetKey = "BTS.Itch.WindowsTarget";
        const string Channel = ":windows-beta";
        static string Butler => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BelowTheSurface", "Tools", "butler", "butler.exe");
        static string Target => EditorPrefs.GetString(TargetKey, "https://bloxzstop.itch.io/below-the-surface-beta");
        string project;

        [MenuItem(Menu + "Setup")]
        static void Setup() => GetWindow<ItchBeta>("Private Beta");
        void OnEnable() => project = Target;

        static string Slug(string value)
        {
            var match = Regex.Match(value.Trim().TrimEnd('/'),
                @"^https://([a-z0-9][a-z0-9-]*)\.itch\.io/([a-z0-9][a-z0-9-]*)$");
            return match.Success ? match.Groups[1].Value + "/" + match.Groups[2].Value : "";
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Create a Downloadable game on itch.io. Set Visibility to Restricted and save. Only give keys to testers. Check that access stays restricted before uploading.", MessageType.Info);
            if (!File.Exists(Butler)) EditorGUILayout.HelpBox("Install butler.exe in " + Path.GetDirectoryName(Butler), MessageType.Warning);
            else if (GUILayout.Button("Sign in to itch.io with Butler"))
                Process.Start(new ProcessStartInfo(Butler,"login"){UseShellExecute=true});
            EditorGUILayout.LabelField("Game URL  (https://username.itch.io/game-name)");
            project = EditorGUILayout.TextField(project ?? "");
            using (new EditorGUI.DisabledScope(Slug(project) == ""))
                if (GUILayout.Button("Save project on this PC")) EditorPrefs.SetString(TargetKey,project.Trim());
            EditorGUILayout.LabelField("Upload destination", Slug(Target)+Channel);
            if (GUILayout.Button("Build player beta locally")) BuildLocal();
            if (GUILayout.Button("Build local developer sandbox")) Developer();
            using (new EditorGUI.DisabledScope(Slug(Target)=="" || project.Trim()!=Target || !File.Exists(Butler)))
                if (GUILayout.Button("Build and upload player beta")) Upload();
        }

        [MenuItem(Menu + "Build player beta locally")]
        public static void BuildLocal() => Build(false,false);
        [MenuItem(Menu + "Build developer sandbox locally")]
        public static void Developer() => Build(true,false);
        [MenuItem(Menu + "Build and upload player beta")]
        static void Upload() => Build(false,true);

        static void Build(bool dev,bool upload)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                BuildPipeline.isBuildingPlayer || EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new BuildFailedException("Stop Play, wait for compilation and select Windows x64 first.");
            if (PlayerSettings.companyName != BetaSaves.Company || PlayerSettings.productName != BetaSaves.Player)
                throw new BuildFailedException("Save identity changed. Keep company and product names unchanged. Change Version only.");
            var target = Slug(Target);
            if (upload && (dev || target=="" || !File.Exists(Butler)))
            {
                Setup();
                return;
            }
            if (upload && !EditorUtility.DisplayDialog("Confirm private beta",
                "Confirm the page is Restricted. Upload a new Windows build to " + target + Channel + "?",
                "Build and upload","Cancel")) return;
            var stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)
                + "-" + Guid.NewGuid().ToString("N").Substring(0,6);
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BelowTheSurface", "Builds", stamp);
            string dir=Path.Combine(root,dev?"Developer":"Windows");
            var exe=Path.Combine(dir,"BelowTheSurface.exe");
            try
            {
                if(dev) PlayerSettings.productName=BetaSaves.Developer;
                CoopBuild.Build(BuildTarget.StandaloneWindows64,StandaloneBuildSubtarget.Player,exe,
                    dev ? BuildOptions.Development : BuildOptions.None);
            }
            finally
            {
                if(dev) PlayerSettings.productName=BetaSaves.Player;
            }
            var data=Path.Combine(dir,"BelowTheSurface_Data");
            var info=File.ReadAllLines(Path.Combine(data,"app.info"));
            if(info.Length<2 || info[0]!=BetaSaves.Company || info[1]!=(dev?BetaSaves.Developer:BetaSaves.Player))
                throw new BuildFailedException("Unexpected save identity in built app.info. Upload stopped.");
            if(!dev)
            {
                File.WriteAllText(Path.Combine(data,BetaSaves.Stamp),stamp);
                foreach(var folder in Directory.GetDirectories(dir))
                    if(Regex.IsMatch(Path.GetFileName(folder), "(?i)DoNotShip|DontShip|BurstDebugInformation"))
                    Directory.Move(folder,Path.Combine(root,Path.GetFileName(folder)));
                foreach(var file in Directory.GetFiles(dir,"*",SearchOption.AllDirectories))
                    if(Regex.IsMatch(file,@"(?i)(\.reg|\.bts(\.bak)?|\.pem|\.key|\.pfx|\.env|\.log|\.zip)$"))
                        throw new BuildFailedException("Review unexpected file before upload: "+file);
            }
            Debug.Log("Built " + exe);
            if(!upload)
            {
                if(!Application.isBatchMode) EditorUtility.RevealInFinder(exe);
                return;
            }
            var args="push \""+dir+"\" "+target+Channel+" --userversion "+stamp;
            using(var p=Process.Start(new ProcessStartInfo(Butler,args){UseShellExecute=false,WorkingDirectory=root}))
            {
                try
                {
                    while(!p.WaitForExit(500))
                        EditorUtility.DisplayProgressBar("Uploading beta",target+Channel+"  "+stamp,.5f);
                    if(p.ExitCode!=0) throw new BuildFailedException("Butler failed. Check login and project URL. Local build: "+dir);
                }
                finally { EditorUtility.ClearProgressBar(); }
            }
            EditorUtility.DisplayDialog("Butler upload complete","Check itch.io for processing and Windows availability. Version "+stamp,"OK");
        }
    }
}
