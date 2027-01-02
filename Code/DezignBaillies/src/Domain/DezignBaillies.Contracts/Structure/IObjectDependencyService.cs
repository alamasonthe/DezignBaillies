namespace DezignBaillies.Contracts.Structure;

/// <summary>Follows the links between the views, the stored procedures, the functions and the tables of a structure.</summary>
public interface IObjectDependencyService
{
    /// <summary>Returns the tables that a view, a stored procedure or a function uses, directly or through the other objects that it uses.</summary>
    /// <returns>Each table once, or null when the tables of one of these objects are not known.</returns>
    IList<ITable>? FindTables(IDependentObject source);

    /// <summary>Returns the columns that a view, a stored procedure or a function uses, directly or through the other objects that it uses.</summary>
    /// <returns>
    /// The known tables. As in <see cref="IDependencies.ColumnUsages"/>, the list of a table is null when it cannot be complete,
    /// and a table is absent when its columns were not searched.
    /// </returns>
    IDictionary<ITable, IList<IColumn>?> FindColumnUsages(IDependentObject source);

    /// <summary>
    /// Returns the views, the stored procedures and the functions that use each table, directly or through other objects.
    /// The shortest way to a table is kept. An object that uses something unknown is listed with the tables that are known.
    /// </summary>
    /// <returns>Only the tables that are used, with each object once.</returns>
    IDictionary<ITable, IList<ITableUsage>> FindTableUsages(IDatabaseStructure structure);
}
