namespace DezignBaillies.Contracts.Contributions;

public interface IContributionLoadResult
{
    IContributionInfo ContributionInfo { get; set; }
    object? Instance { get; set; }
    string? ErrorMessage { get; set; }
}
