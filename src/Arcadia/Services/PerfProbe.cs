using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Arcadia.Services;

/// <summary>Developer tool (--perf): scrolls the largest visible list for a few seconds and measures the frame rate.</summary>
public static class PerfProbe
{
    public static async Task<string> RunAsync(Window window, double seconds = 4)
    {
        var sv = FindScrollViewers(window)
            .Where(s => s.IsVisible && s.ScrollableHeight > 0)
            .OrderByDescending(s => s.ScrollableHeight)
            .FirstOrDefault();
        if (sv == null) return "PERF no scrollable list";

        var times = new List<double>();
        const double speed = 3500; // px/s: a brisk wheel scroll, the same distance whatever the frame rate
        var last = TimeSpan.Zero;
        var direction = 1.0;
        var tier = RenderCapability.Tier >> 16;
        var tcs = new TaskCompletionSource();
        var start = DateTime.UtcNow;

        void OnRendering(object? s, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime;
            if (t == last) return;
            var dt = last == TimeSpan.Zero ? 0 : (t - last).TotalMilliseconds;
            if (last != TimeSpan.Zero) times.Add(dt);
            last = t;
            var next = sv.VerticalOffset + speed * Math.Min(dt, 50) / 1000 * direction;
            if (next >= sv.ScrollableHeight || next <= 0) direction = -direction;
            sv.ScrollToVerticalOffset(Math.Clamp(next, 0, sv.ScrollableHeight));
            if ((DateTime.UtcNow - start).TotalSeconds >= seconds) tcs.TrySetResult();
        }

        CompositionTarget.Rendering += OnRendering;
        await tcs.Task;
        CompositionTarget.Rendering -= OnRendering;
        sv.ScrollToVerticalOffset(0);
        times.Sort();
        double At(double p) => times.Count == 0 ? 0 : times[(int)Math.Min(times.Count - 1, times.Count * p)];
        return $"PERF fps={times.Count / seconds:0.0} p95={At(0.95):0.0}ms p99={At(0.99):0.0}ms worstFrame={At(1):0}ms over25ms={times.Count(t => t > 25)} renderTier={tier}";
    }

    /// <summary>Time to show each page (until the interface is idle again), and to type a search.</summary>
    public static async Task<string> NavigationAsync(Window window, ViewModels.MainViewModel vm)
    {
        var lines = new List<string>();
        async Task<long> Measure(Action action)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            action();
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            return sw.ElapsedMilliseconds;
        }
        // twice: the first round builds the pages, the second one is what is felt afterwards
        for (var round = 1; round <= 2; round++)
        {
            lines.Add($"[{round}]");
            foreach (var section in new[] { ViewModels.Section.All, ViewModels.Section.NotInstalled, ViewModels.Section.Home, ViewModels.Section.Stats, ViewModels.Section.Favorites })
            {
                lines.Add($"{section}={await Measure(() => vm.NavigateCommand.Execute(section))}ms");
                await Task.Delay(700); // the page's entrance animation
            }
        }
        foreach (var text in new[] { "h", "ho", "hol", "" })
            lines.Add($"search '{text}'={await Measure(() => { vm.SearchText = text; vm.Refresh(); })}ms");
        return "PERF navigation " + string.Join(" ", lines);
    }

    private static IEnumerable<ScrollViewer> FindScrollViewers(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer sv) yield return sv;
            foreach (var nested in FindScrollViewers(child)) yield return nested;
        }
    }
}
