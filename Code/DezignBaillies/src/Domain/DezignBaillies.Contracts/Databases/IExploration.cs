namespace DezignBaillies.Contracts.Databases;

/// <summary>Path of the user in a database: a start table with some levels of neighbors, then the tables expanded one by one.</summary>
public interface IExploration
{
    ITable StartTable { get; set; }
    int Levels { get; set; }

    /// <summary>Tables whose direct neighbors were added by the user.</summary>
    IList<ITable> ExpandedTables { get; set; }
}
