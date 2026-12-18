using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDatabaseSchemaExtractor : IContribution
{
    Task<IDatabaseSchema> ExtractAsync(string connectionSettingsJson);
}
