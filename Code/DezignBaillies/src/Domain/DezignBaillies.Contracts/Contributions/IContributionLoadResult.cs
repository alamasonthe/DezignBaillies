using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Contributions;

public interface IContributionLoadResult
{
    IContributionInfo ContributionInfo { get; set; }
    LoadStatusEnum Status { get; set; }
    object? Instance { get; set; }
    string? ErrorMessage { get; set; }
}
