namespace DezignBaillies.Contracts.Databases;

/// <summary>Tables chosen by the user to understand one subject of a database.</summary>
public interface IPerspective
{
    int? Id { get; set; }
    string Name { get; set; }

    /// <summary>Tables by schema and name, because each analysis creates new tables.</summary>
    IList<(string SchemaName, string TableName)> Tables { get; set; }

    /// <summary>
    /// Favorite columns of this perspective only, by name for the same reason.
    /// They stay when their table leaves the perspective, and are found again when it returns.
    /// </summary>
    ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns { get; set; }
}
