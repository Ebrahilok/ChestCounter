using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ChestCounter.Desktop;

/// <summary>
/// Detalle de una partida (clic en una fila): línea de tiempo, tus cofres por tipo, lo que abrió cada compañero,
/// la probabilidad del token y los tesoros con quién los consiguió. Igual que en la versión de Windows.
/// </summary>
internal static class MatchWindow
{
    public static void Show(Window owner, MatchRow row, string reportPath)
    {
        var d = row.Detail;
        var w = Ui.Dialog(owner, L.T("Detalle de la partida", "Match details"), 480, 760);
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(18) };

        // ---- Cabecera ----------------------------------------------------------------------------------------
        var when = row.Live ? L.T("Partida en curso", "Match in progress") : row.Start.ToString(L.En ? "dddd, MMM d · HH:mm" : "dddd d/MM · HH:mm", L.Culture);
        body.Children.Add(Ui.Text(char.ToUpper(when[0], L.Culture) + when[1..], 18, row.Live ? Ui.Mint : Ui.Ink, FontWeight.Bold));
        var facts = new List<string> { row.Mode };
        if (row.Placement is { } p) facts.Add(p == 1 ? "🏆 " + L.T("Victoria", "Victory") : row.Players is { } n ? L.F("Puesto {0} de {1}", "Placed {0} of {1}", L.N(p), L.N(n)) : L.F("Puesto {0}", "Placed {0}", L.N(p)));
        if (row.Eliminations is { } e) facts.Add(L.Count(e, "eliminación", "eliminaciones", "elimination", "eliminations"));
        if (d.DurationSeconds is { } secs) facts.Add(L.F("{0} min", "{0} min", secs / 60));
        body.Children.Add(Ui.Text(string.Join("  ·  ", facts), 13, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap));

        // ---- Línea de tiempo -----------------------------------------------------------------------------------
        if (d.Timeline.Count > 0)
        {
            var times = d.Timeline.Select(c => c.Seconds).ToList();
            var busiest = times.GroupBy(t => (int)(t / 60)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
            var tl = Section(body, L.T("Línea de tiempo", "Timeline"), L.F("1.º a los {0}", "1st at {0}", Clock(times[0])), Ui.Amber);
            tl.Children.Add(new TimelineView(d.Timeline, d.TreasureTimes, d.DurationSeconds ?? 0) { Height = 90, Margin = new Thickness(0, 4) });
            tl.Children.Add(Ui.Row(L.F("La mitad ({0}) ya a los {1}", "Half of them ({0}) by {1}", L.N((times.Count + 1) / 2), Clock(times[(times.Count - 1) / 2])), "", Ui.Ink));
            tl.Children.Add(Ui.Row(L.F("Minuto más activo: {0}–{1} ({2})", "Busiest minute: {0}–{1} ({2})", busiest.Key, busiest.Key + 1,
                L.Count(busiest.Count(), "cofre", "cofres", "chest", "chests")), "", Ui.Ink));
            tl.Children.Add(Ui.Row(L.F("Último cofre a los {0}", "Last chest at {0}", Clock(times[^1])), "", Ui.Ink));
            tl.Children.Add(Ui.Row(L.T("blanco normal · cian raro · ámbar especial · rojo roto · ◆ tesoro", "white normal · cyan rare · amber special · red broken · ◆ treasure"), "", Ui.Muted, Ui.Muted, size: 12));
        }

        // ---- Tú -----------------------------------------------------------------------------------------------
        var you = Section(body, L.T("Tú", "You"), L.Count(row.Chests, "cofre", "cofres", "chest", "chests"), Ui.Amber);
        if (d.MyChests.Count == 0) you.Children.Add(Ui.Row(L.T("No abriste ningún cofre.", "You didn't open any chests."), "", Ui.Muted, Ui.Muted));
        foreach (var c in d.MyChests) you.Children.Add(Ui.Row(c.Name, L.N(c.Count), Ui.Ink));
        var opened = d.MyChests.Sum(c => c.Count);
        if (d.Destroyed > 0) you.Children.Add(Ui.Row(L.F("Rotos, no abiertos (de {0})", "Broken, not opened (of {0})", L.N(opened)), L.N(d.Destroyed), Ui.Muted, Ui.Muted));
        if (d.MyOthers.Count > 0)
        {
            you.Children.Add(Ui.Divider());
            foreach (var c in d.MyOthers)
            {
                you.Children.Add(Ui.Row(c.Counted ? "+ " + c.Name : c.Name + "  " + L.T("(no suma)", "(not counted)"), L.N(c.Count), c.Counted ? Ui.Ink : Ui.Muted, c.Counted ? Ui.Ink : Ui.Muted));
            }
        }

        // ---- Compañeros --------------------------------------------------------------------------------------
        if (d.Mates == null)
        {
            body.Children.Add(Note(L.T("Esta partida se analizó con una versión antigua: no tiene datos de compañeros.",
                "This match was analyzed by an older version: it has no teammate data.")));
        }
        else if (d.Mates.Count == 0)
        {
            body.Children.Add(Note(L.T("Partida en solitario: sin compañeros.", "Solo match: no teammates.")));
        }
        else
        {
            var mateTotal = d.Mates.Sum(m => m.Chests);
            var exact = d.Mates.All(m => m.Verified);
            var team = Section(body, L.T("Compañeros", "Teammates"), exact
                ? L.F("✓ {0} exactos", "✓ {0} exact", L.N(mateTotal))
                : L.F("{0} observados", "{0} observed", L.N(mateTotal)), Ui.Cyan);
            team.Children.Add(Ui.Row(L.T("Total del escuadrón (incluyéndote)", "Squad total (including you)"), L.N(row.Chests + mateTotal) + (exact ? "" : "+"), Ui.Cyan));
            foreach (var m in d.Mates)
            {
                team.Children.Add(Ui.Divider(4, 2));
                team.Children.Add(Ui.Row(m.Name, m.Verified ? "✓ " + L.N(m.Chests) : m.Chests > 0 ? L.N(m.Chests) + "+" : "0", m.Verified ? Ui.Mint : Ui.Ink, bold: true));
                if (m.Verified) team.Children.Add(Ui.Row(L.T("exacto: lo subió desde la party (su propio replay)", "exact: uploaded through the party (their own replay)"), "", Ui.Muted, indent: 14));
                if (m.Kinds.Count == 0) team.Children.Add(Ui.Row(m.Verified ? L.T("no abrió nada", "opened nothing") : L.T("no se le vio abrir nada", "not seen opening anything"), "", Ui.Muted, indent: 14));
                foreach (var k in m.Kinds) team.Children.Add(Ui.Row(k.Name, L.N(k.Count), Ui.Muted, indent: 14));
            }
            if (!exact)
            {
                body.Children.Add(Note(L.T("«+» = al menos. Tu replay solo guarda lo que pasa cerca de ti: si un compañero abre cofres lejos, no se pueden contar. Con una party tus amigos suben su número exacto.",
                    "“+” = at least. Your replay only stores what happens near you: chests a teammate opens far away can't be counted. With a party your friends upload their exact number.")));
            }
        }

        // ---- Token pirata ----------------------------------------------------------------------------------------
        if (row.OwnChestCount + row.TokenMateChests > 0 || row.TokenOwnerMates.Count > 0)
        {
            var oneIn = TokenOdds.OneInChests.ToString("#,0", L.Culture);
            var tk = Section(body, L.T("Token pirata", "Pirate token"), TokenOdds.Percent(row.TokenChance), Ui.Amber);
            tk.Children.Add(Ui.Row(L.F("Probabilidad en esta partida ({0})", "Chance in this match ({0})", TokenOdds.OneIn(row.TokenChance)), TokenOdds.Percent(row.TokenChance), Ui.Ink));
            var all = row.OwnChestCount + row.TokenMateChests;
            tk.Children.Add(Ui.Row(L.F("{0} cofres × 1 de cada {1}", "{0} chests × 1 in {1}", L.N(all), oneIn), "", Ui.Muted, Ui.Muted));
            if (row.TokenMateChests > 0)
            {
                tk.Children.Add(Ui.Row(row.TeamExact
                    ? L.F("tuyos {0} + compañeros {1}", "yours {0} + teammates {1}", L.N(row.OwnChestCount), L.N(row.TokenMateChests))
                    : L.F("tuyos {0} + compañeros {1}+", "yours {0} + teammates {1}+", L.N(row.OwnChestCount), L.N(row.TokenMateChests)), "", Ui.Muted, indent: 14));
            }
            if (row.TokenHourChests > 0)
            {
                tk.Children.Add(Ui.Row(L.F("★ {0} en la Hora del tesoro (token potenciado)", "★ {0} during Treasure Hour (boosted token)", L.N(row.TokenHourChests)), "", Ui.Amber, Ui.Amber));
            }
            if (row.TokenOwnerMates.Count > 0)
            {
                tk.Children.Add(Ui.Row(L.F("Sin {0} (ya tienen el token)", "Without {0} (already have the token)", string.Join(", ", row.TokenOwnerMates)), "", Ui.Muted, Ui.Muted));
            }
            var teamGot = row.TokenIncludesTeam && row.TeamTokens > 0;
            tk.Children.Add(Ui.Row(row.OwnTokens > 0
                    ? L.T("Resultado: ★ ¡te salió el token!", "Result: ★ you got the token!")
                    : teamGot ? L.T("Resultado: ★ ¡le salió el token a tu equipo!", "Result: ★ your team got the token!")
                    : L.T("Resultado: no salió (lo normal con esta probabilidad)", "Result: no token (as expected at these odds)"),
                "", Ui.Muted, row.OwnTokens > 0 || teamGot ? Ui.Amber : Ui.Muted));
        }

        // ---- Tesoros -----------------------------------------------------------------------------------------------
        if (d.Treasures.Count > 0)
        {
            var t = Section(body, L.T("Tesoros", "Treasures"), L.N(d.Treasures.Count), Ui.Rose);
            foreach (var f in d.Treasures) t.Children.Add(Ui.Row((f.Golden ? "★★ " : "★ ") + f.Name, f.Who, f.Mine ? Ui.Rose : Ui.Ink));
        }

        // ---- Botones ------------------------------------------------------------------------------------------------
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 4, 0, 0) };
        buttons.Children.Add(Ui.Pill(L.T("Ver en el informe", "View in report"), () => LinuxHost.Open(new Uri(reportPath).AbsoluteUri + "#partidas")));
        var close = Ui.Pill(L.T("Cerrar", "Close"), w.Close, accent: true);
        Grid.SetColumn(close, 2);
        buttons.Children.Add(close);
        body.Children.Add(buttons);

        w.Content = Ui.Scroll(body);
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) w.Close(); };
        w.Show(owner);
    }

    /// <summary>Tarjeta con título a la izquierda y la cifra destacada a la derecha; devuelve el panel para las filas.</summary>
    private static StackPanel Section(Panel body, string title, string figure, Color color)
    {
        var rows = new StackPanel { Spacing = 2 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        head.Children.Add(Ui.Text(title, 15, Ui.Ink, FontWeight.Bold));
        var fig = Ui.Text(figure, 15, color, FontWeight.Bold);
        Grid.SetColumn(fig, 1);
        head.Children.Add(fig);
        var box = new StackPanel();
        box.Children.Add(head);
        box.Children.Add(rows);
        body.Children.Add(Ui.Card(box, new Thickness(14, 12)));
        return rows;
    }

    private static Control Note(string text) =>
        Ui.Text(text, 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap);

    public static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
}

/// <summary>Línea de tiempo de la partida: una marca por cofre (color por tipo, rojo si se rompió) y ◆ en los tesoros.</summary>
internal sealed class TimelineView : Control
{
    private readonly IReadOnlyList<ChestMoment> _chests;
    private readonly IReadOnlyList<TreasureMoment> _treasures;
    private readonly float _duration;

    public TimelineView(IReadOnlyList<ChestMoment> chests, IReadOnlyList<TreasureMoment> treasures, int durationSeconds)
    {
        _chests = chests;
        _treasures = treasures;
        _duration = Math.Max(durationSeconds, chests.Count > 0 ? chests.Max(c => c.Seconds) + 30 : 60);
    }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        var axisY = h - 18;
        ctx.DrawLine(new Pen(Ui.B(Ui.Line), 1), new Point(0, axisY), new Point(w, axisY));
        var small = new Typeface(Ui.Font);
        for (var m = 0; m <= _duration / 60; m += 5)
        {
            var x = w * m * 60 / _duration;
            ctx.DrawLine(new Pen(Ui.B(Ui.Line), 1), new Point(x, axisY), new Point(x, axisY + 4));
            var t = new FormattedText($"{m}'", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, small, 10, Ui.B(Ui.Muted));
            ctx.DrawText(t, new Point(Math.Min(w - t.Width, Math.Max(0, x - t.Width / 2)), axisY + 4));
        }
        foreach (var c in _chests)
        {
            var x = w * c.Seconds / _duration;
            var color = c.Destroyed ? Ui.Coral : c.Kind switch
            {
                ChestKinds.Normal => Ui.Ink,
                ChestKinds.Rare => Ui.Cyan,
                _ => Ui.Amber, // enterrado, extracción, cartel…
            };
            ctx.DrawLine(new Pen(Ui.B(color, 200), 2), new Point(x, axisY - 34), new Point(x, axisY - 4));
        }
        var bold = new Typeface(Ui.Font, FontStyle.Normal, FontWeight.Bold);
        foreach (var t in _treasures)
        {
            var x = w * t.Seconds / _duration;
            var mark = new FormattedText("◆", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold, 13, Ui.B(t.Golden ? Ui.Amber : Ui.Rose));
            ctx.DrawText(mark, new Point(x - mark.Width / 2, axisY - 56));
        }
    }
}
