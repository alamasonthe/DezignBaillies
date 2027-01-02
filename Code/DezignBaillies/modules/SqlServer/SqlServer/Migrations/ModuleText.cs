using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace SqlServer.Migrations;

/// <summary>
/// Adapts the SQL text of a view, of a procedure, of a function or of a trigger. SQL Server keeps the text as it was written: without its schema when
/// the user did not give it, and with its first name when the object was renamed.
/// </summary>
internal class ModuleText
{
    private string Text { get; set; }
    private int CreateStart { get; set; }
    private SchemaObjectName? Name { get; set; }
    private SchemaObjectName? Target { get; set; }

    /// <summary>What a function returns: a value, a query or a table. Changing it needs another function.</summary>
    internal string? ReturnKind { get; set; }

    internal bool IsReadable => Name is not null;

    internal ModuleText(string text)
    {
        Text = text;
        var script = SqlSyntax.CreateParser().Parse(new StringReader(text), out var errors) as TSqlScript;
        if (errors.Count > 0 || script?.Batches is not [{ Statements: [var statement] }])
            return;

        (Name, Target) = statement switch
        {
            ViewStatementBody view => (view.SchemaObjectName, null),
            ProcedureStatementBody procedure => (procedure.ProcedureReference.Name, null),
            FunctionStatementBody function => (function.Name, null),
            TriggerStatementBody trigger => (trigger.Name, trigger.TriggerObject.Name),
            _ => ((SchemaObjectName?)null, (SchemaObjectName?)null)
        };
        ReturnKind = (statement as FunctionStatementBody)?.ReturnType?.GetType().Name;
        if (script.ScriptTokenStream.FirstOrDefault(token => token.TokenType == TSqlTokenType.Create) is { } create)
            CreateStart = create.Offset;
        else
            Name = null;
    }

    // Without schema, the name means the default one of the user, almost always this one. The text then stays the same as in the model.
    private static string DefaultSchema { get; set; } = "dbo";

    /// <summary>The name in the text when the object was renamed after its creation, or null.</summary>
    internal string? GetOldName(string name) => Name is null || SqlText.AreSame(Name.BaseIdentifier.Value, name) ? null : Name.BaseIdentifier.Value;

    /// <param name="targetSchemaName">Schema of the table or of the view of a trigger, or null.</param>
    internal string Write(bool isAlter, string? schemaName, string name, string? targetSchemaName = null)
    {
        var text = Text;

        // From the end, so that the positions of the other parts do not move.
        if (Target is { SchemaIdentifier: null } && targetSchemaName is not null && !SqlText.AreSame(targetSchemaName, DefaultSchema))
            text = Replace(text, Target, SqlText.GetName(targetSchemaName, Target.BaseIdentifier.Value));
        if (Name is not null && (!SqlText.AreSame(Name.BaseIdentifier.Value, name) || (schemaName is not null && !SqlText.AreSame(Name.SchemaIdentifier?.Value ?? DefaultSchema, schemaName))))
            text = Replace(text, Name, SqlText.GetName(schemaName, name));
        if (isAlter)
            text = $"{text[..CreateStart]}ALTER{text[(CreateStart + "CREATE".Length)..]}";
        return text.Trim();
    }

    private static string Replace(string text, TSqlFragment fragment, string value) =>
        $"{text[..fragment.StartOffset]}{value}{text[(fragment.StartOffset + fragment.FragmentLength)..]}";
}
