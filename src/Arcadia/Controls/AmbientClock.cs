using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Arcadia.Controls;

/// <summary>
/// One heartbeat for every endless ARCADIA+ animation (living background, turning lights, Ken Burns, sheens,
/// pulses). WPF gives each animation its own clock: a dozen clocks at 30 frames per second that are not in step
/// make the window redraw up to the screen's rate (144 times per second on a fast screen). Here a single clock
/// ticks 30 times per second and every subscriber moves in that same frame. Its time only runs while
/// <see cref="Live"/> (someone looks at the window): everything freezes where it is, then carries on.
/// </summary>
public static class AmbientClock
{
    public const double FramesPerSecond = 30;

    private static readonly List<Action<double>> Subscribers = new();
    private static readonly Stopwatch Watch = new();
    private static readonly TranslateTransform Carrier = new(); // the heartbeat animates this (seen by nobody)
    private static AnimationClock? _heart;
    private static bool _live;

    /// <summary>Seconds of ambient time (only counts while running).</summary>
    public static double Now => Watch.Elapsed.TotalSeconds;

    /// <summary>False freezes every ambient motion (no frame is drawn for them).</summary>
    public static bool Live
    {
        get => _live;
        set
        {
            if (_live == value) return;
            _live = value;
            Update();
        }
    }

    /// <summary>Calls <paramref name="tick"/> with the ambient time on every frame (and once right away).</summary>
    public static IDisposable Subscribe(Action<double> tick)
    {
        Subscribers.Add(tick);
        Update();
        tick(Now);
        return new Subscription(tick);
    }

    private static void Update()
    {
        var run = _live && Subscribers.Count > 0;
        if (run == Watch.IsRunning) return;
        if (run)
        {
            Watch.Start();
            if (_heart == null)
            {
                var beat = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(10)) { RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(beat, (int)FramesPerSecond);
                _heart = beat.CreateClock();
                _heart.CurrentTimeInvalidated += OnBeat;
                Carrier.ApplyAnimationClock(TranslateTransform.XProperty, _heart);
            }
            else _heart.Controller?.Resume();
        }
        else
        {
            Watch.Stop();
            _heart?.Controller?.Pause();
        }
    }

    private static void OnBeat(object? sender, EventArgs e)
    {
        if (!Watch.IsRunning) return;
        var now = Now;
        // a copy: a subscriber may leave during its tick
        foreach (var tick in Subscribers.ToArray()) tick(now);
    }

    private sealed class Subscription(Action<double> tick) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Subscribers.Remove(tick);
            Update();
        }
    }

    // ------------------------------------------------------------------------------------
    // Curves (the same shapes as the WPF animations they replace)
    // ------------------------------------------------------------------------------------

    /// <summary>Goes from <paramref name="from"/> to <paramref name="to"/> in <paramref name="seconds"/> and back, eased (sine).</summary>
    public static double Drift(double t, double from, double to, double seconds) =>
        from + (to - from) * (1 - Math.Cos(Math.PI * t / seconds)) / 2;

    /// <summary>From <paramref name="from"/> to <paramref name="to"/> in <paramref name="seconds"/>, then again from the start.</summary>
    public static double Loop(double t, double from, double to, double seconds)
    {
        var p = t / seconds;
        return from + (to - from) * (p - Math.Floor(p));
    }

    /// <summary>Sine ease-in-out of a 0..1 progress.</summary>
    public static double SineInOut(double p) => (1 - Math.Cos(Math.PI * Math.Clamp(p, 0, 1))) / 2;
}
