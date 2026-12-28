using System.Windows;

namespace DezignBaillies.Theming;

/// <summary>What App.PanelTabItem shows in the header of a tab. The header text is the name of the tab, shown above its content.</summary>
public static class PanelTab
{
    public static DependencyProperty IconNameProperty { get; set; } = DependencyProperty.RegisterAttached(
        "IconName", typeof(string), typeof(PanelTab));

    /// <summary>Short text next to the icon, or null.</summary>
    public static DependencyProperty BadgeProperty { get; set; } = DependencyProperty.RegisterAttached(
        "Badge", typeof(string), typeof(PanelTab));

    public static string? GetIconName(DependencyObject tab) => (string?)tab.GetValue(IconNameProperty);

    public static void SetIconName(DependencyObject tab, string? value) => tab.SetValue(IconNameProperty, value);

    public static string? GetBadge(DependencyObject tab) => (string?)tab.GetValue(BadgeProperty);

    public static void SetBadge(DependencyObject tab, string? value) => tab.SetValue(BadgeProperty, value);
}
