using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class SpecificProperty : ISpecificProperty
{
    public required string Name { get; set; }
    public string? Value { get; set; }
    public bool IsReadable { get; set; } = true;
    public bool IsSql { get; set; }
    public bool IsMinor { get; set; }
}
