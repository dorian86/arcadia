using System.Windows;
using System.Windows.Controls;

namespace Arcadia.Controls;

/// <summary>
/// Content that is only built once it is needed: nothing exists until <see cref="When"/> is true, then it is kept
/// and simply hidden. For what most cards never show (badges, "Introuvable", selection…): an element that is
/// merely collapsed still costs its creation and its bindings on every card.
/// </summary>
public sealed class Lazy : Decorator
{
    public static readonly DependencyProperty WhenProperty = DependencyProperty.Register(
        nameof(When), typeof(bool), typeof(Lazy), new PropertyMetadata(false, (d, _) => ((Lazy)d).Update()));

    public bool When
    {
        get => (bool)GetValue(WhenProperty);
        set => SetValue(WhenProperty, value);
    }

    public static readonly DependencyProperty TemplateProperty = DependencyProperty.Register(
        nameof(Template), typeof(DataTemplate), typeof(Lazy), new PropertyMetadata(null, (d, _) => ((Lazy)d).Update()));

    public DataTemplate? Template
    {
        get => (DataTemplate?)GetValue(TemplateProperty);
        set => SetValue(TemplateProperty, value);
    }

    private void Update()
    {
        // (a presenter rather than the bare content: the triggers of the template need it)
        if (When && Child == null && Template is { } template)
        {
            var presenter = new ContentPresenter { ContentTemplate = template };
            presenter.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding());
            Child = presenter;
        }
        if (Child is { } child) child.Visibility = When ? Visibility.Visible : Visibility.Collapsed;
    }
}
