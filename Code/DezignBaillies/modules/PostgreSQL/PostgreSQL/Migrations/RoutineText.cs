using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>The parts of the SQL text of a function or of a procedure, as PostgreSQL writes it.</summary>
internal class RoutineText
{
    private IDependentObject Routine { get; set; }

    /// <summary>Name with its schema and the quotation marks that it needs.</summary>
    private string FullName { get; set; }

    /// <summary>Name without the types that distinguish several routines.</summary>
    internal string Name { get; set; }

    /// <summary>The parameters with their names and their default values, and the type of the result.</summary>
    internal string Header { get; set; } = "";

    private IList<string> Arguments { get; set; } = [];

    // The analysis adds these types to the name only when several routines share it.
    private IList<string>? NamedTypes { get; set; }

    internal RoutineText(IDependentObject routine)
    {
        Routine = routine;
        Name = routine.Name;
        FullName = SqlText.GetName(routine.SchemaName, routine.Name);
        var prefix = $"CREATE OR REPLACE {Kind} ";
        if (routine.Definition is not { } definition || !definition.StartsWith(prefix, StringComparison.Ordinal))
        {
            // An aggregate has no SQL text.
            if (routine.Name.EndsWith(')') && routine.Name.IndexOf('(') is > 0 and var position)
                SetName(routine.Name[..position]);
            return;
        }

        var start = SqlText.FindOutside(definition, "(", prefix.Length);
        FullName = definition[prefix.Length..start];
        var name = FullName[(SqlText.FindOutside(FullName, ".") + 1)..];
        SetName(name.StartsWith('"') ? name[1..^1].Replace("\"\"", "\"") : name);
        var end = SqlText.FindOutside(definition, ")", start + 1);
        Arguments = SqlText.Split(definition[(start + 1)..end]);
        Header = definition[start..Math.Max(end, definition.IndexOf("\n LANGUAGE ", end, StringComparison.Ordinal))];
    }

    private void SetName(string name)
    {
        Name = name;
        FullName = Routine.Definition is null ? SqlText.GetName(Routine.SchemaName, name) : FullName;
        if (Routine.Name.Length > name.Length + 1 && Routine.Name.StartsWith($"{name}(", StringComparison.Ordinal) && Routine.Name.EndsWith(')'))
            NamedTypes = SqlText.Split(Routine.Name[(name.Length + 1)..^1]);
    }

    internal string Kind => Routine is IStoredProcedure ? "PROCEDURE" : "FUNCTION";

    /// <summary>PostgreSQL follows the objects that such a body uses. Any other body is only a text for it.</summary>
    private bool IsBodyFollowed => Routine.DependenciesError is null;

    /// <summary>SQL that names all that PostgreSQL needs when it creates this routine.</summary>
    internal string References => IsBodyFollowed ? Routine.Definition ?? "" : Header;

    /// <summary>Tells whether these two routines, whose names are the same, also have the same parameters.</summary>
    internal bool HasSameTypes(RoutineText other) => NamedTypes is { } types ? other.NamedTypes is { } others ? types.SequenceEqual(others) : other.HasTypes(types)
        : other.NamedTypes is { } otherTypes ? HasTypes(otherTypes) : Routine.Definition is not null && Arguments.Select(RemoveDefault).SequenceEqual(other.Arguments.Select(RemoveDefault));

    // The name of a parameter comes before its type.
    private bool HasTypes(IList<string> types)
    {
        var inputs = Arguments.Select(RemoveDefault).Where(argument => !argument.StartsWith("OUT ", StringComparison.Ordinal)).ToList();
        return Routine.Definition is not null && inputs.Count == types.Count && inputs.Zip(types).All(pair => pair.First == pair.Second || pair.First.EndsWith($" {pair.Second}", StringComparison.Ordinal));
    }

    private static string RemoveDefault(string argument) => SqlText.FindOutside(argument, " DEFAULT ") is >= 0 and var end ? argument[..end] : argument;

    /// <summary>"Or replace" is only for a routine that exists. A new one must never take the place of another.</summary>
    internal string GetCreation(bool isReplaced)
    {
        var definition = Routine.Definition!;
        return SqlText.End(isReplaced ? definition : $"CREATE {definition["CREATE OR REPLACE ".Length..]}");
    }

    internal string GetDeletion() => Routine.Definition is not null ? $"DROP {Kind} {FullName}({string.Join(", ", Arguments.Select(RemoveDefault))});"
        : $"DROP ROUTINE {FullName}{(NamedTypes is null ? "" : $"({string.Join(", ", NamedTypes)})")};";
}
