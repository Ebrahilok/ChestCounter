using System.Diagnostics;
using System.Text;
using ChestCounter;

/// <summary>
/// ChestCounter para Linux (Fortnite con Proton/Wine). El mismo núcleo que la versión de Windows, sin ventana:
/// vigila los replays, guarda el historial, sincroniza la party, escribe el informe HTML y sirve la página
/// del overlay/OBS en http://localhost:7373. El estado se muestra en la terminal.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            ErrorLog.Write("Unexpected error", e.ExceptionObject);
            Console.WriteLine(L.T("Error inesperado: ", "Unexpected error: ") + e.ExceptionObject);
        };

        string? dataDir = null, demosArg = null, importDir = null;
        var once = false;
        var openReport = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--data" or "--demos" or "--import" && i + 1 >= args.Length)
            {
                Console.WriteLine("  " + L.F("Falta el valor de {0} (ver --help).", "Missing value for {0} (see --help).", args[i]));
                return 1;
            }
            switch (args[i])
            {
                case "--data": dataDir = args[++i]; break;
                case "--demos": demosArg = args[++i]; break;
                case "--import": importDir = args[++i]; break;
                case "--once": once = true; break;
                case "--report": openReport = true; break;
                case "-h":
                case "--help":
                    Console.WriteLine(L.T("""
                        Contador de cofres de Fortnite (Linux)

                        Uso: chestcounter [opciones]
                          (sin opciones)       vigila tus partidas; overlay/OBS en http://localhost:7373 ; Ctrl+C para salir
                          --once               analiza los replays terminados, escribe el informe y sale
                          --report             abre el informe en el navegador y sale
                          --import <carpeta>   copia el historial de Windows (%APPDATA%\ChestCounter) a Linux
                          --demos <carpeta>    carpeta de replays (por defecto se busca en el prefijo de Proton/Wine)
                          --data <carpeta>     carpeta de datos (por defecto ~/.config/ChestCounter)
                        """, """
                        Fortnite Chest Counter (Linux)

                        Usage: chestcounter [options]
                          (no options)         watch your matches; overlay/OBS at http://localhost:7373 ; Ctrl+C to quit
                          --once               analyze the finished replays, write the report and quit
                          --report             open the report in the browser and quit
                          --import <folder>    copy the Windows history (%APPDATA%\ChestCounter) to Linux
                          --demos <folder>     replays folder (default: searched in the Proton/Wine prefix)
                          --data <folder>      data folder (default ~/.config/ChestCounter)
                        """));
                    return 0;
            }
        }

        dataDir ??= Store.DefaultFolder();
        if (importDir != null)
        {
            return Import(importDir, dataDir);
        }

        var store = new Store(dataDir);
        ErrorLog.FilePath = store.ErrorLogPath;
        if (openReport)
        {
            return OpenInBrowser(store.ReportPath) ? 0 : 1;
        }

        using var instance = new Mutex(false, AppInfo.InstanceMutexFor(dataDir));
        if (!AcquireInstance(instance))
        {
            Console.WriteLine("  " + L.T("El contador ya está abierto en otra terminal.", "The counter is already running in another terminal."));
            return 0;
        }

        var config = store.LoadConfig();
        var firstRun = config == null;
        config ??= new Config();
        L.Use(config.Language);

        // La ruta de Windows (C:\Users\...) no existe aquí: se busca la carpeta Demos dentro del prefijo de Proton/Wine.
        if (demosArg != null)
        {
            config.DemosFolder = demosArg;
        }
        else if (string.IsNullOrWhiteSpace(config.DemosFolder) || !Directory.Exists(config.DemosFolder))
        {
            var found = FindDemosFolder();
            if (found == null)
            {
                Console.WriteLine("  " + L.T(
                    "No encuentro la carpeta de replays de Fortnite. Indícala con --demos <carpeta> (…/drive_c/users/<usuario>/AppData/Local/FortniteGame/Saved/Demos).",
                    "Fortnite's replays folder was not found. Pass it with --demos <folder> (…/drive_c/users/<user>/AppData/Local/FortniteGame/Saved/Demos)."));
                return 1;
            }
            config.DemosFolder = found;
        }
        // Sin auto-actualización en Linux: el actualizador descarga el .exe de Windows.
        config.UpdateMode = "off";
        if (firstRun)
        {
            config.ThanksShown = true;
        }
        store.SaveConfig(config);

        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        store.LoadPrizeNames();
        var data = store.LoadData();
        store.BackupDaily();
        var tracker = new Tracker(store, config, data);
        var reanalyzing = tracker.UpgradeIfNeeded();

        Console.WriteLine();
        Console.WriteLine($"  ChestCounter {AppInfo.Version} · Linux");
        Console.WriteLine("  " + L.F("Replays: {0}", "Replays: {0}", config.DemosFolder));
        Console.WriteLine("  " + L.F("Datos:   {0}", "Data:    {0}", dataDir));

        if (once)
        {
            tracker.Scan(ignoreQuietPeriod: true);
            while (tracker.IsAnalyzing)
            {
                while (tracker.IsAnalyzing) Thread.Sleep(500);
                tracker.Scan(ignoreQuietPeriod: true);
            }
            ReportWriter.WriteAll(store, config, data);
            tracker.PrintSummary();
            Console.WriteLine(L.F("  Informe: {0}", "  Report: {0}", store.ReportPath));
            return 0;
        }

        var monitor = new ChestCounter.Monitor(store, config, data, tracker, dataDir);
        if (reanalyzing)
        {
            monitor.SetNotice(L.T("Nueva versión del análisis: se vuelven a leer los replays (sin duplicados).",
                "New analysis version: the replays are read again (no duplicates)."));
        }

        var port = config.ObsPort > 0 ? config.ObsPort : ObsServer.DefaultPort;
        Console.WriteLine("  " + L.F("Overlay/OBS: http://localhost:{0}", "Overlay/OBS: http://localhost:{0}", port));
        Console.WriteLine("  " + L.F("Informe:     {0}", "Report:      {0}", store.ReportPath));
        Console.WriteLine("  " + L.T("Ctrl+C para salir.", "Ctrl+C to quit."));
        Console.WriteLine();

        string? lastLine = null, lastParty = null, lastNotice = null;
        var gate = new object();
        monitor.Changed += state =>
        {
            lock (gate)
            {
                var line = StatusLine(state);
                if (line != lastLine)
                {
                    lastLine = line;
                    Console.WriteLine($"  [{DateTime.Now:HH:mm:ss}] {line}");
                }
                if (state.Notice != lastNotice)
                {
                    lastNotice = state.Notice;
                    if (state.Notice is { Length: > 0 } n) Console.WriteLine("  · " + n);
                }
                var party = PartyLine(state.Party);
                if (party != lastParty)
                {
                    lastParty = party;
                    if (party != null) Console.WriteLine("  " + party);
                }
            }
        };

        var quit = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Set(); };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => quit.Set();
        monitor.CloseRequested += quit.Set;

        monitor.Start();
        quit.Wait();
        monitor.Stop();
        Console.WriteLine("  " + L.T("Hasta luego.", "Bye."));
        return 0;
    }

    private static string StatusLine(MonitorState s)
    {
        var sb = new StringBuilder();
        sb.Append(L.F("Total {0} · hoy {1}", "Total {0} · today {1}", s.View.Total, s.Stats.Today));
        if (s.Recent.FirstOrDefault() is { } last)
        {
            if (last.Live)
            {
                sb.Append(L.F(" · EN CURSO: {0} cofres", " · LIVE: {0} chests", last.Counted));
            }
            else
            {
                sb.Append(L.F(" · última: {0} cofres ({1}{2})", " · last: {0} chests ({1}{2})",
                    last.Counted, last.Mode, last.Placement is { } p ? $", #{p}" : ""));
            }
        }
        if (s.Refreshing) sb.Append(L.T(" · analizando…", " · analyzing…"));
        return sb.ToString();
    }

    private static string? PartyLine(PartyView? p)
    {
        if (p == null) return null;
        var members = string.Join(", ", p.Members.Select(m => $"{m.Name} {m.Today}/{m.Total}"));
        var line = L.F("Party {0}: {1}", "Party {0}: {1}", p.Code, members);
        if (p.Error is { Length: > 0 } e) line += " · " + e;
        if (p.WebUrl != null) line += "\n  " + L.F("Web de la party: {0}", "Party website: {0}", p.WebUrl);
        return line;
    }

    /// <summary>Busca …/FortniteGame/Saved/Demos en los prefijos de Proton/Wine habituales (Epic, Heroic, Lutris, Steam).</summary>
    private static string? FindDemosFolder()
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
    private static int Import(string from, string to)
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

    private static bool OpenInBrowser(string path)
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

    private static bool AcquireInstance(Mutex m)
    {
        try { return m.WaitOne(TimeSpan.Zero); }
        catch (AbandonedMutexException) { return true; }
    }
}
