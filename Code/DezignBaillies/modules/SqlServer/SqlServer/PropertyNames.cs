namespace SqlServer;

/// <summary>Names and values of the properties that the domain does not describe. The reading writes them and the scripts use them.</summary>
internal static class PropertyNames
{
    internal static string AutoIncrementStart { get; set; } = "Auto-increment start";
    internal static string AutoIncrementStep { get; set; } = "Auto-increment step";
    internal static string IsStored { get; set; } = "Calculation is stored";
    internal static string Collation { get; set; } = "Collation";
    internal static string IndexKind { get; set; } = "Index kind";
    internal static string Enabled { get; set; } = "Enabled";
    internal static string AllRowsChecked { get; set; } = "All the rows were checked";
    internal static string IncludedColumns { get; set; } = "Included columns";
    internal static string PeriodColumns { get; set; } = "Period columns";
    internal static string HistoryTable { get; set; } = "History table";

    /// <summary>On a history table whose name SQL Server chose: the table that has this history.</summary>
    internal static string CurrentTable { get; set; } = "Current table";

    /// <summary>On a constraint whose name SQL Server chose.</summary>
    internal static string NameGenerated { get; set; } = "Name chosen by the database";
    internal static string DataType { get; set; } = "Data type";
    internal static string Start { get; set; } = "Start";
    internal static string Increment { get; set; } = "Increment";
    internal static string Minimum { get; set; } = "Minimum";
    internal static string Maximum { get; set; } = "Maximum";
    internal static string StartsAgain { get; set; } = "Starts again after the last number";
    internal static string Cache { get; set; } = "Cache";
    internal static string Target { get; set; } = "Target";
    internal static string Kind { get; set; } = "Kind";
    internal static string BaseType { get; set; } = "Base type";
    internal static string AcceptsNull { get; set; } = "Accepts NULL";

    /// <summary>The names in the analyses that an older version saved, by present name.</summary>
    internal static IDictionary<string, string> OldNames { get; set; } = new Dictionary<string, string>
    {
        [IncludedColumns] = "Included fields",
        [PeriodColumns] = "Period fields",
        [CurrentTable] = "CreatedFor"
    };

    /// <summary>Shown instead of a name that is not the same in each database, and never means anything.</summary>
    internal static string GeneratedName { get; set; } = "Chosen by the database";

    internal static string AliasType { get; set; } = "Alias type";
    internal static string TableType { get; set; } = "Table type";
    internal static string DefaultSize { get; set; } = "Default size";
}
