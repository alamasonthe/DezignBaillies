using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

internal static class DatabaseAdapter
{
    internal static DatabaseDto ToDto(this IDatabase database, ITextProtection protection)
    {
        var json = database.ConnectionSettings?.ConnectionSettingsJson;
        return new DatabaseDto
        {
            Name = database.Name,
            Description = database.Description,
            ContributionId = database.ConnectionSettings?.ContributionId,
            ProtectedConnectionSettings = json is null ? null : protection.Protect(json)
        };
    }

    internal static IDatabase ToDatabase(this DatabaseDto dto, IEntityFactory factory, string? connectionSettingsJson)
    {
        var settings = dto.ContributionId is null || connectionSettingsJson is null
            ? null
            : factory.CreateConnectionSettings(dto.ContributionId, connectionSettingsJson);

        return factory.CreateDatabase(dto.Id, dto.Name, dto.Description, settings, dto.LastAnalyzedAt,
            factory.CreateDatabaseStructure([]));
    }
}
