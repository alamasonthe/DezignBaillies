using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

/// <summary>Converts the objects of a structure to the common form of the comparison.</summary>
internal class StructureConverter(IDatabaseStructure structure)
{
    internal static string ColumnKind { get; set; } = "Field";

    internal IList<ComparableElement> Convert() => ConvertCommonObjects().Concat(ConvertSpecificObjects(item => item.Table is null && item.View is null)).ToList();

    private IEnumerable<ComparableElement> ConvertCommonObjects() => structure.Schemas.SelectMany(schema => schema.Tables.Select(Convert)
        .Concat(schema.Views.Select(Convert))
        .Concat(schema.StoredProcedures.Select(Convert))
        .Concat(schema.Functions.Select(function => ConvertCode(function, "Function", "Functions", StructureKindEnum.Functions))));

    #region Tables

    private ComparableElement Convert(ITable table)
    {
        var element = new ComparableElement
        {
            Source = table,
            Kind = "Table",
            PluralKind = "Tables",
            Part = StructureKindEnum.Tables,
            SchemaName = table.SchemaName,
            Name = table.Name,

            // The database chose its name, so the table that it completes recognizes it.
            HasOwnName = table.CreatedFor is null,
            Content = table.CreatedFor is null ? null : $"For {table.CreatedFor}",
            Properties = ConvertSpecificProperties(table),
            Children = table.Columns.Select(Convert).ToList()
        };
        if (table.PrimaryKey is { } key)
            element.Children.Add(Convert(key));
        foreach (var child in table.ForeignKeys.Select(Convert)
            .Concat(table.UniqueConstraints.Select(Convert))
            .Concat(table.CheckConstraints.Select(Convert))
            .Concat(table.Indexes.Select(index => Convert(index, table)))
            .Concat(table.Triggers.Select(Convert))
            .Concat(ConvertSpecificObjects(item => item.Table == table)))
            element.Children.Add(child);
        return element;
    }

    private ComparableElement Convert(IColumn column)
    {
        var element = new ComparableElement
        {
            Source = column,
            Kind = ColumnKind,
            PluralKind = "Fields",
            Part = StructureKindEnum.Tables,
            Name = column.Name,
            Summary = Describe(column),
            Properties =
            [
                new() { Name = "Type", Value = column.DataType },
                new() { Name = "Accepts NULL", Value = GetText(column.IsNullable) },
                new() { Name = "Default value", Value = column.DefaultExpression, Part = StructureKindEnum.ColumnDefaults, IsSql = true },
                new() { Name = "Auto-increment", Value = GetText(column.IsAutoIncrement, StructureKindEnum.AutoIncrements), Part = StructureKindEnum.AutoIncrements },
                new() { Name = "Computed", Value = GetText(column.IsComputed, StructureKindEnum.ComputedColumns), Part = StructureKindEnum.ComputedColumns }
            ]
        };
        if (column.IsComputed)
            element.Properties.Add(new() { Name = "Calculation", Value = column.ComputedExpression, IsUnreadable = column.ComputedExpression is null, IsSql = true });
        AddSpecificProperties(element, column);
        return element;
    }

    private static string Describe(IColumn column) => $"{column.DataType}, {(column.IsNullable ? "accepts NULL" : "required")}";

    private static string GetText(bool value) => value ? "Yes" : "No";

    // "No" would be wrong when nobody looked.
    private string? GetText(bool value, StructureKindEnum part) =>
        value || (structure.Readings.TryGetValue(part, out var reading) && reading.State != ReadingStateEnum.NotRead) ? GetText(value) : null;

    #endregion

    #region Keys and constraints

    // A table has only one primary key, so its name never identifies it.
    private static ComparableElement Convert(IPrimaryKey key) => new()
    {
        Source = key,
        Kind = "Primary key",
        PluralKind = "Primary keys",
        Part = StructureKindEnum.Tables,
        Name = key.Name ?? "Primary key",
        HasOwnName = false,
        Content = "",
        Summary = GetNames(key.Columns),
        Properties = [CreateName(key.Name, key.IsNameGenerated), new() { Name = "Fields", Value = GetNames(key.Columns) }, .. ConvertSpecificProperties(key)]
    };

    private static ComparableElement Convert(IForeignKey key)
    {
        var source = GetNames(key.ColumnPairs.Select(pair => pair.SourceColumn));
        var target = $"{GetFullName(key.ReferencedTable.SchemaName, key.ReferencedTable.Name)} ({GetNames(key.ColumnPairs.Select(pair => pair.ReferencedColumn))})";
        return new()
        {
            Source = key,
            Kind = "Foreign key",
            PluralKind = "Foreign keys",
            Part = StructureKindEnum.Tables,
            Name = key.Name,
            HasOwnName = key.IsNameGenerated != true,
            Content = $"{source} > {target}",
            Summary = $"{source} to {target}",
            Properties =
            [
                CreateName(key.Name, key.IsNameGenerated),
                new() { Name = "Fields", Value = source },
                new() { Name = "Referenced fields", Value = target },
                new() { Name = "ON DELETE", Value = GetText(key.DeleteAction), Part = StructureKindEnum.ForeignKeyRules },
                new() { Name = "ON UPDATE", Value = GetText(key.UpdateAction), Part = StructureKindEnum.ForeignKeyRules },
                .. ConvertSpecificProperties(key)
            ]
        };
    }

    private static string? GetText(ReferentialActionEnum? action) => action switch
    {
        ReferentialActionEnum.NoAction => "No action",
        ReferentialActionEnum.SetNull => "Set NULL",
        ReferentialActionEnum.SetDefault => "Set default",
        _ => action?.ToString()
    };

    private static ComparableElement Convert(IUniqueConstraint constraint) => new()
    {
        Source = constraint,
        Kind = "Unique constraint",
        PluralKind = "Unique constraints",
        Part = StructureKindEnum.UniqueConstraints,
        Name = constraint.Name ?? $"({GetNames(constraint.Columns)})",
        HasOwnName = constraint.Name is not null && constraint.IsNameGenerated != true,
        Content = GetNames(constraint.Columns),
        Summary = GetNames(constraint.Columns),
        Properties = [CreateName(constraint.Name, constraint.IsNameGenerated), new() { Name = "Fields", Value = GetNames(constraint.Columns) }, .. ConvertSpecificProperties(constraint)]
    };

    private static ComparableElement Convert(ICheckConstraint constraint) => new()
    {
        Source = constraint,
        Kind = "Check constraint",
        PluralKind = "Check constraints",
        Part = StructureKindEnum.CheckConstraints,
        Name = constraint.Name ?? constraint.Expression ?? "(no name)",
        HasOwnName = constraint.Name is not null && constraint.IsNameGenerated != true,
        Content = constraint.Expression,
        Summary = constraint.Expression,
        Properties =
        [
            CreateName(constraint.Name, constraint.IsNameGenerated),
            new() { Name = "Condition", Value = constraint.Expression, IsUnreadable = constraint.Expression is null, IsSql = true },
            .. ConvertSpecificProperties(constraint)
        ]
    };

    // SQL Server ends the names that it chooses with other characters in each database.
    private static ComparableProperty CreateName(string? name, bool? isGenerated) => new()
    {
        Name = "Name",
        Value = isGenerated == true ? "Chosen by the database" : name,
        IsMinor = isGenerated == true
    };

    #endregion

    #region Indexes and triggers

    // An index of a table that the database created can have the name of this table inside its own.
    private static ComparableElement Convert(IIndex index, ITable? table)
    {
        var hasOwnName = table?.CreatedFor is null || !index.Name.Contains(table.Name);
        var columns = string.Join(", ", index.Columns
            .Select(item => $"{item.Column?.Name ?? item.Expression ?? "(expression)"}{(item.IsDescending ? " descending" : "")}"));
        var element = new ComparableElement
        {
            Source = index,
            Kind = "Index",
            PluralKind = "Indexes",
            Part = StructureKindEnum.Indexes,
            Name = index.Name,
            HasOwnName = hasOwnName,
            Content = hasOwnName ? null : columns,
            Summary = index.IsUnique ? $"{columns}, unique" : columns,
            Properties =
            [
                new() { Name = "Fields", Value = columns, IsUnreadable = index.Definition is null && index.Columns.Any(item => item.Column is null && item.Expression is null), IsSql = true },
                new() { Name = "Unique", Value = GetText(index.IsUnique) },
                new()
                {
                    Name = "Condition",
                    Value = index.FilterExpression ?? (index.IsFiltered && index.Definition is not null ? "In the SQL text" : null),
                    IsUnreadable = index.IsFiltered && index.FilterExpression is null && index.Definition is null,
                    IsSql = true
                }
            ]
        };
        if (index.Definition is not null)
            element.Properties.Add(new() { Name = "SQL text", Value = index.Definition, Part = StructureKindEnum.Indexes, IsSql = true });
        AddSpecificProperties(element, index);
        return element;
    }

    private static ComparableElement Convert(ITrigger trigger) => new()
    {
        Source = trigger,
        Kind = "Trigger",
        PluralKind = "Triggers",
        Part = StructureKindEnum.Triggers,
        Name = trigger.Name,
        Summary = GetMoment(trigger),
        Properties =
        [
            new() { Name = "Moment", Value = GetMoment(trigger), IsUnreadable = trigger.Timing is null },
            new() { Name = "Enabled", Value = GetText(trigger.IsEnabled) },
            CreateText(trigger.Definition)
        ]
    };

    private static string? GetMoment(ITrigger trigger) => trigger.Timing is null
        ? null
        : $"{(trigger.Timing == TriggerTimingEnum.InsteadOf ? "Instead of" : trigger.Timing.ToString())} {string.Join(", ", trigger.Events.Order()).ToLowerInvariant()}";

    #endregion

    #region Views, procedures and functions

    private ComparableElement Convert(IView view)
    {
        var element = ConvertCode(view, "View", "Views", StructureKindEnum.Views);

        // Without column, the database could not evaluate the view.
        element.Properties.Add(new() { Name = "Fields", Value = view.Columns.Count.ToString(), IsUnreadable = view.Columns.Count == 0 });
        foreach (var column in view.Columns)
            element.Properties.Add(new() { Name = $"Field {column.Name}", Value = Describe(column) });
        element.Children = view.Indexes.Select(index => Convert(index, null)).Concat(view.Triggers.Select(Convert))
            .Concat(ConvertSpecificObjects(item => item.View == view)).ToList();
        return element;
    }

    private static ComparableElement Convert(IStoredProcedure procedure)
    {
        var element = ConvertCode(procedure, "Stored procedure", "Stored procedures", StructureKindEnum.StoredProcedures);
        foreach (var (parameter, index) in procedure.Parameters.Select((parameter, index) => (parameter, index)))
        {
            var direction = parameter.Direction == ParameterDirectionEnum.InputOutput ? "input and output" : parameter.Direction.ToString().ToLowerInvariant();
            element.Properties.Add(new() { Name = $"Parameter {parameter.Name}", Value = $"{parameter.DataType}, {direction}, position {index + 1}" });
        }
        return element;
    }

    private static ComparableElement ConvertCode(IDependentObject source, string kind, string pluralKind, StructureKindEnum part) => new()
    {
        Source = source,
        Kind = kind,
        PluralKind = pluralKind,
        Part = part,
        SchemaName = source.SchemaName,
        Name = source.Name,
        Properties = [CreateText(source.Definition)]
    };

    #endregion

    #region Specific objects and properties

    private IEnumerable<ComparableElement> ConvertSpecificObjects(Func<ISpecificObject, bool> isWanted) =>
        structure.SpecificKinds.SelectMany(kind => kind.Objects.Where(isWanted).Select(item => Convert(kind, item)));

    private static ComparableElement Convert(ISpecificKind kind, ISpecificObject source)
    {
        var element = new ComparableElement
        {
            Source = source,
            Kind = kind.Name,
            PluralKind = kind.PluralName,
            Part = StructureKindEnum.SpecificObjects,
            SchemaName = source.SchemaName,
            Name = source.Name,
            Summary = string.Join(", ", source.Properties.Where(property => property.Value is not null).Select(property => $"{property.Name}: {property.Value}")),
            Properties = source.Properties.Select(Convert).ToList()
        };
        if (source.Definition is not null || !source.IsDefinitionReadable)
            element.Properties.Add(CreateText(source.Definition));
        return element;
    }

    private static IList<ComparableProperty> ConvertSpecificProperties(ISpecificDetails source) => source.SpecificProperties.Select(property =>
    {
        var converted = Convert(property);
        converted.Part = StructureKindEnum.SpecificProperties;
        return converted;
    }).ToList();

    private static void AddSpecificProperties(ComparableElement element, ISpecificDetails source)
    {
        foreach (var property in ConvertSpecificProperties(source))
            element.Properties.Add(property);
    }

    private static ComparableProperty Convert(ISpecificProperty property) => new()
    {
        Name = property.Name,
        Value = property.Value,
        IsUnreadable = !property.IsReadable,
        IsSql = property.IsSql,
        IsMinor = property.IsMinor
    };

    #endregion

    private static ComparableProperty CreateText(string? definition) =>
        new() { Name = "SQL text", Value = definition, IsUnreadable = definition is null, IsSql = true, IsText = true };

    private static string GetFullName(string schemaName, string name) => schemaName.Length == 0 ? name : $"{schemaName}.{name}";

    private static string GetNames(IEnumerable<IColumn> columns) => string.Join(", ", columns.Select(column => column.Name));
}
