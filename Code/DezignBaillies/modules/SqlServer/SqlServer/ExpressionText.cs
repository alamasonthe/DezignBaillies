using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace SqlServer;

/// <summary>SQL Server keeps an expression between parentheses that the user did not write, for example ((0)) for 0.</summary>
internal static class ExpressionText
{
    /// <summary>The expression alone. The parentheses inside it stay, for example in (1)+(2).</summary>
    /// <returns>The same text when it is not an expression, for example the command of a default that is a separate object.</returns>
    internal static string? RemoveParentheses(string? sql)
    {
        if (sql is null)
            return null;

        var parser = SqlSyntax.CreateParser();
        TSqlFragment? expression = parser.ParseExpression(new StringReader(sql), out var errors);
        if (errors.Count > 0)
            expression = parser.ParseBooleanExpression(new StringReader(sql), out errors);
        if (errors.Count > 0)
            return sql;

        // A comment around the expression would be lost, so its parentheses stay.
        var text = sql;
        while (GetContent(expression) is { } content && sql.Substring(content.StartOffset, content.FragmentLength) is var inner && text.Trim()[1..^1].Trim() == inner)
            (expression, text) = (content, inner);
        return text;
    }

    private static TSqlFragment? GetContent(TSqlFragment? expression) => expression switch
    {
        ParenthesisExpression item => item.Expression,
        BooleanParenthesisExpression item => item.Expression,
        _ => null
    };
}
