using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace Integration;

// These classes are loaded by the module.json files of the TestModules folder.
public class TestDatabaseAnalysis(IEntityFactory factory) : IDatabaseAnalysis
{
    public string CreateConnectionSettings() => "{}";

    public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
        Task.FromResult<(bool, string?)>((true, null));

    public IConnectionPage? GetConnectionPage(InterfaceTypeEnum interfaceType, string connectionSettingsJson) => null;

    public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) =>
        Task.FromResult(factory.CreateDatabaseStructure([]));

    public object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson) => null;
}

public class TestDiagramGeneration : IDiagramGeneration
{
    public Task<string> GenerateDiagramAsync(IDatabaseStructure structure) => Task.FromResult("diagram");
    public object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson) => null;
}

public class TestDiagramVisualization : IDiagramVisualization
{
    public Task<object?> GetViewerAsync(string diagram, InterfaceTypeEnum interfaceType) =>
        Task.FromResult<object?>(diagram);

    public object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson) => null;
}

public class FailingContribution : TestDiagramGeneration
{
    public FailingContribution()
    {
        throw new InvalidOperationException("The constructor failed.");
    }
}
