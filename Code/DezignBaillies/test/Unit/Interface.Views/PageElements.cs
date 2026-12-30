using System.Windows;
using Xunit;

namespace Unit;

internal static class PageElements
{
    internal static T Find<T>(FrameworkElement page, string name) => Assert.IsType<T>(page.FindName(name));
}
