using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Modules;

public interface IContributionLoadResult
{
    IContributionInfo ContributionInfo { get; set; }
    LoadStatusEnum Status { get; set; }
    object? Instance { get; set; }
    string? ErrorMessage { get; set; }
}
