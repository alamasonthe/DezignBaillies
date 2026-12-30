namespace SQLite;

/// <summary>
/// What SQLite only gives inside the text of a table. SQLite has already checked this text, and the words that start a constraint
/// cannot be names without quotes. Only these words are searched, never inside an expression.
/// </summary>
internal class TableText
{
    private static ISet<string> TableConstraints { get; set; } = CreateSet("CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK", "FOREIGN");
    private static ISet<string> OtherConstraints { get; set; } = CreateSet("PRIMARY", "UNIQUE", "NOT", "NULL", "DEFAULT", "COLLATE", "REFERENCES", "FOREIGN", "GENERATED", "AS");

    internal IList<(string? Name, string Expression)> Checks { get; set; } = [];
    internal IDictionary<string, string> Calculations { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>For each foreign key, in the order of the text, true when it is checked at the end of the transaction.</summary>
    internal IList<bool> DeferredForeignKeys { get; set; } = [];

    /// <summary>What replaces an error, for a column, or for the table when the name is empty. For example "IGNORE for NOT NULL". A key always belongs to the table.</summary>
    internal IList<(string ColumnName, string Action)> Conflicts { get; set; } = [];

    private static ISet<string> CreateSet(params IEnumerable<string> words) => words.ToHashSet(StringComparer.OrdinalIgnoreCase);

    // Returns null when the text is not the expected one.
    internal static TableText? Read(string sql)
    {
        var words = SqlWords.Read(sql).ToList();
        var position = words.FindIndex(word => word.Text == "(");
        if (position < 0)
            return null;

        var table = new TableText();
        var item = new List<(string Text, int Start, int End)>();
        for (position++; position < words.Count; position++)
        {
            var (text, start) = words[position];
            if (text is ")" or ",")
            {
                if (item.Count > 0)
                    table.ReadItem(sql, item);
                item.Clear();
                if (text == ")")
                    return table;
                continue;
            }

            // An expression between parentheses is a single word.
            var last = text == "(" ? FindEnd(words, position) : position;
            if (last < 0)
                return null;
            item.Add((text, start, words[last].Start + words[last].Text.Length));
            position = last;
        }

        return null;
    }

    private static int FindEnd(IList<(string Text, int Start)> words, int position)
    {
        var depth = 0;
        for (; position < words.Count; position++)
        {
            depth += words[position].Text switch { "(" => 1, ")" => -1, _ => 0 };
            if (depth == 0)
                return position;
        }

        return -1;
    }

    // An item is a column with its constraints, or some constraints of the table.
    private void ReadItem(string sql, IList<(string Text, int Start, int End)> words)
    {
        var columnName = TableConstraints.Contains(words[0].Text) ? "" : SqlWords.GetName(words[0].Text);
        string? constraintName = null;
        var rule = "";
        for (var index = columnName.Length == 0 ? 0 : 1; index < words.Count; index++)
        {
            (string Text, int Start, int End) next = index + 1 < words.Count ? words[index + 1] : ("", 0, 0);
            var word = words[index].Text.ToUpperInvariant();
            if (word == "CONSTRAINT")
            {
                constraintName = SqlWords.GetName(next.Text);
                index++;
                continue;
            }

            rule = GetRule(sql, word, next, columnName) ?? rule;
            if (word == "CHECK" && next.Text == "(")
                Checks.Add((constraintName, GetExpression(sql, next)));
            else if (word == "AS" && next.Text == "(")
                Calculations[columnName] = GetExpression(sql, next);
            else if (word == "REFERENCES")
                DeferredForeignKeys.Add(false);
            else if (word == "DEFERRABLE" && !Is(words, index - 1, "NOT") && Is(words, index + 1, "INITIALLY") && Is(words, index + 2, "DEFERRED") && DeferredForeignKeys.Count > 0)
                DeferredForeignKeys[^1] = true;
            else if (word == "CONFLICT" && Is(words, index - 1, "ON"))
                Conflicts.Add((rule == "NOT NULL" ? columnName : "", $"{next.Text.ToUpperInvariant()} for {rule}"));

            // The name belongs only to the constraint that follows it.
            if (word == "CHECK" || OtherConstraints.Contains(word))
                constraintName = null;
        }
    }

    // The rule that a word starts, or null.
    private static string? GetRule(string sql, string word, (string Text, int Start, int End) next, string columnName) => word switch
    {
        "PRIMARY" => "PRIMARY KEY",
        "NOT" => "NOT NULL",
        "UNIQUE" => $"UNIQUE ({(columnName.Length > 0 ? columnName : string.Join(", ", GetNames(GetExpression(sql, next))))})",
        "CHECK" => word,
        _ => null
    };

    // A collation or an order can follow each name.
    private static IEnumerable<string> GetNames(string list)
    {
        var words = SqlWords.Read(list).Select(word => word.Text).ToList();
        return words.Where((_, index) => index == 0 || words[index - 1] == ",").Select(SqlWords.GetName);
    }

    private static bool Is(IList<(string Text, int Start, int End)> words, int index, string expected) =>
        index >= 0 && index < words.Count && string.Equals(words[index].Text, expected, StringComparison.OrdinalIgnoreCase);

    private static string GetExpression(string sql, (string Text, int Start, int End) word) => sql[(word.Start + 1)..(word.End - 1)].Trim();
}
