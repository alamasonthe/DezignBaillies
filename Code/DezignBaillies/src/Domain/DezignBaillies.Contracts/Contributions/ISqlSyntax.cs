namespace DezignBaillies.Contracts.Contributions;

/// <summary>Contribution that describes one SQL dialect, so that its texts can be colored. The case of the words does not matter.</summary>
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
}
