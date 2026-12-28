using System;
using System.IO;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // PlayerPrefs is keyed by company/product on Windows. These are save IDs,
    // not display versions. Keep the shipped 0.9.0 identity for future patches.
    public static class BetaSaves
    {
        public const string Company = "2 Idiots";
        public const string Player = "BelowTheSurface (0.9.0 Beta)";
        public const string Developer = "BelowTheSurface Dev Sandbox";
        public const string Stamp = "bts-beta-version.txt";

        public static string Release
        {
            get
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
                try
                {
                    var file = Path.Combine(Application.dataPath, Stamp);
                    if (File.Exists(file)) return File.ReadAllText(file).Trim();
                }
                catch (IOException) { }
#endif
                return "";
            }
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void BeforeUpdate()
        {
            if (Application.companyName != Company ||
                (Application.productName != Player && Application.productName != Developer)) return;
            try
            {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BelowTheSurface", "Safety", Application.productName);
                string target = Path.Combine(root, Application.buildGUID);
                if (Directory.Exists(target)) return;
                Directory.CreateDirectory(root);
                string work = Path.Combine(root, ".pending-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                var prefs = @"HKCU\Software\" + Company + "\\" + Application.productName;
                string output = Path.Combine(work, "PlayerPrefs.reg");
                // New installations may have no PlayerPrefs key yet.
                if (RunRegistry("query \"HKCU\\Software\\" + Company + "\" /k /e /f \"" + Application.productName + "\""))
                {
                    if (!RunRegistry("export \"" + prefs + "\" \"" + output + "\"") ||
                        !File.Exists(output) || new FileInfo(output).Length < 50)
                        throw new IOException("Unable to export player preferences.");
                }
                string snapshots = Path.Combine(Application.persistentDataPath, "ExpeditionBackups");
                if (Directory.Exists(snapshots))
                {
                    var dest = Directory.CreateDirectory(Path.Combine(work,"ExpeditionBackups"));
                    foreach (var file in Directory.GetFiles(snapshots, "*.bts*"))
                        File.Copy(file, Path.Combine(dest.FullName, Path.GetFileName(file)));
                }
                File.WriteAllText(Path.Combine(work, "version.txt"), Application.version + " " + Release);
                Directory.Move(work, target);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Pre-update save backup failed. The original files were not moved. " + error.Message);
            }
        }

        static bool RunRegistry(string args)
        {
            var info = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"reg.exe"), args)
                { UseShellExecute = false, CreateNoWindow = true };
            using (var child = System.Diagnostics.Process.Start(info))
            {
                if (!child.WaitForExit(10000)) throw new IOException("Timed out backing up preferences.");
                return child.ExitCode == 0;
            }
        }
#endif
    }
}
