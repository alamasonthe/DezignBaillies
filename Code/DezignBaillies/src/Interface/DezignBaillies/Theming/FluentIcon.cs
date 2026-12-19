using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DesignSystem.Icons;

namespace DezignBaillies.Theming;

public class FluentIcon : Control
{
    private static IIconService Icons { get; set; } = new IconService();

    public static DependencyProperty IconNameProperty { get; set; } = DependencyProperty.Register(
        nameof(IconName), typeof(string), typeof(FluentIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnIconChanged));

    public string? IconName
    {
        get => (string?)GetValue(IconNameProperty);
        set => SetValue(IconNameProperty, value);
    }

    private Geometry? _geometry;
    private Size _viewBox;

    static FluentIcon()
    {
        ForegroundProperty.OverrideMetadata(typeof(FluentIcon),
            new FrameworkPropertyMetadata { AffectsRender = true });
        FontSizeProperty.OverrideMetadata(typeof(FluentIcon),
            new FrameworkPropertyMetadata { AffectsMeasure = true, AffectsRender = true });
        FocusableProperty.OverrideMetadata(typeof(FluentIcon), new FrameworkPropertyMetadata(false));
    }

    private static void OnIconChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (FluentIcon)sender;
        var icon = Icons.FindIcon(control.IconName);
        if (icon == null)
        {
            control._geometry = null;
            return;
        }

        // Match the nonzero winding rule used by TrueType outlines and SVG.
        var geometry = Geometry.Parse("F1 " + icon.PathData);
        geometry.Freeze();
        control._geometry = geometry;
        control._viewBox = new Size(icon.Width, icon.Height);
    }

    protected override Size MeasureOverride(Size constraint) => new(FontSize, FontSize);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_geometry == null)
            return;

        var scale = Math.Min(Math.Min(ActualWidth, ActualHeight), FontSize) /
                    Math.Max(_viewBox.Width, _viewBox.Height);
        drawingContext.PushTransform(new TranslateTransform((ActualWidth - _viewBox.Width * scale) / 2,
                                                     (ActualHeight - _viewBox.Height * scale) / 2));
        drawingContext.PushTransform(new ScaleTransform(scale, scale));
        drawingContext.DrawGeometry(Foreground, null, _geometry);
        drawingContext.Pop();
        drawingContext.Pop();
    }
}
