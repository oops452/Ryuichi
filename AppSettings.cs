using System;
using System.IO;

namespace KantanIpFileShare;

internal static class AppSettings
{
    private static string SettingsFile =>
        Path.Combine(AppPaths.AppDataDir, "receive_dir.txt");

    public static string LoadReceiveDir()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                string dir = File.ReadAllText(SettingsFile).Trim();

                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                {
                    return dir;
                }
            }
        }
        catch
        {
        }

        return AppPaths.DefaultReceiveDir;
    }

    public static void SaveReceiveDir(string dir)
    {
        AppPaths.EnsureBaseFolders();
        File.WriteAllText(SettingsFile, dir);
    }
}
