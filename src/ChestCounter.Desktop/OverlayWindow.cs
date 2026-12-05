using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace ChestCounter.Desktop;

/// <summary>
/// Overlay: ventana pequeña siempre encima con el total, la partida en curso (o la última) y las filas de la sesión.
/// Se arrastra con el ratón y recuerda su sitio. Encima del juego funciona con Fortnite en «Ventana sin bordes».
/// </summary>
internal sealed class OverlayWindow : Window
{
    private readonly Config _config;
    private readonly TextBlock _title = Ui.Text("CHESTS", 11, Ui.Muted, FontWeight.Bold);
    private readonly TextBlock _total = Ui.Text("—", 30, Ui.Amber, FontWeight.Bold);
    private readonly TextBlock _current = Ui.Text("—", 22, Ui.Ink, FontWeight.Bold);
    private readonly TextBlock _caption = Ui.Text("", 10, Ui.Muted, FontWeight.Bold);
    private readonly StackPanel _rows = new() { Orientation = Orientation.Horizontal, Spacing = 16 };
    private readonly Border _frame;

    public OverlayWindow(Config config)
    {
        _config = config;
        Title = "Chests";
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        FontFamily = Ui.Font;
        if (config.OverlayX is { } x && config.OverlayY is { } y && x > -10000)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(x, y);
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        var totalBox = new StackPanel();
        totalBox.Children.Add(_total);
        totalBox.Children.Add(Ui.Text("TOTAL", 10, Ui.Muted, FontWeight.Bold));
        var currentBox = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 0, 0, 0) };
        _current.HorizontalAlignment = HorizontalAlignment.Right;
        _caption.HorizontalAlignment = HorizontalAlignment.Right;
        currentBox.Children.Add(_current);
        currentBox.Children.Add(_caption);
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(totalBox);
        Grid.SetColumn(currentBox, 1);
        top.Children.Add(currentBox);

        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(_title);
        body.Children.Add(top);
        body.Children.Add(new Border { Height = 1, Background = Ui.B(Ui.Line) });
        body.Children.Add(_rows);
        _frame = new Border
        {
            Background = Ui.B(Ui.CardBg, 235),
            BorderBrush = Ui.B(Ui.CardEdge),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 10),
            Child = body,
            Cursor = new Cursor(StandardCursorType.SizeAll),
        };
        Content = _frame;
        ToolTip.SetTip(_frame, L.T("Arrastra para moverlo · clic derecho para cerrarlo", "Drag to move · right-click to close"));

        PointerPressed += (_, e) =>
        {
            var point = e.GetCurrentPoint(this);
            if (point.Properties.IsLeftButtonPressed) BeginMoveDrag(e);
            else if (point.Properties.IsRightButtonPressed) Close();
        };
        PositionChanged += (_, _) =>
        {
            _config.OverlayX = Position.X;
            _config.OverlayY = Position.Y;
        };
    }

    public void Render(OverlayView v)
    {
        _total.Text = v.Total;
        _current.Text = v.Current ?? "—";
        _current.Foreground = Ui.B(v.CurrentLive ? Ui.Mint : Ui.Ink);
        _caption.Text = v.CurrentCaption.ToUpper(L.Culture);
        _title.Text = v.TreasureHour ?? (v.Badge ?? L.T("COFRES", "CHESTS"));
        _title.Foreground = Ui.B(v.TreasureHour != null ? Ui.Amber : Ui.Muted);
        _frame.BorderBrush = Ui.B(v.TreasureHour != null ? Ui.Amber : Ui.CardEdge);
        _rows.Children.Clear();
        foreach (var r in v.Rows)
        {
            var cell = new StackPanel { Spacing = 0 };
            cell.Children.Add(Ui.Text(r.Label.ToUpper(L.Culture), 9, Ui.Muted, FontWeight.Bold));
            cell.Children.Add(Ui.Text(r.Value, 13, r.Treasure ? Ui.Rose : Ui.Ink, FontWeight.Bold));
            _rows.Children.Add(cell);
        }
    }
}
