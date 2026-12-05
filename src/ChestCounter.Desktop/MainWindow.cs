using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace ChestCounter.Desktop;

/// <summary>
/// Ventana principal, como la de Windows: Hora del tesoro y estado arriba, resumen (total, hoy, media, tesoros),
/// lista de partidas por día a la izquierda, últimos 7 días y récords/equipo a la derecha, franja del token y botones.
/// </summary>
internal sealed class MainWindow : Window
{
    private readonly Monitor _monitor;
    private readonly Store _store;
    private MonitorState? _last;
    private string _listSignature = "";

    private readonly TextBlock _status = Ui.Text("", 14, Ui.Amber, FontWeight.Bold);
    private readonly TextBlock _profile = Ui.Text("", 12, Ui.Muted);
    private readonly TextBlock _notice = Ui.Text("", 12, Ui.AccentSoft, FontWeight.Normal, TextWrapping.Wrap);
    private readonly TextBlock _live = Ui.Text("", 13, Ui.Mint, FontWeight.SemiBold);
    private readonly TextBlock _total = Ui.Text("—", 34, Ui.Cyan, FontWeight.Bold);
    private readonly TextBlock _today = Ui.Text("—", 28, Ui.Ink, FontWeight.Bold);
    private readonly TextBlock _todayCap = Ui.Text(L.T("hoy", "today"), 12, Ui.Muted);
    private readonly TextBlock _average = Ui.Text("—", 28, Ui.Ink, FontWeight.Bold);
    private readonly TextBlock _treasures = Ui.Text("—", 28, Ui.Rose, FontWeight.Bold);
    private readonly TextBlock _matchesCount = Ui.Text("", 12, Ui.Muted);
    private readonly StackPanel _list = new() { Spacing = 0 };
    private readonly DayChart _chart = new() { Height = 200 };
    private readonly TextBlock _sideTitle = Ui.Text(L.T("Récords", "Records"), 12, Ui.Muted);
    private readonly StackPanel _side = new() { Spacing = 4 };
    private readonly TextBlock _tokenLine = Ui.Text("", 13, Ui.Muted, FontWeight.SemiBold);
    private readonly TextBlock _tokenTotals = Ui.Text("", 13, Ui.Muted);
    private readonly Border _summaryCard;
    private readonly Border _tokenCard;
    private readonly Button _partyButton;
    private readonly Button _overlayButton;
    private OverlayWindow? _overlay;

    public MainWindow(Monitor monitor, Store store)
    {
        _monitor = monitor;
        _store = store;
        Title = $"Chest Counter v{AppInfo.VersionText}";
        Width = 1240;
        Height = 960;
        MinWidth = 900;
        MinHeight = 640;
        Background = Ui.B(Ui.Bg);
        FontFamily = Ui.Font;
        Icon = AppAssets.Icon;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // ---- Cabecera -------------------------------------------------------------------------------------
        var refresh = Ui.Pill("⟳  " + L.T("Actualizar", "Refresh"), () => _monitor.RefreshNow());
        var headerRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        headerRight.Children.Add(_live);
        headerRight.Children.Add(refresh);
        var headerLeft = new StackPanel { Spacing = 2 };
        headerLeft.Children.Add(_status);
        headerLeft.Children.Add(_profile);
        headerLeft.Children.Add(_notice);
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(headerLeft);
        Grid.SetColumn(headerRight, 1);
        header.Children.Add(headerRight);

        // ---- Resumen -------------------------------------------------------------------------------------
        var summary = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        AddFigure(summary, 0, _total, Ui.Text(L.T("cofres en total", "chests in total"), 12, Ui.Muted));
        AddFigure(summary, 1, _today, _todayCap);
        AddFigure(summary, 2, _average, Ui.Text(L.T("media por partida", "average per match"), 12, Ui.Muted));
        AddFigure(summary, 3, _treasures, Ui.Text(L.T("tesoros", "treasures"), 12, Ui.Muted));
        _summaryCard = Ui.Card(summary, new Thickness(20, 12), Ui.Amber);

        // ---- Lista de partidas ---------------------------------------------------------------------------------
        var listHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        listHeader.Children.Add(Ui.Text(L.T("Partidas", "Matches"), 15, Ui.Ink, FontWeight.Bold));
        Grid.SetColumn(_matchesCount, 1);
        listHeader.Children.Add(_matchesCount);
        var listPanel = new DockPanel();
        DockPanel.SetDock(listHeader, Dock.Top);
        listPanel.Children.Add(listHeader);
        listPanel.Children.Add(Ui.Scroll(_list));
        var listCard = Ui.Card(listPanel, new Thickness(14, 12, 6, 8));

        // ---- Columna derecha -----------------------------------------------------------------------------
        var chartBox = new StackPanel { Spacing = 6 };
        chartBox.Children.Add(Ui.Text(L.T("Últimos 7 días", "Last 7 days"), 12, Ui.Muted));
        chartBox.Children.Add(_chart);
        var sideBox = new StackPanel { Spacing = 6 };
        sideBox.Children.Add(_sideTitle);
        sideBox.Children.Add(_side);
        var right = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 12 };
        right.Children.Add(Ui.Card(chartBox));
        var sideCard = Ui.Card(sideBox);
        ToolTip.SetTip(sideCard, L.T("«+»: como mínimo. Tu replay solo tiene lo que pasa cerca de ti. «✓»: exacto, lo subió tu compañero desde la party.",
            "“+”: at least. Your replay only has what happens near you. “✓”: exact, uploaded by your teammate through the party."));
        Grid.SetRow(sideCard, 1);
        right.Children.Add(sideCard);

        var middle = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,1.05*"), ColumnSpacing = 12 };
        middle.Children.Add(listCard);
        Grid.SetColumn(right, 1);
        middle.Children.Add(right);

        // ---- Token pirata -----------------------------------------------------------------------------------
        var tokenBox = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center };
        _tokenLine.HorizontalAlignment = HorizontalAlignment.Center;
        _tokenTotals.HorizontalAlignment = HorizontalAlignment.Center;
        tokenBox.Children.Add(_tokenLine);
        tokenBox.Children.Add(_tokenTotals);
        _tokenCard = Ui.Card(tokenBox, new Thickness(16, 8), Ui.Amber, Ui.TreasurePanel);
        _tokenCard.Cursor = new Cursor(StandardCursorType.Hand);
        _tokenCard.PointerPressed += (_, _) => StatsWindow.Show(this, _last);

        // ---- Botones ------------------------------------------------------------------------------------------
        _partyButton = Ui.Pill("Party", () => PartyWindow.Show(this, _monitor, () => _last?.Party));
        var stats = Ui.Pill(L.T("Estadísticas", "Stats"), () => StatsWindow.Show(this, _last));
        _overlayButton = Ui.Pill("● Overlay", ToggleOverlay);
        var report = Ui.Pill(L.T("Informe", "Report"), () => LinuxHost.Open(_store.ReportPath));
        var settings = Ui.Pill(L.T("Ajustes", "Settings"), () => SettingsWindow.Show(this, _monitor, _store));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var b in new[] { _partyButton, stats, _overlayButton, report, settings }) buttons.Children.Add(b);

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto,Auto"),
            RowSpacing = 12,
            Margin = new Thickness(20, 14, 20, 16),
        };
        root.Children.Add(header);
        Grid.SetRow(_summaryCard, 1);
        root.Children.Add(_summaryCard);
        Grid.SetRow(middle, 2);
        root.Children.Add(middle);
        Grid.SetRow(_tokenCard, 3);
        root.Children.Add(_tokenCard);
        Grid.SetRow(buttons, 4);
        root.Children.Add(buttons);
        Content = root;

        _monitor.Changed += s => Dispatcher.UIThread.Post(() => Render(s));
        // La cuenta atrás de la Hora del tesoro y «hace X min» avanzan aunque no llegue estado nuevo.
        DispatcherTimer.Run(() =>
        {
            if (_last != null) RenderHeader(_last);
            return IsVisible;
        }, TimeSpan.FromSeconds(1));
        Closed += (_, _) => _overlay?.Close();
        RenderOverlayButton();
    }

    private static void AddFigure(Grid grid, int col, TextBlock value, TextBlock caption)
    {
        var box = new StackPanel { Spacing = 0, Margin = new Thickness(col == 0 ? 0 : 16, 0, 0, 0) };
        box.Children.Add(value);
        box.Children.Add(caption);
        Grid.SetColumn(box, col);
        grid.Children.Add(box);
        if (col > 0)
        {
            var sep = new Border { Width = 1, Background = Ui.B(Ui.Line), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10) };
            Grid.SetColumn(sep, col);
            grid.Children.Add(sep);
        }
    }

    // ---- Estado -------------------------------------------------------------------------------------------

    private bool _snapshotDone;

    private void Render(MonitorState s)
    {
        _last = s;
        if (!_snapshotDone && Environment.GetEnvironmentVariable("CHESTCOUNTER_SNAPSHOT") is { Length: > 0 } dir && s.Recent.Count > 0)
        {
            _snapshotDone = true;
            DispatcherTimer.RunOnce(() => Snapshots(dir), TimeSpan.FromSeconds(2));
        }
        var st = s.Stats;
        var live = s.Recent.FirstOrDefault()?.Live == true;

        RenderHeader(s);
        _total.Text = s.View.Total;
        _today.Text = L.N(st.Today);
        if (s.DailyGoal > 0)
        {
            _todayCap.Text = st.Today >= s.DailyGoal
                ? L.F("hoy · ✓ meta {0}", "today · ✓ goal {0}", L.N(s.DailyGoal))
                : L.F("hoy · meta {0}", "today · goal {0}", L.N(s.DailyGoal));
            _todayCap.Foreground = Ui.B(st.Today >= s.DailyGoal ? Ui.Mint : Ui.Muted);
        }
        else
        {
            _todayCap.Text = live ? L.T("hoy (con la actual)", "today (incl. current)") : L.T("hoy", "today");
            _todayCap.Foreground = Ui.B(Ui.Muted);
        }
        _average.Text = st.Matches > 0 ? st.Average.ToString("0.0", L.Culture) : "—";
        _treasures.Text = $"{OverlayModel.TreasureIcon} {L.N(st.Treasures)}";
        _matchesCount.Text = st.HistoryMatches == 0 ? "" : L.Count(st.HistoryMatches, "partida", "partidas", "match", "matches");

        RenderList(s);
        _chart.SetDays(st.LastDays);
        if (s.Team != null) RenderTeam(s.Team); else RenderRecords(st);

        _tokenLine.Text = TokenLine(s);
        _partyButton.Content = s.Party != null ? "✓ Party" : "Party";
        _partyButton.Foreground = Ui.B(s.Party != null ? Ui.Mint : Ui.Ink);
        _overlay?.Render(s.View);
    }

    /// <summary>Cabecera y franja del token: dependen de la hora (cuenta atrás), por eso se repintan cada segundo.</summary>
    private void RenderHeader(MonitorState s)
    {
        var now = DateTime.UtcNow;
        var hour = TreasureHours.Active(now);
        var pirateAlert = s.PirateTokenLive || s.Stats.LastMatch?.PirateToken == true;
        if (hour != null)
        {
            _status.Text = L.F("★ HORA DEL TESORO · quedan {0}", "★ TREASURE HOUR · {0} left", TreasureHours.Countdown(hour.EndUtc - now));
            _status.Foreground = Ui.B(Ui.Amber);
        }
        else if (TreasureHours.Next(now) is { } next)
        {
            _status.Text = L.F("Próxima Hora del tesoro: {0}", "Next Treasure Hour: {0}", TreasureHours.When(next));
            _status.Foreground = Ui.B(Ui.Muted);
        }
        else
        {
            _status.Text = "Chest Counter";
            _status.Foreground = Ui.B(Ui.Ink);
        }
        _profile.Text = _monitor.ShownProfileName is { Length: > 0 } name ? L.F("Perfil: {0}", "Profile: {0}", name) : "";
        _notice.Text = s.Notice ?? "";
        _notice.IsVisible = !string.IsNullOrEmpty(s.Notice);

        var live = s.Recent.FirstOrDefault()?.Live == true;
        if (s.Refreshing)
        {
            _live.Text = L.T("Buscando partidas…", "Looking for matches…");
            _live.Foreground = Ui.B(Ui.AccentSoft);
        }
        else if (live)
        {
            _live.Text = "● " + L.T("Partida en curso", "Match in progress");
            _live.Foreground = Ui.B(Ui.Mint);
        }
        else if (s.CheckedUtc is { } checkedAt)
        {
            var ago = now - checkedAt;
            _live.Text = ago.TotalMinutes < 1 ? L.T("Actualizado ahora", "Updated just now")
                : L.F("Actualizado hace {0} min", "Updated {0} min ago", (int)ago.TotalMinutes);
            _live.Foreground = Ui.B(Ui.Muted);
        }

        var status = pirateAlert
            ? L.T("★ TOKEN PIRATA", "★ PIRATE TOKEN") + " · " + (s.TokenDetails ?? L.T("Ver Tesoros", "See Treasures"))
            : hour != null ? L.T("★ HORA DEL TESORO", "★ TREASURE HOUR") + " · TOKEN ×" + hour.Boost.ToString("0.#", L.Culture)
            : "";
        _tokenTotals.Text = L.F("Total estimado {0}  ·  personal {1}", "Overall est. {0}  ·  personal {1}",
            TokenOdds.Percent(s.TokenOverall), TokenOdds.Percent(s.TokenAllTime)) + (status.Length > 0 ? "  ·  " + status : "");
        _tokenTotals.Foreground = Ui.B(pirateAlert || hour != null ? Ui.Amber : Ui.Muted);
        _tokenCard.Background = Ui.B(hour != null || pirateAlert ? Ui.TreasurePanel : Ui.CardBg);
        _tokenCard.BorderBrush = Ui.B(hour != null || pirateAlert ? Ui.Amber : Ui.CardEdge);
        _summaryCard.BorderBrush = Ui.B(hour != null ? Ui.Amber : Ui.CardEdge);
    }

    private static string TokenLine(MonitorState s)
    {
        var last = s.TokenLast is { } lastChance ? TokenOdds.MatchPercent(lastChance) : "—";
        var text = L.F("Token · última partida {0}", "Token · last game {0}", last);
        if (s.TokenLive is { } live) text += "  ·  " + L.F("actual {0}", "live {0}", TokenOdds.MatchPercent(live));
        return text + "  ·  " + L.F("hoy {0}", "today {0}", TokenOdds.Percent(s.TokenToday));
    }

    // ---- Lista de partidas --------------------------------------------------------------------------------

    private void RenderList(MonitorState s)
    {
        // Solo se rehace si cambió algo (el estado llega cada pocos segundos durante una partida).
        var signature = s.CountsTeammates + "|" + string.Join(";", s.Recent.Select(r =>
            $"{r.Start:O},{r.Counted},{r.Chests},{r.Live},{r.Pending},{r.TeamTotal},{r.TeamExact},{r.Treasures},{r.Placement},{r.PirateToken}"));
        if (signature == _listSignature) return;
        _listSignature = signature;

        _list.Children.Clear();
        if (s.Recent.Count == 0)
        {
            _list.Children.Add(Ui.Text(L.T("Aún no hay partidas. Juega una con los replays activados y aparecerá aquí.",
                "No matches yet. Play one with replays turned on and it will show up here."), 13, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));
            return;
        }
        var best = s.Recent.Where(r => !r.Live).Select(r => r.Chests).DefaultIfEmpty(0).Max();
        foreach (var day in s.Recent.GroupBy(r => r.Start.Date))
        {
            var rows = day.ToList();
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(4, 12, 10, 4) };
            head.Children.Add(Ui.Text(DayName(day.Key).ToUpper(L.Culture), 13, Ui.Cyan, FontWeight.Bold));
            var sum = Ui.Text(L.Count(rows.Count(r => !r.Pending), "partida", "partidas", "match", "matches") + "  ·  "
                + L.Count(rows.Sum(r => r.Counted), "cofre", "cofres", "chest", "chests") + (s.CountsTeammates ? "*" : ""), 12, Ui.Muted);
            Grid.SetColumn(sum, 1);
            head.Children.Add(sum);
            _list.Children.Add(head);
            foreach (var r in rows) _list.Children.Add(MatchRowView(r, best));
        }
    }

    private Control MatchRowView(MatchRow r, int best)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,150,Auto"), Margin = new Thickness(0) };
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        if (r.Live)
        {
            left.Children.Add(Ui.Text("● " + L.T("En curso", "In progress"), 15, Ui.Mint, FontWeight.Bold));
            left.Children.Add(Ui.Text(r.Pending ? L.T("se cuenta al terminar", "counted when it ends") : r.Mode, 12, Ui.Muted));
        }
        else
        {
            left.Children.Add(Ui.Text(r.Start.ToString("HH:mm", L.Culture), 15, Ui.Ink, FontWeight.Bold));
            left.Children.Add(Ui.Text(r.Mode, 12, Ui.Muted));
        }
        grid.Children.Add(left);

        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        if (r.Placement is { } place)
        {
            var text = place == 1 ? L.T("Victoria", "Victory") : "#" + L.N(place) + (r.Players is { } n ? "/" + L.N(n) : "");
            var (fg, bg) = place == 1 ? (Ui.Amber, Ui.B(Ui.Amber, 60)) : place <= 10 ? (Ui.Cyan, Ui.B(Ui.Cyan, 40)) : (Ui.Ink, Ui.B(Ui.Panel));
            mid.Children.Add(Ui.Badge(text, fg, bg));
        }
        if (r.Eliminations is { } elim) mid.Children.Add(Ui.Text(L.F("{0} elim.", "{0} elim.", L.N(elim)), 12, Ui.Muted));
        Grid.SetColumn(mid, 1);
        grid.Children.Add(mid);

        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MinWidth = 110 };
        var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 4 };
        var marks = (r.PirateToken ? "★ " : "") + (r.Treasures > 0 ? OverlayModel.TreasureIcon + (r.Treasures > 1 ? L.N(r.Treasures) : "") : "");
        if (marks.Length > 0) top.Children.Add(Ui.Text(marks, 14, r.PirateToken ? Ui.Amber : Ui.Rose, FontWeight.Bold));
        var chestColor = r.Live ? Ui.Mint : r.Chests == best && r.Chests > 0 ? Ui.Amber : Ui.Ink;
        top.Children.Add(Ui.Text(r.Pending ? "…" : L.N(r.Chests), 24, chestColor, FontWeight.Bold));
        right.Children.Add(top);
        if (r.TeamTotal is { } team)
        {
            var t = Ui.Text(r.TeamExact ? L.F("equipo ✓ {0}", "team ✓ {0}", L.N(team)) : L.F("equipo {0}+", "team {0}+", L.N(team)), 12, Ui.Muted);
            t.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(t);
        }
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        var row = new Border
        {
            Child = grid,
            Padding = new Thickness(10, 6, 12, 6),
            CornerRadius = new CornerRadius(8),
            Background = r.Live ? Ui.B(Ui.Mint, 26) : Brushes.Transparent,
            BorderBrush = Ui.B(Ui.Line, 90),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Cursor = r.Pending ? null : new Cursor(StandardCursorType.Hand),
        };
        if (!r.Pending)
        {
            row.PointerEntered += (_, _) => { if (!r.Live) row.Background = Ui.B(Ui.Panel); };
            row.PointerExited += (_, _) => { if (!r.Live) row.Background = Brushes.Transparent; };
            row.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Left) MatchWindow.Show(this, r, _store.ReportPath);
            };
        }
        return row;
    }

    /// <summary>«Hoy», «Ayer», «Domingo» (esta semana) o «Domingo 9/11».</summary>
    private static string DayName(DateTime day)
    {
        var days = (DateTime.Now.Date - day.Date).Days;
        var name = L.Culture.DateTimeFormat.GetDayName(day.DayOfWeek);
        name = name.Length > 0 ? char.ToUpper(name[0], L.Culture) + name[1..] : name;
        return days switch
        {
            0 => L.T("Hoy", "Today"),
            1 => L.T("Ayer", "Yesterday"),
            > 1 and < 7 => name,
            _ => $"{name} {day.ToString(L.En ? "M/d" : "d/M", L.Culture)}",
        };
    }

    // ---- Columna derecha ---------------------------------------------------------------------------------

    private void RenderRecords(ChestStats st)
    {
        _sideTitle.Text = L.T("Récords", "Records");
        _sideTitle.Foreground = Ui.B(Ui.Muted);
        _side.Children.Clear();
        _side.Children.Add(Ui.Row(st.BestDay is { } bd ? L.F("Mejor día ({0:dd/MM})", "Best day ({0:dd/MM})", bd) : L.T("Mejor día", "Best day"),
            st.BestDay != null ? L.N(st.BestDayChests) : "—", Ui.Amber, Ui.Muted, size: 14));
        _side.Children.Add(Ui.Row(L.T("Mejor partida", "Best match"), st.Matches > 0 ? L.N(st.BestMatch) : "—", Ui.Amber, Ui.Muted, size: 14));
        _side.Children.Add(Ui.Row(L.T("Partidas jugadas", "Matches played"), L.N(st.HistoryMatches), Ui.Ink, Ui.Muted, size: 14));
    }

    private void RenderTeam(TeamSummary team)
    {
        _sideTitle.Text = team.Live ? L.T("Equipo · partida actual", "Team · current match") : L.T("Equipo · última partida", "Team · last match");
        _sideTitle.Foreground = Ui.B(team.Live ? Ui.Mint : Ui.Muted);
        _side.Children.Clear();
        _side.Children.Add(Ui.Row(L.T("Tú", "You"), L.N(team.Mine), Ui.Amber, Ui.Ink, size: 14));
        if (team.Unknown) _side.Children.Add(Ui.Text(L.T("Sin datos de equipo", "No team data"), 13, Ui.Muted));
        else if (team.Mates.Count == 0) _side.Children.Add(Ui.Text(L.T("Partida en solitario", "Solo match"), 13, Ui.Muted));
        foreach (var m in team.Mates)
        {
            _side.Children.Add(Ui.Row(m.Name, m.Verified ? "✓ " + L.N(m.Chests) : L.N(m.Chests) + "+", m.Verified ? Ui.Mint : Ui.Ink, Ui.Muted, size: 14));
        }
    }

    /// <summary>Desarrollo: CHESTCOUNTER_SNAPSHOT=carpeta abre cada ventana y la guarda como PNG (sin tocar el ratón).</summary>
    private void Snapshots(string dir)
    {
        Directory.CreateDirectory(dir);
        var row = _last!.Recent.FirstOrDefault(r => !r.Live && r.Detail.Mates is { Count: > 0 }) ?? _last.Recent.First(r => !r.Pending);
        MatchWindow.Show(this, row, _store.ReportPath);
        PartyWindow.Show(this, _monitor, () => _last?.Party);
        StatsWindow.Show(this, _last);
        SettingsWindow.Show(this, _monitor, _store);
        ToggleOverlay();
        DispatcherTimer.RunOnce(() =>
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime life)
            {
                var i = 0;
                foreach (var w in life.Windows.ToList())
                {
                    var size = new PixelSize((int)Math.Max(1, w.Bounds.Width), (int)Math.Max(1, w.Bounds.Height));
                    using var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
                    bmp.Render(w);
                    bmp.Save(Path.Combine(dir, $"{i++}-{string.Concat(w.Title!.Split(Path.GetInvalidFileNameChars()))}.png"));
                    if (w != this) w.Close();
                }
            }
        }, TimeSpan.FromSeconds(3));
    }

    // ---- Overlay -------------------------------------------------------------------------------------------

    private void ToggleOverlay()
    {
        if (_overlay != null)
        {
            _overlay.Close();
            _overlay = null;
        }
        else
        {
            _overlay = new OverlayWindow(_monitor.Config);
            _overlay.Closed += (_, _) => { _overlay = null; RenderOverlayButton(); };
            if (_last != null) _overlay.Render(_last.View);
            _overlay.Show();
        }
        RenderOverlayButton();
    }

    private void RenderOverlayButton()
    {
        _overlayButton.Content = (_overlay != null ? "● " : "○ ") + "Overlay";
        _overlayButton.Foreground = Ui.B(_overlay != null ? Ui.Mint : Ui.Ink);
    }
}
