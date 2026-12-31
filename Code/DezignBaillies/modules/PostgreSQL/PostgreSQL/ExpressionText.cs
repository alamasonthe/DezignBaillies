using PostgreSQL.Migrations;

namespace PostgreSQL;

/// <summary>PostgreSQL gives a calculation or a condition between parentheses that the user did not write, for example (price * 2).</summary>
internal static class ExpressionText
{
    /// <summary>The expression alone. The parentheses inside it stay, for example in (a + 1) * (b + 1).</summary>
    internal static string? RemoveParentheses(string? sql)
    {
        while (sql?.StartsWith('(') == true && SqlText.FindOutside(sql, ")", 1) == sql.Length - 1)
            sql = sql[1..^1].Trim();
        return sql;
    }
}
