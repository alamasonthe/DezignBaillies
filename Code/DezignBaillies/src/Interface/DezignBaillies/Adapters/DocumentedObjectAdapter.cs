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

    internal static string GetObjectType(object item) => item switch
    {
        ITable => "table",
        IView => "view",
        IFunction => "function",
        _ => "procedure"
    };

    /// <summary>An expression often comes on several lines, and SQL Server adds parentheses around it.</summary>
    private static string GetExpression(string sql)
    {
        var text = string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        while (IsInParentheses(text))
            text = text[1..^1].Trim();
        return text;
    }

    // In "(a) + (b)", the first parenthesis does not close at the end. A parenthesis between quotes is only a text.
    private static bool IsInParentheses(string text)
    {
        if (text.Length < 3 || text[0] != '(' || text[^1] != ')')
            return false;

        var (depth, isQuoted) = (0, false);
        foreach (var (index, character) in text.Index())
        {
            if (character == '\'')
                isQuoted = !isQuoted;
            else if (!isQuoted && character is '(' or ')')
                depth += character == '(' ? 1 : -1;
            if (depth == 0)
                return index == text.Length - 1;
        }
        return false;
    }

    #endregion

    #region Fields

    /// <summary>Only the objects that have fields or parameters receive some.</summary>
    internal static void TakeFields(DocumentedObjectDto sheet, object item, ISet<IColumn> uniqueColumns)
    {
        sheet.FieldTitle = item is IStoredProcedure ? "Parameter" : "Field";
        sheet.Fields = item switch
        {
            ITable table => table.Columns.Select(column => CreateField(table, column, uniqueColumns.Contains(column))).ToList(),
            IView view => view.Columns.Select(column => new DocumentedFieldDto { Name = column.Name, DataType = column.DataType }).ToList(),
            IStoredProcedure procedure => procedure.Parameters.Select(CreateField).ToList(),
            _ => []
        };
        sheet.HasRules = sheet.Fields.Any(field => field.Rules.Length > 0);
        sheet.FieldCountText = sheet.Fields.Count == 0 ? "" : Count(sheet.Fields.Count, sheet.FieldTitle.ToLowerInvariant());
    }

    private static bool IsInPrimaryKey(ITable table, IColumn column) => table.PrimaryKey?.Columns.Contains(column) == true;

    private static bool IsLink(ITable table, IColumn column) => table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column));

    private static DocumentedFieldDto CreateField(ITable table, IColumn column, bool isUnique)
    {
        var isInPrimaryKey = IsInPrimaryKey(table, column);
        var isLink = IsLink(table, column);
        var rules = new List<string>();
        if (isInPrimaryKey)
            rules.Add("primary key");
        if (isLink)
            rules.Add("link");
        if (column.IsComputed)
            rules.Add(column.ComputedExpression is { } expression ? $"computed: {GetExpression(expression)}" : "computed");
        else if (!isInPrimaryKey)
            rules.Add(column.IsNullable ? "optional" : "required");
        if (isUnique)
            rules.Add("unique");
        if (column.IsAutoIncrement)
            rules.Add("automatic number");
        else if (column.DefaultExpression is { } value)
            rules.Add($"default {GetExpression(value)}");
        return new DocumentedFieldDto { Name = column.Name, DataType = column.DataType, Rules = Capitalize(string.Join(", ", rules)), IsKey = isInPrimaryKey || isLink };
    }

    private static DocumentedFieldDto CreateField(IProcedureParameter parameter) => new()
    {
        Name = parameter.Name,
        DataType = parameter.DataType,
        Rules = parameter.Direction switch
        {
            ParameterDirectionEnum.Output => "Output",
            ParameterDirectionEnum.InputOutput => "Input and output",
            _ => "Input"
        }
    };

    /// <summary>For example "by CustomerId and by PayerId".</summary>
    internal static string GetKeyText(IEnumerable<IForeignKey> keys)
    {
        var names = keys.Select(key => string.Join(", ", key.ColumnPairs.Select(pair => pair.SourceColumn.Name))).Where(name => name.Length > 0).ToList();
        return names.Count == 0 ? "" : $"by {string.Join(" and by ", names)}";
    }

    #endregion

    #region SQL text and notices

    internal static string GetSqlText(object item) => (item as IDependentObject)?.Definition ?? (item as ISpecificObject)?.Definition ?? "";

    /// <summary>What the analysis could not read about an object.</summary>
    internal static IList<string> GetNotices(object item, string objectType)
    {
        var notices = new List<string>();
        if (item is IFunction)
            notices.Add("The analysis does not read the parameters of the functions.");
        if (item is IDependentObject { Definition: null } or ISpecificObject { IsDefinitionReadable: false })
            notices.Add($"The SQL text of this {objectType} cannot be read.");
        if (item is IDependentObject { Dependencies: null } source)
            notices.Add($"What this {objectType} uses is not known. {source.DependenciesError ?? "Analyze the database again to read it."}");
        return notices;
    }

    #endregion

    #region Technical details

    internal static IList<KeyValuePair<string, string>> GetProperties(object item) =>
        item is ISpecificObject specific ? specific.Properties.Select(property => KeyValuePair.Create(property.Name, GetValue(property))).ToList() : [];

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

    // The fields already say which ones are in a key. Only the characteristics that depend on the type of database are missing.
    private static IList<TechnicalDetailDto> CreateDetails(ITable table, Func<object, string> getName) =>
    [
        .. table.SpecificProperties.Select(property => CreateDetail("Table detail", property.Name, GetValue(property))),
        .. new[] { table.PrimaryKey }.OfType<IPrimaryKey>().Where(key => key.SpecificProperties.Count > 0).Select(key => CreateDetail("Primary key", key.Name, AddProperties("", key))),
        .. table.ForeignKeys.Where(key => key.SpecificProperties.Count > 0).Select(key => CreateDetail("Foreign key", key.Name, AddProperties($"to {getName(key.ReferencedTable)}", key))),
        .. table.Indexes.Select(CreateDetail),
        .. table.UniqueConstraints.Select(constraint => CreateDetail("Unique constraint", constraint.Name, AddProperties($"on {string.Join(", ", constraint.Columns.Select(column => column.Name))}", constraint))),
        .. table.CheckConstraints.Select(constraint => CreateDetail("Check", constraint.Name, AddProperties(constraint.Expression is { } expression ? GetExpression(expression) : "", constraint))),
        .. table.Triggers.Select(CreateDetail),
        .. table.Columns.Where(column => column.SpecificProperties.Count > 0).Select(column => CreateDetail("Field detail", column.Name, AddProperties("", column)))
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
            parts.Add(index.FilterExpression is { } filter ? $"only where {GetExpression(filter)}" : "only for some rows");
        return CreateDetail("Index", index.Name, AddProperties(string.Join(", ", parts), index));
    }

    private static string GetColumnText(IIndexColumn item) =>
        $"{item.Column?.Name ?? (item.Expression is { } sql ? GetExpression(sql) : "an expression")}{(item.IsDescending ? " descending" : "")}";

    private static TechnicalDetailDto CreateDetail(ITrigger trigger)
    {
        var timing = trigger.Timing switch
        {
            TriggerTimingEnum.Before => "before ",
            TriggerTimingEnum.After => "after ",
            TriggerTimingEnum.InsteadOf => "instead of ",
            _ => ""
        };
        var start = trigger.Events.Count == 0 ? "" : $"{timing}{string.Join(" or ", trigger.Events.Select(item => item.ToString().ToLowerInvariant()))}";
        return CreateDetail("Trigger", trigger.Name, string.Join(", ", new[] { start, trigger.IsEnabled ? "" : "disabled" }.Where(part => part.Length > 0)));
    }

    private static string GetValue(ISpecificProperty property) => property.IsReadable ? property.Value ?? "" : "not given by the database";

    /// <summary>Completes an explanation with the characteristics that the other types of databases may not have.</summary>
    private static string AddProperties(string explanation, ISpecificDetails owner) =>
        string.Join("; ", owner.SpecificProperties.Select(property => $"{Uncapitalize(property.Name)}: {GetValue(property)}").Prepend(explanation).Where(part => part.Length > 0));

    #endregion
}
