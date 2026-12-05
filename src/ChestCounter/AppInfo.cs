namespace ChestCounter;

/// <summary>Version, GitHub repository and names shared by the tool's processes.</summary>
public static class AppInfo
{
    public static Version Version { get; } = typeof(AppInfo).Assembly.GetName().Version ?? new Version(1, 0, 0);

    /// <summary>
    /// La versión de Windows corriendo en Linux con Wine. Wine dibuja los emojis fuera del plano básico (💎 🏆 🎯, dos
    /// unidades UTF-16) como dos cuadros: ahí se usan símbolos equivalentes del plano básico (ver <see cref="Emoji"/>).
    /// </summary>
    public static bool UnderWine { get; } = DetectWine();

    /// <summary>El emoji, o en Wine su equivalente que sí se dibuja.</summary>
    public static string Emoji(string emoji, string wineFallback) => UnderWine ? wineFallback : emoji;

    private static bool DetectWine()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try { return GetProcAddress(GetModuleHandle("ntdll.dll"), "wine_get_version") != IntPtr.Zero; }
        catch { return false; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string name);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Ansi, BestFitMapping = false)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);

    public static string VersionText => $"{Version.Major}.{Version.Minor}.{Math.Max(0, Version.Build)}";

    public const string Repo = "Ebrahilok/ChestCounter"; // fork (el original es xdoofy92/ChestCounter)
    public static string RepoUrl => "https://github.com/" + Repo;
    public static string IssuesUrl => RepoUrl + "/issues";

    /// <summary>Path of ChestCounter.exe when running as the published exe (null under "dotnet ChestCounter.dll").</summary>
    public static string? ExePath
    {
        get
        {
            var p = Environment.ProcessPath;
            return p != null && Path.GetFileName(p).Equals("ChestCounter.exe", StringComparison.OrdinalIgnoreCase) ? p : null;
        }
    }

    // Names of the per-user kernel objects that let the processes find each other.
    /// <summary>One instance per data folder (the normal folder, or a test folder given with --data).</summary>
    public static string InstanceMutexFor(string dataDir)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(dataDir).TrimEnd('\\', '/').ToLowerInvariant()));
        // En Linux «Local\» es por sesión de terminal: dos contadores abiertos desde sitios distintos no se verían.
        var scope = OperatingSystem.IsWindows() ? @"Local\" : @"Global\";
        return scope + "ChestCounter.Instance." + Convert.ToHexString(hash, 0, 8);
    }
    public const string StandbyMutex = @"Local\ChestCounter.Standby";
    public const string StandbyStopEvent = @"Local\ChestCounter.StandbyStop";
}
