using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

/// <summary>Converts the objects of a structure to the common form of the comparison.</summary>
internal class StructureConverter(IDatabaseStructure structure)
{
    internal IList<ComparableElement> Convert() => ConvertCommonObjects().Concat(ConvertSpecificDatabaseObjects(item => item.Table is null && item.View is null)).ToList();

    private IEnumerable<ComparableElement> ConvertCommonObjects() => structure.Tables.Select(Convert)
        .Concat(structure.Views.Select(Convert))
        .Concat(structure.Procedures.Select(Convert))
        .Concat(structure.Functions.Select(function => ConvertCode(function, DatabaseObjectTypeEnum.Function, StructureKindEnum.Functions)));

    #region Tables

    private ComparableElement Convert(ITable table)
    {
        var replacement = FindNameReplacement(table);
        var element = new ComparableElement
        {
            Source = table,
            DatabaseObjectType = DatabaseObjectTypeEnum.Table,
            Part = StructureKindEnum.Tables,
            SchemaName = table.SchemaName,
            Name = table.Name,

            HasOwnName = replacement is null,
            Content = replacement?.Value,
            Properties = ConvertSpecificDatabaseObjectProperties(table),
            Children = table.Columns.Select(Convert).ToList()
        };
        if (table.PrimaryKey is { } key)
            element.Children.Add(Convert(key));
        foreach (var child in table.ForeignKeys.Select(Convert)
            .Concat(table.UniqueConstraints.Select(Convert))
            .Concat(table.CheckConstraints.Select(Convert))
            .Concat(table.Indexes.Select(index => Convert(index, table)))
            .Concat(table.Triggers.Select(Convert))
            .Concat(ConvertSpecificDatabaseObjects(item => item.Table == table)))
            element.Children.Add(child);
        return element;
    }

    private static ISpecificDatabaseObjectProperty? FindNameReplacement(ISpecificDetails source) => source.SpecificDatabaseObjectProperties.FirstOrDefault(property => property.ReplacesName);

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
                CreateFlag(ComparedPropertyEnum.IsGenerated, column.IsGenerated, StructureKindEnum.GeneratedColumns)
            ]
        };
        if (column.IsGenerated)
            element.Properties.Add(new() { Property = ComparedPropertyEnum.GenerationExpression, Value = column.GenerationExpression, IsUnreadable = column.GenerationExpression is null, IsSql = true });
        AddSpecificDatabaseObjectProperties(element, column);
        return element;
    }

    // "False" would be wrong when nobody looked.
    private ComparableProperty CreateFlag(ComparedPropertyEnum property, bool value, StructureKindEnum part) => new()
    {
        Property = property,
        Value = value || (structure.UnreadParts is { } unread && !unread.Any(item => item.Part == part && item.State == ReadingStateEnum.NotRead)) ? value : null,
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
        Properties = [CreateName(key), CreateColumns(key.Columns), .. ConvertSpecificDatabaseObjectProperties(key)]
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
            HasOwnName = FindNameReplacement(key) is null,
            Content = $"{GetNames(key.ColumnPairs.Select(pair => pair.ReferencingColumn))} > {referenced}",
            Properties =
            [
                CreateName(key),
                CreateColumns(key.ColumnPairs.Select(pair => pair.ReferencingColumn)),
                new() { Property = ComparedPropertyEnum.ReferencedColumns, Value = referenced },
                new() { Property = ComparedPropertyEnum.DeleteRule, Value = key.DeleteRule, Part = StructureKindEnum.ForeignKeyRules },
                new() { Property = ComparedPropertyEnum.UpdateRule, Value = key.UpdateRule, Part = StructureKindEnum.ForeignKeyRules },
                .. ConvertSpecificDatabaseObjectProperties(key)
            ]
        };
    }

    private static ComparableElement Convert(IUniqueConstraint constraint) => new()
    {
        Source = constraint,
        DatabaseObjectType = DatabaseObjectTypeEnum.UniqueConstraint,
        Part = StructureKindEnum.UniqueConstraints,
        Name = constraint.Name,
        HasOwnName = constraint.Name is not null && FindNameReplacement(constraint) is null,
        Content = GetNames(constraint.Columns),
        Properties = [CreateName(constraint), CreateColumns(constraint.Columns), .. ConvertSpecificDatabaseObjectProperties(constraint)]
    };

    private static ComparableElement Convert(ICheckConstraint constraint) => new()
    {
        Source = constraint,
        DatabaseObjectType = DatabaseObjectTypeEnum.CheckConstraint,
        Part = StructureKindEnum.CheckConstraints,
        Name = constraint.Name,
        HasOwnName = constraint.Name is not null && FindNameReplacement(constraint) is null,
        Content = constraint.CheckClause,
        Properties =
        [
            CreateName(constraint),
            new() { Property = ComparedPropertyEnum.CheckClause, Value = constraint.CheckClause, IsUnreadable = constraint.CheckClause is null, IsSql = true },
            .. ConvertSpecificDatabaseObjectProperties(constraint)
        ]
    };

    // Some databases end the names that they choose with other characters each time. Two such names are the same.
    private static ComparableProperty CreateName(IConstraint constraint)
    {
        var isReplaced = FindNameReplacement(constraint) is not null;
        return new() { Property = ComparedPropertyEnum.Name, Value = isReplaced ? isReplaced : constraint.Name, IsMinor = isReplaced };
    }

    private static ComparableProperty CreateColumns(IEnumerable<IColumn> columns) => new() { Property = ComparedPropertyEnum.Columns, Value = GetNames(columns) };

    #endregion

    #region Indexes and triggers

    // The index of a table whose name means nothing can have this name inside its own.
    private static ComparableElement Convert(IIndex index, ITable? table)
    {
        var hasOwnName = table is null || FindNameReplacement(table) is null || !index.Name.Contains(table.Name);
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
                    Property = ComparedPropertyEnum.FilterCondition,
                    Value = index.IsFiltered && index.FilterCondition is null && index.Definition is not null ? index.IsFiltered : index.FilterCondition,
                    IsUnreadable = index.IsFiltered && index.FilterCondition is null && index.Definition is null,
                    IsSql = true
                }
            ]
        };
        if (index.Definition is not null)
            element.Properties.Add(new() { Property = ComparedPropertyEnum.Definition, Value = index.Definition, Part = StructureKindEnum.Indexes, IsSql = true });
        AddSpecificDatabaseObjectProperties(element, index);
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
                Value = trigger.ActionTiming is { } actionTiming ? (actionTiming, string.Join(", ", trigger.Events.Order())) : null,
                IsUnreadable = trigger.ActionTiming is null
            },
            new() { Property = ComparedPropertyEnum.IsEnabled, Value = trigger.IsEnabled },
            CreateDefinition(trigger.Definition),
            .. ConvertSpecificDatabaseObjectProperties(trigger)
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
            .Concat(ConvertSpecificDatabaseObjects(item => item.View == view)).ToList();
        return element;
    }

    private static ComparableElement Convert(IProcedure procedure)
    {
        var element = ConvertCode(procedure, DatabaseObjectTypeEnum.Procedure, StructureKindEnum.Procedures);
        foreach (var (position, parameter) in procedure.Parameters.Index())
            element.Properties.Add(new() { Property = ComparedPropertyEnum.Parameter, Item = parameter, ItemName = parameter.Name, Value = (parameter.DataType, parameter.Mode, position) });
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

    private IEnumerable<ComparableElement> ConvertSpecificDatabaseObjects(Func<ISpecificDatabaseObject, bool> isWanted) =>
        structure.SpecificDatabaseObjects.Where(isWanted).Select(Convert);

    private ComparableElement Convert(ISpecificDatabaseObject source)
    {
        var element = new ComparableElement
        {
            Source = source,
            DatabaseObjectType = DatabaseObjectTypeEnum.SpecificDatabaseObject,
            SpecificDatabaseObjectType = source.SpecificDatabaseObjectType,
            SpecificDatabaseObjectTypePluralName = structure.SpecificDatabaseObjectReadings.First(reading => reading.SpecificDatabaseObjectType == source.SpecificDatabaseObjectType).SpecificDatabaseObjectTypePluralName,
            Part = StructureKindEnum.SpecificDatabaseObjects,
            SchemaName = source.SchemaName,
            Name = source.Name,
            Properties = source.Properties.Select(Convert).ToList()
        };
        if (source.Definition is not null || !source.IsDefinitionReadable)
            element.Properties.Add(CreateDefinition(source.Definition));
        return element;
    }

    // The value that replaces a name already recognizes the object, so it is not compared again.
    private static IList<ComparableProperty> ConvertSpecificDatabaseObjectProperties(ISpecificDetails source) => source.SpecificDatabaseObjectProperties.Where(property => !property.ReplacesName).Select(property =>
    {
        var converted = Convert(property);
        converted.Part = StructureKindEnum.SpecificDatabaseObjectProperties;
        return converted;
    }).ToList();

    private static void AddSpecificDatabaseObjectProperties(ComparableElement element, ISpecificDetails source)
    {
        foreach (var property in ConvertSpecificDatabaseObjectProperties(source))
            element.Properties.Add(property);
    }

    private static ComparableProperty Convert(ISpecificDatabaseObjectProperty property) => new()
    {
        Property = ComparedPropertyEnum.SpecificDatabaseObjectProperty,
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
