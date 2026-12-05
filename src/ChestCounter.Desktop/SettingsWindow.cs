using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace ChestCounter.Desktop;

/// <summary>Ajustes: compañeros y token, qué cuenta como cofre, meta diaria, idioma y carpeta de replays.</summary>
internal static class SettingsWindow
{
    public static void Show(Window owner, Monitor monitor, Store store)
    {
        var c = monitor.Config;
        var w = Ui.Dialog(owner, L.T("Ajustes", "Settings"), 560, 820);
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(18) };
        body.Children.Add(Ui.Text(L.T("Ajustes", "Settings"), 20, Ui.Ink, FontWeight.Bold));

        // ---- Compañeros y token ------------------------------------------------------------------------------
        var team = Section(body, L.T("Compañeros", "Teammates"));
        team.Children.Add(Toggle(L.T("Mostrar compañeros (ventana e informe)", "Show teammates (window and report)"), c.ShowTeammates, monitor.SetShowTeammates));
        team.Children.Add(Toggle(L.T("Sumar sus cofres a tu total", "Add their chests to your total"), c.CountTeammateChests, monitor.SetCountTeammates,
            L.T("Tu total, tu media, tus récords y el overlay incluyen también los cofres de tus compañeros. Tu historial no cambia.",
                "Your total, average, records and overlay also include your teammates' chests. Your history does not change.")));
        team.Children.Add(Toggle(L.T("Sumar tesoros del equipo", "Include team treasures"), c.CountTeammateTreasures, on => monitor.SetCountExtra(x => x.CountTeammateTreasures = on)));
        team.Children.Add(Toggle(L.T("Token: contar cofres del equipo", "Token odds: count team chests"), c.TokenCountsTeammates, on => monitor.Change(x => x.TokenCountsTeammates = on),
            L.T("El token se comparte con el equipo: sus cofres también te dan opciones.", "The token is shared with the team: their chests give you chances too.")));
        var owners = monitor.KnownTeammates();
        if (owners.Count > 0)
        {
            team.Children.Add(Ui.Text(L.T("Ya tienen el token (sus cofres no cuentan):", "Already have the token (their chests don't count):"), 13, Ui.Muted));
            var chosen = new HashSet<string>(c.TokenOwners, StringComparer.OrdinalIgnoreCase);
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var (key, name, matches) in owners.Take(20))
            {
                var box = new CheckBox { Content = $"{name} ({L.N(matches)})", IsChecked = chosen.Contains(key), Margin = new Thickness(0, 0, 14, 0), Foreground = Ui.B(Ui.Ink) };
                box.IsCheckedChanged += (_, _) =>
                {
                    if (box.IsChecked == true) chosen.Add(key); else chosen.Remove(key);
                    monitor.SetTokenOwners(chosen);
                };
                wrap.Children.Add(box);
            }
            team.Children.Add(wrap);
        }

        // ---- Qué cuenta como cofre -------------------------------------------------------------------------------
        var extras = Section(body, L.T("Contar también como cofre", "Also count as a chest"));
        extras.Children.Add(Toggle(L.T("Cajas de munición", "Ammo boxes"), c.CountAmmoBoxes, on => monitor.SetCountExtra(x => x.CountAmmoBoxes = on)));
        extras.Children.Add(Toggle(L.T("Cajas de comida", "Food boxes"), c.CountFoodBoxes, on => monitor.SetCountExtra(x => x.CountFoodBoxes = on)));
        extras.Children.Add(Toggle(L.T("Cañones de botín", "Loot cannons"), c.CountLootCannons, on => monitor.SetCountExtra(x => x.CountLootCannons = on)));

        // ---- Meta diaria ------------------------------------------------------------------------------------------
        var goal = Section(body, L.T("Meta diaria", "Daily goal"));
        var goalRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,140") };
        goalRow.Children.Add(Ui.Text(L.T("Cofres al día (0 = sin meta)", "Chests per day (0 = no goal)"), 13, Ui.Ink));
        var goalBox = new NumericUpDown { Value = c.DailyGoal, Minimum = 0, Maximum = 100000, Increment = 50, FormatString = "0" };
        goalBox.ValueChanged += (_, _) => monitor.SetDailyGoal((int)(goalBox.Value ?? 0));
        Grid.SetColumn(goalBox, 1);
        goalRow.Children.Add(goalBox);
        goal.Children.Add(goalRow);

        // ---- Idioma ---------------------------------------------------------------------------------------------------
        var lang = Section(body, L.T("Idioma", "Language"));
        var langBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        langBox.Items.Add(L.T("Automático (el del sistema)", "Automatic (system)"));
        foreach (var (_, name) in L.Languages) langBox.Items.Add(name);
        var current = L.Languages.Select((x, i) => (x.Code, i)).FirstOrDefault(x => x.Code == c.Language);
        langBox.SelectedIndex = c.Language == null ? 0 : current.Code != null ? current.i + 1 : 0;
        langBox.SelectionChanged += (_, _) =>
        {
            var code = langBox.SelectedIndex <= 0 ? null : L.Languages[langBox.SelectedIndex - 1].Code;
            monitor.Change(x => x.Language = code);
        };
        lang.Children.Add(langBox);
        lang.Children.Add(Note(L.T("El idioma nuevo se aplica al volver a abrir el contador.", "The new language applies when the counter is opened again.")));

        // ---- Replays y datos ---------------------------------------------------------------------------------------------
        var files = Section(body, L.T("Replays y datos", "Replays and data"));
        var demos = Ui.Text(c.DemosFolder, 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap);
        files.Children.Add(Ui.Text(L.T("Carpeta de replays", "Replays folder"), 13, Ui.Ink));
        files.Children.Add(demos);
        var change = Ui.Pill(L.T("Cambiar…", "Change…"), async () =>
        {
            var picked = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = L.T("Carpeta de replays", "Replays folder"), AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
            {
                monitor.ChangeDemosFolder(path);
                demos.Text = path;
            }
        });
        change.HorizontalAlignment = HorizontalAlignment.Left;
        files.Children.Add(change);
        files.Children.Add(Ui.Text(L.T("Carpeta de datos", "Data folder"), 13, Ui.Ink));
        var dataRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        dataRow.Children.Add(Ui.Pill(L.T("Abrir", "Open"), () => LinuxHost.Open(store.Folder)));
        dataRow.Children.Add(Ui.Pill("OBS / overlay", () => LinuxHost.Open($"http://localhost:{(c.ObsPort > 0 ? c.ObsPort : ObsServer.DefaultPort)}")));
        files.Children.Add(dataRow);
        files.Children.Add(Note(store.Folder));

        body.Children.Add(Ui.Text($"Chest Counter {AppInfo.VersionText} · Linux · github.com/Ebrahilok/ChestCounter", 12, Ui.Muted));
        var close = Ui.Pill(L.T("Cerrar", "Close"), w.Close, accent: true);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(close);
        w.Content = Ui.Scroll(body);
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) w.Close(); };
        w.Show(owner);
    }

    private static StackPanel Section(StackPanel body, string title)
    {
        var rows = new StackPanel { Spacing = 8 };
        rows.Children.Add(Ui.Text(title, 15, Ui.Ink, FontWeight.Bold));
        body.Children.Add(Ui.Card(rows, new Thickness(14, 12)));
        return rows;
    }

    private static Control Toggle(string text, bool on, Action<bool> changed, string? tip = null)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var label = new StackPanel { Spacing = 2 };
        label.Children.Add(Ui.Text(text, 13, Ui.Ink, FontWeight.Normal, TextWrapping.Wrap));
        if (tip != null) label.Children.Add(Ui.Text(tip, 11, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
        row.Children.Add(label);
        var sw = new ToggleSwitch { IsChecked = on, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
        sw.IsCheckedChanged += (_, _) => changed(sw.IsChecked == true);
        Grid.SetColumn(sw, 1);
        row.Children.Add(sw);
        return row;
    }

    private static Control Note(string text) => Ui.Text(text, 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap);
}
