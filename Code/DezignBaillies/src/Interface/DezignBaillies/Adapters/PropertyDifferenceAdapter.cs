using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Converts the compared properties of an object into the lines of a table, with their texts.</summary>
public static class PropertyDifferenceAdapter
{
    #region Lines of the details

    /// <summary>The properties of the object, then what it contains when it is in only one database. The different ones are first.</summary>
    public static IList<ComparisonPropertyDto> CreateDtos(IDatabaseObjectDifference difference, string referenceName, string comparedName)
    {
        // Everything is different in an object of only one database, so nothing stands out.
        var isInOne = difference.State is DifferenceEnum.OnlyInReference or DifferenceEnum.OnlyInCompared;
        return difference.Properties.Where(property => !IsLongText(property, difference) || !HasLongText(difference))
            .Select(property => CreateDto(GetName(property), GetText(property, difference, true), GetText(property, difference, false),
                property.State == PropertyStateEnum.Different && !isInOne, referenceName, comparedName))
            .Concat(difference.Parts.Select(part => CreateDto(GetPartName(part), GetPartText(part.ReferenceObject, part, true), GetPartText(part.ComparedObject, part, false),
                !isInOne, referenceName, comparedName)))
            .OrderByDescending(property => property.IsDifferent).ToList();
    }

    // A table has only one primary key, so its type is enough when it has no name.
    private static string GetPartName(IDatabaseObjectDifference part) => part.DatabaseObjectType == DatabaseObjectTypeEnum.PrimaryKey && part.Name.Length == 0
        ? DatabaseObjectTypeAdapter.GetName(part) : $"{DatabaseObjectTypeAdapter.GetName(part)} {DifferenceAdapter.GetName(part)}";

    private static ComparisonPropertyDto CreateDto(string name, string reference, string compared, bool isDifferent, string referenceName, string comparedName) => new()
    {
        Name = name,
        ReferenceText = reference,
        ComparedText = compared,
        IsDifferent = isDifferent,
        Description = $"{name}{(isDifferent ? ", different" : "")}. {referenceName}: {reference}. {comparedName}: {compared}."
    };

    private static string GetText(IPropertyDifference property, IDatabaseObjectDifference difference, bool isReference) =>
        IsMissing(difference, isReference) ? ""
        : !IsRead(property, isReference) ? "Not read"
        : GetValue(property, difference, isReference) ?? "None";

    private static string GetPartText(object? part, IDatabaseObjectDifference difference, bool isReference) => IsMissing(difference, isReference) ? "" : GetContent(part) ?? "None";

    private static bool IsMissing(IDatabaseObjectDifference difference, bool isReference) => difference.State == (isReference ? DifferenceEnum.OnlyInCompared : DifferenceEnum.OnlyInReference);

    private static bool IsRead(IPropertyDifference property, bool isReference) => isReference ? property.IsReferenceRead : property.IsComparedRead;

    #endregion

    #region SQL text

    /// <summary>The SQL text of the object in both databases, to show line by line. Null when it is not in any of them.</summary>
    public static (string? Reference, string? Compared, PropertyStateEnum State)? GetLongText(IDatabaseObjectDifference difference) =>
        difference.Properties.FirstOrDefault(property => IsLongText(property, difference)) is { } property && HasLongText(difference)
            ? (GetDefinition(difference.ReferenceObject), GetDefinition(difference.ComparedObject), property.State) : null;

    // The definition of an index is short, so it is with the other properties.
    private static bool IsLongText(IPropertyDifference property, IDatabaseObjectDifference difference) =>
        property.Property == ComparedPropertyEnum.Definition && difference.DatabaseObjectType != DatabaseObjectTypeEnum.Index;

    private static bool HasLongText(IDatabaseObjectDifference difference) => (GetDefinition(difference.ReferenceObject) ?? GetDefinition(difference.ComparedObject)) is not null;

    private static string? GetDefinition(object? source) => source switch
    {
        IDependentObject code => code.Definition,
        ITrigger trigger => trigger.Definition,
        IIndex index => index.Definition,
        ISpecificDatabaseObject specific => specific.Definition,
        _ => null
    };

    #endregion

    #region Summary

    /// <summary>One side of a difference in a few words, for example "nvarchar(200), required".</summary>
    public static string GetSummary(IDatabaseObjectDifference difference, bool isReference)
    {
        if (IsMissing(difference, isReference))
            return "None";

        // What identifies the object is always told. The rest is told when it differs, or when it says something about a new object.
        var isInBoth = difference.State is DifferenceEnum.Different or DifferenceEnum.NotComparable;
        var texts = difference.Properties
            .Where(property => property.Property is ComparedPropertyEnum.DataType or ComparedPropertyEnum.IsNullable or ComparedPropertyEnum.Columns
                || (isInBoth ? property.State != PropertyStateEnum.Same : IsUsefulAlone(property, difference)))
            .Select(property => GetShortText(property, difference, isReference)).ToList();
        return texts.Count == 0 ? "Exists" : string.Join(", ", texts);
    }

    private static bool IsUsefulAlone(IPropertyDifference property, IDatabaseObjectDifference difference) =>
        property.Property is not (ComparedPropertyEnum.Name or ComparedPropertyEnum.Definition) && (difference.ReferenceObject ?? difference.ComparedObject) switch
        {
            IColumn column when property.Property == ComparedPropertyEnum.IsAutoIncrement => column.IsAutoIncrement,
            IColumn column when property.Property == ComparedPropertyEnum.IsGenerated => column.IsGenerated,
            IIndex index when property.Property == ComparedPropertyEnum.IsUnique => index.IsUnique,
            ITrigger trigger when property.Property == ComparedPropertyEnum.IsEnabled => trigger.IsEnabled,
            _ => GetValue(property, difference, difference.ReferenceObject is not null) is not null
        };

    private static string GetShortText(IPropertyDifference property, IDatabaseObjectDifference difference, bool isReference)
    {
        var name = GetName(property);
        if (!IsRead(property, isReference))
            return $"{name}: Not read";

        var source = isReference ? difference.ReferenceObject : difference.ComparedObject;
        if (property.Property == ComparedPropertyEnum.Definition)
            return GetDefinition(source) is null ? "No SQL text" : "Different SQL text";
        if (property.Property == ComparedPropertyEnum.IsNullable && source is IColumn column)
            return GetNullText(column);
        if (property.Property == ComparedPropertyEnum.IsUnique && source is IIndex index)
            return index.IsUnique ? "unique" : "not unique";

        // The lines and the end of a long expression are in the details.
        var text = string.Join(' ', (GetValue(property, difference, isReference) ?? "None").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 80)
            text = $"{text[..79]}…";
        return property.Property is ComparedPropertyEnum.DataType or ComparedPropertyEnum.Columns or ComparedPropertyEnum.FilterCondition or ComparedPropertyEnum.CheckClause or ComparedPropertyEnum.Events
            ? text : $"{name}: {text}";
    }

    #endregion

    #region Names

    private static string GetName(IPropertyDifference property) => property.Property switch
    {
        ComparedPropertyEnum.DataType => "Type",
        ComparedPropertyEnum.IsNullable => "Accepts NULL",
        ComparedPropertyEnum.ColumnDefault => "Default value",
        ComparedPropertyEnum.IsAutoIncrement => "Auto-increment",
        ComparedPropertyEnum.IsGenerated => "Computed",
        ComparedPropertyEnum.GenerationExpression => "Calculation",
        ComparedPropertyEnum.ColumnOrder => "Column order",
        ComparedPropertyEnum.ReferencedColumns => "Referenced columns",
        ComparedPropertyEnum.DeleteRule => "ON DELETE",
        ComparedPropertyEnum.UpdateRule => "ON UPDATE",
        ComparedPropertyEnum.IsUnique => "Unique",
        ComparedPropertyEnum.FilterCondition or ComparedPropertyEnum.CheckClause => "Condition",
        ComparedPropertyEnum.Events => "Moment",
        ComparedPropertyEnum.IsEnabled => "Enabled",
        ComparedPropertyEnum.Definition => "SQL text",
        ComparedPropertyEnum.ViewColumn or ComparedPropertyEnum.Parameter or ComparedPropertyEnum.SpecificDatabaseObjectProperty => GetItemName(property.ReferenceItem ?? property.ComparedItem),
        _ => property.Property.ToString()
    };

    private static string GetItemName(object? item) => item switch
    {
        IColumn column => $"Column {column.Name}",
        IRoutineParameter parameter => $"Parameter {parameter.Name}",
        ISpecificDatabaseObjectProperty property => property.Name,
        _ => ""
    };

    #endregion

    #region Values

    /// <returns>Null when the object does not have this property.</returns>
    private static string? GetValue(IPropertyDifference property, IDatabaseObjectDifference difference, bool isReference)
    {
        var source = isReference ? difference.ReferenceObject : difference.ComparedObject;
        return (isReference ? property.ReferenceItem : property.ComparedItem) switch
        {
            IColumn column => DescribeColumn(column),
            IRoutineParameter parameter => $"{parameter.DataType}, {GetMode(parameter)}, position {((IProcedure)source!).Parameters.IndexOf(parameter) + 1}",
            ISpecificDatabaseObjectProperty specific => specific.Value,
            _ => GetValue(property.Property, source)
        };
    }

    private static string? GetValue(ComparedPropertyEnum property, object? source) => source switch
    {
        ITable table when property == ComparedPropertyEnum.ColumnOrder => GetNames(table.Columns),
        IColumn column => GetValue(property, column),
        IPrimaryKey key => property == ComparedPropertyEnum.Name ? GetConstraintName(key) : GetNames(key.Columns),
        IForeignKey key => GetValue(property, key),
        IUniqueConstraint constraint => property == ComparedPropertyEnum.Name ? GetConstraintName(constraint) : GetNames(constraint.Columns),
        ICheckConstraint constraint => property == ComparedPropertyEnum.Name ? GetConstraintName(constraint) : constraint.CheckClause,
        IIndex index => GetValue(property, index),
        ITrigger trigger when property == ComparedPropertyEnum.Events => GetMoment(trigger),
        ITrigger trigger when property == ComparedPropertyEnum.IsEnabled => GetText(trigger.IsEnabled),
        IView view when property == ComparedPropertyEnum.Columns => view.Columns.Count.ToString(),
        _ => property == ComparedPropertyEnum.Definition ? GetDefinition(source) : null
    };

    private static string? GetValue(ComparedPropertyEnum property, IColumn column) => property switch
    {
        ComparedPropertyEnum.DataType => column.DataType,
        ComparedPropertyEnum.IsNullable => GetText(column.IsNullable),
        ComparedPropertyEnum.ColumnDefault => column.ColumnDefault,
        ComparedPropertyEnum.IsAutoIncrement => GetText(column.IsAutoIncrement),
        ComparedPropertyEnum.IsGenerated => GetText(column.IsGenerated),
        ComparedPropertyEnum.GenerationExpression => column.GenerationExpression,
        _ => null
    };

    private static string? GetValue(ComparedPropertyEnum property, IForeignKey key) => property switch
    {
        ComparedPropertyEnum.Name => GetConstraintName(key),
        ComparedPropertyEnum.Columns => GetNames(key.ColumnPairs.Select(pair => pair.ReferencingColumn)),
        ComparedPropertyEnum.ReferencedColumns => GetReferencedColumns(key),
        ComparedPropertyEnum.DeleteRule => GetText(key.DeleteRule),
        ComparedPropertyEnum.UpdateRule => GetText(key.UpdateRule),
        _ => null
    };

    private static string? GetValue(ComparedPropertyEnum property, IIndex index) => property switch
    {
        ComparedPropertyEnum.Columns => GetColumns(index),
        ComparedPropertyEnum.IsUnique => GetText(index.IsUnique),
        ComparedPropertyEnum.FilterCondition => index.FilterCondition ?? (index.IsFiltered && index.Definition is not null ? "In the SQL text" : null),
        ComparedPropertyEnum.Definition => index.Definition,
        _ => null
    };

    /// <summary>An object in one line, inside the table or the view that contains it.</summary>
    private static string? GetContent(object? source) => source switch
    {
        IColumn column => DescribeColumn(column),
        IPrimaryKey key => GetNames(key.Columns),
        IForeignKey key => $"{GetNames(key.ColumnPairs.Select(pair => pair.ReferencingColumn))} to {GetReferencedColumns(key)}",
        IUniqueConstraint constraint => GetNames(constraint.Columns),
        ICheckConstraint constraint => constraint.CheckClause,
        IIndex index => index.IsUnique ? $"{GetColumns(index)}, unique" : GetColumns(index),
        ITrigger trigger => string.Join(", ", new[] { GetMoment(trigger), GetValues(trigger.SpecificDatabaseObjectProperties) }.Where(text => !string.IsNullOrEmpty(text))),
        ISpecificDatabaseObject specific => GetValues(specific.Properties),
        _ => null
    };

    private static string GetValues(IList<ISpecificDatabaseObjectProperty> properties) =>
        string.Join(", ", properties.Where(property => property.Value is not null).Select(property => $"{property.Name}: {property.Value}"));

    private static string GetText(bool value) => value ? "Yes" : "No";

    private static string? GetText(ReferentialActionEnum? action) => action switch
    {
        ReferentialActionEnum.NoAction => "No action",
        ReferentialActionEnum.SetNull => "Set NULL",
        ReferentialActionEnum.SetDefault => "Set default",
        _ => action?.ToString()
    };

    private static string GetNullText(IColumn column) => column.IsNullable ? "accepts NULL" : "required";

    private static string DescribeColumn(IColumn column) => $"{column.DataType}, {GetNullText(column)}";

    private static string GetMode(IRoutineParameter parameter) =>
        parameter.Mode == RoutineParameterModeEnum.InputOutput ? "input and output" : parameter.Mode.ToString().ToLowerInvariant();

    private static string? GetConstraintName(IConstraint constraint) =>
        constraint.SpecificDatabaseObjectProperties.Any(property => property.ReplacesName) ? "Chosen by the database" : constraint.Name;

    private static string GetNames(IEnumerable<IColumn> columns) => string.Join(", ", columns.Select(column => column.Name));

    private static string GetReferencedColumns(IForeignKey key)
    {
        var table = key.ReferencedTable;
        return $"{(table.SchemaName is null ? table.Name : $"{table.SchemaName}.{table.Name}")} ({GetNames(key.ColumnPairs.Select(pair => pair.ReferencedColumn))})";
    }

    private static string GetColumns(IIndex index) => string.Join(", ", index.Columns
        .Select(item => $"{item.Column?.Name ?? item.Expression ?? "(expression)"}{(item.IsDescending ? " descending" : "")}"));

    /// <summary>For example "After insert, update".</summary>
    private static string? GetMoment(ITrigger trigger) => trigger.ActionTiming is null
        ? null
        : $"{(trigger.ActionTiming == TriggerActionTimingEnum.InsteadOf ? "Instead of" : trigger.ActionTiming.ToString())} {string.Join(", ", trigger.Events.Order()).ToLowerInvariant()}".TrimEnd();

    #endregion
}
