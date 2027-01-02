using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>Chooses the tables, the columns and the marks that a diagram shows.</summary>
public interface IDiagramContentService
{
    /// <summary>Returns the id of each table in the diagrams of this structure.</summary>
    IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure);

    /// <summary>Returns the explored tables and the foreign keys between them, or the entire database without exploration.</summary>
    /// <param name="structure">Structure of the database.</param>
    /// <param name="exploration">The explored tables, or null.</param>
    /// <param name="columns">The columns to show.</param>
    /// <param name="favorites">Favorite columns of the database, or null when they are not known: they have then no mark.</param>
    /// <param name="perspective">Tables of the present perspective and its favorite columns, or null. Only these tables can have its marks.</param>
    /// <param name="source">The view, the stored procedure or the function whose used columns are shown, or null. A table whose used columns are not known shows all of them.</param>
    IDiagramContent GetContent(IDatabaseStructure structure, ITableExploration? exploration, DiagramColumnDisplayEnum columns,
        ISet<(string? SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string? SchemaName, string TableName)> Tables, ISet<(string? SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective = null,
        IDependentObject? source = null);
}
