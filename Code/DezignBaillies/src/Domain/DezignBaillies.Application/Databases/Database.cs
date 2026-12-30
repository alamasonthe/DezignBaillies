using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Databases;

public class Database : IDatabase
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public IConnectionSettings? ConnectionSettings { get; set; }
    public DateTimeOffset? LastAnalyzedAt { get; set; }
    public DateTimeOffset? LastOpenedAt { get; set; }
    public IDatabaseStructure Structure { get; set; } = new DatabaseStructure();
}
