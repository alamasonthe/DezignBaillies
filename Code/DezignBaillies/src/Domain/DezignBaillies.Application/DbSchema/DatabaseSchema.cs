using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Application.DbSchema;

public class DatabaseSchema : IDatabaseSchema
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public IList<ITable> Tables { get; set; } = [];
}
