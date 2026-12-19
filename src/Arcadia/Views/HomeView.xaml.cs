using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Arcadia.Controls;
using Arcadia.Models;
using Arcadia.ViewModels;

namespace Arcadia.Views;

public partial class HomeView : UserControl
{
    private bool _aIsFront = true;
    private Game? _shown;

    public HomeView()
    {
        InitializeComponent();
        MouseMove += OnStageMouseMove;
        Scroller.ScrollChanged += OnStageScroll;
        Loaded += (_, _) =>
        {
            var vm = MainViewModel.Instance;
            vm.PropertyChanged -= OnVmChanged;
            vm.PropertyChanged += OnVmChanged;
            ShowFeatured(vm.FeaturedGame, animate: false);
        };
    }

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.FeaturedGame)) ShowFeatured(MainViewModel.Instance.FeaturedGame, animate: IsVisible);
    }

    /// <summary>Cross-fades the backdrop and slides the text of the newly featured game.</summary>
    private void ShowFeatured(Game? game, bool animate)
    {
        if (game == null || game == _shown) return;
        _shown = game;
        // the framed hero (light interface) and the full-page stage (ARCADIA+) follow the same game, decoded once
        // at the same width (one bitmap in memory for both)
        CrossFade(_aIsFront ? LayerB : LayerA, _aIsFront ? LayerA : LayerB, game, HeroDecodeWidth, animate);
        CrossFade(_aIsFront ? StageB : StageA, _aIsFront ? StageA : StageB, game, HeroDecodeWidth, animate);
        _aIsFront = !_aIsFront;

        if (!animate) return;
        var t = (TranslateTransform)HeroContent.RenderTransform;
        var ease2 = new CubicEase { EasingMode = EasingMode.EaseOut };
        HeroContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500)) { EasingFunction = ease2 });
        t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-24, 0, TimeSpan.FromMilliseconds(600)) { EasingFunction = ease2 });
    }

    private void Hero_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        MainViewModel.Instance.PauseFeatured = true;
        FadeTo(PrevButton, 1);
        FadeTo(NextButton, 1);
    }

    private void Hero_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        MainViewModel.Instance.PauseFeatured = false;
        FadeTo(PrevButton, 0);
        FadeTo(NextButton, 0);
    }

    /// <summary>Shows <paramref name="game"/> on <paramref name="front"/> and fades <paramref name="back"/> out.</summary>
    private const int HeroDecodeWidth = 1920;

    private static void CrossFade(Border front, Border back, Game game, int decodeWidth, bool animate)
    {
        // Hero artwork, or the cover decoded tiny and stretched: a soft blur for free (no BlurEffect)
        ImageLoader.SetAlignY(front, AlignmentY.Center);
        RenderOptions.SetBitmapScalingMode(front, BitmapScalingMode.Linear);
        ImageLoader.SetDecodeWidth(front, game.HasHero ? decodeWidth : 28);
        ImageLoader.SetSource(front, null);
        ImageLoader.SetSource(front, game.HasHero ? game.HeroFullPath : game.CoverFullPath);
        Panel.SetZIndex(front, 1);
        Panel.SetZIndex(back, 0);

        var duration = TimeSpan.FromMilliseconds(animate ? 750 : 0);
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        front.BeginAnimation(OpacityProperty, new DoubleAnimation(0, game.HasHero ? 1 : 0.7, duration) { EasingFunction = ease });
        var fadeOut = new DoubleAnimation(0, duration) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(animate ? 250 : 0) };
        // once hidden, the previous artwork is let go (a full-width image weighs several MB)
        fadeOut.Completed += (_, _) => { if (Panel.GetZIndex(back) == 0) ImageLoader.SetSource(back, null); };
        back.BeginAnimation(OpacityProperty, fadeOut);
    }

    // ------------------------------------------------------------------------------------
    // ARCADIA+: the stage drifts against the mouse and rises slower than the page (depth)
    // ------------------------------------------------------------------------------------

    private DateTime _lastParallax;

    private (TranslateTransform Mouse, TranslateTransform Scroll) StageTransforms()
    {
        var group = (TransformGroup)StageMove.RenderTransform;
        return ((TranslateTransform)group.Children[0], (TranslateTransform)group.Children[1]);
    }

    private void OnStageMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!Fx.GetPlus(this) || ActualWidth < 1) return;
        var now = DateTime.UtcNow;
        if ((now - _lastParallax).TotalMilliseconds < 40) return;
        _lastParallax = now;
        var p = e.GetPosition(this);
        var (mouse, _) = StageTransforms();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        mouse.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation((0.5 - p.X / ActualWidth) * 40, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease });
        mouse.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation((0.5 - p.Y / ActualHeight) * 24, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease });
    }

    private void OnStageScroll(object sender, ScrollChangedEventArgs e)
    {
        if (!Fx.GetPlus(this) || e.VerticalChange == 0) return;
        var (_, scroll) = StageTransforms();
        scroll.Y = -e.VerticalOffset * 0.45;
        PlusStage.Opacity = Math.Clamp(1 - e.VerticalOffset / 900, 0.25, 1);
    }

    private static void FadeTo(UIElement el, double to) =>
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(200)));
}
