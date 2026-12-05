using System.Diagnostics;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using ChestCounter.Desktop;

namespace ChestCounter.Desktop;

/// <summary>
/// ChestCounter con ventana, nativo de Linux (Avalonia). El núcleo es el mismo que en Windows; la ventana se rehace aquí.
/// Datos en ~/.config/ChestCounter (mismo formato que %APPDATA%\ChestCounter).
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string? dataDir = null, demosArg = null, importDir = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--data" when i + 1 < args.Length: dataDir = args[++i]; break;
                case "--demos" when i + 1 < args.Length: demosArg = args[++i]; break;
                case "--import" when i + 1 < args.Length: importDir = args[++i]; break;
                case "-h":
                case "--help":
                    Console.WriteLine(L.T("""
                        ChestCounter (Linux, con ventana)
                          --demos <carpeta>   carpeta de replays (por defecto se busca en el prefijo de Proton/Wine)
                          --data <carpeta>    carpeta de datos (por defecto ~/.config/ChestCounter)
                          --import <carpeta>  copia el historial de Windows (%APPDATA%\ChestCounter) y sale
                        """, """
                        ChestCounter (Linux, windowed)
                          --demos <folder>    replays folder (default: searched in the Proton/Wine prefix)
                          --data <folder>     data folder (default ~/.config/ChestCounter)
                          --import <folder>   copy the Windows history (%APPDATA%\ChestCounter) and quit
                        """));
                    return 0;
            }
        }
        dataDir ??= Store.DefaultFolder();
        if (importDir != null)
        {
            return LinuxHost.Import(importDir, dataDir);
        }

        Session.DataDir = dataDir;
        Session.DemosArg = demosArg;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorLog.Write("Unexpected error", e.ExceptionObject);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}

/// <summary>Arranque de la sesión: datos, vigilancia y ventana principal.</summary>
internal static class Session
{
    public static string DataDir = "";
    public static string? DemosArg;
    public static Mutex? Instance;
}

internal sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
        // Acento cian de la app (interruptores, casillas, selección) en lugar del color del sistema.
        foreach (var key in new[] { "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
                     "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3" })
        {
            Resources[key] = Ui.Cyan;
        }
        Name = "ChestCounter";
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = Start(desktop);
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static Window Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var dataDir = Session.DataDir;
        var store = new Store(dataDir);
        ErrorLog.FilePath = store.ErrorLogPath;

        // Una sola instancia por carpeta de datos: dos contarían las mismas partidas.
        Session.Instance = new Mutex(false, AppInfo.InstanceMutexFor(dataDir));
        bool mine;
        try { mine = Session.Instance.WaitOne(TimeSpan.Zero); }
        catch (AbandonedMutexException) { mine = true; }
        if (!mine)
        {
            return Message(L.T("El contador de cofres ya está abierto.", "The chest counter is already open."));
        }

        var config = store.LoadConfig();
        var firstRun = config == null;
        config ??= new Config();
        L.Use(config.Language);
        if (LinuxHost.PrepareDemos(config, Session.DemosArg) == null)
        {
            return Message(L.T(
                "No encuentro la carpeta de replays de Fortnite.\nÁbrelo con --demos <carpeta> (…/drive_c/users/<usuario>/AppData/Local/FortniteGame/Saved/Demos).",
                "Fortnite's replays folder was not found.\nStart it with --demos <folder> (…/drive_c/users/<user>/AppData/Local/FortniteGame/Saved/Demos)."));
        }
        if (firstRun) config.ThanksShown = true;
        store.SaveConfig(config);

        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        store.LoadPrizeNames();
        var data = store.LoadData();
        store.BackupDaily();
        var tracker = new Tracker(store, config, data);
        var reanalyzing = tracker.UpgradeIfNeeded();

        var monitor = new Monitor(store, config, data, tracker, dataDir);
        if (reanalyzing)
        {
            monitor.SetNotice(L.T("Nueva versión del análisis: se vuelven a leer los replays (sin duplicados).",
                "New analysis version: the replays are read again (no duplicates)."));
        }
        var window = new MainWindow(monitor, store);
        desktop.ShutdownRequested += (_, _) => monitor.Stop();
        monitor.CloseRequested += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => window.Close());
        monitor.Start();
        return window;
    }

    private static Window Message(string text)
    {
        var w = Ui.Dialog(null, "ChestCounter", 460, 200);
        w.Content = new Avalonia.Controls.Border
        {
            Padding = new Thickness(24),
            Child = Ui.Text(text, 14, null, Avalonia.Media.FontWeight.Normal, Avalonia.Media.TextWrapping.Wrap),
        };
        return w;
    }
}

/// <summary>Icono de la app (el mismo .ico de Windows).</summary>
internal static class AppAssets
{
    private static WindowIcon? _icon;

    public static WindowIcon? Icon
    {
        get
        {
            if (_icon != null) return _icon;
            try { _icon = new WindowIcon(AssetLoader.Open(new Uri("avares://chestcounter-desktop/Assets/app.ico"))); }
            catch { /* sin icono */ }
            return _icon;
        }
    }
}
