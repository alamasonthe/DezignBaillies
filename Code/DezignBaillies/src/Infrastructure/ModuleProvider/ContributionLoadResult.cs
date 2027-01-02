using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class ContributionLoadResult : IContributionLoadResult
{
    public required IContribution Contribution { get; set; }
    public ContributionLoadStatusEnum Status { get; set; }
    public object? Instance { get; set; }
    public string? ErrorMessage { get; set; }
}
