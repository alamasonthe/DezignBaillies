using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>Path of the user in a database: the start tables, then the tables expanded one by one.</summary>
public interface ITableExploration
{
    /// <summary>One table, or the tables of a perspective or of a view. They always stay visible. Empty when only the kept tables are shown.</summary>
    IList<ITable> StartTables { get; set; }

    /// <summary>Tables of the perspective being edited. They stay visible too.</summary>
    IList<ITable> KeptTables { get; set; }

    /// <summary>Tables whose direct neighbors are shown: the tables they reference and the tables that reference them.</summary>
    IList<ITable> ExpandedTables { get; set; }
}
