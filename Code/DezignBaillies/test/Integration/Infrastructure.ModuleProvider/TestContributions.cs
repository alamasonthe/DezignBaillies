using System.Text;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace Integration;

// These classes are loaded by the module.json files of the TestModules folder.
public class TestDatabaseAnalysis(IEntityFactory factory) : IDatabaseAnalysis
{
    public string CreateConnectionSettings() => "{}";

    public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
        Task.FromResult<(bool, string?)>((true, null));

    public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming) => null;

    public Task<IDatabaseStructure> GetStructureAsync(string connectionSettingsJson) =>
        Task.FromResult(factory.CreateDatabaseStructure([], [], [], []));

    public object? GetSettingsPage(string settingsJson) => null;
}

public class TestDiagramGeneration : IDiagramGeneration
{
    public Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds,
        IDictionary<IColumn, string> columnIds, IDiagramOptions options, string settingsJson) => Task.FromResult("diagram");
    public object? GetSettingsPage(string settingsJson) => null;
}

public class TestDiagramVisualization : IDiagramVisualization
{
    public Task<object?> GetViewerAsync(string diagram) =>
        Task.FromResult<object?>(diagram);

    public object? GetSettingsPage(string settingsJson) => null;
}

public class TestSqlSyntax : ISqlSyntax
{
    public IList<string> Keywords { get; set; } = ["SELECT"];
    public IList<string> Types { get; set; } = [];
    public IList<string> Functions { get; set; } = [];
    public IList<ISqlSpan> Spans { get; set; } = [];
    public string VariablePrefixes { get; set; } = "";
    public string NameCharacters { get; set; } = "";
    public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);

    public IList<ISqlError>? Check(string script) => null;
    public string? WriteMigration(IDatabaseMigration migration) => null;
    public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => null;
    public string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount) => null;
}

public class WpfDiagramGeneration : TestDiagramGeneration { }

public class FailingContribution : TestDiagramGeneration
{
    public FailingContribution()
    {
        throw new InvalidOperationException("The constructor failed.");
    }
}
