namespace DezignBaillies.Contracts.Contributions;

public interface IContribution
{
    ContributionTypeEnum Type { get; set; }
    IContributionInfo Info { get; set; }
    System.Type ImplementationType { get; set; }

    TContract CreateInstance<TContract>() where TContract : class;

    Task<TResult> ExecuteAsync<TContract, TResult>(Func<TContract, Task<TResult>> operation)
        where TContract : class
    {
        ArgumentNullException.ThrowIfNull(operation);
        return operation(CreateInstance<TContract>());
    }
}
