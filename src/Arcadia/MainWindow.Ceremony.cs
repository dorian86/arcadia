using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Arcadia.Models;
using Arcadia.Services;

namespace Arcadia;

/// <summary>
/// ARCADIA+ launch ceremony: the screen darkens over the game's artwork, the cover comes forward and turns
/// over, opens into the screen, black bars close in like at the cinema and the game's logo appears in full,
/// crossed by a gleam. The game starts during the animation; a click skips it.
/// </summary>
public partial class MainWindow
{
    private const int CeremonyLaunchAt = 1300;
    private const int CeremonyFadeAt = 2050;
    private const int CeremonyTotal = 2400;

    private void InitializeCeremony() => _vm.LaunchCeremonyRequested += (game, launch) => _ = PlayLaunchCeremonyAsync(game, launch);

    /// <summary>Developer run (--ceremony): the ceremony of a game, without starting it.</summary>
    public void DevCeremony(Game game) => _ = PlayLaunchCeremonyAsync(game, () => Log.Info($"Ceremony test: {game.Name}"));

    private static BitmapSource? LoadImage(string? path, int width)
    {
        try { return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : ImageUtil.Decode(File.ReadAllBytes(path), width); }
        catch { return null; }
    }

    private async Task PlayLaunchCeremonyAsync(Game game, Action launch)
    {
        var launched = false;
        void LaunchOnce()
        {
            if (launched) return;
            launched = true;
            launch();
        }

        if (!IsVisible || WindowState == WindowState.Minimized || RootGrid.ActualWidth < 200)
        {
            LaunchOnce();
            return;
        }

        Grid? overlay = null;
        try
        {
            overlay = BuildCeremony(game);
            Grid.SetColumnSpan(overlay, 2);
            Panel.SetZIndex(overlay, 45);
            var skip = new TaskCompletionSource();
            overlay.MouseLeftButtonDown += (_, e) => { e.Handled = true; skip.TrySetResult(); };
            RootGrid.Children.Add(overlay);
            _vm.Sound.Play(Sfx.Open);
            PlaySteps();

            var launchAt = Task.Delay(CeremonyLaunchAt);
            if (await Task.WhenAny(launchAt, skip.Task) == skip.Task)
            {
                LaunchOnce();
                await FadeOutAsync(overlay, 220);
                return;
            }
            LaunchOnce();
            var fadeAt = Task.Delay(CeremonyFadeAt - CeremonyLaunchAt);
            await Task.WhenAny(fadeAt, skip.Task);
            await FadeOutAsync(overlay, skip.Task.IsCompleted ? 200 : CeremonyTotal - CeremonyFadeAt);
        }
        catch (Exception ex)
        {
            Log.Warn($"Launch ceremony: {ex.Message}");
            LaunchOnce();
        }
        finally
        {
            if (overlay != null) RootGrid.Children.Remove(overlay);
        }
    }

    private static Task FadeOutAsync(UIElement element, int ms)
    {
        var done = new TaskCompletionSource();
        var fade = new DoubleAnimation(element.Opacity, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        fade.Completed += (_, _) => done.TrySetResult();
        element.BeginAnimation(OpacityProperty, fade);
        return done.Task;
    }

    private Grid BuildCeremony(Game game)
    {
        double w = RootGrid.ActualWidth, h = RootGrid.ActualHeight;
        var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };
        var accent = ColorExtractor.Parse(game.AccentColor) ?? ThemeService.Current.A;

        var overlay = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = null };

        // 1. darkness, then the game's artwork slowly coming closer
        var veil = new Rectangle { Fill = new SolidColorBrush(Color.FromRgb(4, 4, 10)), Opacity = 0 };
        overlay.Children.Add(veil);
        Animate(veil, OpacityProperty, 0, 1, 0, 320, outEase);

        var art = LoadImage(game.HeroFullPath ?? game.CoverFullPath, 1600);
        if (art != null)
        {
            var scale = new ScaleTransform(1.18, 1.18);
            var bg = new Rectangle
            {
                Fill = new ImageBrush(art) { Stretch = Stretch.UniformToFill },
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = scale,
                IsHitTestVisible = false,
            };
            overlay.Children.Add(bg);
            Animate(bg, OpacityProperty, 0, 0.5, 120, 700, outEase);
            Animate(scale, ScaleTransform.ScaleXProperty, 1.18, 1.03, 0, CeremonyTotal, new QuadraticEase { EasingMode = EasingMode.EaseOut });
            Animate(scale, ScaleTransform.ScaleYProperty, 1.18, 1.03, 0, CeremonyTotal, new QuadraticEase { EasingMode = EasingMode.EaseOut });
        }
        // vignette and a glow of the game's colour
        overlay.Children.Add(new Rectangle
        {
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush(Color.FromArgb(0x10, 0, 0, 0), Color.FromArgb(0xF0, 2, 2, 6)) { RadiusX = 0.75, RadiusY = 0.75 },
        });
        var glow = new Ellipse
        {
            Width = 900, Height = 900, IsHitTestVisible = false, Opacity = 0,
            Fill = new RadialGradientBrush(Color.FromArgb(0x90, accent.R, accent.G, accent.B), Color.FromArgb(0, accent.R, accent.G, accent.B)),
        };
        overlay.Children.Add(glow);
        Animate(glow, OpacityProperty, 0, 1, 500, 700, outEase);

        // 2. the cover: forward, turns over, opens into the screen
        const double cw = 220, ch = 330;
        var cover = LoadImage(game.CoverFullPath, 440);
        var frontScale = new ScaleTransform(0.6, 0.6);
        var front = new Border
        {
            Width = cw, Height = ch, CornerRadius = new CornerRadius(14), Opacity = 0,
            Background = cover != null ? new ImageBrush(cover) { Stretch = Stretch.UniformToFill } : new SolidColorBrush(accent),
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = frontScale,
            Effect = new DropShadowEffect { BlurRadius = 50, ShadowDepth = 10, Opacity = 0.7 },
            IsHitTestVisible = false,
        };
        overlay.Children.Add(front);
        Animate(front, OpacityProperty, 0, 1, 0, 300, outEase);
        Animate(frontScale, ScaleTransform.ScaleYProperty, 0.6, 1, 0, 420, new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut });
        Animate(frontScale, ScaleTransform.ScaleXProperty, 0.6, 1, 0, 420, new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut });
        Animate(frontScale, ScaleTransform.ScaleXProperty, 1, 0, 460, 170, inEase);

        var backScale = new ScaleTransform(0, 1);
        var back = new Border
        {
            Width = cw, Height = ch, CornerRadius = new CornerRadius(14),
            Background = new LinearGradientBrush(Color.FromRgb(accent.R, accent.G, accent.B), Color.FromRgb(12, 12, 24), 60),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), BorderThickness = new Thickness(1.5),
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = backScale,
            IsHitTestVisible = false,
            Child = new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Arcadia;component/Assets/Logo.png")),
                Width = 84, Height = 84, Opacity = 0.9,
            },
        };
        overlay.Children.Add(back);
        Animate(backScale, ScaleTransform.ScaleXProperty, 0, 1, 630, 170, outEase);
        Animate(backScale, ScaleTransform.ScaleXProperty, 1, 2.6, 860, 360, inEase);
        Animate(backScale, ScaleTransform.ScaleYProperty, 1, 2.6, 860, 360, inEase);
        Animate(back, OpacityProperty, 1, 0, 900, 320, inEase);

        // 3. cinema bars
        var barHeight = Math.Round(h * 0.11);
        foreach (var top in new[] { true, false })
        {
            var bar = new Rectangle
            {
                Fill = Brushes.Black, Height = barHeight, IsHitTestVisible = false,
                VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                RenderTransform = new TranslateTransform(0, top ? -barHeight : barHeight),
            };
            overlay.Children.Add(bar);
            Animate((TranslateTransform)bar.RenderTransform, TranslateTransform.YProperty, top ? -barHeight : barHeight, 0, 700, 420, outEase);
        }

        // 4. the logo (or the name) in full, crossed by a gleam
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
        var logo = LoadImage(game.LogoFullPath, 1000);
        FrameworkElement title;
        if (logo != null)
        {
            var ratio = logo.PixelWidth / (double)Math.Max(1, logo.PixelHeight);
            var lw = Math.Min(w * 0.5, 620);
            var lh = Math.Min(lw / ratio, h * 0.3);
            title = new Image { Source = logo, Width = lh * ratio, Height = lh, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(title, BitmapScalingMode.HighQuality);
        }
        else
        {
            title = new TextBlock
            {
                Text = game.Name, FontSize = 64, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap, MaxWidth = w * 0.7,
                FontFamily = TryFindResource("DisplayFont") as FontFamily ?? new FontFamily("Segoe UI"),
            };
        }
        title.Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 0, Color = accent, Opacity = 0.8 };
        var titleScale = new ScaleTransform(0.86, 0.86);
        var titleHost = new Grid { ClipToBounds = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = titleScale, Opacity = 0 };
        titleHost.Children.Add(title);
        // the gleam: a slanted light band crossing the title, limited to its shape when it is an image
        var gleamMove = new TranslateTransform(-w, 0);
        var gleam = new Rectangle
        {
            Fill = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0, 255, 255, 255), 0.35),
                new(Color.FromArgb(0xC0, 255, 255, 255), 0.5),
                new(Color.FromArgb(0, 255, 255, 255), 0.65),
            }, new Point(0, 0), new Point(1, 0.3)),
            RenderTransform = gleamMove,
        };
        if (title is Image img) gleam.OpacityMask = new ImageBrush(img.Source) { Stretch = Stretch.Uniform };
        var gleamHost = new Grid { ClipToBounds = true };
        gleamHost.Children.Add(gleam);
        titleHost.Children.Add(gleamHost);
        middle.Children.Add(titleHost);
        Animate(titleHost, OpacityProperty, 0, 1, 920, 480, outEase);
        Animate(titleScale, ScaleTransform.ScaleXProperty, 0.86, 1, 920, 900, new QuinticEase { EasingMode = EasingMode.EaseOut });
        Animate(titleScale, ScaleTransform.ScaleYProperty, 0.86, 1, 920, 900, new QuinticEase { EasingMode = EasingMode.EaseOut });
        Animate(gleamMove, TranslateTransform.XProperty, -w, w, 1250, 650, new SineEase { EasingMode = EasingMode.EaseInOut });

        var caption = new TextBlock
        {
            Text = "L A N C E M E N T", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 34, 0, 0), Opacity = 0,
        };
        middle.Children.Add(caption);
        Animate(caption, OpacityProperty, 0, 1, 1150, 300, outEase);
        var track = new Grid { Width = 240, Height = 2, Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        track.Children.Add(new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)) });
        var progressScale = new ScaleTransform(0, 1);
        track.Children.Add(new Rectangle
        {
            Fill = new LinearGradientBrush(Colors.White, accent, 0),
            RenderTransform = progressScale,
        });
        middle.Children.Add(track);
        Animate(progressScale, ScaleTransform.ScaleXProperty, 0, 1, 1150, 850, new QuadraticEase { EasingMode = EasingMode.EaseInOut });
        overlay.Children.Add(middle);

        overlay.Children.Add(new TextBlock
        {
            Text = "Clic pour passer", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 28, barHeight / 2 - 8),
        });
        return overlay;
    }
}
