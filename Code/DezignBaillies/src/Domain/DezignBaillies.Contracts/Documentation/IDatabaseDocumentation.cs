using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Documentation;

/// <summary>What is known about a whole database: what its analysis read, and what this reading implies.</summary>
public interface IDatabaseDocumentation
{
    string DatabaseName { get; set; }

    /// <summary>For example "SQL Server", or null when it is not known.</summary>
    string? DatabaseManagementSystem { get; set; }

    /// <summary>When the structure was read, or null when it is not known.</summary>
    DateTimeOffset? AnalyzedAt { get; set; }

    IDatabaseStructure Structure { get; set; }

    /// <summary>The objects belong to several schemas, so two of them can have the same name.</summary>
    bool HasSeveralSchemas { get; set; }

    /// <summary>The foreign keys that reference each table, with the table that contains them. A table can reference itself.</summary>
    IDictionary<ITable, IList<(ITable Source, IForeignKey ForeignKey)>> References { get; set; }

    /// <summary>The views, the procedures and the functions that use each table, directly or through other objects.</summary>
    IDictionary<ITable, IList<ITableUsage>> TableUsages { get; set; }

    /// <summary>The columns that never have the same value twice by themselves. The primary keys are not listed.</summary>
    ISet<IColumn> UniqueColumns { get; set; }

    /// <summary>The views, the procedures and the functions whose tables are not all known.</summary>
    IList<IDependentObject> ObjectsWithUnknownTables { get; set; }
}
