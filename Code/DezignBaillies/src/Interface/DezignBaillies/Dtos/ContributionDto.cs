using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Dtos;

public class ContributionDto
{
    public required string Label { get; set; }
    public required string Type { get; set; }
    public string ErrorMessage { get; set; } = "";
    public ContributionLoadStatusEnum Status { get; set; }
}
