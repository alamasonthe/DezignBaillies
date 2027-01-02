using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ComparisonAdapterTests
{
    private EntityFactory Factory { get; set; } = new();

    #region Properties

    [Fact]
    public void EachPropertyIsWrittenInWords()
    {
        var (id, name) = (Factory.CreateColumn("Id", "int", false), Factory.CreateColumn("Name", "text", true));
        (id.IsAutoIncrement, name.ColumnDefault, name.GenerationExpression) = (true, "(0)", "[Id]*2");
        var table = Factory.CreateTable("dbo", "Orders", [id, name], null, []);
        var key = Factory.CreateForeignKey("FK", table, [(name, id)]);
        (key.DeleteRule, key.UpdateRule) = (ReferentialActionEnum.SetNull, ReferentialActionEnum.NoAction);
        var index = Factory.CreateIndex("IX", true, [Factory.CreateIndexColumn(id, null, true), Factory.CreateIndexColumn(null, "lower(x)", false)]);
        var check = Factory.CreateCheckConstraint("CK", "[Id]>0");
        var replacement = Factory.CreateSpecificDatabaseObjectProperty("Generated name", "Yes");
        replacement.ReplacesName = true;
        check.SpecificDatabaseObjectProperties.Add(replacement);
        var trigger = Factory.CreateTrigger("TR", TriggerActionTimingEnum.InsteadOf, [TriggerEventEnum.Update, TriggerEventEnum.Insert], null);
        var parameter = Factory.CreateRoutineParameter("@Id", "int", RoutineParameterModeEnum.InputOutput);
        var procedure = Factory.CreateProcedure("dbo", "Add", [parameter], "SELECT 1");
        var view = Factory.CreateView("dbo", "List", [id, name], null);

        Assert.Equal(
            [
                "Type: int", "Accepts NULL: Yes", "Default value: (0)", "Auto-increment: Yes", "Computed: No", "Calculation: [Id]*2", "Column order: Id, Name",
                "Columns: Name", "Referenced columns: dbo.Orders (Id)", "ON DELETE: Set NULL", "ON UPDATE: No action",
                "Columns: Id descending, lower(x)", "Unique: Yes", "Condition: None", "Name: Chosen by the database", "Condition: [Id]>0",
                "Moment: Instead of insert, update", "Enabled: Yes", "Parameter @Id: int, input and output, position 1", "Columns: 2", "Column Name: text, accepts NULL", "Detail: 1"
            ],
            [
                Write(id, ComparedPropertyEnum.DataType), Write(name, ComparedPropertyEnum.IsNullable), Write(name, ComparedPropertyEnum.ColumnDefault),
                Write(id, ComparedPropertyEnum.IsAutoIncrement), Write(id, ComparedPropertyEnum.IsGenerated), Write(name, ComparedPropertyEnum.GenerationExpression), Write(table, ComparedPropertyEnum.ColumnOrder),
                Write(key, ComparedPropertyEnum.Columns), Write(key, ComparedPropertyEnum.ReferencedColumns), Write(key, ComparedPropertyEnum.DeleteRule), Write(key, ComparedPropertyEnum.UpdateRule),
                Write(index, ComparedPropertyEnum.Columns), Write(index, ComparedPropertyEnum.IsUnique), Write(index, ComparedPropertyEnum.FilterCondition),
                Write(check, ComparedPropertyEnum.Name), Write(check, ComparedPropertyEnum.CheckClause), Write(trigger, ComparedPropertyEnum.Events), Write(trigger, ComparedPropertyEnum.IsEnabled),
                Write(procedure, ComparedPropertyEnum.Parameter, parameter), Write(view, ComparedPropertyEnum.Columns), Write(view, ComparedPropertyEnum.ViewColumn, name),
                Write(table, ComparedPropertyEnum.SpecificDatabaseObjectProperty, Factory.CreateSpecificDatabaseObjectProperty("Detail", "1"))
            ]);
    }

    private static string Write(object source, ComparedPropertyEnum property, object? item = null)
    {
        var difference = new DatabaseObjectDifference
        {
            State = DifferenceEnum.Different,
            ReferenceObject = source,
            ComparedObject = source,
            Properties = [new PropertyDifference { Property = property, ReferenceItem = item, ComparedItem = item, State = PropertyStateEnum.Same }]
        };
        var line = Assert.Single(PropertyDifferenceAdapter.CreateDtos(difference, "Dev", "Prod"));
        Assert.Equal((line.ReferenceText, false), (line.ComparedText, line.IsDifferent));
        return $"{line.Name}: {line.ReferenceText}";
    }

    [Fact]
    public void ContentOfAMissingTableIsWrittenInWords()
    {
        var table = Factory.CreateTable("dbo", "Orders", [Factory.CreateColumn("Id", "int", false)], null, []);
        table.PrimaryKey = Factory.CreatePrimaryKey(null, [table.Columns[0]]);
        var trigger = Factory.CreateTrigger("TR", TriggerActionTimingEnum.After, [], null);
        trigger.SpecificDatabaseObjectProperties.Add(Factory.CreateSpecificDatabaseObjectProperty("Other event", "START"));
        DatabaseObjectDifference CreatePart(DatabaseObjectTypeEnum type, string name, object part) => new() { DatabaseObjectType = type, Name = name, State = DifferenceEnum.OnlyInCompared, ComparedObject = part };
        var difference = new DatabaseObjectDifference
        {
            DatabaseObjectType = DatabaseObjectTypeEnum.Table,
            Name = "Orders",
            State = DifferenceEnum.OnlyInCompared,
            ComparedObject = table,
            Parts =
            [
                CreatePart(DatabaseObjectTypeEnum.Column, "Id", table.Columns[0]), CreatePart(DatabaseObjectTypeEnum.PrimaryKey, "", table.PrimaryKey),
                CreatePart(DatabaseObjectTypeEnum.UniqueConstraint, "", Factory.CreateUniqueConstraint(null, [table.Columns[0]])), CreatePart(DatabaseObjectTypeEnum.Trigger, "TR", trigger)
            ]
        };

        Assert.Equal([("Column Id", "", "int, required", false), ("Primary key", "", "Id", false), ("Unique constraint (Id)", "", "Id", false), ("Trigger TR", "", "After, Other event: START", false)],
            PropertyDifferenceAdapter.CreateDtos(difference, "Dev", "Prod").Select(line => (line.Name, line.ReferenceText, line.ComparedText, line.IsDifferent)));
    }

    #endregion

    #region Summary

    [Fact]
    public void SummaryTellsWhatThePartIsAndWhatChanges()
    {
        static PropertyDifference Property(ComparedPropertyEnum property, bool isDifferent = false) => new() { Property = property, State = isDifferent ? PropertyStateEnum.Different : PropertyStateEnum.Same };
        static (string, string) Summarize(object? reference, object? compared, params IPropertyDifference[] properties)
        {
            var difference = new DatabaseObjectDifference { State = compared is null ? DifferenceEnum.OnlyInReference : DifferenceEnum.Different, ReferenceObject = reference, ComparedObject = compared, Properties = properties };
            return (PropertyDifferenceAdapter.GetSummary(difference, true), PropertyDifferenceAdapter.GetSummary(difference, false));
        }

        Assert.Equal(("nvarchar(200), required", "nvarchar(200), accepts NULL"), Summarize(Factory.CreateColumn("Email", "nvarchar(200)", false), Factory.CreateColumn("Email", "nvarchar(200)", true),
            Property(ComparedPropertyEnum.DataType), Property(ComparedPropertyEnum.IsNullable, true), Property(ComparedPropertyEnum.IsGenerated)));

        var column = Factory.CreateColumn("Number", "int", false);
        column.ColumnDefault = "0";
        Assert.Equal(("int, required, Default value: 0", "None"), Summarize(column, null,
            Property(ComparedPropertyEnum.DataType), Property(ComparedPropertyEnum.IsNullable), Property(ComparedPropertyEnum.ColumnDefault), Property(ComparedPropertyEnum.IsGenerated)));

        IIndex CreateIndex(bool isUnique) => Factory.CreateIndex("IX", isUnique, [Factory.CreateIndexColumn(column, null, false)]);
        Assert.Equal(("Number, unique", "Number, not unique"), Summarize(CreateIndex(true), CreateIndex(false), Property(ComparedPropertyEnum.Columns), Property(ComparedPropertyEnum.IsUnique, true)));
    }

    #endregion

    #region Obstacles

    [Theory]
    [InlineData(ObstacleEnum.PartialReading, "the analysis may have missed it there. No right.")]
    [InlineData(ObstacleEnum.OutdatedAnalysis, "Analyze the database again.")]
    [InlineData(ObstacleEnum.UnknownIdentity, "it cannot be recognized in the other database.")]
    [InlineData(ObstacleEnum.UnreadableContent, "At least one database does not give all its content.")]
    public void EachObstacleIsExplained(ObstacleEnum obstacle, string end) =>
        Assert.EndsWith(end, DifferenceAdapter.GetObstacleText(new DatabaseObjectDifference { Obstacle = obstacle, ReadingReason = "No right." }));

    [Fact]
    public void EachUnreadPartHasItsName()
    {
        var reading = Factory.CreateStructureReading(ReadingStateEnum.Complete, null);
        IUnreadPart CreatePart(StructureKindEnum part, string? type = null, string? pluralName = null) => new UnreadPart
        {
            Part = part,
            SpecificDatabaseObjectType = type,
            SpecificDatabaseObjectTypePluralName = pluralName,
            Reference = reading,
            Compared = reading,
            IsComparedOutdated = true
        };

        Assert.Equal(("Computed columns", "Views", "Aliases"), (UnreadPartAdapter.GetName(CreatePart(StructureKindEnum.ComputedColumns)), UnreadPartAdapter.GetName(CreatePart(StructureKindEnum.Views)),
            UnreadPartAdapter.GetName(CreatePart(StructureKindEnum.SpecificDatabaseObjects, "Alias", "Aliases"))));
    }

    #endregion
}
