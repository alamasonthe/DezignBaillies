using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class DatabaseStructureService : IDatabaseStructureService
{
    private IDatabaseAnalysisService _analysis;
    private IDatabaseStructureRepository _repository;
    private IEntityFactory _factory;
    private ILogger _logger;
    private TimeProvider _time;
    private Task _previous = Task.CompletedTask;

    public DatabaseStructureService(IDatabaseAnalysisService analysis, IDatabaseStructureRepository repository, IEntityFactory factory,
        ILogger logger, TimeProvider time)
    {
        _analysis = analysis;
        _repository = repository;
        _factory = factory;
        _logger = logger;
        _time = time;
    }

    public Task<IDatabaseStructure> GetStructureAsync(IDatabase database, Action started, CancellationToken cancellationToken)
    {
        var analysis = RunAfterAsync(_previous, database, started, cancellationToken);
        _previous = analysis;
        return analysis;
    }

    public async Task<IDatabaseStructure> LoadAsync(IDatabase database)
    {
        // The persistence may work synchronously, so the reading runs in the background.
        var structure = database.Id is { } id ? await Task.Run(() => _repository.GetAsync(id)) : null;
        return structure ?? throw new InvalidOperationException("The structure of the database has not been read.");
    }

    public Task<IDictionary<int, int>> GetTableCountsAsync() => _repository.GetTableCountsAsync();

    private async Task<IDatabaseStructure> RunAfterAsync(Task previous, IDatabase database, Action started,
        CancellationToken cancellationToken)
    {
        // The failure of one analysis does not prevent the next one.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        cancellationToken.ThrowIfCancellationRequested();
        started();

        // Modules and persistence may work synchronously, so everything runs in the background.
        return await Task.Run(() => GetAndSaveStructureAsync(database, cancellationToken), cancellationToken);
    }

    private async Task<IDatabaseStructure> GetAndSaveStructureAsync(IDatabase database, CancellationToken cancellationToken)
    {
        if (database.ConnectionSettings is not { ConnectionSettingsJson: not null } settings)
            throw new InvalidOperationException("The connection settings are missing or cannot be read with this Windows account. Edit the connection to enter them again.");

        var structure = await _analysis.GetStructureAsync(settings);

        // Without a reason, the user would be invited to analyze again, which would change nothing.
        var objects = structure.Views.Concat<IDependentObject>(structure.Procedures).Concat(structure.Functions);
        foreach (var item in objects.Where(item => item.Dependencies is null))
            item.DependenciesError ??= "This type of database does not provide them.";

        // The same for the columns: a module that does not know them would not know them better next time.
        foreach (var dependencies in objects.Select(item => item.Dependencies).OfType<IDependencies>())
        {
            foreach (var table in dependencies.Tables.Where(table => !dependencies.ColumnUsages.ContainsKey(table)))
                dependencies.ColumnUsages.Add(table, null);
        }

        // A module that does not say what it could not read gives no guarantee about any part.
        structure.UnreadParts ??= Enum.GetValues<StructureKindEnum>()
            .Select(part => _factory.CreateUnreadStructurePart(part, ReadingStateEnum.NotRead, "This type of database does not provide them.")).ToList();

        var analyzedAt = _time.GetUtcNow();
        await _repository.SaveAsync(database, structure, analyzedAt, cancellationToken);
        database.LastAnalyzedAt = analyzedAt;
        LogDetails(database, structure);
        return structure;
    }

    // The log tells what was read, to understand an analysis afterwards.
    private void LogDetails(IDatabase database, IDatabaseStructure structure)
    {
        var tables = structure.Tables;
        var views = structure.Views;
        var columns = tables.SelectMany(table => table.Columns).ToList();
        var actions = tables.SelectMany(table => table.ForeignKeys)
            .Count(key => key.DeleteRule is not (null or ReferentialActionEnum.NoAction) || key.UpdateRule is not (null or ReferentialActionEnum.NoAction));
        var counts = new (string Name, int Count)[]
        {
            ("indexes", tables.Sum(table => table.Indexes.Count) + views.Sum(view => view.Indexes.Count)),
            ("unique constraints", tables.Sum(table => table.UniqueConstraints.Count)),
            ("check constraints", tables.Sum(table => table.CheckConstraints.Count)),
            ("triggers", tables.Sum(table => table.Triggers.Count) + views.Sum(view => view.Triggers.Count)),
            ("default values", columns.Count(column => column.ColumnDefault is not null)),
            ("computed columns", columns.Count(column => column.IsGenerated)),
            ("auto-increment columns", columns.Count(column => column.IsAutoIncrement)),
            ("foreign keys with an ON DELETE or ON UPDATE action", actions)
        };
        _logger.Log(LogLevelEnum.Information,
            $"Details of database '{database.Name}': {string.Join(", ", counts.Select(item => $"{item.Name} {item.Count}"))}.");
        if (structure.SpecificDatabaseObjectReadings.Count > 0)
            _logger.Log(LogLevelEnum.Information,
                $"Specific objects of database '{database.Name}': {string.Join(", ", structure.SpecificDatabaseObjectReadings.Select(reading =>
                    $"{reading.SpecificDatabaseObjectTypePluralName} {structure.SpecificDatabaseObjects.Count(item => item.SpecificDatabaseObjectType == reading.SpecificDatabaseObjectType)}"))}.");

        var readings = structure.UnreadParts.OrderBy(item => item.Part).Select(item => (Name: item.Part.ToString(), item.State, item.Reason))
            .Concat(structure.SpecificDatabaseObjectReadings.Select(reading => (Name: reading.SpecificDatabaseObjectTypePluralName, reading.State, reading.Reason)));
        foreach (var (name, readingState, reason) in readings.Where(item => item.State != ReadingStateEnum.Complete))
        {
            var state = readingState == ReadingStateEnum.Partial ? "partly read" : "not read";
            _logger.Log(LogLevelEnum.Information, $"{name} of database '{database.Name}': {state}. {reason}");
        }
    }
}
