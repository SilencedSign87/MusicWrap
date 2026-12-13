using System.Windows;
using System.Windows.Controls.Primitives;

namespace MusicWrap.UI.Controls;

public class AppToggleButton : ToggleButton
{
    static AppToggleButton()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(AppToggleButton), new FrameworkPropertyMetadata(typeof(AppToggleButton)));
    }
    #region

    public object UncheckedContent
    {
        get { return (object)GetValue(UncheckedContentProperty); }
        set { SetValue(UncheckedContentProperty, value); }
    }

    public static readonly DependencyProperty UncheckedContentProperty =
        DependencyProperty.Register(nameof(UncheckedContent), typeof(object), typeof(AppToggleButton), new PropertyMetadata(null));



    public object CheckedContent
    {
        get { return (object)GetValue(CheckedContentProperty); }
        set { SetValue(CheckedContentProperty, value); }
    }

    public static readonly DependencyProperty CheckedContentProperty =
        DependencyProperty.Register(nameof(CheckedContent), typeof(object), typeof(AppToggleButton), new PropertyMetadata(null));

    public static readonly DependencyProperty CornerRadiusProperty =
    DependencyProperty.Register(
        nameof(CornerRadius),
        typeof(CornerRadius),
        typeof(AppToggleButton),
        new FrameworkPropertyMetadata(
            new CornerRadius(4),
            FrameworkPropertyMetadataOptions.AffectsRender));

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }
    #endregion
}
