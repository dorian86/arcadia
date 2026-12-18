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
        "Plus", typeof(bool), typeof(Fx), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits, OnPlusChanged));

    public static bool GetPlus(DependencyObject d) => (bool)d.GetValue(PlusProperty);
    public static void SetPlus(DependencyObject d, bool value) => d.SetValue(PlusProperty, value);

    // called on every element whose inherited value changes: only the ambient ones care
    private static void OnPlusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement el && Ambients.TryGetValue(el, out var state)) UpdateAmbient(el, state);
    }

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
    // Ambient motions: endless loops driven by the shared heartbeat (AmbientClock), only while ARCADIA+ is on
    // and the element is shown. They freeze where they are when nobody looks at the window.
    // ------------------------------------------------------------------------------------

    [Flags]
    private enum Motion { None = 0, KenBurns = 1, Sheen = 2, Pulse = 4, Spin = 8 }

    private sealed class AmbientState
    {
        public Motion Motions;
        public Motion Active; // the motions of the running subscription
        public IDisposable? Ticking;
        public double Start;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, AmbientState> Ambients = new();

    /// <summary>Ken Burns: a slow zoom that drifts back and forth on an illustration.</summary>
    public static readonly DependencyProperty KenBurnsProperty = DependencyProperty.RegisterAttached(
        "KenBurns", typeof(bool), typeof(Fx), new PropertyMetadata(false, (d, e) => SetMotion(d, Motion.KenBurns, (bool)e.NewValue)));

    public static bool GetKenBurns(DependencyObject d) => (bool)d.GetValue(KenBurnsProperty);
    public static void SetKenBurns(DependencyObject d, bool value) => d.SetValue(KenBurnsProperty, value);

    /// <summary>A light glides across the element's background (a gradient with a TranslateTransform) every 6 s.</summary>
    public static readonly DependencyProperty SheenProperty = DependencyProperty.RegisterAttached(
        "Sheen", typeof(bool), typeof(Fx), new PropertyMetadata(false, (d, e) => SetMotion(d, Motion.Sheen, (bool)e.NewValue)));

    public static bool GetSheen(DependencyObject d) => (bool)d.GetValue(SheenProperty);
    public static void SetSheen(DependencyObject d, bool value) => d.SetValue(SheenProperty, value);

    /// <summary>A glow that breathes slowly (opacity 0.15 ↔ 0.75 in 1.8 s).</summary>
    public static readonly DependencyProperty PulseProperty = DependencyProperty.RegisterAttached(
        "Pulse", typeof(bool), typeof(Fx), new PropertyMetadata(false, (d, e) => SetMotion(d, Motion.Pulse, (bool)e.NewValue)));

    public static bool GetPulse(DependencyObject d) => (bool)d.GetValue(PulseProperty);
    public static void SetPulse(DependencyObject d, bool value) => d.SetValue(PulseProperty, value);

    /// <summary>Seconds per turn of the light around a border (its BorderBrush has a RotateTransform); 0 = still.</summary>
    public static readonly DependencyProperty SpinPeriodProperty = DependencyProperty.RegisterAttached(
        "SpinPeriod", typeof(double), typeof(Fx), new PropertyMetadata(0.0, (d, e) => SetMotion(d, Motion.Spin, (double)e.NewValue > 0)));

    public static double GetSpinPeriod(DependencyObject d) => (double)d.GetValue(SpinPeriodProperty);
    public static void SetSpinPeriod(DependencyObject d, double value) => d.SetValue(SpinPeriodProperty, value);

    private static void SetMotion(DependencyObject d, Motion motion, bool on)
    {
        if (d is not FrameworkElement el) return;
        var state = Ambients.GetOrCreateValue(el);
        var before = state.Motions;
        state.Motions = on ? before | motion : before & ~motion;
        if (before == Motion.None && state.Motions != Motion.None) el.IsVisibleChanged += OnAmbientVisible;
        if (before != Motion.None && state.Motions == Motion.None) el.IsVisibleChanged -= OnAmbientVisible;
        Stop(el, state);
        UpdateAmbient(el, state);
    }

    private static void OnAmbientVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement el && Ambients.TryGetValue(el, out var state)) UpdateAmbient(el, state);
    }

    private static void UpdateAmbient(FrameworkElement el, AmbientState state)
    {
        var on = state.Motions != Motion.None && GetPlus(el) && el.IsVisible;
        if (!on)
        {
            Stop(el, state);
            return;
        }
        if (state.Ticking != null) return;
        Prepare(el, state.Motions);
        state.Active = state.Motions;
        state.Start = AmbientClock.Now;
        state.Ticking = AmbientClock.Subscribe(t => Animate(el, state, t - state.Start));
    }

    /// <summary>Leaves the element as the template drew it.</summary>
    private static void Stop(FrameworkElement el, AmbientState state)
    {
        if (state.Ticking == null) return;
        state.Ticking.Dispose();
        state.Ticking = null;
        var was = state.Active;
        state.Active = Motion.None;
        if (was.HasFlag(Motion.KenBurns) && el.RenderTransform is ScaleTransform { IsFrozen: false } zoom) zoom.ScaleX = zoom.ScaleY = 1;
        if (was.HasFlag(Motion.Pulse)) el.ClearValue(UIElement.OpacityProperty);
        if (was.HasFlag(Motion.Sheen) && SheenShift(el) is { } shift) shift.X = -1.4;
    }

    /// <summary>Gives the element its own transforms to move (the template's are frozen and shared).</summary>
    private static void Prepare(FrameworkElement el, Motion motions)
    {
        if (motions.HasFlag(Motion.KenBurns) && el.RenderTransform is not ScaleTransform { IsFrozen: false })
        {
            el.RenderTransformOrigin = new Point(0.62, 0.42);
            el.RenderTransform = new ScaleTransform();
        }
        if (motions.HasFlag(Motion.Sheen) && el is Border { Background: { RelativeTransform: TranslateTransform t } sheen } sb && (sheen.IsFrozen || t.IsFrozen))
        {
            var mine = sheen.Clone();
            mine.RelativeTransform = new TranslateTransform(-1.4, 0);
            sb.Background = mine;
        }
        if (motions.HasFlag(Motion.Spin) && el is Border { BorderBrush: { RelativeTransform: RotateTransform r } ring } rb && (ring.IsFrozen || r.IsFrozen))
        {
            var mine = ring.Clone();
            mine.RelativeTransform = new RotateTransform(0, r.CenterX, r.CenterY);
            rb.BorderBrush = mine;
        }
    }

    private static TranslateTransform? SheenShift(FrameworkElement el) =>
        el is Border { Background.RelativeTransform: TranslateTransform { IsFrozen: false } t } ? t : null;

    private static void Animate(FrameworkElement el, AmbientState state, double t)
    {
        var m = state.Active;
        if (m.HasFlag(Motion.KenBurns) && el.RenderTransform is ScaleTransform { IsFrozen: false } zoom)
            zoom.ScaleX = zoom.ScaleY = AmbientClock.Drift(t, 1.0, 1.09, 16);
        if (m.HasFlag(Motion.Sheen) && SheenShift(el) is { } shift)
        {
            // waits 3.6 s off the button, crosses it in 1.2 s, waits again (6 s a turn)
            var c = t % 6;
            shift.X = c < 3.6 ? -1.4 : c < 4.8 ? -1.4 + 2.8 * AmbientClock.SineInOut((c - 3.6) / 1.2) : 1.4;
        }
        if (m.HasFlag(Motion.Pulse))
            el.Opacity = AmbientClock.Drift(t, 0.15, 0.75, 1.8);
        if (m.HasFlag(Motion.Spin) && el is Border { BorderBrush.RelativeTransform: RotateTransform { IsFrozen: false } turn })
            turn.Angle = AmbientClock.Loop(t, 0, 360, GetSpinPeriod(el));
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
