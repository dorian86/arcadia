using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Arcadia.Controls;
using Arcadia.Models;
using Arcadia.Services;
using Arcadia.ViewModels;

namespace Arcadia;

/// <summary>
/// ARCADIA+ in the window: switches the look (inherited <see cref="Fx.PlusProperty"/>, glass palette, living
/// background, floating sidebar with a lit edge, light gliding to the active entry, ripples under clicks,
/// zooming page entrances), plays the "warp" transition when the switch is used, and pauses every ambient
/// animation whenever nobody sees it (window minimised or hidden, TV mode, console theme, a game running).
/// </summary>
public partial class MainWindow
{
    private const double SidebarWidth = 256;
    private const double PlusSidebarWidth = 276;

    private readonly DispatcherTimer _plusWatch = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _plusTransition;
    private RotateTransform? _sidebarSpin;
    private Canvas? _fxLayer;
    private bool _gliderQueued;

    private void InitializePlus()
    {
        _vm.ArcadiaPlusRequested += on => _ = PlayPlusTransitionAsync(on);
        _vm.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppSettings.ArcadiaPlus) && !_plusTransition) ApplyPlus(_vm.Settings.ArcadiaPlus, animate: true);
        };
        _vm.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.AmbientColor):
                    if (Fx.GetPlus(this)) Aurora.SetAmbient(_vm.AmbientColor);
                    break;
                case nameof(MainViewModel.HasWallpaper):
                    Aurora.ShowBase = !_vm.HasWallpaper;
                    break;
                case nameof(MainViewModel.IsTvMode):
                case nameof(MainViewModel.ShowShell):
                    UpdateAuroraRunning();
                    break;
                case nameof(MainViewModel.Section):
                case nameof(MainViewModel.CurrentCollection):
                case nameof(MainViewModel.CurrentPlatform):
                case nameof(MainViewModel.CurrentStatus):
                case nameof(MainViewModel.CollectionItems):
                case nameof(MainViewModel.PlatformItems):
                case nameof(MainViewModel.StatusItems):
                case nameof(MainViewModel.MissingCount):
                case nameof(MainViewModel.HiddenCount):
                    QueueGlider(animate: true);
                    break;
            }
        };
        _plusWatch.Tick += (_, _) => UpdateAuroraRunning();
        StateChanged += (_, _) => UpdateAuroraRunning();
        IsVisibleChanged += (_, _) => UpdateAuroraRunning();
        Activated += (_, _) => UpdateAuroraRunning();
        Deactivated += (_, _) => UpdateAuroraRunning();
        MouseEnter += (_, _) => UpdateAuroraRunning();
        MouseLeave += (_, _) => UpdateAuroraRunning();
        MouseMove += (_, e) => { if (Fx.GetPlus(this)) Aurora.Follow(e.GetPosition(Aurora)); };
        PreviewMouseLeftButtonDown += OnPlusClick;
        NavList.SizeChanged += (_, _) => QueueGlider(animate: false);

        Aurora.ShowBase = !_vm.HasWallpaper;
        ApplyPlus(_vm.Settings.ArcadiaPlus, animate: false);
    }

    /// <summary>Switches the look of the default interface.</summary>
    private void ApplyPlus(bool on, bool animate)
    {
        Fx.SetPlus(this, on);
        ThemeService.ApplyGlass(Application.Current.Resources, on, animate);
        Aurora.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        AmbientTop.Visibility = AmbientBottom.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        RootGrid.ColumnDefinitions[0].Width = new GridLength(on ? PlusSidebarWidth : SidebarWidth);
        SetSidebarEdge(on);
        if (on) Aurora.SetAmbient(_vm.AmbientColor, animate: false);
        if (on) _plusWatch.Start();
        else _plusWatch.Stop();
        UpdateAuroraRunning();
        QueueGlider(animate: false);
    }

    /// <summary>The living background (and the lights turning around the logo and the sidebar) only move while someone can see them.</summary>
    private void UpdateAuroraRunning()
    {
        var shown = Fx.GetPlus(this) && IsVisible && WindowState != WindowState.Minimized
                    && !_vm.IsTvMode && !ShellActive && !_vm.Library.Games.Any(g => g.IsRunning);
        // someone looks at the window: it has the focus, or the mouse is over it (e.g. on a second screen);
        // otherwise every ambient motion freezes where it is and carries on when they come back
        AmbientClock.Live = shown && (IsActive || IsMouseOver);
        if (shown)
        {
            Aurora.Start();
            _spinning ??= AmbientClock.Subscribe(t =>
            {
                LogoSpin.Angle = AmbientClock.Loop(t, 0, 360, 7);
                if (_sidebarSpin != null) _sidebarSpin.Angle = AmbientClock.Loop(t, 0, 360, 14);
            });
        }
        else
        {
            Aurora.Pause();
            _spinning?.Dispose();
            _spinning = null;
        }
    }

    /// <summary>The lights turning around the logo and the sidebar (on the shared heartbeat).</summary>
    private IDisposable? _spinning;

    /// <summary>Empties the image cache and gives the freed pixel memory back to Windows.</summary>
    private static void ReleaseImages()
    {
        ImageLoader.Trim();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    /// <summary>The floating sidebar gets an edge of light that slowly turns around it.</summary>
    private void SetSidebarEdge(bool on)
    {
        _sidebarSpin = null;
        if (!on)
        {
            Sidebar.ClearValue(Border.BorderBrushProperty);
            return;
        }
        _sidebarSpin = new RotateTransform { CenterX = 0.5, CenterY = 0.5 };
        Sidebar.BorderBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            RelativeTransform = _sidebarSpin,
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x14, 0xA9, 0xC4, 0xFF), 0),
                new GradientStop(Color.FromArgb(0xC8, 0xA9, 0xC4, 0xFF), 0.22),
                new GradientStop(Color.FromArgb(0x70, 0x8B, 0x6C, 0xFF), 0.4),
                new GradientStop(Color.FromArgb(0x14, 0xA9, 0xC4, 0xFF), 0.55),
                new GradientStop(Color.FromArgb(0x90, 0xFF, 0x7A, 0xC6), 0.78),
                new GradientStop(Color.FromArgb(0x14, 0xA9, 0xC4, 0xFF), 1),
            },
        };
    }

    // ------------------------------------------------------------------------------------
    // Sidebar glider: one light that slides to the active entry
    // ------------------------------------------------------------------------------------

    private void QueueGlider(bool animate)
    {
        if (_gliderQueued) return;
        _gliderQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _gliderQueued = false;
            UpdateGlider(animate);
        }, DispatcherPriority.Loaded);
    }

    private void UpdateGlider(bool animate)
    {
        var target = Fx.GetPlus(this) ? ActiveNavEntry() : null;
        if (target == null)
        {
            NavGlider.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)));
            return;
        }
        var shift = (TranslateTransform)NavGlider.RenderTransform;
        var p = target.TranslatePoint(new Point(0, 0), NavHost);
        NavGlider.Width = target.ActualWidth;
        NavGlider.Height = Math.Max(0, target.ActualHeight - 2);
        Canvas.SetLeft(NavGlider, p.X);
        var y = p.Y + 1;
        if (!animate || NavGlider.Opacity < 0.5)
        {
            shift.BeginAnimation(TranslateTransform.YProperty, null);
            shift.Y = y;
        }
        else
        {
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(560))
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.32 },
            });
        }
        NavGlider.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)));
    }

    /// <summary>The checked entry of the sidebar (fixed entries, collections, platforms, progress).</summary>
    private FrameworkElement? ActiveNavEntry()
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(NavList);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            if (d is UIElement { IsVisible: false }) continue;
            if (d is RadioButton { IsChecked: true } radio) return radio;
            if (d is ButtonBase b && Ui.GetIsActive(b)) return b;
            for (var i = VisualTreeHelper.GetChildrenCount(d) - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
        return null;
    }

    // ------------------------------------------------------------------------------------
    // Ripples, page entrances
    // ------------------------------------------------------------------------------------

    /// <summary>A ring of light spreads from every click.</summary>
    private void OnPlusClick(object sender, MouseButtonEventArgs e)
    {
        if (!Fx.GetPlus(this) || _plusTransition || ShellActive || _vm.IsTvMode) return;
        if (_fxLayer == null)
        {
            _fxLayer = new Canvas { IsHitTestVisible = false };
            Grid.SetColumnSpan(_fxLayer, 2);
            Panel.SetZIndex(_fxLayer, 30);
            RootGrid.Children.Add(_fxLayer);
        }
        var p = e.GetPosition(_fxLayer);
        var ring = new Ellipse
        {
            StrokeThickness = 1.6,
            Stroke = new LinearGradientBrush(Color.FromRgb(0xC4, 0xD4, 0xFF), Color.FromRgb(0x9B, 0x7C, 0xFF), 45),
            Fill = new RadialGradientBrush(Color.FromArgb(0x00, 0x9C, 0xB4, 0xFF), Color.FromArgb(0x30, 0x9C, 0xB4, 0xFF)),
            IsHitTestVisible = false,
        };
        _fxLayer.Children.Add(ring);
        const double size = 120;
        var duration = TimeSpan.FromMilliseconds(620);
        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        ring.BeginAnimation(WidthProperty, new DoubleAnimation(8, size, duration) { EasingFunction = ease });
        ring.BeginAnimation(HeightProperty, new DoubleAnimation(8, size, duration) { EasingFunction = ease });
        ring.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(p.X - 4, p.X - size / 2, duration) { EasingFunction = ease });
        ring.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(p.Y - 4, p.Y - size / 2, duration) { EasingFunction = ease });
        var fade = new DoubleAnimation(0.95, 0, duration);
        fade.Completed += (_, _) => _fxLayer.Children.Remove(ring);
        ring.BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Page entrance: a slide in the light interface; in ARCADIA+, a zoom from depth and cards rising in cascade.</summary>
    private void AnimatePageIn(FrameworkElement page)
    {
        if (!Fx.GetPlus(this))
        {
            AnimateIn(page, 14);
            return;
        }
        var duration = TimeSpan.FromMilliseconds(640);
        var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
        var scale = new ScaleTransform(0.96, 0.96);
        var shift = new TranslateTransform(0, 36);
        page.RenderTransformOrigin = new Point(0.5, 0.15);
        page.RenderTransform = new TransformGroup { Children = { scale, shift } };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        if (_vm.DetailGame == null) StaggerPage(page);
    }

    /// <summary>After a navigation in ARCADIA+, the cards of the page rise one after another.</summary>
    private void StaggerPage(FrameworkElement page)
    {
        if (!Fx.GetPlus(this)) return;
        Dispatcher.BeginInvoke(() => Fx.Stagger(page), DispatcherPriority.Loaded);
    }

    private FrameworkElement CurrentPage() => _vm.Section switch
    {
        Section.Home => HomePage,
        Section.Settings => SettingsPage,
        Section.Stats => StatsPage,
        _ => LibraryPage,
    };

    // ------------------------------------------------------------------------------------
    // Transition
    // ------------------------------------------------------------------------------------

    private async Task PlayPlusTransitionAsync(bool on)
    {
        if (_plusTransition) return;
        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            _vm.Settings.ArcadiaPlus = on;
            return;
        }
        _plusTransition = true;
        try
        {
            _vm.Sound.Play(on ? Sfx.Startup : Sfx.Toggle);
            var origin = PlusSwitch.IsVisible
                ? PlusSwitch.TranslatePoint(new Point(PlusSwitch.ActualWidth / 2, PlusSwitch.ActualHeight / 2), RootGrid)
                : new Point(RootGrid.ActualWidth / 2, RootGrid.ActualHeight / 2);
            var stage = new FrameworkElement[] { Sidebar, ContentRoot, Aurora };
            foreach (var el in stage)
            {
                el.RenderTransformOrigin = new Point(0.5, 0.5);
                el.RenderTransform = new ScaleTransform();
            }
            var overlay = on ? BuildOnOverlay(origin, out var applyAt, out var total) : BuildOffOverlay(out applyAt, out total);
            Grid.SetColumnSpan(overlay, 2);
            Panel.SetZIndex(overlay, 40);
            RootGrid.Children.Add(overlay);

            await Task.Delay(applyAt);
            _vm.Settings.ArcadiaPlus = on;
            ApplyPlus(on, animate: false);
            if (on && _vm.DetailGame == null) StaggerPage(CurrentPage());
            await Task.Delay(total - applyAt);
            RootGrid.Children.Remove(overlay);
            foreach (var el in stage)
            {
                el.RenderTransform = Transform.Identity;
            }
        }
        finally { _plusTransition = false; }
    }

    /// <summary>
    /// Switching on, a jump to light speed: the interface recedes into the dark, rings spread from the switch,
    /// the stars stretch into streaks, the logo bursts out and "ARCADIA+" writes itself letter by letter; a flash,
    /// and the new interface rushes forward, its cards rising in cascade.
    /// </summary>
    private Grid BuildOnOverlay(Point origin, out TimeSpan applyAt, out TimeSpan total)
    {
        applyAt = TimeSpan.FromMilliseconds(1050);
        total = TimeSpan.FromMilliseconds(2900);
        double w = RootGrid.ActualWidth, h = RootGrid.ActualHeight;
        var center = new Point(w / 2, h / 2);
        var reach = Math.Sqrt(w * w + h * h) / 2;
        var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };

        var overlay = new Grid { Background = Brushes.Transparent }; // blocks clicks during the transition
        var veil = new Rectangle
        {
            Fill = new RadialGradientBrush(Color.FromArgb(0xF4, 0x10, 0x18, 0x36), Color.FromArgb(0xFF, 0x02, 0x03, 0x08)) { RadiusX = 0.8, RadiusY = 0.8 },
            Opacity = 0,
        };
        overlay.Children.Add(veil);
        var canvas = new Canvas { IsHitTestVisible = false };
        overlay.Children.Add(canvas);

        // the interface recedes, then rushes back in at the end
        foreach (var el in new FrameworkElement[] { Sidebar, ContentRoot })
        {
            var s = (ScaleTransform)el.RenderTransform;
            Animate(s, ScaleTransform.ScaleXProperty, 1, 0.93, 0, 600, inEase);
            Animate(s, ScaleTransform.ScaleXProperty, 1.07, 1, 2000, 700, new QuinticEase { EasingMode = EasingMode.EaseOut });
            Animate(s, ScaleTransform.ScaleYProperty, 1, 0.93, 0, 600, inEase);
            Animate(s, ScaleTransform.ScaleYProperty, 1.07, 1, 2000, 700, new QuinticEase { EasingMode = EasingMode.EaseOut });
        }
        var sky = (ScaleTransform)Aurora.RenderTransform;
        Animate(sky, ScaleTransform.ScaleXProperty, 1.2, 1, 2000, 900, new QuinticEase { EasingMode = EasingMode.EaseOut });
        Animate(sky, ScaleTransform.ScaleYProperty, 1.2, 1, 2000, 900, new QuinticEase { EasingMode = EasingMode.EaseOut });

        Animate(veil, OpacityProperty, 0, 1, 0, 520, outEase);
        Animate(veil, OpacityProperty, 1, 0, 2050, 750, new CubicEase { EasingMode = EasingMode.EaseInOut });

        // rings from the switch
        const double ring = 160;
        var spread = 2 * Math.Max(Math.Max(Dist(origin, 0, 0), Dist(origin, w, 0)), Math.Max(Dist(origin, 0, h), Dist(origin, w, h)));
        var wave = new Ellipse
        {
            Width = ring,
            Height = ring,
            Fill = new RadialGradientBrush(Color.FromArgb(0x00, 0x4A, 0x7B, 0xFF), Color.FromArgb(0x50, 0x4A, 0x7B, 0xFF)),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(0, 0),
        };
        Canvas.SetLeft(wave, origin.X - ring / 2);
        Canvas.SetTop(wave, origin.Y - ring / 2);
        canvas.Children.Add(wave);
        Grow(wave, spread / ring, 0, 1000);
        Animate(wave, OpacityProperty, 1, 0, 450, 600, null);
        var ring1 = new Ellipse { StrokeThickness = 2.5, Stroke = new LinearGradientBrush(Color.FromRgb(0xC4, 0xD4, 0xFF), Color.FromRgb(0x8B, 0x6C, 0xFF), 45) };
        canvas.Children.Add(ring1);
        Widen(ring1, origin, spread, 60, 1000);
        Animate(ring1, OpacityProperty, 1, 0, 600, 450, null);

        // warp: streaks of light shooting from the centre
        var rng = new Random();
        Color[] tints = { Colors.White, Color.FromRgb(0xA9, 0xC4, 0xFF), Color.FromRgb(0x9B, 0x7C, 0xFF), Color.FromRgb(0x4F, 0xD8, 0xFF), Color.FromRgb(0xFF, 0x9A, 0xD5) };
        for (var i = 0; i < 160; i++)
        {
            var tint = tints[rng.Next(tints.Length)];
            var thick = 1 + rng.NextDouble() * 1.8;
            var streak = new Rectangle
            {
                Width = 2,
                Height = thick,
                Fill = new LinearGradientBrush(Color.FromArgb(0, tint.R, tint.G, tint.B), tint, 0),
                IsHitTestVisible = false,
            };
            var fly = new TranslateTransform();
            streak.RenderTransform = new TransformGroup { Children = { fly, new RotateTransform(rng.NextDouble() * 360) } };
            Canvas.SetLeft(streak, center.X);
            Canvas.SetTop(streak, center.Y - thick / 2);
            canvas.Children.Add(streak);
            var begin = 380 + (int)(rng.NextDouble() * 1150);
            var ms = 520 + rng.Next(420);
            var start = 30 + rng.NextDouble() * reach * 0.45;
            Animate(fly, TranslateTransform.XProperty, start, reach * 1.25, begin, ms, new QuadraticEase { EasingMode = EasingMode.EaseIn });
            Animate(streak, WidthProperty, 2, 80 + rng.NextDouble() * 260, begin, ms, new QuadraticEase { EasingMode = EasingMode.EaseIn });
            Animate(streak, OpacityProperty, 0, 1, begin, 140, null);
        }

        // logo burst
        var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5) };
        var middleScale = new ScaleTransform(1, 1);
        middle.RenderTransform = middleScale;
        var logoHost = new Grid { Width = 150, Height = 150, RenderTransformOrigin = new Point(0.5, 0.5), Opacity = 0 };
        var logoScale = new ScaleTransform(0.3, 0.3);
        logoHost.RenderTransform = logoScale;
        var burst = new Ellipse { Margin = new Thickness(-120), Fill = (Brush)FindResource("AccentGlow"), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(0.2, 0.2) };
        logoHost.Children.Add(burst);
        var halo = new Ellipse
        {
            Margin = new Thickness(-10),
            StrokeThickness = 2,
            Stroke = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.1), new(Color.FromArgb(0xF0, 0xC4, 0xD4, 0xFF), 0.5), new(Color.FromArgb(0x00, 0x8B, 0x6C, 0xFF), 0.9),
            }, 45),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(),
        };
        logoHost.Children.Add(halo);
        logoHost.Children.Add(new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Arcadia;component/Assets/Logo.png")) });
        middle.Children.Add(logoHost);

        var backEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };
        Animate(logoHost, OpacityProperty, 0, 1, 620, 320, outEase);
        Animate(logoScale, ScaleTransform.ScaleXProperty, 0.3, 1, 620, 820, backEase);
        Animate(logoScale, ScaleTransform.ScaleYProperty, 0.3, 1, 620, 820, backEase);
        var burstScale = (ScaleTransform)burst.RenderTransform;
        Animate(burstScale, ScaleTransform.ScaleXProperty, 0.2, 1.6, 620, 900, outEase);
        Animate(burstScale, ScaleTransform.ScaleYProperty, 0.2, 1.6, 620, 900, outEase);
        Animate(burst, OpacityProperty, 1, 0.55, 1100, 700, null);
        Animate((RotateTransform)halo.RenderTransform, RotateTransform.AngleProperty, 0, 540, 620, 2000, new CubicEase { EasingMode = EasingMode.EaseOut });

        // "ARCADIA+" letter by letter
        var title = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 30, 0, 0) };
        var font = (FontFamily)FindResource("DisplayFont");
        var word = "ARCADIA";
        for (var i = 0; i < word.Length; i++)
        {
            var letter = new TextBlock
            {
                Text = word[i].ToString(),
                FontFamily = font,
                FontSize = 64,
                FontWeight = FontWeights.Bold,
                Foreground = new LinearGradientBrush(Colors.White, Color.FromRgb(0xC9, 0xD5, 0xFF), 90),
                Margin = new Thickness(3, 0, 3, 0),
                Opacity = 0,
            };
            var rise = new TranslateTransform(0, 34);
            letter.RenderTransform = rise;
            title.Children.Add(letter);
            var begin = 980 + i * 60;
            Animate(letter, OpacityProperty, 0, 1, begin, 380, outEase);
            Animate(rise, TranslateTransform.YProperty, 34, 0, begin, 520, backEase);
        }
        var plus = new TextBlock
        {
            Text = "+",
            FontFamily = font,
            FontSize = 76,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(6, -8, 0, 0),
            Foreground = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromRgb(0xA9, 0xC4, 0xFF), 0), new(Color.FromRgb(0x9B, 0x7C, 0xFF), 0.5), new(Color.FromRgb(0xFF, 0x7A, 0xC6), 1),
            }, 45),
            RenderTransformOrigin = new Point(0.5, 0.55),
            Opacity = 0,
        };
        var plusScale = new ScaleTransform(0, 0);
        plus.RenderTransform = plusScale;
        title.Children.Add(plus);
        var plusAt = 980 + word.Length * 60 + 60;
        var pop = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 4 };
        Animate(plus, OpacityProperty, 0, 1, plusAt, 160, null);
        Animate(plusScale, ScaleTransform.ScaleXProperty, 0, 1, plusAt, 700, pop);
        Animate(plusScale, ScaleTransform.ScaleYProperty, 0, 1, plusAt, 700, pop);
        middle.Children.Add(title);

        var subtitle = new TextBlock
        {
            Text = "INTERFACE IMMERSIVE ACTIVÉE",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0xC6, 0xE8)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 10, 0, 0),
            Opacity = 0,
        };
        middle.Children.Add(subtitle);
        Animate(subtitle, OpacityProperty, 0, 1, 1500, 400, outEase);
        overlay.Children.Add(middle);

        // flash, then everything opens onto the new interface
        var flash = new Rectangle
        {
            Fill = new RadialGradientBrush(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xA9, 0xC4, 0xFF)) { RadiusX = 0.7, RadiusY = 0.7 },
            Opacity = 0,
            IsHitTestVisible = false,
        };
        overlay.Children.Add(flash);
        Animate(flash, OpacityProperty, 0, 0.55, 1900, 110, null);
        Animate(flash, OpacityProperty, 0.55, 0, 2010, 520, outEase);
        Animate(middleScale, ScaleTransform.ScaleXProperty, 1, 1.35, 1950, 520, inEase);
        Animate(middleScale, ScaleTransform.ScaleYProperty, 1, 1.35, 1950, 520, inEase);
        Animate(middle, OpacityProperty, 1, 0, 1950, 420, inEase);

        PlaySteps();
        return overlay;
    }

    /// <summary>Switching off: a short fade with "Mode léger", the light interface settling behind it.</summary>
    private Grid BuildOffOverlay(out TimeSpan applyAt, out TimeSpan total)
    {
        applyAt = TimeSpan.FromMilliseconds(320);
        total = TimeSpan.FromMilliseconds(1100);
        var overlay = new Grid { Background = Brushes.Transparent };
        var veil = new Rectangle { Fill = (Brush)FindResource("Bg0"), Opacity = 0 };
        overlay.Children.Add(veil);
        var text = new TextBlock
        {
            Text = "Mode léger",
            FontFamily = (FontFamily)FindResource("DisplayFont"),
            FontSize = 26,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextSecondary"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0,
        };
        overlay.Children.Add(text);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Animate(veil, OpacityProperty, 0, 1, 0, 300, ease);
        Animate(text, OpacityProperty, 0, 1, 80, 260, ease);
        Animate(text, OpacityProperty, 1, 0, 640, 300, null);
        Animate(veil, OpacityProperty, 1, 0, 680, 400, ease);
        foreach (var el in new FrameworkElement[] { Sidebar, ContentRoot })
        {
            var s = (ScaleTransform)el.RenderTransform;
            Animate(s, ScaleTransform.ScaleXProperty, 0.97, 1, 680, 420, ease);
            Animate(s, ScaleTransform.ScaleYProperty, 0.97, 1, 680, 420, ease);
        }
        PlaySteps();
        return overlay;
    }

    private static double Dist(Point p, double x, double y) => Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));

    private void Grow(Ellipse e, double to, int beginMs, int ms)
    {
        var s = (ScaleTransform)e.RenderTransform;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Animate(s, ScaleTransform.ScaleXProperty, 0, to, beginMs, ms, ease);
        Animate(s, ScaleTransform.ScaleYProperty, 0, to, beginMs, ms, ease);
    }

    /// <summary>A ring that widens from <paramref name="origin"/> (its size grows, so its line stays thin).</summary>
    private void Widen(Ellipse e, Point origin, double diameter, int beginMs, int ms)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Animate(e, WidthProperty, 0, diameter, beginMs, ms, ease);
        Animate(e, HeightProperty, 0, diameter, beginMs, ms, ease);
        Animate(e, Canvas.LeftProperty, origin.X, origin.X - diameter / 2, beginMs, ms, ease);
        Animate(e, Canvas.TopProperty, origin.Y, origin.Y - diameter / 2, beginMs, ms, ease);
    }

    // the steps of a transition, one key-frame animation per animated property (played together by PlaySteps)
    private readonly Dictionary<(IAnimatable Target, DependencyProperty Property), DoubleAnimationUsingKeyFrames> _steps = new();

    /// <summary>
    /// One step of the transition (steps of one property must be added in time order): the value goes from
    /// <paramref name="from"/> to <paramref name="to"/> between <paramref name="beginMs"/> and beginMs + ms.
    /// </summary>
    private void Animate(IAnimatable target, DependencyProperty property, double from, double to, int beginMs, int ms, IEasingFunction? ease)
    {
        if (!_steps.TryGetValue((target, property), out var a))
        {
            _steps[(target, property)] = a = new DoubleAnimationUsingKeyFrames();
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        }
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(beginMs))));
        a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(beginMs + ms)), ease));
    }

    private void PlaySteps()
    {
        foreach (var ((target, property), a) in _steps) target.BeginAnimation(property, a);
        _steps.Clear();
    }
}
