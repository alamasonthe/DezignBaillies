namespace SqlServer.Migrations;

/// <summary>How a column can become like the one of the reference.</summary>
internal enum ColumnChangeEnum
{
    /// <summary>Its type and its rule about NULL stay. Its default can still change.</summary>
    None,

    Alter,

    /// <summary>A computed column is deleted, then created again. It contains no data of its own.</summary>
    Rebuild,

    /// <summary>SQL Server needs another table, so the script leaves it to the user.</summary>
    Impossible
}
