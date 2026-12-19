using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace DezignBaillies.Views.DialogHost;

internal static class ModalBackground
{
    internal static void SetVisible(UIElement content, UIElement overlay, bool visible)
    {
        var duration = TimeSpan.FromMilliseconds(150);
        var blur = content.Effect as BlurEffect ?? new BlurEffect { Radius = 0 };
        content.Effect = blur;
        var animation = new DoubleAnimation(visible ? 4 : 0, duration);
        if (!visible)
            animation.Completed += (_, _) => content.Effect = null;

        blur.BeginAnimation(BlurEffect.RadiusProperty, animation);
        overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(visible ? 1 : 0, duration));
    }
}
