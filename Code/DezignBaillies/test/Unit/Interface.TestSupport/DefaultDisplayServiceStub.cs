using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class DefaultDisplayServiceStub : IDefaultDisplayService
{
    public bool IsLarge { get; set; }
    public DiagramColumnDisplayEnum DefaultColumns { get; set; }

    public Task<bool> IsLargeAsync(IDatabaseStructure structure) => Task.FromResult(IsLarge);

    public Task<DiagramColumnDisplayEnum> GetDefaultColumnDisplayAsync() => Task.FromResult(DefaultColumns);
}
