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
                if (Git(root, "rev-parse --is-shallow-repository") != "false") return 0;
                return int.TryParse(Git(root, "rev-list --first-parent --count HEAD"), out int count)
                    && count > 0 ? count : 0;
            }
            catch (Exception) { return 0; }
        }

        static string Git(string root, string args)
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", args)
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
