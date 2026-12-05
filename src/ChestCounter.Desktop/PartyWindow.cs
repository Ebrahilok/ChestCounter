using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace ChestCounter.Desktop;

/// <summary>
/// Party: sin party, crear o unirse con un código; con party, «Estado de la party» (cofres de cada miembro) y
/// «Partidas juntos» (cada partida con los cofres exactos de cada uno). Se actualiza sola mientras está abierta.
/// </summary>
internal sealed class PartyWindow : Window
{
    private static PartyWindow? _open;
    private readonly Monitor _monitor;
    private readonly Func<PartyView?> _view;
    private readonly ContentControl _body = new();
    private string _signature = "\0";
    private int _tab;
    private bool _busy;
    private string? _error;
    private string _code = "";

    public static void Show(Window owner, Monitor monitor, Func<PartyView?> view)
    {
        if (_open != null)
        {
            _open.Activate();
            return;
        }
        _open = new PartyWindow(monitor, view);
        _open.Closed += (_, _) => _open = null;
        _open.Show(owner);
    }

    private PartyWindow(Monitor monitor, Func<PartyView?> view)
    {
        _monitor = monitor;
        _view = view;
        Title = "Party";
        Width = 560;
        Height = 760;
        MinWidth = 420;
        MinHeight = 400;
        Background = Ui.B(Ui.Bg);
        FontFamily = Ui.Font;
        Icon = AppAssets.Icon;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = Ui.Scroll(_body);
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(); };
        Rebuild(force: true);
        DispatcherTimer.Run(() =>
        {
            Rebuild();
            return IsVisible;
        }, TimeSpan.FromSeconds(1));
    }

    private void Rebuild(bool force = false)
    {
        var v = _view();
        var signature = v == null ? $"none|{_busy}|{_error}"
            : $"{_tab}|{_busy}|{_error}|{v.Syncing}|{v.Error}|{v.LastSyncUtc:O}|"
              + string.Join("|", v.Members.Select(m => $"{m.Name},{m.Today},{m.Total},{m.Matches},{m.Together},{m.LastSync:O}"))
              + string.Join(";", v.Games.Select(g => $"{g.StartUtc:O},{string.Join(",", g.Players.Select(p => $"{p.Name}={p.Chests}{p.Exact}"))}"));
        if (!force && signature == _signature) return;
        _signature = signature;

        var body = new StackPanel { Spacing = 10, Margin = new Thickness(18) };
        if (v == null) BuildJoin(body);
        else BuildParty(body, v);
        if (_error != null) body.Children.Add(Ui.Text(_error, 13, Ui.Coral, FontWeight.Normal, TextWrapping.Wrap));
        _body.Content = body;
    }

    // ---- Sin party ------------------------------------------------------------------------------------------

    private void BuildJoin(StackPanel body)
    {
        body.Children.Add(Ui.Text(L.T("Jugar en party", "Play as a party"), 20, Ui.Ink, FontWeight.Bold));
        body.Children.Add(Ui.Text(L.T("Juega con tus amigos y ved exactamente cuántos cofres abrió cada uno. Cada miembro sube los cofres de su propio replay, así que el número es exacto en vez del «N+» que se ve desde el tuyo.",
            "Play with your friends and see exactly how many chests each of you opened. Every member uploads the chests from their own replay, so the number is exact instead of the “N+” seen from yours."), 13, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
        var key = _monitor.ShownProfileKey;
        var name = _monitor.ShownProfileName;
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(name))
        {
            body.Children.Add(Ui.Text(L.T("Primero juega una partida con el contador abierto: hace falta saber cuál es tu cuenta de Epic.",
                "Play a match with the counter open first: it needs to know your Epic account."), 13, Ui.Amber, FontWeight.Normal, TextWrapping.Wrap));
            return;
        }
        body.Children.Add(Ui.Text(L.F("Entras como {0}.", "You join as {0}.", name), 13, Ui.Ink));

        var create = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var createText = new StackPanel();
        createText.Children.Add(Ui.Text(L.T("Crear una party nueva", "Create a new party"), 14, Ui.Ink, FontWeight.Bold));
        createText.Children.Add(Ui.Text(L.T("Te da un código para tus amigos", "Gives you a code for your friends"), 12, Ui.Muted));
        create.Children.Add(createText);
        var createButton = Ui.Pill(L.T("Crear", "Create"), () => Run(() => _monitor.Party.CreateAsync(key, name)), accent: true);
        createButton.IsEnabled = !_busy;
        Grid.SetColumn(createButton, 1);
        create.Children.Add(createButton);
        body.Children.Add(Ui.Card(create));

        var join = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var box = new TextBox { Text = _code, MaxLength = 8, PlaceholderText = "ABC123", FontSize = 16, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
        box.TextChanged += (_, _) => _code = (box.Text ?? "").ToUpperInvariant();
        var joinBox = new StackPanel { Spacing = 6 };
        joinBox.Children.Add(Ui.Text(L.T("Unirse con un código", "Join with a code"), 14, Ui.Ink, FontWeight.Bold));
        joinBox.Children.Add(box);
        join.Children.Add(joinBox);
        void DoJoin()
        {
            var code = _code.Trim();
            if (code.Length < 4)
            {
                _error = L.T("Escribe el código que te pasó tu amigo.", "Type the code your friend gave you.");
                Rebuild(force: true);
                return;
            }
            Run(() => _monitor.Party.JoinAsync(code, key, name));
        }
        var joinButton = Ui.Pill(L.T("Unirse", "Join"), DoJoin);
        joinButton.IsEnabled = !_busy;
        joinButton.VerticalAlignment = VerticalAlignment.Bottom;
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) DoJoin(); };
        Grid.SetColumn(joinButton, 1);
        join.Children.Add(joinButton);
        body.Children.Add(Ui.Card(join));
    }

    // ---- Con party -------------------------------------------------------------------------------------------

    private void BuildParty(StackPanel body, PartyView v)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.Text(L.F("Party {0}", "Party {0}", v.Code), 20, Ui.Ink, FontWeight.Bold));
        var copy = Ui.Pill(L.T("Copiar código", "Copy code"), async () =>
        {
            if (Clipboard is { } cb) await cb.SetTextAsync(v.Code);
        });
        Grid.SetColumn(copy, 1);
        head.Children.Add(copy);
        body.Children.Add(head);
        if (v.WebUrl != null)
        {
            var web = Ui.Pill("↗ " + L.T("Web de la party (perfiles, partidas y ajustes de cada uno)", "Party website (profiles, matches and settings)"), () => LinuxHost.Open(v.WebUrl));
            web.HorizontalAlignment = HorizontalAlignment.Stretch;
            body.Children.Add(web);
        }

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var names = new[] { L.T("Estado de la party", "Party status"), L.F("Partidas juntos ({0})", "Matches together ({0})", L.N(v.Games.Count)) };
        for (var i = 0; i < names.Length; i++)
        {
            var index = i;
            var tab = Ui.Pill(names[i], () => { _tab = index; Rebuild(force: true); }, accent: _tab == i);
            tabs.Children.Add(tab);
        }
        body.Children.Add(tabs);
        if (_tab == 0) BuildStatus(body, v);
        else BuildGames(body, v);
    }

    private void BuildStatus(StackPanel body, PartyView v)
    {
        var list = new StackPanel { Spacing = 0 };
        var first = true;
        foreach (var m in v.Members.OrderByDescending(m => m.Today).ThenByDescending(m => m.Total))
        {
            if (!first) list.Children.Add(Ui.Divider(6, 6));
            first = false;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var info = new StackPanel { Spacing = 2 };
            info.Children.Add(Ui.Text(m.Name + (m.IsMe ? "  " + L.T("(tú)", "(you)") : ""), 15, m.IsMe ? Ui.Amber : Ui.Ink, FontWeight.Bold));
            var detail = L.F("{0} en total · {1}", "{0} in total · {1}", L.N(m.Total), L.Count(m.Matches, "partida", "partidas", "match", "matches"));
            if (!m.IsMe) detail += " · " + L.F("{0} contigo", "{0} with you", L.N(m.Together));
            detail += " · " + (m.LastSync is { } at ? Ago(at) : L.T("aún no se ha conectado", "not connected yet"));
            info.Children.Add(Ui.Text(detail, 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
            row.Children.Add(info);
            var today = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            today.Children.Add(Ui.Text(L.N(m.Today), 24, m.Today > 0 ? Ui.Cyan : Ui.Muted, FontWeight.Bold));
            today.Children.Add(Ui.Text(L.T("hoy", "today"), 12, Ui.Muted));
            Grid.SetColumn(today, 1);
            row.Children.Add(today);
            list.Children.Add(row);
        }
        body.Children.Add(Ui.Card(list));

        var status = v.Error ?? (v.Syncing ? L.T("Sincronizando…", "Syncing…")
            : v.LastSyncUtc is { } last ? L.F("Sincronizado {0}. Se actualiza cada minuto y al terminar cada partida.", "Synced {0}. Updates every minute and after every match.", Ago(last))
            : L.T("Conectando…", "Connecting…"));
        body.Children.Add(Ui.Text(status, 12, v.Error != null ? Ui.Coral : Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));

        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var leave = Ui.Pill(L.T("Salir de la party", "Leave party"), () => ConfirmLeave());
        leave.Foreground = Ui.B(Ui.Coral);
        leave.IsEnabled = !_busy;
        buttons.Children.Add(leave);
        var resync = Ui.Pill("⟳ " + L.T("Resincronizar", "Resync all"), () =>
        {
            _monitor.Party.ResyncAll();
            _monitor.RequestPublish();
        });
        resync.IsEnabled = !_busy && !v.Syncing;
        Grid.SetColumn(resync, 2);
        buttons.Children.Add(resync);
        body.Children.Add(buttons);
    }

    private void BuildGames(StackPanel body, PartyView v)
    {
        var games = v.Games;
        if (games.Count == 0)
        {
            body.Children.Add(Ui.Text(L.T("Todavía no hay partidas juntos. Aparecen cuando al menos dos miembros juegan la misma partida y la suben.",
                "No matches together yet. They show up when at least two members play the same match and upload it."), 13, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
            return;
        }
        var totals = games.SelectMany(g => g.Players.Where(p => p.Exact))
            .GroupBy(p => p.Name)
            .Select(g => (Name: g.Key, IsMe: g.First().IsMe, Chests: g.Sum(p => p.Chests)))
            .OrderByDescending(t => t.Chests);
        body.Children.Add(Ui.Text(L.Count(games.Count, "partida juntos", "partidas juntos", "match together", "matches together") + ":  "
            + string.Join("  ·  ", totals.Select(t => $"{(t.IsMe ? L.T("tú", "you") : t.Name)} {L.N(t.Chests)}")), 13, Ui.Ink, FontWeight.SemiBold, TextWrapping.Wrap));

        var list = new StackPanel { Spacing = 0 };
        var first = true;
        foreach (var g in games.Take(100))
        {
            if (!first) list.Children.Add(Ui.Divider(8, 8));
            first = false;
            var local = g.StartUtc == DateTime.MinValue ? (DateTime?)null : g.StartUtc.ToLocalTime();
            var when = local is not { } at ? "—"
                : at.Date == DateTime.Today ? L.T("Hoy", "Today") + " " + at.ToString("HH:mm", L.Culture)
                : at.Date == DateTime.Today.AddDays(-1) ? L.T("Ayer", "Yesterday") + " " + at.ToString("HH:mm", L.Culture)
                : at.ToString(L.En ? "MMM d · HH:mm" : "d/MM · HH:mm", L.Culture);
            var title = when + "  ·  " + g.Mode + (g.Placement is { } place ? "  ·  " + (place == 1 ? L.T("Victoria", "Victory") : "#" + L.N(place)) : "");
            list.Children.Add(Ui.Row(title, L.F("equipo {0}", "team {0}", L.N(g.Total)) + (g.Exact ? "" : "+"), Ui.Cyan, g.Placement == 1 ? Ui.Amber : Ui.Ink, bold: true));
            foreach (var p in g.Players)
            {
                var name = p.IsMe ? p.Name + "  " + L.T("(tú)", "(you)")
                    : p.InParty ? p.Name + (p.Exact ? "" : "  " + L.T("(aún no la subió)", "(not uploaded yet)"))
                    : p.Name + "  " + L.T("(random)", "(random)");
                var value = p.IsMe ? L.N(p.Chests) : p.Exact ? "✓ " + L.N(p.Chests) : L.N(p.Chests) + "+";
                list.Children.Add(Ui.Row(name, value, p.IsMe ? Ui.Amber : p.Exact ? Ui.Mint : Ui.Muted,
                    p.IsMe ? Ui.Amber : p.Exact ? Ui.Ink : Ui.Muted, indent: 14));
            }
        }
        body.Children.Add(Ui.Card(list));
        body.Children.Add(Ui.Text(L.T("✓ = exacto (lo subió desde su replay) · + = al menos (visto desde el tuyo)", "✓ = exact (uploaded from their replay) · + = at least (seen from yours)"), 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
    }

    // ---- Acciones ----------------------------------------------------------------------------------------------

    private async void Run(Func<Task<string?>> action)
    {
        _busy = true;
        _error = null;
        Rebuild(force: true);
        string? error;
        try { error = await action(); }
        catch (Exception e) { error = e.Message; }
        _busy = false;
        _error = error;
        _monitor.RequestPublish();
        Rebuild(force: true);
    }

    private void ConfirmLeave()
    {
        var w = Ui.Dialog(this, "Party", 440, 220);
        var body = new StackPanel { Spacing = 16, Margin = new Thickness(20) };
        body.Children.Add(Ui.Text(L.T("¿Salir de la party? Tus partidas subidas se borran del servidor; los números exactos que ya tienes se quedan.",
            "Leave the party? Your uploaded matches are deleted from the server; the exact numbers you already have stay."), 14, Ui.Ink, FontWeight.Normal, TextWrapping.Wrap));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Ui.Pill(L.T("Cancelar", "Cancel"), w.Close));
        var leave = Ui.Pill(L.T("Salir", "Leave"), () =>
        {
            w.Close();
            Run(() => _monitor.Party.LeaveAsync());
        });
        leave.Foreground = Ui.B(Ui.Coral);
        buttons.Children.Add(leave);
        body.Children.Add(buttons);
        w.Content = body;
        w.ShowDialog(this);
    }

    private static string Ago(DateTime utc)
    {
        var ago = DateTime.UtcNow - utc;
        return ago.TotalMinutes < 1 ? L.T("ahora", "just now")
            : ago.TotalHours < 1 ? L.F("hace {0} min", "{0} min ago", (int)ago.TotalMinutes)
            : ago.TotalDays < 1 ? L.F("hace {0} h", "{0} h ago", (int)ago.TotalHours)
            : L.F("hace {0} d", "{0} d ago", (int)ago.TotalDays);
    }
}
