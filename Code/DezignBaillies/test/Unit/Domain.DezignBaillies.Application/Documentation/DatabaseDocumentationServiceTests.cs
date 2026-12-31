using DezignBaillies.Application;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseDocumentationServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private DatabaseDocumentationService Service { get; set; } = new(new ObjectDependencyService(), TimeProvider.System);

    [Fact]
    public void RulesOfTheFieldsAreWrittenInWords()
    {
        IColumn CreateColumn(string name, bool isNullable = false, string? value = null)
        {
            var column = Factory.CreateColumn(name, "int", isNullable);
            column.DefaultExpression = value;
            return column;
        }
        var customer = Factory.CreateTable("dbo", "Customer", [CreateColumn("Id")], null, []);
        IList<IColumn> columns = [CreateColumn("Id"), CreateColumn("CustomerId"), CreateColumn("ReferrerId", true), CreateColumn("Price", true, "((0))"), CreateColumn("State", false, "('a)' + (1))"),
            CreateColumn("Total"), CreateColumn("Code"), CreateColumn("Line")];
        columns[0].IsAutoIncrement = true;
        columns[5].IsComputed = true;
        columns[5].ComputedExpression = "([Price])\r\n * (2)";
        var order = Factory.CreateTable("dbo", "Order", columns, Factory.CreatePrimaryKey("PK", [columns[0], columns[7]]),
            [Factory.CreateForeignKey("FK1", customer, [(columns[1], customer.Columns[0])]), Factory.CreateForeignKey("FK2", customer, [(columns[2], customer.Columns[0])])]);
        order.Indexes.Add(Factory.CreateIndex("IX_Code", true, [Factory.CreateIndexColumn(columns[6], null, false)]));
        order.Indexes.Add(Factory.CreateIndex("IX_Two", true, [Factory.CreateIndexColumn(columns[1], null, false), Factory.CreateIndexColumn(columns[3], null, true)]));
        order.CheckConstraints.Add(Factory.CreateCheckConstraint(null, "([Price]>=(0))"));
        order.Triggers.Add(Factory.CreateTrigger("TR", TriggerTimingEnum.After, [TriggerEventEnum.Insert, TriggerEventEnum.Update], null));

        var documentation = Create([customer, order]);
        var sheet = documentation.Chapters[0].Sheets[1];
        Assert.Equal(["Primary key, automatic number", "Link, required", "Link, optional", "Optional, default 0", "Required, default 'a)' + (1)",
            "Computed: ([Price]) * (2)", "Required, unique", "Primary key"], sheet.Fields.Select(field => field.Rules));
        Assert.Equal("8 fields", sheet.FieldCountText);
        Assert.Equal("Depends on: Customer by CustomerId and by ReferrerId", GetLinks(sheet));
        Assert.Equal("Tables that need it: Order by CustomerId and by ReferrerId", GetLinks(documentation.Chapters[0].Sheets[0]));
        Assert.Equal("2 indexes, 1 check, 1 trigger", sheet.TechnicalDetailsText);
        Assert.Equal(["Index IX_Code unique, on Code", "Index IX_Two unique, on CustomerId, Price descending", "Check  [Price]>=(0)", "Trigger TR after insert or update"],
            sheet.TechnicalDetails.Select(detail => $"{detail.Kind} {detail.Name} {detail.Explanation}"));
    }

    [Fact]
    public void ObjectsAreLinkedEvenWhenTheyReferenceEachOther()
    {
        var (first, second) = (Factory.CreateTable("a", "Item", [Factory.CreateColumn("ItemId", "int", true)], null, []), Factory.CreateTable("b", "Item", [Factory.CreateColumn("ItemId", "int", true)], null, []));
        first.ForeignKeys.Add(Factory.CreateForeignKey("FK1", second, [(first.Columns[0], second.Columns[0])]));
        second.ForeignKeys.Add(Factory.CreateForeignKey("FK2", first, [(second.Columns[0], first.Columns[0])]));
        second.ForeignKeys.Add(Factory.CreateForeignKey("FK3", second, [(second.Columns[0], second.Columns[0])]));
        var (inner, outer) = (Factory.CreateView("a", "Inner", [], "SELECT 1"), Factory.CreateView("a", "Outer", [], null));
        inner.Dependencies = Factory.CreateDependencies([first], [outer], [], []);
        outer.Dependencies = Factory.CreateDependencies([], [inner], [], []);
        var function = Factory.CreateFunction("b", "Unknown", "SELECT 2");
        var documentation = Service.Create(Factory.CreateDatabase(1, "Shop", null, null, null), "SQLite", Factory.CreateDatabaseStructure([
            Factory.CreateSchema(null, "a", [first], [inner, outer], [], []), Factory.CreateSchema(null, "b", [second], [], [], [function])]));

        Assert.Equal(("SQLite, 2 tables, 2 views, 1 function", null), (documentation.Summary, documentation.AnalysisText));
        Assert.Equal(["Tables", "Views", "Functions"], documentation.Chapters.Select(chapter => chapter.Title));
        Assert.Equal(["a.Item", "b.Item"], documentation.Chapters[0].Sheets.Select(sheet => sheet.Name));
        Assert.Equal("Depends on: b.Item by ItemId; Tables that need it: b.Item by ItemId; Used in SQL by: a.Inner view, a.Outer view, through a.Inner",
            GetLinks(documentation.Chapters[0].Sheets[0]));
        Assert.Equal("Uses: a.Item table, a.Outer view", GetLinks(documentation.Chapters[1].Sheets[0]));
        Assert.Same(documentation.Chapters[1].Sheets[1], documentation.Chapters[1].Sheets[0].LinkLists[0].Links[1].Target);
        Assert.Equal(["The SQL text of this view cannot be read."], documentation.Chapters[1].Sheets[1].Notices);

        // What the analysis does not know is said, not guessed.
        Assert.Equal(["The analysis does not read the parameters of the functions.", "What this function uses is not known. Analyze the database again to read it."],
            documentation.Chapters[2].Sheets[0].Notices);
        Assert.Equal(["The objects that only this type of database has were not read. Analyze the database again to see them.",
            "The tables used by 1 object are not known, so some uses may be missing."], documentation.Notices);
    }

    [Fact]
    public void ObjectsOfTheTypeOfDatabaseComeAfterTheOtherOnes()
    {
        var (orders, invoices) = (Factory.CreateTable("dbo", "Orders", [], null, []), Factory.CreateTable("dbo", "Invoices", [], null, []));
        var hidden = Factory.CreateSpecificProperty("Condition", null);
        hidden.IsReadable = false;
        ISpecificObject CreatePolicy(ITable table)
        {
            var policy = Factory.CreateSpecificObject("", "own_rows", [hidden], null);
            policy.Table = table;
            return policy;
        }
        var trigger = Factory.CreateSpecificObject("", "Audit", [], null);
        trigger.IsDefinitionReadable = false;
        ISpecificKind CreateKind(string name, string pluralName, string? reason, params IList<ISpecificObject> objects) => Factory.CreateSpecificKind(name, pluralName,
            Factory.CreateStructureReading(reason is null ? ReadingStateEnum.Complete : ReadingStateEnum.Partial, reason), objects);
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", [orders, invoices], [], [], [])]);
        structure.Readings[StructureKindEnum.SpecificObjects] = Factory.CreateStructureReading(ReadingStateEnum.Complete, null);
        structure.SpecificKinds = [
            CreateKind("Sequence", "Sequences", "No right.", Factory.CreateSpecificObject("dbo", "Numbers", [Factory.CreateSpecificProperty("Start", "1")], null)),
            CreateKind("Synonym", "Synonyms", "No right."),
            CreateKind("Rule", "Rules", null),
            CreateKind("Type", "Types", null, Factory.CreateSpecificObject("dbo", "Numbers", [], null)),
            CreateKind("Row security policy", "Row security policies", null, CreatePolicy(orders), CreatePolicy(invoices)),
            CreateKind("Database trigger", "Database triggers", null, trigger),
            Factory.CreateSpecificKind("Extension", "Extensions", Factory.CreateStructureReading(ReadingStateEnum.NotRead, "Too old."), [])];

        var documentation = Service.Create(Factory.CreateDatabase(1, "Shop", null, null, null), null, structure);
        Assert.Equal(["Tables", "Sequences", "Types", "Row security policies", "Database triggers"], documentation.Chapters.Select(chapter => chapter.Title));
        Assert.Equal("2 tables, 1 sequence, 1 type, 2 row security policies, 1 database trigger", documentation.Summary);
        Assert.Equal(["The analysis could not read everything about these objects: sequences, synonyms. No right.", "These objects were not read: extensions. Too old."], documentation.Notices);
        Assert.Equal("None in this database: rules", documentation.AbsentKindsText);

        var sequence = Assert.Single(documentation.Chapters[1].Sheets);
        Assert.Equal(("Numbers", "sequence", "Start", "1"), (sequence.Name, sequence.Kind, sequence.Properties[0].Name, sequence.Properties[0].Value));
        var policies = documentation.Chapters[3].Sheets;
        Assert.Equal(["own_rows on Invoices", "own_rows on Orders"], policies.Select(sheet => sheet.Name));
        Assert.Equal("Belongs to: Orders table", GetLinks(policies[1]));
        Assert.Equal("not given by the database", policies[1].Properties[0].Value);
        Assert.Equal("Row security policies: own_rows on Orders ", GetLinks(documentation.Chapters[0].Sheets[1]));
        Assert.Equal(["The SQL text of this database trigger cannot be read."], documentation.Chapters[4].Sheets[0].Notices);
    }

    [Fact]
    public void DetailsOfTheTypeOfDatabaseAreWithTheTechnicalDetails()
    {
        var table = Factory.CreateTable("dbo", "Orders", [Factory.CreateColumn("Id", "int", false), Factory.CreateColumn("ParentId", "int", true)], null, []);
        table.PrimaryKey = Factory.CreatePrimaryKey("PK", [table.Columns[0]]);
        table.ForeignKeys.Add(Factory.CreateForeignKey("FK", table, [(table.Columns[1], table.Columns[0])]));
        table.Indexes.Add(Factory.CreateIndex("IX", false, [Factory.CreateIndexColumn(table.Columns[1], null, false)]));
        foreach (var (owner, name) in new (ISpecificDetails, string)[] { (table, "Row security"), (table.PrimaryKey, "Index kind"), (table.ForeignKeys[0], "Enabled"), (table.Indexes[0], "Included fields"), (table.Columns[0], "Collation") })
            owner.SpecificProperties.Add(Factory.CreateSpecificProperty(name, "Value"));

        var sheet = Create([table]).Chapters[0].Sheets[0];
        Assert.Equal("1 table detail, 1 primary key, 1 foreign key, 1 index, 1 field detail", sheet.TechnicalDetailsText);
        Assert.Equal(["Row security Value", "PK index kind: Value", "FK to Orders; enabled: Value", "IX on ParentId; included fields: Value", "Id collation: Value"],
            sheet.TechnicalDetails.Select(detail => $"{detail.Name} {detail.Explanation}"));
    }

    [Fact]
    public void EmptyDatabaseHasNoChapter()
    {
        var documentation = Create([]);
        Assert.Empty(documentation.Chapters);
        Assert.Equal("no object", documentation.Summary);
    }

    private IDatabaseDocumentation Create(IList<ITable> tables) =>
        Service.Create(Factory.CreateDatabase(1, "Shop", null, null, null), null, Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", tables, [], [], [])]));

    private static string GetLinks(IObjectSheet sheet) => string.Join("; ", sheet.LinkLists.Select(list =>
        $"{list.Title}: {string.Join(", ", list.Links.Select(link => $"{link.Target.Name} {link.Explanation}"))}"));
}
