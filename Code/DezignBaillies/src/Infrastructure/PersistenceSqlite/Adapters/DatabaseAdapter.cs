using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

internal static class DatabaseAdapter
{
    internal static DatabaseDto ToDto(this IDatabase database)
    {
        return new DatabaseDto
        {
            Name = database.Name,
            Description = database.Description,
            ContributionId = database.ConnectionSettings?.ContributionId,
            ConnectionSettingsJson = database.ConnectionSettings?.ConnectionSettingsJson
        };
    }

    internal static IDatabase ToDatabase(this DatabaseDto dto, IEntityFactory factory)
    {
        var settings = dto.ContributionId is null || dto.ConnectionSettingsJson is null
            ? null
            : factory.CreateConnectionSettings(dto.ContributionId, dto.ConnectionSettingsJson);

        return factory.CreateDatabase(dto.Id, dto.Name, dto.Description, settings,
            factory.CreateDatabaseStructure([]));
    }
}
