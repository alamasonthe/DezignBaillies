using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DatabaseStructure : IDatabaseStructure
{
    public IList<ISchema> Schemas { get; set; } = [];
}
