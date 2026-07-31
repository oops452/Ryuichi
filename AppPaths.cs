using System;
using System.IO;

namespace KantanIpFileShare;

internal static class AppPaths
{
    public static string AppDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KantanIpFileShare");

    public static string LogDir =>
        Path.Combine(AppDataDir, "logs");

    public static string DefaultReceiveDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "かんたんIPファイル共有_受信");

    public static void EnsureBaseFolders()
    {
        Directory.CreateDirectory(AppDataDir);
        Directory.CreateDirectory(LogDir);
        Directory.CreateDirectory(DefaultReceiveDir);
    }
}
