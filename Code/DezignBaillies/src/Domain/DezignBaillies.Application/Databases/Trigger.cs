using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Trigger : ITrigger
{
    public required string Name { get; set; }
    public TriggerTimingEnum? Timing { get; set; }
    public IList<TriggerEventEnum> Events { get; set; } = [];
    public bool IsEnabled { get; set; } = true;
    public string? Definition { get; set; }
}
