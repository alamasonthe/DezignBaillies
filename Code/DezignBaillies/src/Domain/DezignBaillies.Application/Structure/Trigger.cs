using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Trigger : ITrigger
{
    public required string Name { get; set; }
    public TriggerTimingEnum? Timing { get; set; }
    public IList<TriggerEventEnum> Events { get; set; } = [];
    public bool IsEnabled { get; set; } = true;
    public string? Definition { get; set; }
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
