using DezignBaillies.Application;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseDocumentationServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private DatabaseDocumentationService Service { get; set; } = new(new ObjectDependencyService());

    [Fact]
    public void DocumentationContainsWhatTheStructureImplies()
    {
        var customer = Factory.CreateTable("dbo", "Customer", [CreateColumn("Id"), CreateColumn("Email"), CreateColumn("Code"), CreateColumn("Phone")], null, []);
        customer.ForeignKeys.Add(Factory.CreateForeignKey("FK_Self", customer, [(customer.Columns[0], customer.Columns[0])]));
        var order = Factory.CreateTable("dbo", "Order", [CreateColumn("CustomerId")], null, []);
        order.ForeignKeys.Add(Factory.CreateForeignKey("FK_Customer", customer, [(order.Columns[0], customer.Columns[0])]));

        // Neither a filtered index nor an index with two columns makes a column unique.
        customer.Indexes.Add(Factory.CreateIndex("IX_Email", true, [Factory.CreateIndexColumn(customer.Columns[1], null, false)]));
        customer.Indexes.Add(Factory.CreateIndex("IX_Two", true, [Factory.CreateIndexColumn(customer.Columns[0], null, false), Factory.CreateIndexColumn(customer.Columns[3], null, false)]));
        customer.Indexes.Add(Factory.CreateIndex("IX_Phone", true, [Factory.CreateIndexColumn(customer.Columns[3], null, false)]));
        customer.Indexes[2].IsFiltered = true;
        customer.UniqueConstraints.Add(Factory.CreateUniqueConstraint("UQ_Code", [customer.Columns[2]]));

        var (known, unknown) = (Factory.CreateView("dbo", "Known", [], null), Factory.CreateView("dbo", "Unknown", [], null));
        known.Dependencies = Factory.CreateDependencies([customer], [], [], []);
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", [customer, order], [known, unknown], [], [])]);
        var date = new DateTimeOffset(2026, 3, 9, 22, 5, 0, TimeSpan.Zero);

        var documentation = Service.Create(Factory.CreateDatabase(1, "Shop", null, null, date), "SQLite", structure);
        Assert.Equal(("Shop", "SQLite", date), (documentation.DatabaseName, documentation.DatabaseType, documentation.AnalyzedAt));
        Assert.Same(structure, documentation.Structure);
        Assert.Equal([(customer, customer.ForeignKeys[0]), (order, order.ForeignKeys[0])], documentation.References[customer]);
        Assert.Empty(documentation.References[order]);
        Assert.Same(known, Assert.Single(documentation.Users[customer]).Source);
        Assert.Empty(documentation.Users[order]);
        Assert.Equal(["Code", "Email"], documentation.UniqueColumns.Select(column => column.Name).Order());
        Assert.Equal([unknown], documentation.ObjectsWithUnknownTables);
    }

    [Fact]
    public void SpecificObjectsCountAmongTheSchemas()
    {
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "a", [Factory.CreateTable("a", "Item", [], null, [])], [], [], [])]);
        bool HasSeveralSchemas() => Service.Create(Factory.CreateDatabase(1, "Shop", null, null, null), null, structure).HasSeveralSchemas;
        void AddSequence(string schemaName) => structure.SpecificKinds.Add(Factory.CreateSpecificKind("Sequence", "Sequences",
            Factory.CreateStructureReading(ReadingStateEnum.Complete, null), [Factory.CreateSpecificObject(schemaName, "Numbers", [], null)]));

        AddSequence("");
        Assert.False(HasSeveralSchemas());
        AddSequence("b");
        Assert.True(HasSeveralSchemas());
    }

    private IColumn CreateColumn(string name) => Factory.CreateColumn(name, "int", false);
}
