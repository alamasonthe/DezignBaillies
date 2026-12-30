using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Diagrams;

public interface IDatabaseExplorationService
{
    /// <summary>Reads the saved structure of an analyzed database, without blocking the caller.</summary>
    Task<IDatabaseStructure> LoadStructureAsync(IDatabase database);

    /// <summary>
    /// Tells whether a database has too many tables to be drawn without a request of the user.
    /// The limit comes from the settings. It is 50 tables when it is missing or invalid.
    /// </summary>
    Task<bool> IsLargeAsync(IDatabaseStructure structure);

    /// <summary>Returns the columns to show when a database opens. It comes from the settings. All the columns are shown when it is missing or invalid.</summary>
    Task<ColumnDisplayEnum> GetDefaultColumnDisplayAsync();

    /// <summary>Starts from a table with its direct neighbors.</summary>
    IExploration Start(ITable table);

    /// <summary>Starts from some tables, without their neighbors.</summary>
    IExploration Start(IList<ITable> tables);

    /// <summary>Returns the tables that a view, a stored procedure or a function uses, directly or through the other objects that it uses.</summary>
    /// <returns>Each table once, or null when the tables of one of these objects are not known.</returns>
    IList<ITable>? FindTables(IDependentObject source);

    /// <summary>Returns the columns that a view, a stored procedure or a function uses, directly or through the other objects that it uses.</summary>
    /// <returns>
    /// The known tables. As in <see cref="IDependencies.UsedColumns"/>, the list of a table is null when it cannot be complete,
    /// and a table is absent when its columns were not searched.
    /// </returns>
    IDictionary<ITable, IList<IColumn>?> FindUsedColumns(IDependentObject source);

    /// <summary>
    /// Returns the views, the stored procedures and the functions that use each table, directly or through other objects.
    /// The shortest way to a table is kept. An object that uses something unknown is listed with the tables that are known.
    /// </summary>
    /// <returns>Only the tables that are used, with each object once.</returns>
    IDictionary<ITable, IList<ITableUser>> FindUsers(IDatabaseStructure structure);

    /// <summary>Returns the id of each table in the diagrams of this structure.</summary>
    IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure);

    /// <summary>
    /// Adds the direct neighbors of a table, or removes the ones it added when it is already expanded.
    /// A table brought by another way stays.
    /// </summary>
    /// <returns>A new exploration, or null when this table has nothing to add or to remove.</returns>
    IExploration? Toggle(IDatabaseStructure structure, IExploration exploration, string tableId);

    /// <summary>
    /// Changes the start tables and the kept tables. The other choices of the user stay,
    /// except the expanded tables that nothing makes visible any more.
    /// </summary>
    /// <returns>A new exploration, or null when no table remains.</returns>
    IExploration? ChangeTables(IDatabaseStructure structure, IExploration exploration, IList<ITable> startTables, IList<ITable> keptTables);

    /// <summary>Finds the same tables, by schema and name, in the structure of a new analysis.</summary>
    /// <returns>The exploration without the missing tables, or null when all its start tables and kept tables are missing.</returns>
    IExploration? Renew(IDatabaseStructure structure, IExploration exploration);

    /// <summary>Returns the explored tables and the foreign keys between them, or the entire database without exploration.</summary>
    /// <param name="structure">Structure of the database.</param>
    /// <param name="exploration">The explored tables, or null.</param>
    /// <param name="columns">The columns to show.</param>
    /// <param name="favorites">Favorite columns of the database, or null when they are not known: they have then no mark.</param>
    /// <param name="perspective">Tables of the present perspective and its favorite columns, or null. Only these tables can have its marks.</param>
    /// <param name="source">The view, the stored procedure or the function whose used columns are shown, or null. A table whose used columns are not known shows all of them.</param>
    IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective = null,
        IDependentObject? source = null);
}
