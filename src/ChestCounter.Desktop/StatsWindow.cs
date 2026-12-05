using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ChestCounter.Desktop;

/// <summary>Estadísticas, como en la versión de Windows: suerte con los cofres y el token, puesto, modos y compañeros.</summary>
internal static class StatsWindow
{
    public static void Show(Window owner, MonitorState? state)
    {
        var rows = (state?.Recent ?? Array.Empty<MatchRow>()).Where(r => !r.Live && !r.Pending).ToList();
        var w = Ui.Dialog(owner, L.T("Estadísticas", "Stats"), 640, 820);
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(18) };
        body.Children.Add(Ui.Text(L.T("Estadísticas", "Stats"), 20, Ui.Ink, FontWeight.Bold));
        body.Children.Add(Ui.Text(L.Count(rows.Count, "partida", "partidas", "match", "matches"), 13, Ui.Muted));
        Luck(body, rows);
        Placement(body, rows);
        Modes(body, rows);
        Mates(body, rows);
        var close = Ui.Pill(L.T("Cerrar", "Close"), w.Close, accent: true);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(close);
        w.Content = Ui.Scroll(body);
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) w.Close(); };
        w.Show(owner);
    }

    private static void Luck(StackPanel body, List<MatchRow> rows)
    {
        var chests = rows.Sum(r => r.OwnChestCount);
        var treasures = rows.Sum(r => r.OwnTreasures);
        var tokens = rows.Sum(r => r.OwnTokens);
        var perMatch = rows.Count > 0 ? rows.Average(r => r.OwnChestCount) : 0;
        static string Pct(double p) => (p * 100).ToString(p < 0.01 ? "0.00" : "0.0", L.Culture) + " %";
        static double AtLeastOne(double p, double n) => 1 - Math.Pow(1 - p, n);

        var b = Section(body, L.T("Tu suerte con los cofres", "Your chest luck"), L.F("{0} cofres tuyos", "{0} of your chests", L.N(chests)));
        if (chests < 20)
        {
            b.Children.Add(Note(L.T("Todavía hay muy pocos cofres para calcular nada.", "Too few chests yet to work anything out.")));
            return;
        }
        b.Children.Add(Table(new[] { "", L.T("Cada cofre", "Each chest"), L.T("Cada partida", "Each match") }, header: true));
        if (treasures > 0)
        {
            var p = (double)treasures / chests;
            b.Children.Add(Table(new[] { L.F("Algún tesoro ({0} en total)", "Any treasure ({0} in total)", L.N(treasures)), Pct(p), Pct(AtLeastOne(p, perMatch)) }, color: Ui.Rose));
            b.Children.Add(Note(L.F("Te sale un tesoro en 1 de cada {0} cofres.", "You get a treasure in 1 of every {0} chests.", L.N((int)Math.Round(1 / p)))));
        }
        var expected = rows.Sum(r => r.TokenChance);
        var anyChance = TokenOdds.Combine(rows.Select(r => r.TokenChance));
        var mateChests = rows.Sum(r => r.TokenMateChests);
        tokens += rows.Where(r => r.TokenIncludesTeam && r.OwnTokens == 0).Sum(r => r.TeamTokens);
        var yours = mateChests > 0
            ? L.F("tus {0} cofres + {1} de tus compañeros", "your {0} chests + {1} of your teammates'", L.N(chests), L.N(mateChests))
            : L.F("tus {0} cofres", "your {0} chests", L.N(chests));
        b.Children.Add(Table(new[] { L.F("Tasa de Epic: 1 de cada {0}", "Epic rate: 1 in {0}", TokenOdds.OneInChests.ToString("#,0", L.Culture)),
            "1/" + TokenOdds.OneInChests.ToString("#,0", L.Culture), TokenOdds.Percent(rows.Count > 0 ? expected / rows.Count : 0) }, color: Ui.Amber));
        b.Children.Add(Ui.Text((tokens == 0
                ? L.F("Con {0} tenías un {1} de sacar al menos un token (se esperaban {2}). Te han salido 0: es lo normal.",
                    "With {0} you had a {1} chance of at least one token ({2} expected). You got 0: that's normal.",
                    yours, TokenOdds.Percent(anyChance), expected.ToString("0.###", L.Culture))
                : L.F("Con {0} tenías un {1} de sacar al menos un token (se esperaban {2}). Te han salido {3}.",
                    "With {0} you had a {1} chance of at least one token ({2} expected). You got {3}.",
                    yours, TokenOdds.Percent(anyChance), expected.ToString("0.###", L.Culture), L.N(tokens)))
            + " " + L.F("Para un 50 % de opciones harían falta unos {0} cofres.", "For a 50% chance you'd need about {0} chests.",
                ((int)Math.Round(Math.Log(0.5) / Math.Log(1 - TokenOdds.PerChest(false)))).ToString("#,0", L.Culture)),
            13, Ui.Ink, FontWeight.Normal, TextWrapping.Wrap));
        b.Children.Add(Note(L.T("Las Horas del tesoro multiplican la probabilidad del token (×1,5, o lo que anuncie Epic).",
            "Treasure Hours multiply the token chance (×1.5, or whatever Epic announces).")));
    }

    private static void Placement(StackPanel body, List<MatchRow> rows)
    {
        var buckets = new (string Name, Func<int?, bool> Test, Color Color)[]
        {
            (L.T("Victoria", "Victory"), p => p == 1, Ui.Amber),
            (L.T("Puesto 2–10", "Placed 2–10"), p => p is >= 2 and <= 10, Ui.Cyan),
            (L.T("Puesto 11–25", "Placed 11–25"), p => p is >= 11 and <= 25, Ui.Ink),
            (L.T("Puesto 26 o peor", "Placed 26 or lower"), p => p is >= 26, Ui.Ink),
        };
        var b = Section(body, L.T("Cofres según tu puesto", "Chests by placement"), L.T("media por partida", "average per match"));
        b.Children.Add(Table(new[] { L.T("Puesto", "Placement"), L.T("Partidas", "Matches"), L.T("Media", "Average") }, header: true));
        foreach (var (name, test, color) in buckets)
        {
            var m = rows.Where(r => test(r.Placement)).ToList();
            b.Children.Add(Table(new[] { name, L.N(m.Count), m.Count > 0 ? m.Average(r => r.Chests).ToString("0.0", L.Culture) : "—" }, color: color));
        }
        var top = rows.Where(r => r.Placement is <= 10).ToList();
        var rest = rows.Where(r => r.Placement is > 10).ToList();
        if (top.Count >= 3 && rest.Count >= 3)
        {
            var diff = top.Average(r => r.Chests) - rest.Average(r => r.Chests);
            b.Children.Add(Ui.Text(Math.Abs(diff) < 1
                ? L.T("En el top 10 abres prácticamente los mismos cofres que en el resto de partidas.", "In the top 10 you open about the same number of chests as in other matches.")
                : diff > 0
                    ? L.F("Cuando quedas en el top 10 abres de media {0} cofres más que cuando no.", "When you place top 10 you open {0} more chests on average than when you don't.", diff.ToString("0.0", L.Culture))
                    : L.F("Cuando quedas en el top 10 abres de media {0} cofres menos.", "When you place top 10 you open {0} fewer chests on average.", (-diff).ToString("0.0", L.Culture)),
                13, Ui.Ink, FontWeight.Normal, TextWrapping.Wrap));
        }
    }

    private static void Modes(StackPanel body, List<MatchRow> rows)
    {
        var modes = rows.GroupBy(r => r.Mode).OrderByDescending(g => g.Count()).ToList();
        var b = Section(body, L.T("Por modo", "By mode"), L.Count(modes.Count, "modo", "modos", "mode", "modes"));
        b.Children.Add(Table(new[] { L.T("Modo", "Mode"), L.T("Partidas", "Matches"), L.T("Media", "Average"), L.T("Récord", "Best"), L.T("Victorias", "Wins") }, header: true));
        foreach (var g in modes)
        {
            var wins = g.Count(r => r.Placement == 1);
            b.Children.Add(Table(new[] { g.Key, L.N(g.Count()), g.Average(r => r.Chests).ToString("0.0", L.Culture), L.N(g.Max(r => r.Chests)), wins > 0 ? L.N(wins) : "—" }));
        }
    }

    private static void Mates(StackPanel body, List<MatchRow> rows)
    {
        var mates = rows
            .SelectMany(r => (r.Detail.Mates ?? (IReadOnlyList<MateDetail>)Array.Empty<MateDetail>()).Select(m => (Row: r, Mate: m)))
            .GroupBy(x => x.Mate.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Name: g.First().Mate.Name, Matches: g.Count(), Wins: g.Count(x => x.Row.Placement == 1),
                Avg: g.Average(x => x.Mate.Chests), Mine: g.Average(x => x.Row.Chests), Exact: g.All(x => x.Mate.Verified)))
            .OrderByDescending(m => m.Matches).ThenByDescending(m => m.Wins)
            .Take(15)
            .ToList();
        var b = Section(body, L.T("Compañeros", "Teammates"), "");
        if (mates.Count == 0)
        {
            b.Children.Add(Note(L.T("No hay partidas con compañeros guardados.", "No matches with saved teammates.")));
            return;
        }
        b.Children.Add(Table(new[] { L.T("Compañero", "Teammate"), L.T("Juntos", "Together"), L.T("Suyos", "Theirs"), L.T("Tuyos", "Yours"), L.T("Victorias", "Wins") }, header: true));
        foreach (var m in mates)
        {
            b.Children.Add(Table(new[] { m.Name, L.N(m.Matches), m.Avg.ToString("0.0", L.Culture) + (m.Exact ? "" : "+"), m.Mine.ToString("0.0", L.Culture), m.Wins > 0 ? L.N(m.Wins) : "—" }));
        }
        b.Children.Add(Note(L.T("«Suyos» y «Tuyos» son cofres de media por partida juntos. Los suyos son un mínimo (+) salvo que los suba desde la party.",
            "“Theirs” and “Yours” are average chests per match together. Theirs are a minimum (+) unless they upload them through the party.")));
    }

    // ---- Piezas -------------------------------------------------------------------------------------------------

    private static StackPanel Section(StackPanel body, string title, string summary)
    {
        var rows = new StackPanel { Spacing = 4 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        head.Children.Add(Ui.Text(title, 15, Ui.Ink, FontWeight.Bold));
        var s = Ui.Text(summary, 12, Ui.Muted);
        Grid.SetColumn(s, 1);
        head.Children.Add(s);
        var box = new StackPanel();
        box.Children.Add(head);
        box.Children.Add(rows);
        body.Children.Add(Ui.Card(box, new Thickness(14, 12)));
        return rows;
    }

    /// <summary>Fila de tabla: primera columna ancha y el resto a la derecha.</summary>
    private static Grid Table(string[] cells, bool header = false, Color? color = null)
    {
        var cols = "*" + string.Concat(Enumerable.Repeat(",80", cells.Length - 1));
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(cols) };
        for (var i = 0; i < cells.Length; i++)
        {
            var t = Ui.Text(cells[i], header ? 11 : 13, header ? Ui.Muted : i == 0 ? Ui.Ink : color ?? Ui.Ink,
                header ? FontWeight.SemiBold : i == 0 ? FontWeight.Normal : FontWeight.SemiBold);
            if (i > 0) t.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(t, i);
            g.Children.Add(t);
        }
        return g;
    }

    private static Control Note(string text) => Ui.Text(text, 12, Ui.Muted, FontWeight.Normal, TextWrapping.Wrap);
}
