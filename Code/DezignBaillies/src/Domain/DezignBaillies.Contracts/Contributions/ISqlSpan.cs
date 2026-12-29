namespace DezignBaillies.Contracts.Contributions;

/// <summary>A part of a SQL text in which the words have no meaning: a string, a comment or a delimited name.</summary>
public interface ISqlSpan
{
    SqlSpanEnum Kind { get; set; }
    string Start { get; set; }

    /// <summary>Null when the span stops at the end of the line.</summary>
    string? End { get; set; }

    /// <summary>Whether the end written twice belongs to the span, as in 'It''s'.</summary>
    bool IsEndEscapedByDoubling { get; set; }

    /// <summary>Whether the span can contain another one of the same kind.</summary>
    bool IsNested { get; set; }
}
