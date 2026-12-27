using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class ContributionLoadResult : IContributionLoadResult
{
    public required IContributionInfo ContributionInfo { get; set; }
    public LoadStatusEnum Status { get; set; }
    public object? Instance { get; set; }
    public string? ErrorMessage { get; set; }
}
