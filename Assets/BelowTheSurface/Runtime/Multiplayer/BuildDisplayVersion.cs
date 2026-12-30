using System;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // Build marketing version only. Never use this for save identity or network compatibility.
    public static class BuildDisplayVersion
    {
        public const string Base = "0.9.0";
        public static string Display
        {
            get
            {
#if UNITY_EDITOR
                var revision = GitRevision();
                return revision > 0 ? $"v{Base} Beta · r{revision} (Editor)" : $"v{Base} Beta (Editor)";
#else
                if (Version.TryParse(Application.version, out var version) &&
                    version.Revision >= 0 && version.ToString(3) == Base)
                    return $"v{Base} Beta · r{version.Revision}";
                return "v" + Application.version;
#endif
            }
        }

#if UNITY_EDITOR
        // First-parent history gives release branch revisions a monotonic count for normal
        // fast-forward pushes and merges. Repeated builds from the same commit keep the revision.
        public static int GitRevision()
        {
            try
            {
                string root = System.IO.Path.GetDirectoryName(Application.dataPath);
                foreach (var executable in GitExecutables())
                {
                    try
                    {
                        if (Git(executable, root, "rev-parse --is-shallow-repository") != "false") continue;
                        if (int.TryParse(Git(executable, root, "rev-list --first-parent --count HEAD"), out int count) && count > 0)
                            return count;
                    }
                    catch (Exception) { /* Try the next installed Git. */ }
                }
                return 0;
            }
            catch (Exception) { return 0; }
        }

        // Unity Hub can launch the editor without the developer shell's Git PATH.
        // Use standard Git installations, then the installed GitHub Desktop bundled client.
        static System.Collections.Generic.IEnumerable<string> GitExecutables()
        {
            yield return "git";
            foreach (var programFiles in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            {
                var git = System.IO.Path.Combine(programFiles, "Git", "cmd", "git.exe");
                if (System.IO.File.Exists(git)) yield return git;
            }
            var desktop = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GitHubDesktop");
            if (!System.IO.Directory.Exists(desktop)) yield break;
            var apps = System.IO.Directory.GetDirectories(desktop, "app-*");
            Array.Sort(apps, StringComparer.OrdinalIgnoreCase);
            for (int i = apps.Length - 1; i >= 0; i--)
            {
                var git = System.IO.Path.Combine(apps[i], "resources", "app", "git", "cmd", "git.exe");
                if (System.IO.File.Exists(git)) yield return git;
            }
        }
        static string Git(string executable, string root, string args)
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable, args)
            {
                WorkingDirectory = root,
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
            });
            if (process == null) return "";
            if (!process.WaitForExit(3000))
            {
                process.Kill();
                return "";
            }
            return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd().Trim() : "";
        }

        public static string StampedVersion(string fallback)
        {
            int revision = GitRevision();
            return revision > 0 ? Base + "." + revision : fallback;
        }
#endif
    }
}
