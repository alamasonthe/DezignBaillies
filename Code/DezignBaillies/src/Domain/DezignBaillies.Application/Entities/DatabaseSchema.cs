using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class DatabaseSchema : IDatabaseSchema
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public IList<ITable> Tables { get; set; } = [];
}
