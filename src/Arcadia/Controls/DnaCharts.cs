using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Arcadia.Controls;

/// <summary>Base of the drawn charts of "Ton ADN de joueur": colours taken from the current theme.</summary>
public abstract class DnaChart : FrameworkElement
{
    protected static readonly Typeface LabelFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    protected Brush Res(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
    protected Color Accent => (TryFindResource("Accent") as SolidColorBrush)?.Color ?? (TryFindResource("AccentColor") as Color?) ?? Colors.MediumPurple;
    protected Brush Fill => Res("AccentGradient", new SolidColorBrush(Accent));

    protected FormattedText Text(string text, double size, Brush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, LabelFace, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected static Brush WithAlpha(Color c, byte a)
    {
        var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }
}

/// <summary>Radar of the favourite genres (3 to 6 axes, values 0-1).</summary>
public sealed class GenreRadar : DnaChart
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items), typeof(object), typeof(GenreRadar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>List of (genre, value 0-1).</summary>
    public object? Items { get => GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Items is not List<(string Genre, double Value)> items || items.Count < 3) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = Math.Min(ActualWidth, ActualHeight) / 2 - 46;
        var n = items.Count;
        Point At(int i, double r) => new(center.X + r * Math.Sin(2 * Math.PI * i / n), center.Y - r * Math.Cos(2 * Math.PI * i / n));

        var grid = new Pen(Res("Stroke", Brushes.Gray), 1);
        for (var ring = 1; ring <= 4; ring++)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(At(0, radius * ring / 4), false, true);
                for (var i = 1; i < n; i++) g.LineTo(At(i, radius * ring / 4), true, false);
            }
            dc.DrawGeometry(null, grid, geo);
        }
        for (var i = 0; i < n; i++) dc.DrawLine(grid, center, At(i, radius));

        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(At(0, radius * Math.Max(0.08, items[0].Value)), true, true);
            for (var i = 1; i < n; i++) g.LineTo(At(i, radius * Math.Max(0.08, items[i].Value)), true, false);
        }
        var fill = Fill.Clone();
        fill.Opacity = 0.55;
        dc.DrawGeometry(fill, new Pen(WithAlpha(Colors.White, 230), 2) { LineJoin = PenLineJoin.Round }, shape);
        for (var i = 0; i < n; i++) dc.DrawEllipse(Brushes.White, null, At(i, radius * Math.Max(0.08, items[i].Value)), 3.5, 3.5);

        var text = Res("TextPrimary", Brushes.White);
        for (var i = 0; i < n; i++)
        {
            var label = items[i].Genre.Length > 16 ? items[i].Genre[..15] + "…" : items[i].Genre;
            var ft = Text(label, 12.5, text);
            var p = At(i, radius + 18);
            var x = p.X - ft.Width / 2 + Math.Sin(2 * Math.PI * i / n) * ft.Width / 2;
            dc.DrawText(ft, new Point(x, p.Y - ft.Height / 2));
        }
    }
}

/// <summary>24-hour clock: one bar per hour, as long as the play time started in that hour.</summary>
public sealed class HourClock : DnaChart
{
    public static readonly DependencyProperty HoursProperty = DependencyProperty.Register(nameof(Hours), typeof(double[]), typeof(HourClock),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double[]? Hours { get => (double[]?)GetValue(HoursProperty); set => SetValue(HoursProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var hours = Hours ?? new double[24];
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var outer = Math.Min(ActualWidth, ActualHeight) / 2 - 24;
        var inner = outer * 0.42;
        dc.DrawEllipse(null, new Pen(Res("Stroke", Brushes.Gray), 1), center, inner - 6, inner - 6);
        dc.DrawEllipse(null, new Pen(Res("Stroke", Brushes.Gray), 1) { DashStyle = DashStyles.Dot }, center, outer, outer);
        var accent = Accent;
        for (var h = 0; h < 24; h++)
        {
            var angle = 2 * Math.PI * h / 24;
            var len = inner + (outer - inner) * Math.Max(0.04, hours[h]);
            var from = new Point(center.X + inner * Math.Sin(angle), center.Y - inner * Math.Cos(angle));
            var to = new Point(center.X + len * Math.Sin(angle), center.Y - len * Math.Cos(angle));
            var pen = new Pen(hours[h] > 0 ? WithAlpha(accent, (byte)(110 + 145 * hours[h])) : Res("Surface2", Brushes.DimGray), 6.5)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(pen, from, to);
        }
        var muted = Res("TextMuted", Brushes.Gray);
        foreach (var (h, label) in new[] { (0, "0 h"), (6, "6 h"), (12, "12 h"), (18, "18 h") })
        {
            var angle = 2 * Math.PI * h / 24;
            var r = outer + 14;
            var ft = Text(label, 11, muted);
            dc.DrawText(ft, new Point(center.X + r * Math.Sin(angle) - ft.Width / 2, center.Y - r * Math.Cos(angle) - ft.Height / 2));
        }
    }
}

/// <summary>Calendar of the days played: one square per day, Monday at the top, the last week on the right.</summary>
public sealed class DayHeatmap : DnaChart
{
    public static readonly DependencyProperty DaysProperty = DependencyProperty.Register(nameof(Days), typeof(object), typeof(DayHeatmap),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>List of (day, seconds), oldest first, starting on a Monday.</summary>
    public object? Days { get => GetValue(DaysProperty); set => SetValue(DaysProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Days is not List<(DateTime Day, long Seconds)> days || days.Count == 0) return;
        var weeks = (days.Count + 6) / 7;
        const double gap = 3;
        var cell = Math.Min((ActualWidth - gap * (weeks - 1)) / weeks, (ActualHeight - 18 - gap * 6) / 7);
        var played = days.Where(d => d.Seconds > 0).Select(d => d.Seconds).OrderBy(s => s).ToList();
        double Level(long s)
        {
            if (s <= 0 || played.Count == 0) return 0;
            var rank = played.FindLastIndex(x => x <= s) + 1;
            return 0.3 + 0.7 * rank / played.Count;
        }
        var empty = Res("Surface2", Brushes.DimGray);
        var accent = Accent;
        var muted = Res("TextMuted", Brushes.Gray);
        string? lastMonth = null;
        for (var i = 0; i < days.Count; i++)
        {
            var week = i / 7;
            var dow = i % 7;
            var x = week * (cell + gap);
            var y = 18 + dow * (cell + gap);
            var level = Level(days[i].Seconds);
            dc.DrawRoundedRectangle(level > 0 ? WithAlpha(accent, (byte)(255 * level)) : empty, null, new Rect(x, y, cell, cell), 3, 3);
            if (dow == 0)
            {
                var month = days[i].Day.ToString("MMM", CultureInfo.GetCultureInfo("fr-FR"));
                if (month != lastMonth && days[i].Day.Day <= 7)
                {
                    dc.DrawText(Text(month, 10.5, muted), new Point(x, 0));
                    lastMonth = month;
                }
            }
        }
    }
}
