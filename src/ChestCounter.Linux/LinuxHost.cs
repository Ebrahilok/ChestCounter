using System.Diagnostics;

namespace ChestCounter;

/// <summary>Lo propio de Linux que comparten la versión de terminal y la de ventana: replays de Proton, importar de Windows, abrir enlaces.</summary>
public static class LinuxHost
{
    /// <summary>Busca …/FortniteGame/Saved/Demos en los prefijos de Proton/Wine habituales (Epic, Heroic, Lutris, Steam).</summary>
    public static string? FindDemosFolder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new[]
        {
            ".local/share/com.epicgames.eglv2",
            ".var/app/com.heroicgameslauncher.hgl",
            "Games",
            ".config/heroic",
            ".local/share/lutris",
            ".local/share/Steam/steamapps/compatdata",
            ".steam/steam/steamapps/compatdata",
            ".wine",
        }.Select(r => Path.Combine(home, r)).Where(Directory.Exists);

        var candidates = new List<DirectoryInfo>();
        foreach (var root in roots)
        {
            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 12, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var dir in Directory.EnumerateDirectories(root, "Demos", options))
                {
                    if (dir.Replace('\\', '/').EndsWith("FortniteGame/Saved/Demos", StringComparison.OrdinalIgnoreCase))
                    {
                        candidates.Add(new DirectoryInfo(dir));
                    }
                }
            }
            catch
            {
                // carpeta ilegible: se sigue con las demás
            }
        }
        return candidates.OrderByDescending(d => d.LastWriteTimeUtc).FirstOrDefault()?.FullName;
    }

    /// <summary>Copia la carpeta de datos de Windows (historial, party, ajustes) a la de Linux, guardando la actual si existe.</summary>
    public static int Import(string from, string to)
    {
        if (!File.Exists(Path.Combine(from, "data.json")))
        {
            Console.WriteLine("  " + L.F("No hay data.json en {0}.", "There is no data.json in {0}.", from));
            return 1;
        }
        if (Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any())
        {
            var keep = to.TrimEnd('/') + $"-before-import-{DateTime.Now:yyyyMMdd-HHmmss}";
            Directory.Move(to, keep);
            Console.WriteLine("  " + L.F("Datos anteriores guardados en {0}", "Previous data kept in {0}", keep));
        }
        CopyDir(from, to);
        // La carpeta de replays y el auto-arranque de Windows no sirven aquí: se buscan de nuevo al arrancar.
        var store = new Store(to);
        if (store.LoadConfig() is { } config)
        {
            config.DemosFolder = "";
            config.StartWithFortnite = false;
            config.UpdateMode = "off";
            store.SaveConfig(config);
        }
        Console.WriteLine("  " + L.F("Historial importado en {0}", "History imported into {0}", to));
        return 0;

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }

    public static bool OpenInBrowser(string path)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine("  " + L.T("Aún no hay informe: ejecuta chestcounter --once.", "No report yet: run chestcounter --once."));
            return false;
        }
        try
        {
            Process.Start(new ProcessStartInfo("xdg-open", path) { UseShellExecute = false })?.Dispose();
            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine("  " + e.Message);
            return false;
        }
    }


    /// <summary>Abre una URL o un archivo con la aplicación predeterminada (xdg-open).</summary>
    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo("xdg-open", target) { UseShellExecute = false })?.Dispose(); }
        catch { /* sin xdg-open */ }
    }

    /// <summary>
    /// Prepara la configuración para Linux: carpeta de replays (la de Windows no existe aquí) y sin auto-actualización.
    /// Devuelve null si no se encuentra la carpeta de replays.
    /// </summary>
    public static string? PrepareDemos(Config config, string? demosArg)
    {
        if (demosArg != null) config.DemosFolder = demosArg;
        else if (string.IsNullOrWhiteSpace(config.DemosFolder) || !Directory.Exists(config.DemosFolder))
        {
            var found = FindDemosFolder();
            if (found == null) return null;
            config.DemosFolder = found;
        }
        config.UpdateMode = "off"; // el actualizador descarga el .exe de Windows
        return config.DemosFolder;
    }
}
