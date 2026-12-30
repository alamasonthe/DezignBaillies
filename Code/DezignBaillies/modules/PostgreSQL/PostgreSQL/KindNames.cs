namespace PostgreSQL;

/// <summary>The kinds of objects that not all the databases have. The reading writes them and the scripts use them.</summary>
internal static class KindNames
{
    internal static string Sequence { get; set; } = "Sequence";
    internal static string Type { get; set; } = "Type";
    internal static string ExclusionConstraint { get; set; } = "Exclusion constraint";
    internal static string Rule { get; set; } = "Rule";
    internal static string Policy { get; set; } = "Row security policy";
    internal static string Extension { get; set; } = "Extension";
    internal static string EventTrigger { get; set; } = "Event trigger";
}
