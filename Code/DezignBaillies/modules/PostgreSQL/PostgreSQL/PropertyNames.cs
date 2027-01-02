namespace PostgreSQL;

/// <summary>Names and values of the properties that the domain does not describe. The reading writes them and the scripts use them.</summary>
internal static class PropertyNames
{
    internal static string Kind { get; set; } = "Kind";
    internal static string PartitionKey { get; set; } = "Partition key";
    internal static string InheritsFrom { get; set; } = "Inherits from";
    internal static string PartitionOf { get; set; } = "Partition of";
    internal static string PartitionRows { get; set; } = "Rows of the partition";
    internal static string SafeAfterCrash { get; set; } = "Safe after a crash";
    internal static string RowSecurity { get; set; } = "Row security";
    internal static string StorageOptions { get; set; } = "Storage options";
    internal static string AutoIncrementKind { get; set; } = "Auto-increment kind";
    internal static string AutoIncrementStart { get; set; } = "Auto-increment start";
    internal static string AutoIncrementStep { get; set; } = "Auto-increment step";
    internal static string IsStored { get; set; } = "Calculation is stored";
    internal static string Collation { get; set; } = "Collation";
    internal static string CheckedLater { get; set; } = "Can be checked later";
    internal static string IncludedColumns { get; set; } = "Included columns";
    internal static string EqualNulls { get; set; } = "NULL values are equal";
    internal static string EndsWithPeriod { get; set; } = "The last column is a period";
    internal static string DeleteActionColumns { get; set; } = "Columns changed by ON DELETE";
    internal static string OtherEvent { get; set; } = "Other event";
    internal static string Match { get; set; } = "MATCH";
    internal static string Enabled { get; set; } = "Enabled";
    internal static string AllRowsChecked { get; set; } = "All the rows were checked";
    internal static string Inherited { get; set; } = "Also for the inherited tables";
    internal static string IndexKind { get; set; } = "Index kind";
    internal static string CanBeUsed { get; set; } = "Can be used";
    internal static string DataType { get; set; } = "Data type";
    internal static string Start { get; set; } = "Start";
    internal static string Increment { get; set; } = "Increment";
    internal static string Minimum { get; set; } = "Minimum";
    internal static string Maximum { get; set; } = "Maximum";
    internal static string StartsAgain { get; set; } = "Starts again after the last number";
    internal static string Cache { get; set; } = "Cache";
    internal static string Values { get; set; } = "Values";
    internal static string Attributes { get; set; } = "Attributes";
    internal static string BaseType { get; set; } = "Base type";
    internal static string AcceptsNull { get; set; } = "Accepts NULL";
    internal static string DefaultValue { get; set; } = "Default value";
    internal static string CheckConstraint { get; set; } = "Check constraint";
    internal static string LimitType { get; set; } = "Type of the limits";
    internal static string Condition { get; set; } = "Condition";
    internal static string Statements { get; set; } = "Statements";
    internal static string Roles { get; set; } = "Roles";
    internal static string SeveralPolicies { get; set; } = "With several policies";
    internal static string VisibleRows { get; set; } = "Visible rows";
    internal static string AcceptedRows { get; set; } = "Accepted rows";
    internal static string Version { get; set; } = "Version";
    internal static string Schema { get; set; } = "Schema";
    internal static string Event { get; set; } = "Event";
    internal static string Function { get; set; } = "Function";
    internal static string OnlyFor { get; set; } = "Only for";

    /// <summary>The names in the analyses that an older version saved, by present name.</summary>
    internal static IDictionary<string, string> OldNames { get; set; } = new Dictionary<string, string>
    {
        [IncludedColumns] = "Included fields",
        [EndsWithPeriod] = "The last field is a period",
        [DeleteActionColumns] = "Fields changed by ON DELETE",
        [Attributes] = "Fields"
    };

    internal static string ForeignTable { get; set; } = "Foreign table";
    internal static string PartitionedTable { get; set; } = "Partitioned table";
    internal static string Enumeration { get; set; } = "Enumeration";
    internal static string CompositeType { get; set; } = "Composite type";
    internal static string Domain { get; set; } = "Domain";
    internal static string Range { get; set; } = "Range";
    internal static string DeferredLater { get; set; } = "Yes, at the end of the transaction by default";
    internal static string DeferrableOnDemand { get; set; } = "Yes, on demand";
    internal static string ForcedRowSecurity { get; set; } = "Enabled, also for the owner";
    internal static string EnabledRowSecurity { get; set; } = "Enabled";
    internal static string GeneratedAlways { get; set; } = "GENERATED ALWAYS";
    internal static string GeneratedByDefault { get; set; } = "GENERATED BY DEFAULT";
    internal static string Serial { get; set; } = "Default value (serial)";
    internal static string EveryRole { get; set; } = "Everyone";
    internal static string AllStatements { get; set; } = "All";
    internal static string Permissive { get; set; } = "One is enough (PERMISSIVE)";
    internal static string Restrictive { get; set; } = "This one is always required (RESTRICTIVE)";
}
