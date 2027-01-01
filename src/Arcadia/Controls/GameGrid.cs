using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Arcadia.Models;

namespace Arcadia.Controls;

/// <summary>A line of the grid. It is updated in place (<see cref="Update"/>), so the cards on screen are kept.</summary>
public sealed class GameRow : INotifyPropertyChanged
{
    public GameRow(IReadOnlyList<Game> items, int columns, double gap, Thickness margin)
    {
        Items = items;
        Columns = columns;
        Gap = gap;
        Margin = margin;
    }

    public Thickness Margin { get; private set; }
    public IReadOnlyList<Game> Items { get; private set; }
    public int Columns { get; private set; }
    public double Gap { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Takes the content of <paramref name="other"/>; only what differs is announced.</summary>
    public void Update(GameRow other)
    {
        if (Columns != other.Columns) { Columns = other.Columns; Raise(nameof(Columns)); }
        if (!Gap.Equals(other.Gap)) { Gap = other.Gap; Raise(nameof(Gap)); }
        if (Margin != other.Margin) { Margin = other.Margin; Raise(nameof(Margin)); }
        if (!Items.SequenceEqual(other.Items)) { Items = other.Items; Raise(nameof(Items)); }
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Virtualised, justified grid of game cards: games are chunked into rows hosted by a
/// VirtualizingStackPanel, so hundreds of covers stay smooth and memory-friendly.
/// </summary>
public class GameGrid : Control
{
    private ItemsControl? _host;
    private ScrollViewer? _scroll;
    private int _columns;

    static GameGrid()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(GameGrid), new FrameworkPropertyMetadata(typeof(GameGrid)));
    }

    public static readonly DependencyProperty GamesProperty = DependencyProperty.Register(
        nameof(Games), typeof(IReadOnlyList<Game>), typeof(GameGrid),
        new PropertyMetadata(null, (d, _) => ((GameGrid)d).Rebuild(force: true)));

    public IReadOnlyList<Game>? Games
    {
        get => (IReadOnlyList<Game>?)GetValue(GamesProperty);
        set => SetValue(GamesProperty, value);
    }

    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(
        nameof(CardWidth), typeof(double), typeof(GameGrid),
        new PropertyMetadata(184.0, (d, _) => ((GameGrid)d).Rebuild(force: false)));

    public double CardWidth
    {
        get => (double)GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(GameGrid), new PropertyMetadata(22.0));

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _host = GetTemplateChild("PART_Rows") as ItemsControl;
        if (_host != null)
        {
            _host.Loaded += (_, _) => _scroll ??= VisualTreeUtil.FindDescendant<ScrollViewer>(_host);
        }
        Rebuild(force: true);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (sizeInfo.WidthChanged) Rebuild(force: false);
    }

    public void ScrollToTop()
    {
        _scroll ??= _host != null ? VisualTreeUtil.FindDescendant<ScrollViewer>(_host) : null;
        if (_scroll != null) SmoothScroll.ScrollToTop(_scroll);
    }

    private int ComputeColumns()
    {
        var available = ActualWidth - Padding.Left - Padding.Right;
        if (available <= 0) return 0;
        var gap = Gap;
        return Math.Max(1, (int)Math.Floor((available + gap) / (CardWidth + gap)));
    }

    private void Rebuild(bool force)
    {
        if (_host == null) return;
        var columns = ComputeColumns();
        if (columns == 0) return;
        if (!force && columns == _columns) return;

        _columns = columns;
        var games = Games ?? Array.Empty<Game>();
        var rows = new List<GameRow>((games.Count + columns - 1) / columns);
        for (var i = 0; i < games.Count; i += columns)
        {
            var slice = new List<Game>(columns);
            for (var j = i; j < Math.Min(i + columns, games.Count); j++) slice.Add(games[j]);
            var margin = new Thickness(
                Padding.Left - Gap / 2,
                i == 0 ? Padding.Top : 0,
                Padding.Right - Gap / 2,
                i + columns >= games.Count ? Padding.Bottom : 0);
            rows.Add(new GameRow(slice, columns, Gap, margin));
        }

        // The rows are updated in place: only what changed is refreshed, and the cards already built are reused
        // (another list, a new order, a renamed game, a resized window…) — 1000-game libraries stay fluid.
        if (_rows != null && ReferenceEquals(_host.ItemsSource, _rows))
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (i < _rows.Count) _rows[i].Update(rows[i]);
                else _rows.Add(rows[i]);
            }
            // a shorter list: the first lines stay, empty (no height), so their cards are there for the next list
            while (_rows.Count > Math.Max(rows.Count, KeptRows)) _rows.RemoveAt(_rows.Count - 1);
            for (var i = rows.Count; i < _rows.Count; i++)
                _rows[i].Update(new GameRow(Array.Empty<Game>(), columns, Gap, new Thickness()));
            return;
        }
        _rows = new System.Collections.ObjectModel.ObservableCollection<GameRow>(rows);
        _host.ItemsSource = _rows;
    }

    private const int KeptRows = 8; // about a screen and its margins
    private System.Collections.ObjectModel.ObservableCollection<GameRow>? _rows;
}
