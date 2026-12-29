namespace DezignBaillies.Contracts.Contributions;

/// <summary>A syntax error in a script.</summary>
public interface ISqlError
{
    /// <summary>The first line is 1.</summary>
    int Line { get; set; }

    /// <summary>The first character of a line is 1.</summary>
    int Column { get; set; }

    string Message { get; set; }
}
