namespace SQLite;

/// <summary>Names of the details that only SQLite has. The analysis writes them, and the migration script reads them.</summary>
internal static class PropertyNames
{
    internal static string Collation { get; set; } = "Collation";
    internal static string IsStored { get; set; } = "Calculation is stored";
    internal static string IsStrict { get; set; } = "STRICT";
    internal static string IsWithoutRowId { get; set; } = "WITHOUT ROWID";
    internal static string OnConflict { get; set; } = "ON CONFLICT";

    /// <summary>The rule of a foreign key can wait for the end of the transaction.</summary>
    internal static string IsDeferred { get; set; } = "Can be checked later";

    /// <summary>The module of a virtual table, with its arguments.</summary>
    internal static string VirtualTable { get; set; } = "Virtual table";
}
