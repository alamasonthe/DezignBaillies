namespace DezignBaillies.Contracts.Contributions;

/// <summary>A part of a SQL text between two delimiters: a string, a comment, a delimited name, or code written inside a string.</summary>
public interface ISqlSpan
{
    SqlSpanEnum Kind { get; set; }
    string Start { get; set; }

    /// <summary>Null when the span stops at the end of the line.</summary>
    string? End { get; set; }

    /// <summary>Whether the end written twice belongs to the span, as in 'It''s'.</summary>
    bool IsEndEscapedByDoubling { get; set; }

    /// <summary>Character that removes the meaning of the next one, as in E'It\'s'. Null when the dialect has none.</summary>
    char? EscapeCharacter { get; set; }

    /// <summary>Whether a name can be written before the last character of the delimiters, as in $body$ text $body$.</summary>
    bool IsTagged { get; set; }

    /// <summary>Whether the span can contain another one of the same kind.</summary>
    bool IsNested { get; set; }
}
