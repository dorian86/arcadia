using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Arcadia.Controls;

/// <summary>
/// Living background of ARCADIA+: soft lights drifting slowly (one takes the colour of the selected game),
/// two layers of stars rising at different speeds, a light sweep now and then, a halo that follows the mouse
/// and a vignette. Cheap on purpose: every light is a gradient cached as a small bitmap (BitmapCache) and only
/// moved by transforms; the animations ask for 30 frames per second; everything stops while paused
/// (window minimised, a game running, light interface).
/// </summary>
public sealed class AuroraBackground : Grid
{
    private const double StarTile = 512;
    private const double BokehTile = 1024;
    private const double ParallaxRoom = 70;
    private static readonly Color LogoBlue = Color.FromRgb(0x3D, 0x6B, 0xFF);

    private readonly List<AnimationClock> _clocks = new();
    private readonly List<(Ellipse Blob, Color Color)> _blobs = new();
    private readonly Rectangle _base;
    private readonly Ellipse _ambientBlob;
    private readonly Ellipse _spot;
    private readonly TranslateTransform _spotMove = new();
    private readonly Rectangle _starsNear;
    private readonly Rectangle _starsFar;
    private readonly Rectangle _bokeh;
    private readonly Rectangle _sweep;
    private readonly TranslateTransform _sweepMove = new();
    private bool _built;
    private bool _running;
    private DateTime _lastFollow;

    public AuroraBackground()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;

        // deep night-blue base
        _base = new Rectangle
        {
            Fill = new LinearGradientBrush(Color.FromRgb(0x06, 0x08, 0x10), Color.FromRgb(0x0A, 0x0E, 0x1E), 70),
        };
        Children.Add(_base);

        _ambientBlob = AddBlob(Color.FromRgb(0x7C, 0x6C, 0xFF), 1500, 1100, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -520, -420, 0), 0xA0);
        AddBlob(LogoBlue, 1200, 1000, HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(-380, 0, 0, -560), 0x88);
        AddBlob(Color.FromRgb(0x8B, 0x6C, 0xFF), 900, 760, HorizontalAlignment.Center, VerticalAlignment.Center, new Thickness(-200, 120, 0, 0), 0x40);
        AddBlob(Color.FromRgb(0x2F, 0xB5, 0xFF), 760, 640, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -160, -260), 0x48);

        _starsFar = StarLayer(StarTileBitmap(seed: 7, count: 90, maxSize: 1.4), StarTile, opacity: 0.55);
        _starsNear = StarLayer(StarTileBitmap(seed: 21, count: 34, maxSize: 2.3), StarTile, opacity: 0.9);
        _bokeh = StarLayer(BokehTileBitmap(seed: 5), BokehTile, opacity: 1);
        Children.Add(_starsFar);
        Children.Add(_starsNear);
        Children.Add(_bokeh);

        // a diagonal light that crosses the screen now and then
        _sweep = new Rectangle
        {
            Width = 420,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, -400, 0, -400),
            Fill = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0),
                new(Color.FromArgb(0x0E, 0xC8, 0xD8, 0xFF), 0.5),
                new(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1),
            }, new Point(0, 0.5), new Point(1, 0.5)),
            RenderTransform = new TransformGroup { Children = { new RotateTransform(18), _sweepMove } },
            CacheMode = new BitmapCache(0.5),
        };
        Children.Add(_sweep);

        // halo under the mouse
        _spot = new Ellipse
        {
            Width = 820,
            Height = 820,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Fill = new RadialGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0x22, 0x9C, 0xB4, 0xFF), 0),
                new(Color.FromArgb(0x0A, 0x7C, 0x8C, 0xFF), 0.5),
                new(Color.FromArgb(0x00, 0x7C, 0x8C, 0xFF), 1),
            }),
            RenderTransform = _spotMove,
            CacheMode = new BitmapCache(0.4),
            Opacity = 0,
        };
        Children.Add(_spot);

        // vignette: the edges sink into the night
        Children.Add(new Rectangle
        {
            Fill = new RadialGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0x00, 0, 0, 0), 0.55),
                new(Color.FromArgb(0x8C, 0x02, 0x03, 0x08), 1),
            }) { RadiusX = 0.75, RadiusY = 0.8 },
        });

        SizeChanged += (_, _) => SizeStars();
    }

    /// <summary>False when the user has a wallpaper: the lights then play over it.</summary>
    public bool ShowBase
    {
        get => _base.Visibility == Visibility.Visible;
        set => _base.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    private Ellipse AddBlob(Color color, double w, double h, HorizontalAlignment ha, VerticalAlignment va, Thickness margin, byte alpha)
    {
        var blob = new Ellipse
        {
            Width = w,
            Height = h,
            HorizontalAlignment = ha,
            VerticalAlignment = va,
            Margin = margin,
            Fill = BlobBrush(color, alpha),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } },
            CacheMode = new BitmapCache(0.3), // a soft light: a small bitmap scaled up looks the same
            Tag = alpha,
        };
        Children.Add(blob);
        _blobs.Add((blob, color));
        return blob;
    }

    private static RadialGradientBrush BlobBrush(Color c, byte alpha) => new(new GradientStopCollection
    {
        new(Color.FromArgb(alpha, c.R, c.G, c.B), 0),
        new(Color.FromArgb((byte)(alpha * 0.38), c.R, c.G, c.B), 0.48),
        new(Color.FromArgb(0, c.R, c.G, c.B), 1),
    });

    /// <summary>A tiled layer; its transforms are [rising loop, mouse parallax].</summary>
    private static Rectangle StarLayer(BitmapSource tile, double size, double opacity)
    {
        var brush = new ImageBrush(tile)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, size, size),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None,
        };
        brush.Freeze();
        return new Rectangle
        {
            Fill = brush,
            Opacity = opacity,
            Tag = size,
            Margin = new Thickness(0, -ParallaxRoom, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = new TransformGroup { Children = { new TranslateTransform(), new TranslateTransform() } },
        };
    }

    private static TranslateTransform LoopOf(Rectangle layer) => (TranslateTransform)((TransformGroup)layer.RenderTransform).Children[0];
    private static TranslateTransform ParallaxOf(Rectangle layer) => (TranslateTransform)((TransformGroup)layer.RenderTransform).Children[1];

    /// <summary>A 1024 px tile of bokeh: big soft discs of light, out of focus, in front of the stars.</summary>
    private static BitmapSource BokehTileBitmap(int seed)
    {
        var rng = new Random(seed);
        var tints = new[]
        {
            Color.FromRgb(0x7C, 0x9C, 0xFF), Color.FromRgb(0x9B, 0x7C, 0xFF), Color.FromRgb(0xFF, 0x7A, 0xC6),
            Color.FromRgb(0x4F, 0xD8, 0xFF), Color.FromRgb(0xC8, 0xD6, 0xFF),
        };
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            for (var i = 0; i < 16; i++)
            {
                var x = rng.NextDouble() * BokehTile;
                var y = rng.NextDouble() * BokehTile;
                var r = 14 + rng.NextDouble() * 58;
                var t = tints[rng.Next(tints.Length)];
                var a = (byte)(22 + rng.Next(30));
                var disc = new RadialGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(a, t.R, t.G, t.B), 0),
                    new(Color.FromArgb((byte)(a * 0.85), t.R, t.G, t.B), 0.7),
                    new(Color.FromArgb((byte)(a * 1.3), t.R, t.G, t.B), 0.86), // brighter rim, like a lens
                    new(Color.FromArgb(0, t.R, t.G, t.B), 1),
                });
                foreach (var (dx, dy) in Wraps(x, y, r, BokehTile))
                    dc.DrawEllipse(disc, null, new Point(x + dx, y + dy), r, r);
            }
        }
        var rtb = new RenderTargetBitmap((int)BokehTile, (int)BokehTile, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    /// <summary>A 512 px tile of stars: small soft dots, a few brighter ones with a glow.</summary>
    private static BitmapSource StarTileBitmap(int seed, int count, double maxSize)
    {
        var rng = new Random(seed);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            for (var i = 0; i < count; i++)
            {
                var x = rng.NextDouble() * StarTile;
                var y = rng.NextDouble() * StarTile;
                var r = 0.5 + rng.NextDouble() * maxSize;
                var a = (byte)(90 + rng.Next(165));
                var tint = rng.Next(3) switch { 0 => Color.FromRgb(0xC8, 0xD6, 0xFF), 1 => Color.FromRgb(0xFF, 0xFF, 0xFF), _ => Color.FromRgb(0xB4, 0xC0, 0xFF) };
                if (r > maxSize * 0.8)
                {
                    var glow = new RadialGradientBrush(Color.FromArgb((byte)(a / 3), tint.R, tint.G, tint.B), Color.FromArgb(0, tint.R, tint.G, tint.B));
                    // drawn on both sides of the tile edges so the tiling never cuts a star
                    foreach (var (dx, dy) in Wraps(x, y, r * 5))
                        dc.DrawEllipse(glow, null, new Point(x + dx, y + dy), r * 5, r * 5);
                }
                var core = new SolidColorBrush(Color.FromArgb(a, tint.R, tint.G, tint.B));
                foreach (var (dx, dy) in Wraps(x, y, r))
                    dc.DrawEllipse(core, null, new Point(x + dx, y + dy), r, r);
            }
        }
        var rtb = new RenderTargetBitmap((int)StarTile, (int)StarTile, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private static IEnumerable<(double, double)> Wraps(double x, double y, double r, double tile = StarTile)
    {
        yield return (0, 0);
        var xs = x < r ? tile : x > tile - r ? -tile : 0;
        var ys = y < r ? tile : y > tile - r ? -tile : 0;
        if (xs != 0) yield return (xs, 0);
        if (ys != 0) yield return (0, ys);
        if (xs != 0 && ys != 0) yield return (xs, ys);
    }

    private void SizeStars()
    {
        // one tile taller than the screen: rising by exactly one tile loops without a seam
        // (and wider than the screen: the mouse parallax moves them sideways)
        foreach (var layer in new[] { _starsFar, _starsNear, _bokeh })
        {
            layer.Width = ActualWidth + 2 * ParallaxRoom;
            layer.Height = ActualHeight + (double)layer.Tag + 2 * ParallaxRoom;
        }
        _sweep.Height = ActualHeight + 800;
    }

    // ------------------------------------------------------------------------------------
    // Running
    // ------------------------------------------------------------------------------------

    /// <summary>Starts (or resumes) the animations.</summary>
    public void Start()
    {
        if (_running) return;
        _running = true;
        if (!_built)
        {
            _built = true;
            Build();
            return;
        }
        foreach (var c in _clocks) c.Controller?.Resume();
    }

    /// <summary>Freezes the animations where they are (nothing is computed while paused).</summary>
    public void Pause()
    {
        if (!_running) return;
        _running = false;
        foreach (var c in _clocks) c.Controller?.Pause();
    }

    private void Build()
    {
        var rng = new Random(42);
        foreach (var (blob, _) in _blobs)
        {
            var group = (TransformGroup)blob.RenderTransform;
            var scale = (ScaleTransform)group.Children[0];
            var move = (TranslateTransform)group.Children[1];
            Run(move, TranslateTransform.XProperty, Drift(-(140 + rng.Next(160)), 140 + rng.Next(160), 19 + rng.Next(16)));
            Run(move, TranslateTransform.YProperty, Drift(-(90 + rng.Next(120)), 90 + rng.Next(120), 23 + rng.Next(14)));
            var breathe = Drift(0.86, 1.16, 13 + rng.Next(9));
            Run(scale, ScaleTransform.ScaleXProperty, breathe);
            Run(scale, ScaleTransform.ScaleYProperty, Drift(0.9, 1.12, 15 + rng.Next(9)));
        }

        Run(LoopOf(_starsFar), TranslateTransform.YProperty, Loop(0, -StarTile, 150));
        Run(LoopOf(_starsNear), TranslateTransform.YProperty, Loop(0, -StarTile, 70));
        Run(LoopOf(_bokeh), TranslateTransform.YProperty, Loop(0, -BokehTile, 95));
        Run(_bokeh, OpacityProperty, Drift(0.6, 1, 9));
        var twinkle = Drift(0.45, 0.95, 4);
        Run(_starsNear, OpacityProperty, twinkle);

        // sweep: crosses in 3.2 s, then waits (one pass every 16 s)
        var sweep = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(16), RepeatBehavior = RepeatBehavior.Forever };
        sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(-900, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(-900, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(5))));
        sweep.KeyFrames.Add(new EasingDoubleKeyFrame(3800, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(8.2)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(3800, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(16))));
        Run(_sweepMove, TranslateTransform.XProperty, sweep);
    }

    private static DoubleAnimation Drift(double from, double to, double seconds) => new(from, to, TimeSpan.FromSeconds(seconds))
    {
        AutoReverse = true,
        RepeatBehavior = RepeatBehavior.Forever,
        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
    };

    private static DoubleAnimation Loop(double from, double to, double seconds) => new(from, to, TimeSpan.FromSeconds(seconds))
    {
        RepeatBehavior = RepeatBehavior.Forever,
    };

    private void Run(Animatable target, DependencyProperty property, AnimationTimeline animation)
    {
        Timeline.SetDesiredFrameRate(animation, 30);
        var clock = animation.CreateClock();
        target.ApplyAnimationClock(property, clock);
        _clocks.Add(clock);
    }

    private void Run(UIElement target, DependencyProperty property, AnimationTimeline animation)
    {
        Timeline.SetDesiredFrameRate(animation, 30);
        var clock = animation.CreateClock();
        target.ApplyAnimationClock(property, clock);
        _clocks.Add(clock);
    }

    // ------------------------------------------------------------------------------------
    // Colours and mouse
    // ------------------------------------------------------------------------------------

    /// <summary>The main light takes the colour of the selected game (or of the accent).</summary>
    public void SetAmbient(Color c, bool animate = true)
    {
        if (_ambientBlob.Fill is not RadialGradientBrush brush || brush.IsFrozen) return;
        var alpha = (byte)_ambientBlob.Tag;
        var targets = new[] { Color.FromArgb(alpha, c.R, c.G, c.B), Color.FromArgb((byte)(alpha * 0.38), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B) };
        for (var i = 0; i < 3; i++)
        {
            if (!animate) { brush.GradientStops[i].BeginAnimation(GradientStop.ColorProperty, null); brush.GradientStops[i].Color = targets[i]; continue; }
            brush.GradientStops[i].BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(targets[i], TimeSpan.FromMilliseconds(1200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            });
        }
    }

    /// <summary>Moves the halo toward the mouse (position in this element's coordinates).</summary>
    public void Follow(Point p)
    {
        if (!_running) return;
        var now = DateTime.UtcNow;
        if ((now - _lastFollow).TotalMilliseconds < 40) return;
        _lastFollow = now;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        _spotMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(p.X - _spot.Width / 2, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease });
        _spotMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(p.Y - _spot.Height / 2, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease });
        if (_spot.Opacity < 1) _spot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(600)));

        // depth: the nearer a layer, the more it slides against the mouse
        if (ActualWidth < 1 || ActualHeight < 1) return;
        var dx = p.X / ActualWidth - 0.5;
        var dy = p.Y / ActualHeight - 0.5;
        foreach (var (layer, depth) in new[] { (_starsFar, 14.0), (_starsNear, 32.0), (_bokeh, 64.0) })
        {
            var shift = ParallaxOf(layer);
            var slow = new CubicEase { EasingMode = EasingMode.EaseOut };
            shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-dx * depth, TimeSpan.FromMilliseconds(1400)) { EasingFunction = slow });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-dy * depth * 0.6, TimeSpan.FromMilliseconds(1400)) { EasingFunction = slow });
        }
    }
}
