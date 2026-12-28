using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Perspective : IPerspective
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public IList<(string SchemaName, string TableName)> Tables { get; set; } = [];
}
