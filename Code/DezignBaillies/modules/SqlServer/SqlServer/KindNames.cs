namespace SqlServer;

/// <summary>The kinds of objects that only SQL Server has and that a script can create.</summary>
internal static class KindNames
{
    internal static string Sequence { get; set; } = "Sequence";
    internal static string Synonym { get; set; } = "Synonym";
    internal static string Type { get; set; } = "Type";
    internal static string DatabaseTrigger { get; set; } = "Database trigger";
}
