using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

/// <summary>Converts the objects of a structure to the common form of the comparison.</summary>
internal class StructureConverter(IDatabaseStructure structure)
{
    internal IList<ComparableElement> Convert() => ConvertCommonObjects().Concat(ConvertSpecificObjects(item => item.Table is null && item.View is null)).ToList();

    private IEnumerable<ComparableElement> ConvertCommonObjects() => structure.Tables.Select(Convert)
        .Concat(structure.Views.Select(Convert))
        .Concat(structure.StoredProcedures.Select(Convert))
        .Concat(structure.Functions.Select(function => ConvertCode(function, DatabaseObjectTypeEnum.Function, StructureKindEnum.Functions)));

    #region Tables

    private ComparableElement Convert(ITable table)
    {
        var element = new ComparableElement
        {
            Source = table,
            DatabaseObjectType = DatabaseObjectTypeEnum.Table,
            Part = StructureKindEnum.Tables,
            SchemaName = table.SchemaName,
            Name = table.Name,

            // The database chose its name, so the table that it completes recognizes it.
            HasOwnName = table.CreatedFor is null,
            Content = table.CreatedFor,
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
            DatabaseObjectType = DatabaseObjectTypeEnum.Column,
            Part = StructureKindEnum.Tables,
            Name = column.Name,
            Properties =
            [
                new() { Property = ComparedPropertyEnum.DataType, Value = column.DataType },
                new() { Property = ComparedPropertyEnum.IsNullable, Value = column.IsNullable },
                new() { Property = ComparedPropertyEnum.ColumnDefault, Value = column.ColumnDefault, Part = StructureKindEnum.ColumnDefaults, IsSql = true },
                CreateFlag(ComparedPropertyEnum.IsAutoIncrement, column.IsAutoIncrement, StructureKindEnum.AutoIncrements),
                CreateFlag(ComparedPropertyEnum.IsGenerated, column.IsGenerated, StructureKindEnum.ComputedColumns)
            ]
        };
        if (column.IsGenerated)
            element.Properties.Add(new() { Property = ComparedPropertyEnum.GenerationExpression, Value = column.GenerationExpression, IsUnreadable = column.GenerationExpression is null, IsSql = true });
        AddSpecificProperties(element, column);
        return element;
    }

    // "False" would be wrong when nobody looked.
    private ComparableProperty CreateFlag(ComparedPropertyEnum property, bool value, StructureKindEnum part) => new()
    {
        Property = property,
        Value = value || (structure.Readings.TryGetValue(part, out var reading) && reading.State != ReadingStateEnum.NotRead) ? value : null,
        Part = part
    };

    #endregion

    #region Keys and constraints

    // A table has only one primary key, so its name never identifies it.
    private static ComparableElement Convert(IPrimaryKey key) => new()
    {
        Source = key,
        DatabaseObjectType = DatabaseObjectTypeEnum.PrimaryKey,
        Part = StructureKindEnum.Tables,
        Name = key.Name,
        HasOwnName = false,
        Content = "",
        Properties = [CreateName(key.Name, key.IsNameGenerated), CreateColumns(key.Columns), .. ConvertSpecificProperties(key)]
    };

    private static ComparableElement Convert(IForeignKey key)
    {
        var table = key.ReferencedTable;
        var referenced = $"{(table.SchemaName is null ? table.Name : $"{table.SchemaName}.{table.Name}")} ({GetNames(key.ColumnPairs.Select(pair => pair.ReferencedColumn))})";
        return new()
        {
            Source = key,
            DatabaseObjectType = DatabaseObjectTypeEnum.ForeignKey,
            Part = StructureKindEnum.Tables,
            Name = key.Name,
            HasOwnName = key.IsNameGenerated != true,
            Content = $"{GetNames(key.ColumnPairs.Select(pair => pair.SourceColumn))} > {referenced}",
            Properties =
            [
                CreateName(key.Name, key.IsNameGenerated),
                CreateColumns(key.ColumnPairs.Select(pair => pair.SourceColumn)),
                new() { Property = ComparedPropertyEnum.ReferencedColumns, Value = referenced },
                new() { Property = ComparedPropertyEnum.DeleteAction, Value = key.DeleteAction, Part = StructureKindEnum.ForeignKeyRules },
                new() { Property = ComparedPropertyEnum.UpdateAction, Value = key.UpdateAction, Part = StructureKindEnum.ForeignKeyRules },
                .. ConvertSpecificProperties(key)
            ]
        };
    }

    private static ComparableElement Convert(IUniqueConstraint constraint) => new()
    {
        Source = constraint,
        DatabaseObjectType = DatabaseObjectTypeEnum.UniqueConstraint,
        Part = StructureKindEnum.UniqueConstraints,
        Name = constraint.Name,
        HasOwnName = constraint.Name is not null && constraint.IsNameGenerated != true,
        Content = GetNames(constraint.Columns),
        Properties = [CreateName(constraint.Name, constraint.IsNameGenerated), CreateColumns(constraint.Columns), .. ConvertSpecificProperties(constraint)]
    };

    private static ComparableElement Convert(ICheckConstraint constraint) => new()
    {
        Source = constraint,
        DatabaseObjectType = DatabaseObjectTypeEnum.CheckConstraint,
        Part = StructureKindEnum.CheckConstraints,
        Name = constraint.Name,
        HasOwnName = constraint.Name is not null && constraint.IsNameGenerated != true,
        Content = constraint.Expression,
        Properties =
        [
            CreateName(constraint.Name, constraint.IsNameGenerated),
            new() { Property = ComparedPropertyEnum.Expression, Value = constraint.Expression, IsUnreadable = constraint.Expression is null, IsSql = true },
            .. ConvertSpecificProperties(constraint)
        ]
    };

    // Some databases end the names that they choose with other characters each time. Two such names are the same.
    private static ComparableProperty CreateName(string? name, bool? isGenerated) => new()
    {
        Property = ComparedPropertyEnum.Name,
        Value = isGenerated == true ? isGenerated : name,
        IsMinor = isGenerated == true
    };

    private static ComparableProperty CreateColumns(IEnumerable<IColumn> columns) => new() { Property = ComparedPropertyEnum.Columns, Value = GetNames(columns) };

    #endregion

    #region Indexes and triggers

    // An index of a table that the database created can have the name of this table inside its own.
    private static ComparableElement Convert(IIndex index, ITable? table)
    {
        var hasOwnName = table?.CreatedFor is null || !index.Name.Contains(table.Name);
        var columns = string.Join(", ", index.Columns.Select(item => $"{item.Column?.Name ?? item.Expression}{(item.IsDescending ? " DESC" : "")}"));
        var element = new ComparableElement
        {
            Source = index,
            DatabaseObjectType = DatabaseObjectTypeEnum.Index,
            Part = StructureKindEnum.Indexes,
            Name = index.Name,
            HasOwnName = hasOwnName,
            Content = hasOwnName ? null : columns,
            Properties =
            [
                new()
                {
                    Property = ComparedPropertyEnum.Columns,
                    Value = columns,
                    IsUnreadable = index.Definition is null && index.Columns.Any(item => item.Column is null && item.Expression is null),
                    IsSql = true
                },
                new() { Property = ComparedPropertyEnum.IsUnique, Value = index.IsUnique },
                new()
                {
                    // Without its expression, the filter is compared with the whole definition.
                    Property = ComparedPropertyEnum.FilterExpression,
                    Value = index.IsFiltered && index.FilterExpression is null && index.Definition is not null ? index.IsFiltered : index.FilterExpression,
                    IsUnreadable = index.IsFiltered && index.FilterExpression is null && index.Definition is null,
                    IsSql = true
                }
            ]
        };
        if (index.Definition is not null)
            element.Properties.Add(new() { Property = ComparedPropertyEnum.Definition, Value = index.Definition, Part = StructureKindEnum.Indexes, IsSql = true });
        AddSpecificProperties(element, index);
        return element;
    }

    private static ComparableElement Convert(ITrigger trigger) => new()
    {
        Source = trigger,
        DatabaseObjectType = DatabaseObjectTypeEnum.Trigger,
        Part = StructureKindEnum.Triggers,
        Name = trigger.Name,
        Properties =
        [
            new()
            {
                Property = ComparedPropertyEnum.Events,
                Value = trigger.Timing is { } timing ? (timing, string.Join(", ", trigger.Events.Order())) : null,
                IsUnreadable = trigger.Timing is null
            },
            new() { Property = ComparedPropertyEnum.IsEnabled, Value = trigger.IsEnabled },
            CreateDefinition(trigger.Definition),
            .. ConvertSpecificProperties(trigger)
        ]
    };

    #endregion

    #region Views, procedures and functions

    private ComparableElement Convert(IView view)
    {
        var element = ConvertCode(view, DatabaseObjectTypeEnum.View, StructureKindEnum.Views);

        // Without column, the database could not evaluate the view.
        element.Properties.Add(new() { Property = ComparedPropertyEnum.Columns, Value = view.Columns.Count, IsUnreadable = view.Columns.Count == 0 });
        foreach (var column in view.Columns)
            element.Properties.Add(new() { Property = ComparedPropertyEnum.ViewColumn, Item = column, ItemName = column.Name, Value = (column.DataType, column.IsNullable) });
        element.Children = view.Indexes.Select(index => Convert(index, null)).Concat(view.Triggers.Select(Convert))
            .Concat(ConvertSpecificObjects(item => item.View == view)).ToList();
        return element;
    }

    private static ComparableElement Convert(IStoredProcedure procedure)
    {
        var element = ConvertCode(procedure, DatabaseObjectTypeEnum.StoredProcedure, StructureKindEnum.StoredProcedures);
        foreach (var (position, parameter) in procedure.Parameters.Index())
            element.Properties.Add(new() { Property = ComparedPropertyEnum.Parameter, Item = parameter, ItemName = parameter.Name, Value = (parameter.DataType, parameter.Direction, position) });
        return element;
    }

    private static ComparableElement ConvertCode(IDependentObject source, DatabaseObjectTypeEnum type, StructureKindEnum part) => new()
    {
        Source = source,
        DatabaseObjectType = type,
        Part = part,
        SchemaName = source.SchemaName,
        Name = source.Name,
        Properties = [CreateDefinition(source.Definition)]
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
            DatabaseObjectType = DatabaseObjectTypeEnum.Specific,
            SpecificKind = kind,
            Part = StructureKindEnum.SpecificObjects,
            SchemaName = source.SchemaName,
            Name = source.Name,
            Properties = source.Properties.Select(Convert).ToList()
        };
        if (source.Definition is not null || !source.IsDefinitionReadable)
            element.Properties.Add(CreateDefinition(source.Definition));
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
        Property = ComparedPropertyEnum.Specific,
        Item = property,
        ItemName = property.Name,
        Value = property.Value,
        IsUnreadable = !property.IsReadable,
        IsSql = property.IsSql,
        IsMinor = property.IsMinor
    };

    #endregion

    private static ComparableProperty CreateDefinition(string? definition) =>
        new() { Property = ComparedPropertyEnum.Definition, Value = definition, IsUnreadable = definition is null, IsSql = true };

    private static string GetNames(IEnumerable<IColumn> columns) => string.Join(", ", columns.Select(column => column.Name));
}
