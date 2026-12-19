using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDatabaseSchemaExtractor
{
    Task<IDatabaseSchema> ExtractAsync(string connectionSettingsJson);
}
