using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;

namespace DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;

public class DatabaseAnalysisService : IDatabaseAnalysisService
{

    private IFeatureCatalog _catalog;

    public DatabaseAnalysisService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public IConnectionSettings CreateConnectionSettings(string moduleName)
    {
        var provider = GetProvider(moduleName)
            ?? throw new InvalidOperationException($"Database provider '{moduleName}' is unavailable.");

        return new ConnectionSettings
        {
            ModuleName = moduleName,
            ConnectionSettingsJson = provider.CreateConnectionSettings()
        };
    }

    public async Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings)
    {
        var provider = GetProvider(settings.ModuleName);
        if (provider is null)
            return (false, $"Database provider '{settings.ModuleName}' is unavailable.");

        return await provider.TryConnectionAsync(settings.ConnectionSettingsJson);
    }

    public object? GetConnectionPage(IConnectionSettings settings, InterfaceTypeEnum interfaceType)
    {
        var provider = GetProvider(settings.ModuleName);

        return provider?.GetConnectionPage(
            interfaceType, settings.ConnectionSettingsJson);
    }

    public Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings)
    {
        var provider = GetProvider(settings.ModuleName)
            ?? throw new InvalidOperationException($"Database provider '{settings.ModuleName}' is unavailable.");

        return provider.ExtractStructureAsync(settings.ConnectionSettingsJson);
    }

    private IDatabaseAnalysis? GetProvider(string moduleName)
    {
        return _catalog.DatabaseAnalyses.Values
            .SingleOrDefault(entry => entry.ModuleInfo.Name == moduleName)
            ?.Instance;
    }
}
