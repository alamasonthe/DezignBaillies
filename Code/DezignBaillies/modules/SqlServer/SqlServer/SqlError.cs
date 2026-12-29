using DezignBaillies.Contracts.Contributions;

namespace SqlServer;

public class SqlError : ISqlError
{
    public int Line { get; set; }
    public int Column { get; set; }
    public required string Message { get; set; }
}
