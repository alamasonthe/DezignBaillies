namespace SqlServer;

/// <summary>The types of the objects that the domain does not describe.</summary>
internal static class SpecificDatabaseObjectTypeNames
{
    internal static string Sequence { get; set; } = "Sequence";
    internal static string Synonym { get; set; } = "Synonym";
    internal static string Type { get; set; } = "Type";
    internal static string DatabaseTrigger { get; set; } = "Database trigger";
    internal static string PartitionFunction { get; set; } = "Partition function";
    internal static string PartitionScheme { get; set; } = "Partition scheme";
}
