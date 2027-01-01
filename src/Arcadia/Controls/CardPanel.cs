using System.Windows;
using System.Windows.Controls;
using Arcadia.Models;

namespace Arcadia.Controls;

/// <summary>
/// A line of game cards that keeps its cards: when other games are shown (a row reused while scrolling, another
/// list, a new order), the existing cards change game instead of being destroyed and rebuilt. A card is some sixty
/// elements, so rebuilding them is what made scrolling and page changes stutter.
/// </summary>
public sealed class CardPanel : Panel
{
    private static readonly Style CellStyle = CreateCellStyle();

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IReadOnlyList<Game>), typeof(CardPanel),
        new PropertyMetadata(null, (d, _) => ((CardPanel)d).Sync()));

    public IReadOnlyList<Game>? Items
    {
        get => (IReadOnlyList<Game>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public static readonly DependencyProperty ItemTemplateProperty = DependencyProperty.Register(
        nameof(ItemTemplate), typeof(DataTemplate), typeof(CardPanel),
        new PropertyMetadata(null, (d, _) => ((CardPanel)d).Sync()));

    public DataTemplate? ItemTemplate
    {
        get => (DataTemplate?)GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    /// <summary>Number of equal columns sharing the width; 0 for a strip of cards of <see cref="CardWidth"/>.</summary>
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(CardPanel),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(
        nameof(CardWidth), typeof(double), typeof(CardPanel),
        new FrameworkPropertyMetadata(172.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double CardWidth
    {
        get => (double)GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }

    /// <summary>Space between two cards (columns: half on each side of a card, and under the line).</summary>
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(CardPanel),
        new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    private GameRow? _row;

    public CardPanel() => DataContextChanged += (_, e) => Attach(e.NewValue as GameRow);

    /// <summary>
    /// In the grid, the line is read directly rather than through bindings: those only bring their values after the
    /// layout, so every line measured zero at first and the whole library was built to fill the screen.
    /// </summary>
    private void Attach(GameRow? row)
    {
        if (ReferenceEquals(row, _row)) return;
        if (_row != null) _row.PropertyChanged -= OnRowChanged;
        _row = row;
        if (row == null) return;
        row.PropertyChanged += OnRowChanged;
        Columns = row.Columns;
        Gap = row.Gap;
        Margin = row.Margin;
        Items = row.Items;
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_row is not { } row) return;
        switch (e.PropertyName)
        {
            case nameof(GameRow.Columns): Columns = row.Columns; break;
            case nameof(GameRow.Gap): Gap = row.Gap; break;
            case nameof(GameRow.Margin): Margin = row.Margin; break;
            case nameof(GameRow.Items): Items = row.Items; break;
        }
    }

    /// <summary>The hovered card is drawn above its neighbours, so the enlarged cover is never covered.</summary>
    private static Style CreateCellStyle()
    {
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(ZIndexProperty, 1));
        var style = new Style(typeof(ContentPresenter));
        style.Triggers.Add(hover);
        style.Seal();
        return style;
    }

    private void Sync()
    {
        var template = ItemTemplate;
        if (template == null) return;
        var items = Items;
        var count = items?.Count ?? 0;
        for (var i = 0; i < count; i++)
        {
            if (i < InternalChildren.Count)
            {
                var cell = (ContentPresenter)InternalChildren[i];
                if (!ReferenceEquals(cell.ContentTemplate, template)) cell.ContentTemplate = template;
                if (!ReferenceEquals(cell.Content, items![i])) cell.Content = items[i];
                cell.Visibility = Visibility.Visible;
            }
            else
            {
                InternalChildren.Add(new ContentPresenter { Style = CellStyle, ContentTemplate = template, Content = items![i] });
            }
        }
        if (Columns > 0)
        {
            // an incomplete line (the last one): the spare cards wait for the next full line
            for (var i = count; i < InternalChildren.Count; i++) InternalChildren[i].Visibility = Visibility.Collapsed;
        }
        else if (InternalChildren.Count > count) InternalChildren.RemoveRange(count, InternalChildren.Count - count);
        InvalidateMeasure();
    }

    private double CellWidth(double available) =>
        Columns > 0 && !double.IsInfinity(available) ? available / Columns : CardWidth + Gap;

    protected override Size MeasureOverride(Size availableSize)
    {
        var cell = CellWidth(availableSize.Width);
        var child = new Size(Math.Max(0, cell - Gap), double.PositiveInfinity);
        double height = 0;
        var shown = 0;
        foreach (UIElement c in InternalChildren)
        {
            if (c.Visibility == Visibility.Collapsed) continue;
            c.Measure(child);
            height = Math.Max(height, c.DesiredSize.Height);
            shown++;
        }
        return Columns > 0
            ? new Size(double.IsInfinity(availableSize.Width) ? cell * Columns : availableSize.Width, shown == 0 ? 0 : height + Gap + 4)
            : new Size(cell * shown, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var cell = CellWidth(finalSize.Width);
        var left = Columns > 0 ? Gap / 2 : 0;
        var height = Math.Max(0, Columns > 0 ? finalSize.Height - Gap - 4 : finalSize.Height);
        var i = 0;
        foreach (UIElement c in InternalChildren)
        {
            if (c.Visibility == Visibility.Collapsed) continue;
            c.Arrange(new Rect(left + cell * i++, 0, Math.Max(0, cell - Gap), height));
        }
        return finalSize;
    }
}
