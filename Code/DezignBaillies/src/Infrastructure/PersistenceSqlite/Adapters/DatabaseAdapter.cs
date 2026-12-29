using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

internal static class DatabaseAdapter
{
    internal static DatabaseDto ToDto(this IDatabase database, ITextProtection protection)
    {
        var dto = new DatabaseDto { Name = database.Name, Description = database.Description, LastOpenedAt = database.LastOpenedAt };
        dto.SetConnectionSettings(database.ConnectionSettings, protection);
        return dto;
    }

    internal static void SetConnectionSettings(this DatabaseDto dto, IConnectionSettings? settings, ITextProtection protection)
    {
        dto.ContributionId = settings?.ContributionId;
        dto.ProtectedConnectionSettings = settings?.ConnectionSettingsJson is { } json ? protection.Protect(json) : null;
    }

    internal static IDatabase ToDatabase(this DatabaseDto dto, IEntityFactory factory, string? connectionSettingsJson)
    {
        var settings = dto.ContributionId is null
            ? null
            : factory.CreateConnectionSettings(dto.ContributionId, connectionSettingsJson);

        var database = factory.CreateDatabase(dto.Id, dto.Name, dto.Description, settings, dto.LastAnalyzedAt,
            factory.CreateDatabaseStructure([]));
        database.LastOpenedAt = dto.LastOpenedAt;
        return database;
    }
}
