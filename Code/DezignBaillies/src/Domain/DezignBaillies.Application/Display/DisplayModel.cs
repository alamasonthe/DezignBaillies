using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;

namespace DezignBaillies.Application.Display;

public class DisplayModel : IDisplayModel
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public IDatabase? Owner { get; set; }
    public IList<IDatabase> Databases { get; set; } = [];
}
