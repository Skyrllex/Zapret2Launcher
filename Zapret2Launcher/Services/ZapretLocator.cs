using System.IO;

namespace Zapret2Launcher.Services;

public static class ZapretLocator
{
    public static readonly string[] SubDirs =
    {
        @"zapret2\windows-x86_64",
        @"zapret2\windows-x86",
        @"zapret2\windows-x86\windows-x86_64",
        @"zapret2\binaries\windows-x86_64",
        @"zapret2\binaries\windows-x86",
        @"zapret2\binaries\windows64",
        @"zapret2\binaries\windows",
        @"zapret2",                         
        @"zapret2-v1.0.9\zapret2-v1.0.9\binaries\windows-x86_64",
        @"zapret2-v1.0.9\zapret2-v1.0.9\binaries\windows-x86",
        @"zapret2-v1.0.9\binaries\windows-x86_64",
        @"zapret2-v1.0.9\binaries\windows-x86",
    };

    public static bool Is64Bit => Environment.Is64BitOperatingSystem;

    public static string? FindRoot(string baseDir)
    {

        foreach (var sub in SubDirs)
        {
            var dir = Path.Combine(baseDir, sub);
            var exe = Path.Combine(dir, "winws2.exe");
            if (!File.Exists(exe)) continue;


            var cur = dir;
            for (int depth = 0; depth < 5 && cur != null; depth++)
            {
                if (Directory.Exists(Path.Combine(cur, "lua")) &&
                    Directory.Exists(Path.Combine(cur, "files")))
                    return cur;
                cur = Directory.GetParent(cur)?.FullName;
            }

            return dir;
        }


        try
        {
            foreach (var f in Directory.EnumerateFiles(baseDir, "winws2.exe",
                         SearchOption.AllDirectories))
            {
                var dir = Path.GetDirectoryName(f)!;
                var cur = dir;
                for (int depth = 0; depth < 5 && cur != null; depth++)
                {
                    if (Directory.Exists(Path.Combine(cur, "lua")) &&
                        Directory.Exists(Path.Combine(cur, "files")))
                        return cur;
                    cur = Directory.GetParent(cur)?.FullName;
                }
                return dir;
            }
        }
        catch (Exception ex)
        {
            Log.Error("ZapretLocator.FindRoot", ex);
        }
        return null;
    }


    public static string? FindWinwsExe(string zapretRoot)
    {
        if (string.IsNullOrEmpty(zapretRoot)) return null;

        var direct = Path.Combine(zapretRoot, "winws2.exe");
        if (File.Exists(direct)) return direct;


        foreach (var sub in new[]
        {
            "windows-x86_64", "windows-x86",
            @"binaries\windows-x86_64", @"binaries\windows-x86",
            @"binaries\windows64", @"binaries\windows"
        })
        {
            var p = Path.Combine(zapretRoot, sub, "winws2.exe");
            if (File.Exists(p)) return p;
        }

        try
        {
            return Directory.EnumerateFiles(zapretRoot, "winws2.exe",
                       SearchOption.AllDirectories).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Log.Error("ZapretLocator.FindWinwsExe", ex);
            return null;
        }
    }

    public static string UpdateTarget(string baseDir, bool prefer64 = true)
    {
        var arch = prefer64 || Is64Bit ? "windows-x86_64" : "windows-x86";
        return Path.Combine(baseDir, "zapret2", arch);
    }
}