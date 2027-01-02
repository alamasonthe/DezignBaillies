using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Diagrams;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DiagramOptionsViewModelTests : WorkspaceTestBase
{
    [Fact]
    public async Task OptionsStartWithTheSettingsAndRenewTheDiagramWithoutAnalysis()
    {
        Diagrams.DefaultOptions = new DiagramOptions { Layout = DiagramLayoutEnum.Vertical };
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, true), (workspace.Options.Layout, workspace.Options.ShowTypes));

        workspace.Options.Layout = DiagramLayoutEnum.Horizontal;
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);
        workspace.Options.ShowTypes = false;
        workspace.Options.ShowTypes = false;
        Assert.Equal([(DiagramLayoutEnum.Vertical, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, false)],
            Diagrams.RequestedOptions.Select(options => (options.Layout, options.ShowTypes)));
        Assert.Equal(["Orders", "Orders"], Contents.Explored);

        Diagrams.Error = "Too large.";
        workspace.Options.ShowTypes = true;
        Assert.False(workspace.Options.ShowTypes);
        Assert.Equal(["The diagram for \"Orders\" could not be shown: Too large."], Errors);

        Diagrams.Error = null;
        Structure.SetResult(Structures.Saved);
        await workspace.GetStructureAsync();
        Assert.Equal((DiagramLayoutEnum.Horizontal, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
    }

    [Fact]
    public async Task ShownColumnsStartWithTheSettingsAndStayAfterAnAnalysis()
    {
        Defaults.DefaultColumns = DiagramColumnDisplayEnum.None;
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        var (all, none) = (workspace.Options.AvailableColumnDisplays[0], workspace.Options.AvailableColumnDisplays[^1]);
        Assert.Equal((none, true, false), (workspace.Options.ColumnDisplay, none.IsSelected, all.IsSelected));

        workspace.Options.ColumnDisplay = none;
        Assert.Equal([DiagramColumnDisplayEnum.None], Contents.RequestedColumns);

        Diagrams.Error = "Too large.";
        workspace.Options.ColumnDisplay = all;
        Assert.Equal((none, true, false), (workspace.Options.ColumnDisplay, none.IsSelected, all.IsSelected));
        Assert.Single(Errors);

        Diagrams.Error = null;
        workspace.Options.ColumnDisplay = all;
        workspace.Options.ColumnDisplay = none;
        Structure.SetResult(Structures.Saved);
        await workspace.GetStructureAsync();
        Assert.Equal((none, DiagramColumnDisplayEnum.None), (workspace.Options.ColumnDisplay, Contents.RequestedColumns[^1]));
    }

    [Fact]
    public async Task UsedColumnsNeedAViewAProcedureOrAFunction()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var used = workspace.Options.AvailableColumnDisplays.Single(item => item.Display == DiagramColumnDisplayEnum.KeysAndUsedColumns);
        workspace.Options.ColumnDisplay = used;
        Assert.Equal((false, DiagramColumnDisplayEnum.All), (used.IsAvailable, workspace.Options.ColumnDisplay.Display));

        // An analysis of an older version did not search the columns.
        var totals = workspace.Selection.Views.Items.Single(item => item.Name == "Totals");
        workspace.Selection.ShowTables(totals);
        workspace.Options.ColumnDisplay = used;
        Assert.Equal((true, used, DiagramColumnDisplayEnum.KeysAndUsedColumns), (used.IsAvailable, workspace.Options.ColumnDisplay, Contents.RequestedColumns[^1]));
        Assert.Contains("Select Structure", workspace.Diagram.ColumnsNotice);

        // Without source, only the keys stay. The choice comes back with the next source.
        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);
        Assert.Equal((DiagramColumnDisplayEnum.Keys, false, ""), (workspace.Options.ColumnDisplay.Display, used.IsAvailable, workspace.Diagram.ColumnsNotice));
        workspace.Selection.ShowTables(totals);
        Assert.Equal((used, true), (workspace.Options.ColumnDisplay, used.IsSelected));

        // The new analysis knows the columns of one table.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var (tables, views) = (Structures.Saved.Tables, Structures.Saved.Views);
        views[0].Dependencies!.ColumnUsages.Add(tables[0], []);
        views[1].Dependencies!.ColumnUsages.Add(tables[3], null);
        Structure.SetResult(Structures.Saved);
        await workspace.GetStructureAsync();
        Assert.Equal("1 table shows all its columns, because the used ones are not all known.", workspace.Diagram.ColumnsNotice);
        views[1].Dependencies!.ColumnUsages[tables[3]] = [];
        Assert.Equal((used, ""), (workspace.Options.ColumnDisplay, workspace.Diagram.ColumnsNotice));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task LookOfTheDiagramsReturnsAtTheNextOpening()
    {
        var sales = Models.Add(1, "Sales");
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using (var workspace = await OpenAsync(1, true))
        {
            Assert.Empty(Models.Settings);
            workspace.Options.Layout = DiagramLayoutEnum.Vertical;
            workspace.Options.ShowTypes = false;
            workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[1];

            // A choice that cannot be drawn is not kept.
            Diagrams.Error = "Too large.";
            workspace.Options.Layout = DiagramLayoutEnum.Horizontal;
            Diagrams.Error = null;
        }

        using var reopened = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, false, DiagramColumnDisplayEnum.Keys), (reopened.Options.Layout, reopened.Options.ShowTypes, reopened.Options.ColumnDisplay.Display));
        Assert.Equal((DiagramLayoutEnum.Vertical, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
        Assert.Single(Models.Settings);
    }
}
