using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using SqlServer;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class DetailsTests(TemporaryServer server)
{
    private DatabaseAnalysis Analysis { get; set; } = new(new EntityFactory(), new TestLogger());

    [Fact]
    public async Task DetailsOfTablesAndViewsAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Actions
              A: default ((1))
              foreign FK_A SetDefault NoAction
              foreign FK_B NoAction SetNull
            Children; key generated
              ParentId: default ((1)+(1))
              Quantity: default ((5))
              Bound: default CREATE DEFAULT dbo.Zero AS 0
              Twice: computed ([Quantity]*(2))
              foreign generated Cascade NoAction
              foreign FK_Other NoAction NoAction
              unique generated (Label)
              check generated ([Quantity]<(100) OR [Label] IS NULL)
              check CK_Quantity ([Quantity]>(0))
              index IX_Columns ()
              index IX_Computed (Twice)
              index IX_Filtered unique (Quantity desc, Label) where ([Quantity]>(1))
              trigger TR_Both After Insert+Delete
              trigger TR_Off After Update off
            history of dbo.Prices
              index ix_history of dbo.Prices (Ended, Started)
            OldRates
              index ix_OldRates (Ended, Started)
            Parents; key PK_Parents
              Id: auto default none
              unique UQ_Parents (Size, Code)
              trigger TR_Hidden After Insert unknown
            Prices; key PK_Prices
            Properties; key PK_Properties
              Id: auto default none
              Twice: computed ([OtherId]*(2))
              foreign FK_Disabled NoAction NoAction
              foreign FK_Untrusted NoAction NoAction
              unique UQ_Name (Name)
              check CK_Disabled ([OtherId]>(0))
            Rates; key PK_Rates
            view Totals
              index IX_Totals unique (ParentId)
              trigger TR_View InsteadOf Update
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("CREATE TRIGGER dbo.TR_Both ON dbo.Children AFTER INSERT, DELETE AS SELECT 1",
            structure.Schemas[0].Tables.Single(table => table.Name == "Children").Triggers[0].Definition);
        Assert.Equal([(StructureKindEnum.Triggers, ReadingStateEnum.Partial, "SQL Server does not give the text of some of them (1).")],
            structure.Readings.Where(item => item.Value.State != ReadingStateEnum.Complete).Select(item => (item.Key, item.Value.State, item.Value.Reason)));
    }

    [Fact]
    public async Task ObjectsThatOnlySqlServerHasAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Sequences: dbo.Numbers | Data type=decimal(10,0) | Start=5 | Increment=2 | Minimum=1 | Maximum=99 | Starts again after the last number=Yes | Cache=10
            Sequences: dbo.Plain | Data type=int | Start=-2147483648 | Increment=1 | Minimum=-2147483648 | Maximum=2147483647 | Starts again after the last number=No | Cache=No
            Synonyms: dbo.Other | Target=[Shop].[sales].[Orders]
            Synonyms: dbo.Own | Target=[dbo].[Parents]
            Types: dbo.Code | Kind=Alias type | Base type=nvarchar(12) | Accepts NULL=No
            Types: dbo.Lines | Kind=Table type | Field Id=int, required, auto-increment, position 1 | Field Code=Code, required, position 2 | Field Price=decimal(9,2), accepts NULL, default ((0)), position 3 | Field Twice=decimal(11,2), accepts NULL, computed ([Price]*(2)), position 4 | Index IX_Price=Price descending | Primary key=Id | Unique constraint=Code | Check constraint=([Id]>(0)); ([Price]>=(0))
            Database triggers: .TR_Database | Enabled=Yes | Events=CREATE_SCHEMA | CREATE TRIGGER TR_Database ON DATABASE FOR CREATE_SCHEMA AS SELECT 5
            Database triggers: .TR_Tables | Enabled=No | Events=CREATE_VIEW; DDL_TABLE_EVENTS | unknown
            Partition functions: .Years | Data type=date | A limit belongs to=The next partition (RIGHT) | Limits=2025-01-01; 2026-01-01
            Partition schemes: .ByYear | Partition function=Years | Filegroups=PRIMARY; PRIMARY; PRIMARY
            """, string.Join("\n", structure.SpecificKinds.SelectMany(kind => kind.Objects, (kind, item) => $"{kind.PluralName}: {item.SchemaName}.{item.Name} | "
                + string.Join(" | ", item.Properties.Select(property => $"{property.Name}={property.Value}"))
                + (item.IsDefinitionReadable ? item.Definition is null ? "" : $" | {item.Definition}" : " | unknown"))), ignoreLineEndingDifferences: true);
        Assert.Equal([("Database trigger", "SQL Server does not give the text of some of them (1).")],
            structure.SpecificKinds.Where(kind => kind.Reading.State != ReadingStateEnum.Complete).Select(kind => (kind.Name, kind.Reading.Reason)));
    }

    [Fact]
    public async Task PropertiesThatOnlySqlServerHasAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Actions foreign FK_A: Enabled=Yes | All the rows were checked=Yes
            Actions foreign FK_B: Enabled=Yes | All the rows were checked=Yes
            Children key: Index kind=Clustered
            Children.Twice: Calculation is stored=Yes
            Children foreign generated: Enabled=Yes | All the rows were checked=Yes
            Children foreign FK_Other: Enabled=Yes | All the rows were checked=Yes
            Children unique generated: Index kind=Nonclustered
            Children check generated: Enabled=Yes | All the rows were checked=Yes
            Children check CK_Quantity: Enabled=Yes | All the rows were checked=Yes
            Children index IX_Columns: Index kind=Nonclustered columnstore | Enabled=Yes | Included fields=OtherId, Quantity
            Children index IX_Computed: Index kind=Nonclustered | Enabled=No
            Children index IX_Filtered: Index kind=Nonclustered | Enabled=Yes | Included fields=OtherId
            history of dbo.Prices index ix_history of dbo.Prices: Index kind=Clustered | Enabled=Yes
            OldRates index ix_OldRates: Index kind=Clustered | Enabled=Yes
            Parents key: Index kind=Clustered
            Parents.Id: Auto-increment start=1 | Auto-increment step=1
            Parents unique UQ_Parents: Index kind=Nonclustered
            Prices: Period fields=Started, Ended | History table=Chosen by the database
            Prices key: Index kind=Clustered
            Properties key: Index kind=Nonclustered
            Properties.Id: Auto-increment start=1000 | Auto-increment step=-5
            Properties.Name: Collation=Latin1_General_BIN
            Properties.Twice: Calculation is stored=No
            Properties foreign FK_Disabled: Enabled=No | All the rows were checked=No
            Properties foreign FK_Untrusted: Enabled=Yes | All the rows were checked=No
            Properties unique UQ_Name: Index kind=Clustered
            Properties check CK_Disabled: Enabled=No | All the rows were checked=No
            Rates: Period fields=Started, Ended | History table=dbo.OldRates
            Rates key: Index kind=Clustered
            IX_Totals: Index kind=Clustered | Enabled=Yes
            """, string.Join("\n", structure.Schemas.SelectMany(schema => schema.Tables).SelectMany(DescribeProperties)
                .Concat(structure.Schemas.SelectMany(schema => schema.Views).SelectMany(view => view.Indexes).Select(index => DescribeProperties(index.Name, index)))), ignoreLineEndingDifferences: true);
    }

    [Fact]
    public async Task WhatALimitedLoginCannotSeeIsReported()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings("Details").ToJson());

        var table = Assert.Single(structure.Schemas.SelectMany(schema => schema.Tables));
        Assert.All(table.CheckConstraints, constraint => Assert.Null(constraint.Expression));
        var readings = structure.Readings.Where(item => item.Key != StructureKindEnum.SpecificObjects).Select(item => item.Value)
            .Concat(structure.SpecificKinds.Select(kind => kind.Reading)).ToList();
        Assert.All(readings, reading => Assert.Equal(ReadingStateEnum.Partial, reading.State));
        Assert.All(readings, reading => Assert.Contains("VIEW DEFINITION", reading.Reason));
        Assert.Contains("(2)", structure.Readings[StructureKindEnum.CheckConstraints].Reason);
        Assert.Contains("the text of some of them", structure.Readings[StructureKindEnum.ColumnDefaults].Reason);
    }

    // SQL Server ends the names that it chooses with other characters each time.
    private static string GetName(string? name, bool? isGenerated) => isGenerated == true ? "generated" : $"{name}{(isGenerated is null ? "?" : "")}";

    private static IEnumerable<string> DescribeProperties(ITable table) => new[]
        {
            DescribeProperties("", table),
            table.PrimaryKey is null ? "" : DescribeProperties(" key", table.PrimaryKey)
        }
        .Concat(table.Columns.Select(item => DescribeProperties($".{item.Name}", item)))
        .Concat(table.ForeignKeys.Select(item => DescribeProperties($" foreign {GetName(item.Name, item.IsNameGenerated)}", item)))
        .Concat(table.UniqueConstraints.Select(item => DescribeProperties($" unique {GetName(item.Name, item.IsNameGenerated)}", item)))
        .Concat(table.CheckConstraints.Select(item => DescribeProperties($" check {GetName(item.Name, item.IsNameGenerated)}", item)))
        .Concat(table.Indexes.Select(item => DescribeProperties($" index {item.Name.Replace(table.Name, GetName(table))}", item)))
        .Where(text => text.Length > 0)
        .Select(text => GetName(table) + text);

    private static string DescribeProperties(string name, ISpecificDetails item) => item.SpecificProperties.Count == 0 ? ""
        : $"{name}: {string.Join(" | ", item.SpecificProperties.Select(property => $"{property.Name}={property.Value}"))}";

    // The name of a history table contains a number that changes each time.
    private static string GetName(ITable table) => table.CreatedFor is null ? table.Name : $"history of {table.CreatedFor}";

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            .. structure.Schemas.SelectMany(schema => schema.Tables).Select(table => string.Join("\n  ",
                [
                    $"{GetName(table)}{(table.PrimaryKey is null ? "" : $"; key {GetName(table.PrimaryKey.Name, table.PrimaryKey.IsNameGenerated)}")}",
                    .. table.Columns.Where(column => column.DefaultExpression is not null || column.IsComputed || column.IsAutoIncrement)
                        .Select(column => $"{column.Name}: {(column.IsAutoIncrement ? "auto " : "")}{(column.IsComputed ? $"computed {column.ComputedExpression}" : $"default {column.DefaultExpression ?? "none"}")}"),
                    .. table.ForeignKeys.Select(key => $"foreign {GetName(key.Name, key.IsNameGenerated)} {key.DeleteAction} {key.UpdateAction}"),
                    .. table.UniqueConstraints.Select(constraint => $"unique {GetName(constraint.Name, constraint.IsNameGenerated)} {GetNames(constraint.Columns)}"),
                    .. table.CheckConstraints.Select(constraint => $"check {GetName(constraint.Name, constraint.IsNameGenerated)} {constraint.Expression ?? "unknown"}"),
                    .. DescribeIndexes(table.Indexes).Select(text => text.Replace(table.Name, GetName(table))),
                    .. DescribeTriggers(table.Triggers)
                ])),
            .. structure.Schemas.SelectMany(schema => schema.Views).Select(view =>
                string.Join("\n  ", [$"view {view.Name}", .. DescribeIndexes(view.Indexes), .. DescribeTriggers(view.Triggers)]))
        ]);

    private static string GetNames(IEnumerable<IColumn> columns) => $"({string.Join(", ", columns.Select(column => column.Name))})";

    private static IEnumerable<string> DescribeIndexes(IEnumerable<IIndex> indexes) => indexes.Select(index =>
        $"index {index.Name}{(index.IsUnique ? " unique" : "")} ({string.Join(", ", index.Columns
            .Select(item => $"{item.Column?.Name ?? $"[{item.Expression}]"}{(item.IsDescending ? " desc" : "")}"))}){(index.IsFiltered ? $" where {index.FilterExpression}" : "")}");

    private static IEnumerable<string> DescribeTriggers(IEnumerable<ITrigger> triggers) => triggers.Select(trigger =>
        $"trigger {trigger.Name} {trigger.Timing} {string.Join("+", trigger.Events)}{(trigger.IsEnabled ? "" : " off")}{(trigger.Definition is null ? " unknown" : "")}");
}
