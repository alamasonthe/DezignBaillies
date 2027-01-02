using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>Moves from table to table in the structure of a database.</summary>
public interface ITableExplorationService
{
    /// <summary>Starts from a table with its direct neighbors.</summary>
    ITableExploration Start(ITable table);

    /// <summary>Starts from some tables, without their neighbors.</summary>
    ITableExploration Start(IList<ITable> tables);

    /// <summary>
    /// Adds the direct neighbors of a table, or removes the ones it added when it is already expanded.
    /// A table brought by another way stays.
    /// </summary>
    /// <returns>A new exploration, or null when this table has nothing to add or to remove.</returns>
    ITableExploration? Toggle(IDatabaseStructure structure, ITableExploration exploration, ITable table);

    /// <summary>
    /// Changes the start tables and the kept tables. The other choices of the user stay,
    /// except the expanded tables that nothing makes visible any more.
    /// </summary>
    /// <returns>A new exploration, or null when no table remains.</returns>
    ITableExploration? ChangeTables(IDatabaseStructure structure, ITableExploration exploration, IList<ITable> startTables, IList<ITable> keptTables);

    /// <summary>Finds the same tables, by schema and name, in the structure of a new analysis.</summary>
    /// <returns>The exploration without the missing tables, or null when all its start tables and kept tables are missing.</returns>
    ITableExploration? Renew(IDatabaseStructure structure, ITableExploration exploration);

    /// <summary>Returns the tables that an exploration shows.</summary>
    ISet<ITable> FindVisibleTables(IDatabaseStructure structure, ITableExploration exploration);

    /// <summary>Returns the visible tables that can show more neighbors, or hide the ones they added.</summary>
    IList<ITable> FindExplorableTables(IDatabaseStructure structure, ITableExploration exploration);
}
