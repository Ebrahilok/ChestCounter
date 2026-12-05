using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace ChestCounter.Desktop;

/// <summary>Paleta y piezas de la interfaz: los mismos colores que la versión de Windows (azul noche, cian y ámbar).</summary>
internal static class Ui
{
    public static readonly Color Bg = Color.FromRgb(11, 14, 20);
    public static readonly Color CardBg = Color.FromRgb(21, 26, 36);
    public static readonly Color CardEdge = Color.FromRgb(38, 46, 61);
    public static readonly Color Panel = Color.FromRgb(28, 35, 48);
    public static readonly Color PanelHover = Color.FromRgb(38, 47, 64);
    public static readonly Color Line = Color.FromRgb(52, 61, 80);
    public static readonly Color Ink = Color.FromRgb(230, 234, 242);
    public static readonly Color Muted = Color.FromRgb(122, 132, 150);
    public static readonly Color Cyan = Color.FromRgb(56, 214, 240);
    public static readonly Color Amber = Color.FromRgb(255, 184, 77);
    public static readonly Color Mint = Color.FromRgb(61, 220, 151);
    public static readonly Color AccentInk = Color.FromRgb(8, 22, 30);
    public static readonly Color AccentSoft = Color.FromRgb(150, 230, 245);
    public static readonly Color Blue = Color.FromRgb(56, 120, 220);
    public static readonly Color Rose = Color.FromRgb(255, 128, 170);
    public static readonly Color Coral = Color.FromRgb(255, 99, 99);
    public static readonly Color TreasurePanel = Color.FromRgb(48, 38, 20);

    public static readonly FontFamily Font = new("Segoe UI, Noto Sans, DejaVu Sans, Cantarell, sans-serif");

    public static IBrush B(Color c) => new SolidColorBrush(c);

    public static IBrush B(Color c, byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));

    public static TextBlock Text(string text, double size = 13, Color? color = null, FontWeight weight = FontWeight.Normal,
        TextWrapping wrap = TextWrapping.NoWrap) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = B(color ?? Ink),
        TextWrapping = wrap,
        TextTrimming = wrap == TextWrapping.NoWrap ? TextTrimming.CharacterEllipsis : TextTrimming.None,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Tarjeta redondeada con borde, como en la versión de Windows.</summary>
    public static Border Card(Control child, Thickness? padding = null, Color? edge = null, Color? background = null) => new()
    {
        Background = B(background ?? CardBg),
        BorderBrush = B(edge ?? CardEdge),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = padding ?? new Thickness(16, 12),
        Child = child,
    };

    /// <summary>Botón píldora (fondo de panel, borde al pasar el ratón).</summary>
    public static Button Pill(string text, Action onClick, bool accent = false)
    {
        var b = new Button
        {
            Content = text,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            MinWidth = 110,
            Height = 40,
            Padding = new Thickness(18, 0),
            CornerRadius = new CornerRadius(11),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = B(accent ? Cyan : Panel),
            Foreground = B(accent ? AccentInk : Ink),
            BorderBrush = B(accent ? Cyan : Line),
            BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Border Divider(double top = 6, double bottom = 6) => new()
    {
        Height = 1,
        Background = B(Line),
        Margin = new Thickness(0, top, 0, bottom),
    };

    /// <summary>Fila «nombre ··· valor» de las tarjetas de detalle.</summary>
    public static Grid Row(string name, string value, Color valueColor, Color? nameColor = null, bool bold = false, double indent = 0, double size = 13)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(indent, 2, 0, 2) };
        var n = Text(name, size, nameColor ?? (indent > 0 ? Muted : Ink), bold ? FontWeight.SemiBold : FontWeight.Normal, TextWrapping.Wrap);
        var v = Text(value, size, valueColor, bold ? FontWeight.Bold : FontWeight.SemiBold);
        v.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(v, 1);
        g.Children.Add(n);
        g.Children.Add(v);
        return g;
    }

    /// <summary>Insignia redondeada (puesto: «Victoria», «#3/80»).</summary>
    public static Border Badge(string text, Color fg, IBrush bg) => new()
    {
        Background = bg,
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(8, 1),
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = B(fg) },
    };

    public static ScrollViewer Scroll(Control content) => new()
    {
        Content = content,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    /// <summary>Ventana secundaria con el estilo de la app.</summary>
    public static Window Dialog(Window? owner, string title, double width, double height) => new()
    {
        Title = title,
        Width = width,
        Height = height,
        MinWidth = Math.Min(width, 380),
        MinHeight = 300,
        Background = B(Bg),
        FontFamily = Font,
        WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
        Icon = AppAssets.Icon,
    };
}
