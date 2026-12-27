using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Contributions;

public class Contribution : IContribution
{
    public ContributionTypeEnum Type { get; set; }
    public required IContributionInfo Info { get; set; }
    public required System.Type ImplementationType { get; set; }
    public required Func<System.Type, object> Factory { get; set; }

    public TContract CreateInstance<TContract>() where TContract : class
    {
        return Factory(ImplementationType) as TContract
            ?? throw new InvalidOperationException(
                $"Contribution '{Type}' did not produce an instance of '{typeof(TContract).FullName}'.");
    }
}
