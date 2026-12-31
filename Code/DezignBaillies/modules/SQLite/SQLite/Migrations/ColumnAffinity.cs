namespace SQLite.Migrations;

/// <summary>The rules of SQLite that give the kind of values of a column from the words of its type (datatype3, section 3.1).</summary>
internal static class ColumnAffinity
{
    private static string Get(string type)
    {
        var words = type.ToUpperInvariant();
        return words.Contains("INT") ? "INTEGER"
            : words.Contains("CHAR") || words.Contains("CLOB") || words.Contains("TEXT") ? "TEXT"
            : words.Contains("BLOB") || words.Length == 0 ? "BLOB"
            : words.Contains("REAL") || words.Contains("FLOA") || words.Contains("DOUB") ? "REAL"
            : "NUMERIC";
    }

    /// <summary>The values of the first type stay the same in a column of the second one.</summary>
    internal static bool KeepsValues(string present, string next)
    {
        var (first, second) = (Get(present), Get(next));
        return first == second || second == "BLOB" || (first, second) is ("INTEGER", "NUMERIC") or ("NUMERIC", "INTEGER");
    }
}
