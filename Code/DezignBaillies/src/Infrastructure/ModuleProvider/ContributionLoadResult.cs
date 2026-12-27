using DezignBaillies.Contracts.Contributions;

namespace ModuleProvider;

internal class ContributionLoadResult : IContributionLoadResult
{
    public required IContributionInfo ContributionInfo { get; set; }
    public object? Instance { get; set; }
    public string? ErrorMessage { get; set; }
}
