using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DisplayModel : IDisplayModel
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public IDatabase? Owner { get; set; }
    public IList<IDatabase> Databases { get; set; } = [];
}
