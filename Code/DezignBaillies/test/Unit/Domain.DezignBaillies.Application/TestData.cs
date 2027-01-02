using System.Text;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace Unit;

internal class TestModuleInfo : IModuleInfo
{
    public string Name { get; set; } = "Example";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string FilePath { get; set; } = "module.json";
}

internal class TestContributionInfo : IContributionInfo
{
    public string Id { get; set; } = "example";
    public ContributionTypeEnum? Type { get; set; }
    public string? Format { get; set; } = "test";
    public string? FileExtension { get; set; } = "txt";
    public string? Dialect { get; set; } = "test";
    public string Label { get; set; } = "Example";
    public string Description { get; set; } = "Example contribution.";
}

internal class TestContributionResult : IContributionLoadResult
{
    public IContributionInfo ContributionInfo { get; set; } = new TestContributionInfo();
    public LoadStatusEnum Status { get; set; }
    public object? Instance { get; set; }
    public string? ErrorMessage { get; set; }
}

internal class TestModuleResult : IModuleLoadResult
{
    public IModuleInfo ModuleInfo { get; set; } = new TestModuleInfo();
    public LoadStatusEnum Status { get; set; }
    public IList<IContributionLoadResult> Contributions { get; set; } = [];
    public string? ErrorMessage { get; set; }
}

internal class TestModuleProvider : IModuleProvider
{
    public IList<IModuleLoadResult> Modules { get; set; } = [];
    public Exception? Error { get; set; }

    public Task<IList<IModuleLoadResult>> LoadModulesAsync()
    {
        return Error is null ? Task.FromResult(Modules) : throw Error;
    }
}

internal class TestLogger : ILogger
{
    public event Action<string>? LineLogged;
    public IList<string> Lines { get; set; } = [];

    public void Log(LogLevelEnum logLevel, string message)
    {
        Lines.Add($"{logLevel}: {message}");
        LineLogged?.Invoke(message);
    }
}

internal class TestSettingsRepository : ISettingsRepository
{
    public IDictionary<string, string> Sections { get; set; } = new Dictionary<string, string>();
    public IDictionary<string, string> Values { get; set; } = new Dictionary<string, string>();

    public Task<string?> GetJsonSectionSettings(string sectionName) => Task.FromResult(Sections.TryGetValue(sectionName, out var json) ? json : null);
    public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload) => throw new NotSupportedException();
    public Task<string?> GetSetting(string key) => Task.FromResult(Values.TryGetValue(key, out var value) ? value : null);
    public Task<string?> GetSetting(string moduleName, string key) => throw new NotSupportedException();
    public Task<bool> SaveSetting(string key, string value) => throw new NotSupportedException();
    public Task<bool> SaveSetting(string moduleName, string key, string value) => throw new NotSupportedException();
}

internal class TestConnectionPage : IConnectionPage
{
    public string GetDatabaseName() => "Entered name";
    public string GetConnectionSettingsJson() => "entered";
}

internal class TestSqlSyntax : ISqlSyntax
{
    public IList<string> Keywords { get; set; } = [];
    public IList<string> Types { get; set; } = [];
    public IList<string> Functions { get; set; } = [];
    public IList<ISqlSpan> Spans { get; set; } = [];
    public string VariablePrefixes { get; set; } = "";
    public string NameCharacters { get; set; } = "";
    public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);

    public IList<ISqlError>? Check(string script) => null;
    public string? WriteMigration(IMigration migration) => null;
    public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => null;
    public string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount) => $"{rowCount} {schemaName}.{name}";
}

internal class TestDatabaseAnalysis : IDatabaseAnalysis
{
    public IConnectionPage Page { get; set; } = new TestConnectionPage();
    public IDatabaseStructure? Structure { get; set; }
    public string? ReceivedSettings { get; set; }
    public IDatabaseNaming? ReceivedNaming { get; set; }

    public string CreateConnectionSettings() => "{}";

    public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson)
    {
        ReceivedSettings = connectionSettingsJson;
        return Task.FromResult<(bool, string?)>((true, null));
    }

    public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming)
    {
        ReceivedNaming = naming;
        return Page;
    }

    public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) => Task.FromResult(Structure!);
    public object? GetSettingsPage(string settingsJson) => null;
}

internal class TestDiagramGeneration : IDiagramGeneration
{
    public IDatabaseStructure? ReceivedStructure { get; set; }
    public string? ReceivedSettings { get; set; }
    public IDiagramOptions? ReceivedOptions { get; set; }

    public Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds,
        IDictionary<IColumn, string> columnIds, IDiagramOptions options, string settingsJson)
    {
        ReceivedOptions = options;
        ReceivedStructure = structure;
        ReceivedSettings = settingsJson;
        return Task.FromResult("diagram");
    }

    public object? GetSettingsPage(string settingsJson) => null;
}

internal class TestDiagramVisualization : IDiagramVisualization
{
    public object View { get; set; } = new();
    public string? ReceivedDiagram { get; set; }

    public Task<object?> GetViewerAsync(string diagram)
    {
        ReceivedDiagram = diagram;
        return Task.FromResult<object?>(View);
    }

    public object? GetSettingsPage(string settingsJson) => null;
}
