using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Adapters;

public class ContributionItemAdapter
{
    public required string Label { get; set; }
    public required string Type { get; set; }
    public string ErrorMessage { get; set; } = "";
    public LoadStatusEnum Status { get; set; }
}
