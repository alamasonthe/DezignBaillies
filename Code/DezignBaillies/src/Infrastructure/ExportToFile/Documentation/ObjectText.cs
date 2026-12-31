using System.Globalization;
using DezignBaillies.Contracts.Structure;

namespace ExportToFile.Documentation;

/// <summary>Says in words what the analysis read about one object, whatever the format of the file.</summary>
internal static class ObjectText
{
    #region Words

    internal static string Count(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}{(name.EndsWith('x') ? "es" : "s")}";

    internal static string Capitalize(string text) => text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    internal static string Uncapitalize(string text) => text.Length == 0 ? text : $"{char.ToLowerInvariant(text[0])}{text[1..]}";

    // The files can be read in another country, so the month is written in letters.
    internal static string? GetAnalysisText(DateTimeOffset? date, TimeProvider time) => date is { } known
        ? $"Analyzed on {TimeZoneInfo.ConvertTime(known, time.LocalTimeZone).ToString("d MMMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture)}" : null;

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

    internal static string GetFieldTitle(object item) => item is IStoredProcedure ? "Parameter" : "Field";

    /// <summary>For example "12 fields". Empty when there are none.</summary>
    internal static string GetFieldCount(object item, int count) => count == 0 ? "" : Count(count, GetFieldTitle(item).ToLowerInvariant());

    internal static bool IsKey(ITable table, IColumn column) => IsInPrimaryKey(table, column) || IsLink(table, column);

    private static bool IsInPrimaryKey(ITable table, IColumn column) => table.PrimaryKey?.Columns.Contains(column) == true;

    private static bool IsLink(ITable table, IColumn column) => table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column));

    /// <summary>What a field accepts, for example "Link, required".</summary>
    internal static string GetRules(ITable table, IColumn column, bool isUnique)
    {
        var isInPrimaryKey = IsInPrimaryKey(table, column);
        var rules = new List<string>();
        if (isInPrimaryKey)
            rules.Add("primary key");
        if (IsLink(table, column))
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
        return Capitalize(string.Join(", ", rules));
    }

    internal static string GetDirection(IProcedureParameter parameter) => parameter.Direction switch
    {
        ParameterDirectionEnum.Output => "Output",
        ParameterDirectionEnum.InputOutput => "Input and output",
        _ => "Input"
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

    internal static IList<(string Name, string Value)> GetProperties(object item) =>
        item is ISpecificObject specific ? specific.Properties.Select(property => (property.Name, GetValue(property))).ToList() : [];

    /// <summary>For example "3 indexes, 1 check, 1 trigger".</summary>
    internal static string GetSummary(IList<(string Category, string Name, string Explanation)> details) =>
        string.Join(", ", details.GroupBy(detail => detail.Category).Select(category => Count(category.Count(), category.Key.ToLowerInvariant())));

    // The fields already say which ones are in a key. Only the characteristics that depend on the type of database are missing.
    internal static IList<(string Category, string Name, string Explanation)> GetDetails(ITable table, Func<object, string> getName) =>
    [
        .. table.SpecificProperties.Select(property => ("Table detail", property.Name, GetValue(property))),
        .. new[] { table.PrimaryKey }.OfType<IPrimaryKey>().Where(key => key.SpecificProperties.Count > 0).Select(key => ("Primary key", key.Name ?? "", AddProperties("", key))),
        .. table.ForeignKeys.Where(key => key.SpecificProperties.Count > 0).Select(key => ("Foreign key", key.Name ?? "", AddProperties($"to {getName(key.ReferencedTable)}", key))),
        .. table.Indexes.Select(GetDetail),
        .. table.UniqueConstraints.Select(constraint => ("Unique constraint", constraint.Name ?? "", AddProperties($"on {string.Join(", ", constraint.Columns.Select(column => column.Name))}", constraint))),
        .. table.CheckConstraints.Select(constraint => ("Check", constraint.Name ?? "", AddProperties(constraint.Expression is { } expression ? GetExpression(expression) : "", constraint))),
        .. table.Triggers.Select(GetDetail),
        .. table.Columns.Where(column => column.SpecificProperties.Count > 0).Select(column => ("Field detail", column.Name, AddProperties("", column)))
    ];

    internal static IList<(string Category, string Name, string Explanation)> GetDetails(IView view) => [.. view.Indexes.Select(GetDetail), .. view.Triggers.Select(GetDetail)];

    private static (string Category, string Name, string Explanation) GetDetail(IIndex index)
    {
        var parts = new List<string>();
        if (index.IsUnique)
            parts.Add("unique");
        if (index.Columns.Count > 0)
            parts.Add($"on {string.Join(", ", index.Columns.Select(GetColumnText))}");
        if (index.IsFiltered)
            parts.Add(index.FilterExpression is { } filter ? $"only where {GetExpression(filter)}" : "only for some rows");
        return ("Index", index.Name, AddProperties(string.Join(", ", parts), index));
    }

    private static string GetColumnText(IIndexColumn item) =>
        $"{item.Column?.Name ?? (item.Expression is { } sql ? GetExpression(sql) : "an expression")}{(item.IsDescending ? " descending" : "")}";

    private static (string Category, string Name, string Explanation) GetDetail(ITrigger trigger)
    {
        var timing = trigger.Timing switch
        {
            TriggerTimingEnum.Before => "before ",
            TriggerTimingEnum.After => "after ",
            TriggerTimingEnum.InsteadOf => "instead of ",
            _ => ""
        };
        var start = trigger.Events.Count == 0 ? "" : $"{timing}{string.Join(" or ", trigger.Events.Select(item => item.ToString().ToLowerInvariant()))}";
        return ("Trigger", trigger.Name, string.Join(", ", new[] { start, trigger.IsEnabled ? "" : "disabled" }.Where(part => part.Length > 0)));
    }

    private static string GetValue(ISpecificProperty property) => property.IsReadable ? property.Value ?? "" : "not given by the database";

    /// <summary>Completes an explanation with the characteristics that the other types of databases may not have.</summary>
    private static string AddProperties(string explanation, ISpecificDetails owner) =>
        string.Join("; ", owner.SpecificProperties.Select(property => $"{Uncapitalize(property.Name)}: {GetValue(property)}").Prepend(explanation).Where(part => part.Length > 0));

    #endregion
}
