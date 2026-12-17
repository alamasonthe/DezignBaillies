using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDatabaseSchemaExtractor
{
    IContributionInfo Info { get; set; }
    Task<IDatabaseSchema> ExtractAsync(string connectionSettingsJson);
}
