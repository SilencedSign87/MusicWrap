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
