using DezignBaillies.Contracts.Contributions;

namespace TestSupport;

public class SqlSpanStub : ISqlSpan
{
    public SqlSpanEnum Kind { get; set; }
    public required string Start { get; set; }
    public string? End { get; set; }
    public bool IsEndEscapedByDoubling { get; set; }
    public char? EscapeCharacter { get; set; }
    public bool IsTagged { get; set; }
    public bool IsNested { get; set; }
}
