using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Modules;

public interface IContributionLoadResult
{
    IContribution Contribution { get; set; }
    ContributionLoadStatusEnum Status { get; set; }
    object? Instance { get; set; }
    string? ErrorMessage { get; set; }
}
