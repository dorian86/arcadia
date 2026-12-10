using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Arcadia.Controls;
using Arcadia.ViewModels;

namespace Arcadia.Views;

public partial class RankDialog : UserControl
{
    private readonly ScaleTransform _ring = new();

    public RankDialog()
    {
        InitializeComponent();
        BadgeRing.RenderTransform = _ring;
        Loaded += (_, _) => Dispatcher.BeginInvoke(Animate, System.Windows.Threading.DispatcherPriority.Loaded);
        Unloaded += (_, _) =>
        {
            // stop the endless animations of a promotion
            BadgeRing.BeginAnimation(OpacityProperty, null);
            _ring.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _ring.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            Emblem.BeginAnimation(RankEmblem.ShineProperty, null);
        };
    }

    private void Animate()
    {
        if (DataContext is not RankViewModel vm) return;
        var track = ((FrameworkElement)ProgressBar.Parent).ActualWidth;
        ProgressBar.BeginAnimation(WidthProperty, new DoubleAnimation(0, Math.Max(10, track * vm.Progress), TimeSpan.FromMilliseconds(1100))
        {
            BeginTime = TimeSpan.FromMilliseconds(250),
            EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut },
        });

        // a gleam crosses the emblem (again every few seconds after a promotion)
        var shine = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(vm.IsPromotion ? 700 : 450) };
        shine.KeyFrames.Add(new DiscreteDoubleKeyFrame(-1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        shine.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1))));
        shine.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        shine.KeyFrames.Add(new DiscreteDoubleKeyFrame(-1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(901))));
        if (vm.IsPromotion)
        {
            shine.KeyFrames.Add(new DiscreteDoubleKeyFrame(-1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3500))));
            shine.RepeatBehavior = RepeatBehavior.Forever;
        }
        Timeline.SetDesiredFrameRate(shine, 30);
        Emblem.BeginAnimation(RankEmblem.ShineProperty, shine);

        var scale = (ScaleTransform)Badge.RenderTransform;
        if (vm.IsPromotion)
        {
            // new rank: the emblem bursts in and a ring keeps spreading from it
            var pop = new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(900)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
            var pulse = new DoubleAnimation(0.7, 1.3, TimeSpan.FromMilliseconds(1400)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            var fade = new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(1400)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(pulse, 30);
            Timeline.SetDesiredFrameRate(fade, 30);
            _ring.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
            _ring.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
            BadgeRing.BeginAnimation(OpacityProperty, fade);
            HeaderGlow.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.8, TimeSpan.FromMilliseconds(900)));
        }
        else
        {
            var pop = new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(500)) { EasingFunction = new BackEase { Amplitude = 0.5 } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
        }
    }
}
