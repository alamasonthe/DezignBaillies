using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Says in words what the analysis read about one object, for its sheet on the screen.</summary>
internal static class DocumentedObjectAdapter
{
    #region Words

    internal static string Count(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}{(name.EndsWith('x') ? "es" : "s")}";

    private static string Capitalize(string text) => text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    internal static string Uncapitalize(string text) => text.Length == 0 ? text : $"{char.ToLowerInvariant(text[0])}{text[1..]}";

    internal static string GetDatabaseObjectType(object item) => item switch
    {
        ITable => "table",
        IView => "view",
        IFunction => "function",
        _ => "procedure"
    };

    /// <summary>An expression often comes on several lines.</summary>
    private static string GetExpression(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    #endregion

    #region Columns

    /// <summary>Only the objects that have columns or parameters receive some.</summary>
    internal static void TakeColumns(DocumentedObjectDto sheet, object item, ISet<IColumn> uniqueColumns)
    {
        sheet.ColumnTitle = item is IProcedure ? "Parameter" : "Column";
        sheet.Columns = item switch
        {
            ITable table => table.Columns.Select(column => CreateColumn(table, column, uniqueColumns.Contains(column))).ToList(),
            IView view => view.Columns.Select(column => new DocumentedColumnDto { Name = column.Name, DataType = column.DataType }).ToList(),
            IProcedure procedure => procedure.Parameters.Select(CreateColumn).ToList(),
            _ => []
        };
        sheet.HasRules = sheet.Columns.Any(column => column.Rules.Length > 0);
        sheet.ColumnCountText = sheet.Columns.Count == 0 ? "" : Count(sheet.Columns.Count, sheet.ColumnTitle.ToLowerInvariant());
    }

    private static bool IsInPrimaryKey(ITable table, IColumn column) => table.PrimaryKey?.Columns.Contains(column) == true;

    private static bool IsLink(ITable table, IColumn column) => table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.ReferencingColumn == column));

    private static DocumentedColumnDto CreateColumn(ITable table, IColumn column, bool isUnique)
    {
        var isInPrimaryKey = IsInPrimaryKey(table, column);
        var isLink = IsLink(table, column);
        var rules = new List<string>();
        if (isInPrimaryKey)
            rules.Add("primary key");
        if (isLink)
            rules.Add("link");
        if (column.IsGenerated)
            rules.Add(column.GenerationExpression is { } expression ? $"computed: {GetExpression(expression)}" : "computed");
        else if (!isInPrimaryKey)
            rules.Add(column.IsNullable ? "optional" : "required");
        if (isUnique)
            rules.Add("unique");
        if (column.IsAutoIncrement)
            rules.Add("automatic number");
        else if (column.ColumnDefault is { } value)
            rules.Add($"default {GetExpression(value)}");
        return new DocumentedColumnDto { Name = column.Name, DataType = column.DataType, Rules = Capitalize(string.Join(", ", rules)), IsKey = isInPrimaryKey || isLink };
    }

    private static DocumentedColumnDto CreateColumn(IRoutineParameter parameter) => new()
    {
        Name = parameter.Name,
        DataType = parameter.DataType,
        Rules = parameter.Mode switch
        {
            RoutineParameterModeEnum.Output => "Output",
            RoutineParameterModeEnum.InputOutput => "Input and output",
            _ => "Input"
        }
    };

    /// <summary>For example "by CustomerId and by PayerId".</summary>
    internal static string GetKeyText(IEnumerable<IForeignKey> keys)
    {
        var names = keys.Select(key => string.Join(", ", key.ColumnPairs.Select(pair => pair.ReferencingColumn.Name))).Where(name => name.Length > 0).ToList();
        return names.Count == 0 ? "" : $"by {string.Join(" and by ", names)}";
    }

    #endregion

    #region SQL text and notices

    internal static string GetSqlText(object item) => (item as IDependentObject)?.Definition ?? (item as ISpecificDatabaseObject)?.Definition ?? "";

    /// <summary>What the analysis could not read about an object.</summary>
    internal static IList<string> GetNotices(object item, string databaseObjectType)
    {
        var notices = new List<string>();
        if (item is IFunction)
            notices.Add("The structure does not contain the parameters of the functions.");
        if (item is IDependentObject { Definition: null } or ISpecificDatabaseObject { IsDefinitionReadable: false })
            notices.Add($"The SQL text of this {databaseObjectType} cannot be read.");
        if (item is IDependentObject { Dependencies: null } source)
            notices.Add($"What this {databaseObjectType} uses is not known. {source.DependenciesError ?? "Read the structure of the database again to know it."}");
        return notices;
    }

    #endregion

    #region Technical details

    internal static IList<KeyValuePair<string, string>> GetProperties(object item) =>
        item is ISpecificDatabaseObject specific ? specific.Properties.Select(property => KeyValuePair.Create(property.Name, GetValue(property))).ToList() : [];

    internal static void TakeDetails(DocumentedObjectDto sheet, object item, Func<object, string> getName)
    {
        sheet.TechnicalDetails = item switch
        {
            ITable table => CreateDetails(table, getName),
            IView view => [.. view.Indexes.Select(CreateDetail), .. view.Triggers.Select(CreateDetail)],
            _ => []
        };
        sheet.TechnicalDetailsText = string.Join(", ", sheet.TechnicalDetails.GroupBy(detail => detail.Category)
            .Select(category => Count(category.Count(), category.Key.ToLowerInvariant())));
    }

    // The columns already say which ones are in a key. Only the characteristics that depend on the type of database are missing.
    private static IList<TechnicalDetailDto> CreateDetails(ITable table, Func<object, string> getName) =>
    [
        .. GetShownProperties(table).Select(property => CreateDetail("Table detail", property.Name, GetValue(property))),
        .. new[] { table.PrimaryKey }.OfType<IPrimaryKey>().Where(key => GetShownProperties(key).Any()).Select(key => CreateDetail("Primary key", key.Name, AddProperties("", key))),
        .. table.ForeignKeys.Where(key => GetShownProperties(key).Any()).Select(key => CreateDetail("Foreign key", key.Name, AddProperties($"to {getName(key.ReferencedTable)}", key))),
        .. table.Indexes.Select(CreateDetail),
        .. table.UniqueConstraints.Select(constraint => CreateDetail("Unique constraint", constraint.Name, AddProperties($"on {string.Join(", ", constraint.Columns.Select(column => column.Name))}", constraint))),
        .. table.CheckConstraints.Select(constraint => CreateDetail("Check", constraint.Name, AddProperties(constraint.CheckClause is { } expression ? GetExpression(expression) : "", constraint))),
        .. table.Triggers.Select(CreateDetail),
        .. table.Columns.Where(column => column.SpecificDatabaseObjectProperties.Count > 0).Select(column => CreateDetail("Column detail", column.Name, AddProperties("", column)))
    ];

    private static TechnicalDetailDto CreateDetail(string category, string? name, string explanation) => new() { Category = category, Name = name ?? "", Explanation = explanation };

    private static TechnicalDetailDto CreateDetail(IIndex index)
    {
        var parts = new List<string>();
        if (index.IsUnique)
            parts.Add("unique");
        if (index.Columns.Count > 0)
            parts.Add($"on {string.Join(", ", index.Columns.Select(GetColumnText))}");
        if (index.IsFiltered)
            parts.Add(index.FilterCondition is { } filter ? $"only where {GetExpression(filter)}" : "only for some rows");
        return CreateDetail("Index", index.Name, AddProperties(string.Join(", ", parts), index));
    }

    private static string GetColumnText(IIndexColumn item) =>
        $"{item.Column?.Name ?? (item.Expression is { } sql ? GetExpression(sql) : "an expression")}{(item.IsDescending ? " descending" : "")}";

    private static TechnicalDetailDto CreateDetail(ITrigger trigger)
    {
        var actionTiming = trigger.ActionTiming switch
        {
            TriggerActionTimingEnum.Before => "before ",
            TriggerActionTimingEnum.After => "after ",
            TriggerActionTimingEnum.InsteadOf => "instead of ",
            _ => ""
        };
        var start = $"{actionTiming}{string.Join(" or ", trigger.Events.Select(item => item.ToString().ToLowerInvariant()))}".TrimEnd();
        return CreateDetail("Trigger", trigger.Name, AddProperties(string.Join(", ", new[] { start, trigger.IsEnabled ? "" : "disabled" }.Where(part => part.Length > 0)), trigger));
    }

    private static string GetValue(ISpecificDatabaseObjectProperty property) => property.IsReadable ? property.Value ?? "" : "not given by the database";

    private static IEnumerable<ISpecificDatabaseObjectProperty> GetShownProperties(ISpecificDetails owner) => owner.SpecificDatabaseObjectProperties.Where(property => !property.ReplacesName);

    /// <summary>Completes an explanation with the characteristics that the domain does not describe.</summary>
    private static string AddProperties(string explanation, ISpecificDetails owner) =>
        string.Join("; ", GetShownProperties(owner).Select(property => $"{Uncapitalize(property.Name)}: {GetValue(property)}").Prepend(explanation).Where(part => part.Length > 0));

    #endregion
}
