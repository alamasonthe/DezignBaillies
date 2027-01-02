using System.Text;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Contributions;

/// <summary>
/// Contribution for one SQL dialect. It describes the dialect, so that its texts can be colored, and it can also check and write scripts and queries.
/// The case of the words does not matter.
/// </summary>
public interface ISqlSyntax
{
    IList<string> Keywords { get; set; }
    IList<string> Types { get; set; }

    /// <summary>Built-in functions. They are recognized only before a parenthesis.</summary>
    IList<string> Functions { get; set; }

    IList<ISqlSpan> Spans { get; set; }

    /// <summary>Characters that start a variable or a parameter.</summary>
    string VariablePrefixes { get; set; }

    /// <summary>Characters allowed in a name without delimiters, in addition to the letters and the digits.</summary>
    string NameCharacters { get; set; }

    /// <summary>Looks for the syntax errors of a script, without any database. It does not tell whether the objects exist.</summary>
    /// <returns>Empty when the syntax is correct, or null when this contribution cannot check a script.</returns>
    IList<ISqlError>? Check(string script);

    /// <summary>
    /// Writes the script that gives the chosen objects of the compared database the structure that they have in the reference.
    /// What the script cannot do is written in it as a comment, never left out.
    /// </summary>
    /// <returns>Null when this contribution cannot write such a script.</returns>
    string? WriteMigration(IDatabaseMigration migration);

    /// <summary>
    /// Writes the script that creates one table with its keys, its constraints and its indexes. What the script cannot do, and what it leaves to other
    /// scripts, for example the triggers, is written in it as a comment.
    /// </summary>
    /// <param name="structure">The structure that contains the table, because the table can use its other objects.</param>
    /// <returns>Null when this contribution cannot write such a script.</returns>
    string? WriteTableCreation(ITable table, IDatabaseStructure structure);

    /// <summary>Writes the query that reads the first rows of a table or of a view, in the order that the database chooses.</summary>
    /// <returns>Null when this contribution cannot write such a query.</returns>
    string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount);

    /// <summary>Encoding of a script file that the usual tools of this dialect read correctly.</summary>
    Encoding ScriptEncoding { get; set; }
}
