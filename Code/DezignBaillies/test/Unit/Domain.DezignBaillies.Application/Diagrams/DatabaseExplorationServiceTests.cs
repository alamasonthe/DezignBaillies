using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseExplorationServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private InvoiceSample Sample { get; set; } = new();
    private IDictionary<string, ITable> Tables => Sample.Tables;
    private IDatabaseStructure Structure => Sample.Structure;

    [Fact]
    public void TableAddsItsNeighborsThenRemovesThem()
    {
        var start = CreateService().Start(Tables["Country"]);
        Assert.Equal("Customer Country", GetNames(start));

        var expanded = Toggle(start, "Customer");
        Assert.Equal("Invoice Customer Country", GetNames(expanded));
        Assert.Equal("Customer Country", GetNames(start));
        Assert.Equal("Customer Country", GetNames(Toggle(expanded, "Customer")));

        // The start table folds too, with everything that it brought.
        Assert.Equal("Country", GetNames(Toggle(expanded, "Country")));
        Assert.Equal("Customer Country", GetNames(Toggle(Toggle(expanded, "Country"), "Country")));
    }

    [Fact]
    public void FoldedTableKeepsTheTablesBroughtByAnother()
    {
        // Customer and InvoiceLine are both neighbors of Invoice.
        var exploration = Toggle(CreateService().Start(Tables["Invoice"]), "InvoiceLine");
        Assert.Equal("InvoiceLine Invoice Customer Product", GetNames(exploration));

        // InvoiceLine disappears with its own neighbors, even though it also brings Invoice.
        exploration = Toggle(exploration, "Invoice");
        Assert.Equal("Invoice", GetNames(exploration));
        Assert.Empty(exploration.ExpandedTables);

        // Invoice still brings Customer, so folding Customer only removes Country.
        exploration = Toggle(CreateService().Start(Tables["Invoice"]), "Customer");
        Assert.Equal("InvoiceLine Invoice Customer Country", GetNames(exploration));
        Assert.Equal("InvoiceLine Invoice Customer", GetNames(Toggle(exploration, "Customer")));
    }

    [Fact]
    public void OnlyTablesWithAnEffectAreExplorable()
    {
        var exploration = CreateService().Start(Tables["Invoice"]);
        Assert.Equal("Customer Invoice InvoiceLine", GetExplorableNames(exploration));

        // Country is hidden. A table without other neighbor has nothing to add or to fold.
        Assert.Null(CreateService().Toggle(Structure, exploration, Tables["Country"]));
        Assert.Contains("Customer", GetExplorableNames(Toggle(exploration, "Customer")));
        Assert.All(new[] { "Employee", "Log" }, name => Assert.Equal("", GetExplorableNames(CreateService().Start(Tables[name]))));
        Assert.Equal("Customer", GetExplorableNames(CreateService().Start([Tables["Country"], Tables["Customer"]])));
    }

    [Fact]
    public void ExplorationContinuesAfterAnAnalysisWithoutTheMissingTables()
    {
        var exploration = Toggle(Toggle(CreateService().Start(Tables["Country"]), "Customer"), "Invoice");
        Assert.Equal("InvoiceLine Invoice Customer Country", GetNames(exploration));

        // The new analysis creates other objects, and Invoice no longer exists.
        var country = Factory.CreateTable("dbo", "Country", [], null, []);
        var customer = Factory.CreateTable("dbo", "Customer", [], null, [Factory.CreateForeignKey("key", country, [])]);
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [country, customer], [], [], [])]);
        var renewed = CreateService().Renew(structure, exploration);

        Assert.NotNull(renewed);
        Assert.Same(country, Assert.Single(renewed.StartTables));
        Assert.Equal([country, customer], renewed.ExpandedTables);
        Assert.Null(CreateService().Renew(Factory.CreateDatabaseStructure([]), exploration));
    }

    [Fact]
    public void ChosenTablesAreShownWithoutTheirNeighborsThenExplored()
    {
        var exploration = CreateService().Start([Tables["Invoice"], Tables["Customer"], Tables["Log"]]);
        Assert.Equal("Invoice Customer Log", GetNames(exploration));

        exploration = Toggle(exploration, "Customer");
        Assert.Equal("Invoice Customer Country Log", GetNames(exploration));
        Assert.Equal("Invoice Customer Log", GetNames(Toggle(exploration, "Customer")));

        // The other tables stay when one of them no longer exists.
        var log = Factory.CreateTable("dbo", "Log", [], null, []);
        var renewed = CreateService().Renew(Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [log], [], [], [])]), exploration);
        Assert.Same(log, Assert.Single(renewed!.StartTables));
    }

    [Fact]
    public void KeptTablesStayInAdditionToTheExploredOnes()
    {
        var service = CreateService();
        IList<ITable> start = [Tables["Log"]];
        var exploration = service.ChangeTables(Structure, service.Start(start), start, [Tables["Customer"], Tables["Invoice"]])!;

        // The neighbors of a kept table appear only after a click.
        var before = GetNames(exploration);
        Assert.Equal(["Customer", "Invoice", "Log"], before.Split(' ').Order());
        exploration = Toggle(exploration, "Customer");
        Assert.Contains("Country", GetNames(exploration));
        Assert.Equal(2, exploration.KeptTables.Count);

        // A removed table stays when the exploration still brings it. Otherwise, what it added leaves with it.
        Assert.Contains("Invoice", GetNames(service.ChangeTables(Structure, exploration, start, [Tables["Customer"]])!));
        exploration = service.ChangeTables(Structure, exploration, start, [Tables["Invoice"]])!;
        Assert.Equal(["Invoice", "Log"], GetNames(exploration).Split(' ').Order());
        Assert.Empty(exploration.ExpandedTables);

        // The kept tables are enough, even after an analysis.
        exploration = service.ChangeTables(Structure, exploration, [], [Tables["Invoice"]])!;
        Assert.Equal("Invoice", GetNames(service.Renew(Structure, exploration)!));
        Assert.Null(service.ChangeTables(Structure, exploration, [], []));
        Assert.Null(service.Renew(Factory.CreateDatabaseStructure([]), exploration));
    }

    private IExploration Toggle(IExploration exploration, string table)
    {
        var result = CreateService().Toggle(Structure, exploration, Tables[table]);
        Assert.NotNull(result);
        return result;
    }

    // In the order of the structure.
    private string GetNames(IExploration exploration)
    {
        var visible = CreateService().FindVisibleTables(Structure, exploration);
        return string.Join(' ', Tables.Values.Where(visible.Contains).Select(table => table.Name));
    }

    private string GetExplorableNames(IExploration exploration) =>
        string.Join(' ', CreateService().FindExplorableTables(Structure, exploration).Select(table => table.Name).Order());

    private static DatabaseExplorationService CreateService() => new();
}
