namespace PostgreSQL.Migrations;

/// <summary>A key, a constraint, an index, a trigger, a rule or a policy: what a script deletes and creates in one command.</summary>
internal class TablePart
{
    /// <summary>The object of the structure that this part describes.</summary>
    internal required object Source { get; set; }

    internal required string Kind { get; set; }
    internal required string Name { get; set; }

    /// <summary>Table or view that contains it, with its schema.</summary>
    internal required string OwnerName { get; set; }

    internal required string Creation { get; set; }
    internal required string Deletion { get; set; }

    /// <summary>What follows the name of a constraint, which can also be inside CREATE TABLE. Null for the other parts.</summary>
    internal string? ConstraintText { get; set; }

    /// <summary>Command that disables it after its creation, or null when it is enabled.</summary>
    internal string? Disabling { get; set; }

    internal string? Enabling { get; set; }

    /// <summary>It comes after all the tables and the views, because it can use several of them.</summary>
    internal bool IsLate { get; set; }

    /// <summary>What the existing rows can prevent, or null.</summary>
    internal string? Risk { get; set; }

    /// <summary>The columns whose values are unique thanks to it. Empty when a foreign key cannot reference them.</summary>
    internal IList<string> KeyColumns { get; set; } = [];

    internal string Description => $"{Kind} {SqlText.Quote(Name)} of {OwnerName}";
}
