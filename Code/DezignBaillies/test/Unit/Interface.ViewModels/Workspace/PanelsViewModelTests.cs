using System.Windows;
using DezignBaillies.ViewModels.Workspace;
using Xunit;

namespace Unit;

public class PanelsViewModelTests
{
    private static PanelsViewModel Create(double width, bool hasSql = true)
    {
        var panels = new PanelsViewModel { TotalWidth = width };
        panels.SetContent(true, hasSql);
        return panels;
    }

    private static (double Tables, double Sql) GetWidths(PanelsViewModel panels) => (GetWidth(panels.Tables), GetWidth(panels.Sql));

    // Same rule as a column of the page.
    private static double GetWidth(PanelViewModel panel) => Math.Max(panel.MinWidth, Math.Min(panel.MaxWidth, panel.Column.Value));

    [Fact]
    public void PanelsLeaveEnoughPlaceToTheDiagram()
    {
        var panels = Create(1000);
        Assert.Equal((264, 300), GetWidths(panels));
        panels.Sql.Column = new GridLength(500);
        panels.CompleteResize();
        Assert.Equal((264, 500), GetWidths(panels));

        // The SQL text gives its place first, then the tables. The choice comes back with a larger window.
        panels.TotalWidth = 700;
        Assert.Equal((264, 236), GetWidths(panels));
        panels.TotalWidth = 645;
        Assert.Equal((245, 200), GetWidths(panels));
        panels.TotalWidth = 1000;
        Assert.Equal((264, 500), GetWidths(panels));
        Assert.Equal((300, 536), (panels.Tables.MaxWidth, panels.Sql.MaxWidth));
    }

    [Fact]
    public void NarrowWindowShowsTheLastOpenedPanel()
    {
        var panels = Create(470);
        Assert.Equal((264, 0), GetWidths(panels));
        panels.Toggle(panels.Sql);
        Assert.Equal((0, 270), GetWidths(panels));
        Assert.Equal(("Show the list of objects", "Hide the SQL and data panel"), (panels.Tables.ToggleText, panels.Sql.ToggleText));

        // The other panel comes back when this one has nothing to show, or when the window grows.
        panels.SetContent(true, false);
        Assert.Equal((264, 0), GetWidths(panels));
        panels.SetContent(true, true);
        Assert.Equal((0, 270), GetWidths(panels));
        panels.TotalWidth = 1000;
        Assert.Equal((264, 300), GetWidths(panels));
    }

    [Fact]
    public void HiddenPanelKeepsItsWidthAndTheChoiceOfTheUser()
    {
        var panels = Create(1000);
        var choices = 0;
        panels.Chosen += () => choices++;
        panels.Sql.Column = new GridLength(400);
        panels.Toggle(panels.Sql);
        Assert.Equal((264, 0), GetWidths(panels));

        // A column without width is not a choice.
        panels.Sql.Column = new GridLength(0);
        panels.SetContent(true, false);
        panels.SetContent(true, true);
        Assert.False(panels.Sql.IsShown);
        panels.Toggle(panels.Sql);
        Assert.Equal((264, 400), GetWidths(panels));
        Assert.Equal(2, choices);
        panels.SetContent(false, false);
        Assert.Equal((0, 0), GetWidths(panels));
    }
}
