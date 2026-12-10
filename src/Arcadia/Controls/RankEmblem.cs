using System.Windows;
using System.Windows.Media;
using Arcadia.Services;

namespace Arcadia.Controls;

/// <summary>
/// Emblem of an Arcadia rank, drawn in vectors (original artwork): each rank has its own shape, metal and
/// ornaments, richer from Recrue (plain steel shield) to Légende (crowned, winged, radiant crest).
/// Drawn on a 100×100 grid scaled to the control. <see cref="Shine"/> sweeps a gleam across it (0 → 1).
/// </summary>
public sealed class RankEmblem : FrameworkElement
{
    public static readonly DependencyProperty TierProperty = DependencyProperty.Register(nameof(Tier), typeof(RankTier), typeof(RankEmblem),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShineProperty = DependencyProperty.Register(nameof(Shine), typeof(double), typeof(RankEmblem),
        new FrameworkPropertyMetadata(-1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public RankTier? Tier { get => (RankTier?)GetValue(TierProperty); set => SetValue(TierProperty, value); }

    /// <summary>Position of the gleam across the emblem (0-1); outside that range, no gleam.</summary>
    public double Shine { get => (double)GetValue(ShineProperty); set => SetValue(ShineProperty, value); }

    // ---- palette ----
    private Color _light, _mid, _dark, _deep;
    private int _index;

    protected override void OnRender(DrawingContext dc)
    {
        if (Tier is not { } tier) return;
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        _index = Math.Max(0, ArcadiaRank.Tiers.ToList().FindIndex(t => t.Name == tier.Name));
        _light = Parse(tier.Color);
        _dark = Parse(tier.Color2);
        _mid = Mix(_light, _dark, 0.45);
        _deep = Mix(_dark, Colors.Black, 0.45);

        dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
        dc.PushTransform(new ScaleTransform(size / 100, size / 100));
        var detailed = size >= 40; // small emblems (sidebar): the silhouette only, no fine strokes

        // 1. behind: glow, rays, halo
        if (_index >= 3)
            dc.DrawEllipse(new RadialGradientBrush(WithAlpha(_light, (byte)(_index >= 6 ? 0x70 : 0x48)), WithAlpha(_light, 0)), null, new Point(50, 52), 50, 50);
        if (_index is 5 or 7) DrawRays(dc, _index == 7 ? 16 : 12, _index == 7 ? 50 : 46);
        if (_index == 7)
            dc.DrawEllipse(null, new Pen(Metal(Mix(_light, Colors.White, 0.4), _dark), 1.6), new Point(50, 52), 44, 44);

        // 2. wings and laurels
        if (_index >= 5) DrawWings(dc, big: _index >= 6, detailed);
        if (_index is >= 2 and <= 4) DrawLaurels(dc, full: _index >= 3, detailed);

        // 3. the body
        var body = _index switch
        {
            4 => Hexagon(50, 52, 34),
            5 => Diamond(),
            _ => Shield(0),
        };
        var inner = _index switch
        {
            4 => Hexagon(50, 52, 27),
            5 => null,
            _ => Shield(7),
        };
        dc.DrawGeometry(Metal(_mid, _deep), new Pen(new SolidColorBrush(_deep), 1.4) { LineJoin = PenLineJoin.Round }, body);
        if (_index == 5) DrawDiamondFacets(dc);
        else if (inner != null)
        {
            dc.DrawGeometry(Metal(_light, _dark), new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x70)), 0.9) { LineJoin = PenLineJoin.Round }, inner);
            if (_index == 4) DrawHexFacets(dc);
        }
        if (_index >= 6 && detailed) // golden filet inside the crowned crests
            dc.DrawGeometry(null, new Pen(Metal(Color.FromRgb(0xFF, 0xF1, 0xB0), Color.FromRgb(0xB0, 0x74, 0x00)), 1.3), Shield(12));
        // sheen on the upper half
        dc.PushClip(body);
        dc.DrawRectangle(new LinearGradientBrush(WithAlpha(Colors.White, 0x55), WithAlpha(Colors.White, 0), 90), null, new Rect(0, 0, 100, 48));
        dc.Pop();

        // 4. the mark of the rank
        switch (_index)
        {
            case 0: DrawChevrons(dc, 1); break;
            case 1: DrawChevrons(dc, 2); if (detailed) DrawStuds(dc); break;
            case 2: DrawChevrons(dc, 3); break;
            case 3: DrawStar(dc, 50, 50, 17, 7.2, Mix(Colors.White, _light, 0.3)); break;
            case 6: DrawOvalGem(dc); break;
            case 7: DrawStar(dc, 50, 52, 18, 7.6, Colors.White); break;
        }

        // 5. crown
        if (_index >= 6) DrawCrown(dc, detailed);

        // 6. gleam
        if (Shine is >= 0 and <= 1)
        {
            dc.PushClip(body);
            var x = -30 + Shine * 160;
            var band = new StreamGeometry();
            using (var g = band.Open())
            {
                g.BeginFigure(new Point(x, 0), true, true);
                g.LineTo(new Point(x + 14, 0), false, false);
                g.LineTo(new Point(x - 16, 100), false, false);
                g.LineTo(new Point(x - 30, 100), false, false);
            }
            dc.DrawGeometry(new LinearGradientBrush(WithAlpha(Colors.White, 0), WithAlpha(Colors.White, 0xB0), 0) { GradientStops = { new(WithAlpha(Colors.White, 0), 0), new(WithAlpha(Colors.White, 0xB0), 0.5), new(WithAlpha(Colors.White, 0), 1) } }, null, band);
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();
    }

    // ---------------------------------------------------------------------------------------------
    // Shapes
    // ---------------------------------------------------------------------------------------------

    /// <summary>Heater shield, inset by <paramref name="inset"/> units.</summary>
    private static Geometry Shield(double inset)
    {
        double top = 16 + inset, left = 22 + inset * 0.9, right = 78 - inset * 0.9, bottom = 90 - inset * 1.2;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(50, top - 4 + inset * 0.2), true, true);
            c.QuadraticBezierTo(new Point(64, top + 3), new Point(right, top), true, true);
            c.LineTo(new Point(right, 50), true, true);
            c.BezierTo(new Point(right, 68 - inset * 0.3), new Point(66, bottom - 9), new Point(50, bottom), true, true);
            c.BezierTo(new Point(34, bottom - 9), new Point(left, 68 - inset * 0.3), new Point(left, 50), true, true);
            c.LineTo(new Point(left, top), true, true);
            c.QuadraticBezierTo(new Point(36, top + 3), new Point(50, top - 4 + inset * 0.2), true, true);
        }
        g.Freeze();
        return g;
    }

    private static Point[] HexPoints(double cx, double cy, double r) =>
        Enumerable.Range(0, 6).Select(i => new Point(cx + r * Math.Sin(i * Math.PI / 3), cy - r * Math.Cos(i * Math.PI / 3))).ToArray();

    private static Geometry Polygon(IReadOnlyList<Point> points)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(points[0], true, true);
            c.PolyLineTo(points.Skip(1).ToList(), true, true);
        }
        g.Freeze();
        return g;
    }

    private static Geometry Hexagon(double cx, double cy, double r) => Polygon(HexPoints(cx, cy, r));

    // brilliant cut seen from the side: table, crown, girdle, pavilion
    private static readonly Point DTableL = new(37, 22), DTableR = new(63, 22), DGirdleL = new(14, 42), DGirdleR = new(86, 42), DTip = new(50, 92);

    private static Geometry Diamond() => Polygon(new[] { DTableL, DTableR, DGirdleR, DTip, DGirdleL });

    // ---------------------------------------------------------------------------------------------
    // Ornaments
    // ---------------------------------------------------------------------------------------------

    private void DrawRays(DrawingContext dc, int count, double length)
    {
        var ray = _index == 7 ? Color.FromRgb(0xFF, 0xE0, 0x8A) : _light;
        var brush = new RadialGradientBrush(WithAlpha(ray, 0xC0), WithAlpha(ray, 0)) { Center = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
        for (var i = 0; i < count; i++)
        {
            var a = 2 * Math.PI * i / count + Math.PI / count;
            var spread = i % 2 == 0 ? 0.07 : 0.045;
            var len = i % 2 == 0 ? length : length * 0.8;
            var p1 = new Point(50 + len * Math.Cos(a - spread), 52 + len * Math.Sin(a - spread));
            var p2 = new Point(50 + len * Math.Cos(a + spread), 52 + len * Math.Sin(a + spread));
            dc.DrawGeometry(brush, null, Polygon(new[] { new Point(50, 52), p1, p2 }));
        }
    }

    /// <summary>Two rows of tapered feathers on each side: long flight feathers behind, shorter coverts in front.</summary>
    private void DrawWings(DrawingContext dc, bool big, bool detailed)
    {
        var spine = detailed ? new Pen(new SolidColorBrush(WithAlpha(_deep, 0x90)), 0.6) : null;
        var edge = detailed ? new Pen(new SolidColorBrush(WithAlpha(_deep, 0xB0)), 0.6) { LineJoin = PenLineJoin.Round } : null;
        foreach (var side in new[] { -1, 1 })
        {
            var root = new Point(50 + side * (big ? 19 : 21), big ? 44 : 48);
            foreach (var row in new[] { 0, 1 }) // 0: flight feathers (behind), 1: coverts
            {
                var count = big ? (row == 0 ? 7 : 5) : (row == 0 ? 5 : 3);
                for (var i = 0; i < count; i++)
                {
                    var t = count == 1 ? 0 : i / (double)(count - 1);
                    var angle = (row == 0 ? 172 : 180) + t * (big ? 74 : 58); // degrees for the left wing, y down
                    var len = row == 0
                        ? (big ? 30 : 22) + (big ? 10 : 6) * Math.Sin(t * Math.PI * 0.8)
                        : (big ? 17 : 13) + 4 * Math.Sin(t * Math.PI * 0.8);
                    var width = row == 0 ? (big ? 7.5 : 6.5) : (big ? 7 : 6);
                    var light = row == 0 ? Mix(_light, Colors.White, 0.45) : Mix(_light, Colors.White, 0.15);
                    var fill = new LinearGradientBrush(row == 0 ? _mid : _dark, light, new Point(0, 0.5), new Point(1, 0.5));
                    // the feather is drawn along +x from its root, then turned into place
                    var rotation = side < 0 ? angle : 180 - angle;
                    dc.PushTransform(new TranslateTransform(root.X, root.Y));
                    dc.PushTransform(new RotateTransform(rotation));
                    dc.PushTransform(new TranslateTransform(row == 0 ? 2 : 1, 0));
                    var feather = new StreamGeometry();
                    using (var c = feather.Open())
                    {
                        c.BeginFigure(new Point(0, -width * 0.32), true, true);
                        c.BezierTo(new Point(len * 0.35, -width * 0.62), new Point(len * 0.8, -width * 0.5), new Point(len, 0), true, true);
                        c.BezierTo(new Point(len * 0.8, width * 0.3), new Point(len * 0.35, width * 0.52), new Point(0, width * 0.32), true, true);
                    }
                    dc.DrawGeometry(fill, edge, feather);
                    if (spine != null) dc.DrawLine(spine, new Point(1, 0), new Point(len * 0.85, 0));
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                }
            }
        }
    }

    private void DrawLaurels(DrawingContext dc, bool full, bool detailed)
    {
        var leaf = Metal(Mix(_light, Colors.White, 0.15), _dark);
        var stem = new Pen(new SolidColorBrush(_dark), 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var leafPen = detailed ? new Pen(new SolidColorBrush(_deep), 0.5) : null;
        var leaves = full ? 7 : 5;
        foreach (var side in new[] { -1, 1 })
        {
            Point At(double phiDeg)
            {
                var phi = phiDeg * Math.PI / 180;
                var x = 40 * Math.Cos(phi);
                return new Point(50 + (side < 0 ? x : -x), 54 + 40 * Math.Sin(phi));
            }
            var from = 102.0;
            var to = full ? 222.0 : 196.0;
            var arc = new StreamGeometry();
            using (var c = arc.Open())
            {
                c.BeginFigure(At(from), false, false);
                for (var a = from + 6; a <= to; a += 6) c.LineTo(At(a), true, true);
            }
            dc.DrawGeometry(null, stem, arc);
            for (var i = 0; i < leaves; i++)
            {
                var a = from + 10 + (to - from - 10) * i / (leaves - 1);
                var p = At(a);
                var next = At(a + 4);
                var tangent = Math.Atan2(next.Y - p.Y, next.X - p.X) * 180 / Math.PI;
                foreach (var outward in new[] { 1, -1 })
                {
                    var angle = tangent + outward * 38;
                    var r = angle * Math.PI / 180;
                    var center = new Point(p.X + Math.Cos(r) * 4.6, p.Y + Math.Sin(r) * 4.6);
                    dc.DrawGeometry(leaf, leafPen, new EllipseGeometry(center, 5.2, 2.3) { Transform = new RotateTransform(angle, center.X, center.Y) });
                }
            }
        }
    }

    private void DrawChevrons(DrawingContext dc, int count)
    {
        var fill = Metal(_deep, Mix(_deep, Colors.Black, 0.3));
        var highlight = new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x80)), 0.8);
        var top = 58 - (count - 1) * 6.5;
        for (var i = 0; i < count; i++)
        {
            var y = top + i * 13 - 8;
            var chevron = Polygon(new[]
            {
                new Point(32, y), new Point(50, y + 11), new Point(68, y),
                new Point(68, y + 7), new Point(50, y + 18), new Point(32, y + 7),
            });
            dc.PushTransform(new TranslateTransform(0, 0.9));
            dc.DrawGeometry(null, highlight, chevron);
            dc.Pop();
            dc.DrawGeometry(fill, null, chevron);
        }
    }

    private void DrawStuds(DrawingContext dc)
    {
        var stud = new RadialGradientBrush(Mix(_light, Colors.White, 0.5), _dark) { GradientOrigin = new Point(0.3, 0.3) };
        foreach (var p in new[] { new Point(28, 25), new Point(72, 25), new Point(28, 52), new Point(72, 52), new Point(50, 80) })
            dc.DrawEllipse(stud, null, p, 2.1, 2.1);
    }

    private void DrawStar(DrawingContext dc, double cx, double cy, double outer, double inner, Color face)
    {
        var points = Enumerable.Range(0, 10).Select(i =>
        {
            var r = i % 2 == 0 ? outer : inner;
            var a = -Math.PI / 2 + i * Math.PI / 5;
            return new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
        }).ToArray();
        dc.DrawGeometry(Metal(face, _dark), new Pen(new SolidColorBrush(_deep), 1.2) { LineJoin = PenLineJoin.Round }, Polygon(points));
        // facets: a light and a shaded half on every branch
        var shade = new SolidColorBrush(WithAlpha(_deep, 0x50));
        var center = new Point(cx, cy);
        for (var i = 0; i < 10; i += 2)
            dc.DrawGeometry(shade, null, Polygon(new[] { center, points[i], points[(i + 1) % 10] }));
    }

    private void DrawOvalGem(DrawingContext dc)
    {
        var center = new Point(50, 52);
        var gem = new RadialGradientBrush(Mix(_light, Colors.White, 0.4), _dark) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.45, 0.4) };
        dc.DrawEllipse(Metal(Mix(Colors.White, _light, 0.3), _dark), new Pen(new SolidColorBrush(_deep), 1), center, 15, 19);
        dc.DrawEllipse(gem, new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x60)), 0.7), center, 11.5, 15.5);
        var facet = new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x45)), 0.6);
        dc.DrawLine(facet, new Point(50, 36.5), new Point(50, 67.5));
        dc.DrawLine(facet, new Point(38.5, 52), new Point(61.5, 52));
        dc.DrawEllipse(new SolidColorBrush(WithAlpha(Colors.White, 0xC0)), null, new Point(45, 44), 2.6, 3.6);
    }

    private void DrawCrown(DrawingContext dc, bool detailed)
    {
        var gold = Metal(Color.FromRgb(0xFF, 0xF1, 0xB0), Color.FromRgb(0xB0, 0x74, 0x00));
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x6B, 0x45, 0x00)), 1) { LineJoin = PenLineJoin.Round };
        var crown = Polygon(new[]
        {
            new Point(33, 18), new Point(30, 4), new Point(40, 10.5), new Point(50, 1.5), new Point(60, 10.5), new Point(70, 4), new Point(67, 18),
        });
        dc.DrawGeometry(gold, pen, crown);
        dc.DrawRectangle(gold, pen, new Rect(32.5, 15.5, 35, 4.5));
        var jewel = new RadialGradientBrush(Mix(_light, Colors.White, 0.5), _dark) { GradientOrigin = new Point(0.3, 0.3) };
        foreach (var p in new[] { new Point(30, 4), new Point(50, 1.5), new Point(70, 4) })
            dc.DrawEllipse(gold, pen, p, 2.4, 2.4);
        if (detailed) dc.DrawEllipse(jewel, null, new Point(50, 17.7), 2.2, 2.2);
    }

    private void DrawHexFacets(DrawingContext dc)
    {
        var outer = HexPoints(50, 52, 27);
        var inner = HexPoints(50, 52, 14);
        for (var i = 0; i < 6; i++)
        {
            var shade = i is 0 or 5 ? WithAlpha(Colors.White, 0x50) : i is 2 or 3 ? WithAlpha(_deep, 0x60) : WithAlpha(_deep, 0x25);
            dc.DrawGeometry(new SolidColorBrush(shade), null, Polygon(new[] { outer[i], outer[(i + 1) % 6], inner[(i + 1) % 6], inner[i] }));
        }
        dc.DrawGeometry(Metal(Mix(_light, Colors.White, 0.5), _light), new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x90)), 0.7), Polygon(inner));
        dc.DrawEllipse(new SolidColorBrush(WithAlpha(Colors.White, 0xD0)), null, new Point(45, 46), 2.2, 2.2);
    }

    private void DrawDiamondFacets(DrawingContext dc)
    {
        // crown: table, then triangles to the girdle; pavilion: long facets to the tip
        var light = Mix(_light, Colors.White, 0.45);
        var tableMid = new Point(50, 42);
        var crownL = new Point(30, 42);
        var crownR = new Point(70, 42);
        void Facet(Color c, params Point[] p) => dc.DrawGeometry(new SolidColorBrush(c), null, Polygon(p));
        Facet(light, DTableL, DTableR, tableMid);
        Facet(_light, DTableL, tableMid, crownL);
        Facet(_mid, DTableR, crownR, tableMid);
        Facet(Mix(light, _light, 0.5), DTableL, crownL, DGirdleL);
        Facet(_dark, DTableR, DGirdleR, crownR);
        Facet(_mid, DGirdleL, crownL, DTip);
        Facet(_light, crownL, tableMid, DTip);
        Facet(_dark, tableMid, crownR, DTip);
        Facet(_deep, crownR, DGirdleR, DTip);
        var edge = new Pen(new SolidColorBrush(WithAlpha(Colors.White, 0x70)), 0.7) { LineJoin = PenLineJoin.Round };
        dc.DrawLine(edge, DGirdleL, DGirdleR);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(_deep), 1.4) { LineJoin = PenLineJoin.Round }, Diamond());
        dc.DrawEllipse(new SolidColorBrush(WithAlpha(Colors.White, 0xE0)), null, new Point(42, 28), 2.4, 2.4);
    }

    // ---------------------------------------------------------------------------------------------
    // Colours
    // ---------------------------------------------------------------------------------------------

    /// <summary>Brushed metal: light at the top, dark band in the middle, a reflection at the bottom.</summary>
    private static Brush Metal(Color light, Color dark)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.2, 0),
            EndPoint = new Point(0.8, 1),
            GradientStops =
            {
                new GradientStop(Mix(light, Colors.White, 0.25), 0),
                new GradientStop(light, 0.3),
                new GradientStop(Mix(light, dark, 0.65), 0.55),
                new GradientStop(dark, 0.8),
                new GradientStop(Mix(light, dark, 0.4), 1),
            },
        };
        brush.Freeze();
        return brush;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
}
