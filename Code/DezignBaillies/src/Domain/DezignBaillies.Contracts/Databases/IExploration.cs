namespace DezignBaillies.Contracts.Databases;

/// <summary>Path of the user in a database: the start tables with some levels of neighbors, then the tables expanded one by one.</summary>
public interface IExploration
{
    /// <summary>One table, or the tables of a perspective. They always stay visible. Empty when only the kept tables are shown.</summary>
    IList<ITable> StartTables { get; set; }
    int Levels { get; set; }

    /// <summary>Tables of the perspective being edited. They stay visible too, but the levels add no neighbors to them.</summary>
    IList<ITable> KeptTables { get; set; }

    /// <summary>Tables whose direct neighbors were added by the user.</summary>
    IList<ITable> ExpandedTables { get; set; }
}
