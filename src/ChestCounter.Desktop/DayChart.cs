using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ChestCounter.Desktop;

/// <summary>Barras de cofres de los últimos 7 días (hoy en cian, el resto en azul), con la cifra encima y el día debajo.</summary>
internal sealed class DayChart : Control
{
    private IReadOnlyList<DayChests> _days = Array.Empty<DayChests>();

    public void SetDays(IReadOnlyList<DayChests> days)
    {
        _days = days;
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        if (_days.Count == 0) return;
        var w = Bounds.Width;
        var h = Bounds.Height;
        const double top = 20, labelH = 18;
        var max = Math.Max(1, _days.Max(d => d.Chests));
        var slot = w / _days.Count;
        var barW = Math.Min(28, slot * 0.5);
        var typeface = new Typeface(Ui.Font, FontStyle.Normal, FontWeight.Bold);
        var light = new Typeface(Ui.Font);
        for (var i = 0; i < _days.Count; i++)
        {
            var d = _days[i];
            var isToday = d.Day.Date == DateTime.Now.Date;
            var x = slot * i + (slot - barW) / 2;
            var avail = h - top - labelH - 4;
            var barH = d.Chests == 0 ? 3 : Math.Max(3, avail * d.Chests / max);
            var y = top + avail - barH;
            ctx.DrawRectangle(Ui.B(isToday ? Ui.Cyan : Ui.Blue), null, new RoundedRect(new Rect(x, y, barW, barH), 3));

            var value = new FormattedText(L.N(d.Chests), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 11, Ui.B(Ui.Ink));
            ctx.DrawText(value, new Point(x + barW / 2 - value.Width / 2, y - value.Height - 2));
            var name = L.Culture.DateTimeFormat.GetAbbreviatedDayName(d.Day.DayOfWeek);
            name = name.Length > 0 ? char.ToUpper(name[0], L.Culture) + name[1..].TrimEnd('.') : name;
            var label = new FormattedText(name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, light, 11, Ui.B(isToday ? Ui.Ink : Ui.Muted));
            ctx.DrawText(label, new Point(x + barW / 2 - label.Width / 2, h - labelH + 2));
        }
    }
}
