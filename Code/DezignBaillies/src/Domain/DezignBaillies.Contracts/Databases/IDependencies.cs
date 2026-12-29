namespace DezignBaillies.Contracts.Databases;

/// <summary>What the SQL text of an object uses in its own database, directly or not.</summary>
public interface IDependencies
{
    IList<ITable> Tables { get; set; }

    /// <summary>
    /// Columns that the SQL text uses in the tables above, even in a calculation or a condition. All of them for "SELECT *".
    /// A list is null when it cannot be complete. A table is absent when its columns were not searched, for example by an older version.
    /// </summary>
    IDictionary<ITable, IList<IColumn>?> UsedColumns { get; set; }

    /// <summary>These views use other tables in turn. Empty when the tables above already contain them.</summary>
    IList<IView> Views { get; set; }

    /// <summary>These procedures use other tables in turn. A procedure can call itself.</summary>
    IList<IStoredProcedure> StoredProcedures { get; set; }

    /// <summary>These functions use other tables in turn. A function can call itself.</summary>
    IList<IFunction> Functions { get; set; }
}
