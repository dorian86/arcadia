using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Arcadia.Controls;

/// <summary>
/// ARCADIA+ effects. <see cref="PlusProperty"/> is set once on the window and inherited by every element, so
/// templates switch their extra effects on with a plain trigger (<c>&lt;Trigger Property="c:Fx.Plus" Value="True"&gt;</c>).
/// The behaviours below do nothing while it is off: the light interface pays nothing for them.
/// </summary>
public static class Fx
{
    // ------------------------------------------------------------------------------------
    // ARCADIA+ switch (inherited)
    // ------------------------------------------------------------------------------------

    public static readonly DependencyProperty PlusProperty = DependencyProperty.RegisterAttached(
        "Plus", typeof(bool), typeof(Fx), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetPlus(DependencyObject d) => (bool)d.GetValue(PlusProperty);
    public static void SetPlus(DependencyObject d, bool value) => d.SetValue(PlusProperty, value);

    // ------------------------------------------------------------------------------------
    // Tilt: a game card leans toward the mouse, with a glare that follows it
    // ------------------------------------------------------------------------------------

    private const double TiltDegrees = 9;

    public static readonly DependencyProperty TiltProperty = DependencyProperty.RegisterAttached(
        "Tilt", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnTiltChanged));

    public static bool GetTilt(DependencyObject d) => (bool)d.GetValue(TiltProperty);
    public static void SetTilt(DependencyObject d, bool value) => d.SetValue(TiltProperty, value);

    private static void OnTiltChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Control c) return;
        c.MouseMove -= OnTiltMove;
        c.MouseLeave -= OnTiltLeave;
        if (!(bool)e.NewValue) return;
        c.MouseMove += OnTiltMove;
        c.MouseLeave += OnTiltLeave;
    }

    /// <summary>Parts of a card template: "TiltHost" (leans) and "Glare" (radial light).</summary>
    private static (FrameworkElement? Host, FrameworkElement? Glare) Parts(Control c) =>
        c.Template is { } t ? (t.FindName("TiltHost", c) as FrameworkElement, t.FindName("Glare", c) as FrameworkElement) : (null, null);

    private static void OnTiltMove(object sender, MouseEventArgs e)
    {
        if (sender is not Control card || !GetPlus(card)) return;
        var (host, glare) = Parts(card);
        if (host == null || host.ActualWidth < 1 || host.ActualHeight < 1) return;
        var p = e.GetPosition(host);
        var x = Math.Clamp(p.X / host.ActualWidth, 0, 1);
        var y = Math.Clamp(p.Y / host.ActualHeight, 0, 1);

        // a 2D skew reads as a slight 3D lean (WPF has no perspective on 2D content)
        if (host.RenderTransform is not SkewTransform skew || skew.IsFrozen)
        {
            host.RenderTransformOrigin = new Point(0.5, 0.5);
            host.RenderTransform = skew = new SkewTransform();
        }
        Ease(skew, SkewTransform.AngleXProperty, (x - 0.5) * -TiltDegrees, 120);
        Ease(skew, SkewTransform.AngleYProperty, (y - 0.5) * TiltDegrees * 0.6, 120);

        if (glare?.Tag is not RadialGradientBrush light)
        {
            if (glare == null) return;
            light = new RadialGradientBrush
            {
                RadiusX = 0.75,
                RadiusY = 0.55,
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0x3C, 0xFF, 0xFF, 0xFF), 0),
                    new GradientStop(Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF), 0.45),
                    new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1),
                },
            };
            glare.Tag = light;
            if (glare is Border b) b.Background = light;
        }
        light.Center = light.GradientOrigin = new Point(x, y);
        if (glare.Opacity < 1) glare.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
    }

    private static void OnTiltLeave(object sender, MouseEventArgs e)
    {
        if (sender is not Control card) return;
        var (host, glare) = Parts(card);
        if (host?.RenderTransform is SkewTransform { IsFrozen: false } skew)
        {
            Ease(skew, SkewTransform.AngleXProperty, 0, 380);
            Ease(skew, SkewTransform.AngleYProperty, 0, 380);
        }
        glare?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)));
    }

    private static void Ease(Animatable target, DependencyProperty property, double to, int ms) =>
        target.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });

    // ------------------------------------------------------------------------------------
    // Ken Burns: a slow zoom that drifts back and forth on an illustration
    // ------------------------------------------------------------------------------------

    public static readonly DependencyProperty KenBurnsProperty = DependencyProperty.RegisterAttached(
        "KenBurns", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnKenBurnsChanged));

    public static bool GetKenBurns(DependencyObject d) => (bool)d.GetValue(KenBurnsProperty);
    public static void SetKenBurns(DependencyObject d, bool value) => d.SetValue(KenBurnsProperty, value);

    private static readonly DependencyPropertyDescriptor PlusDescriptor =
        DependencyPropertyDescriptor.FromProperty(PlusProperty, typeof(FrameworkElement));

    private static void OnKenBurnsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el) return;
        PlusDescriptor.RemoveValueChanged(el, OnKenBurnsPlusChanged);
        el.IsVisibleChanged -= OnKenBurnsVisible;
        if ((bool)e.NewValue)
        {
            PlusDescriptor.AddValueChanged(el, OnKenBurnsPlusChanged);
            el.IsVisibleChanged += OnKenBurnsVisible;
        }
        UpdateKenBurns(el);
    }

    private static void OnKenBurnsPlusChanged(object? sender, EventArgs e) { if (sender is FrameworkElement el) UpdateKenBurns(el); }
    private static void OnKenBurnsVisible(object sender, DependencyPropertyChangedEventArgs e) => UpdateKenBurns((FrameworkElement)sender);

    private static void UpdateKenBurns(FrameworkElement el)
    {
        var on = GetKenBurns(el) && GetPlus(el) && el.IsVisible;
        if (el.RenderTransform is not ScaleTransform scale || scale.IsFrozen)
        {
            if (!on) return;
            el.RenderTransformOrigin = new Point(0.62, 0.42);
            el.RenderTransform = scale = new ScaleTransform();
        }
        if (!on)
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            return;
        }
        var zoom = new DoubleAnimation(1.0, 1.09, TimeSpan.FromSeconds(16))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Timeline.SetDesiredFrameRate(zoom, 30);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, zoom);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, zoom);
    }

    // ------------------------------------------------------------------------------------
    // Staggered entrance: the cards of a page rise one after another
    // ------------------------------------------------------------------------------------

    /// <summary>Makes the visible game cards (and shelves) of <paramref name="page"/> appear one after another.</summary>
    public static void Stagger(FrameworkElement page, int max = 28)
    {
        var cards = new List<FrameworkElement>();
        Collect(page, cards, max);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        for (var i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            var shift = new TranslateTransform(0, 26);
            card.RenderTransform = shift;
            var begin = TimeSpan.FromMilliseconds(40 + i * 28);
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { BeginTime = begin, EasingFunction = ease, FillBehavior = FillBehavior.Stop };
            fade.Completed += (_, _) => card.Opacity = 1;
            card.Opacity = 0;
            card.BeginAnimation(UIElement.OpacityProperty, fade);
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(520)) { BeginTime = begin, EasingFunction = ease });
        }
    }

    private static void Collect(DependencyObject root, List<FrameworkElement> found, int max)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count && found.Count < max; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Button { Style: { } s } b && b.IsVisible && IsCard(b, s))
            {
                // only what is on screen: the rest is not seen anyway
                if (IsOnScreen(b)) found.Add(b);
                continue;
            }
            Collect(child, found, max);
        }
    }

    private static bool IsCard(Button b, Style s)
    {
        for (var st = s; st != null; st = st.BasedOn)
            if (Application.Current.TryFindResource("GameCardButton") is Style card && ReferenceEquals(st, card)) return true;
        return false;
    }

    private static bool IsOnScreen(FrameworkElement el)
    {
        if (Window.GetWindow(el) is not { } w) return false;
        try
        {
            var r = el.TransformToAncestor(w).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            return r.Bottom > 0 && r.Top < w.ActualHeight && r.Right > 0 && r.Left < w.ActualWidth;
        }
        catch (InvalidOperationException) { return false; }
    }
}
