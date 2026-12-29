using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseStructureService : IDatabaseStructureService
{
    private IDatabaseAnalysisService _analysis;
    private IDatabaseRepository _repository;
    private TimeProvider _time;
    private Task _previous = Task.CompletedTask;

    public DatabaseStructureService(IDatabaseAnalysisService analysis, IDatabaseRepository repository, TimeProvider time)
    {
        _analysis = analysis;
        _repository = repository;
        _time = time;
    }

    public Task<IDatabaseStructure> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken)
    {
        var analysis = RunAfterAsync(_previous, database, started, cancellationToken);
        _previous = analysis;
        return analysis;
    }

    private async Task<IDatabaseStructure> RunAfterAsync(Task previous, IDatabase database, Action started,
        CancellationToken cancellationToken)
    {
        // The failure of one analysis does not prevent the next one.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        cancellationToken.ThrowIfCancellationRequested();
        started();

        // Modules and persistence may work synchronously, so everything runs in the background.
        return await Task.Run(() => ExtractAndSaveAsync(database, cancellationToken), cancellationToken);
    }

    private async Task<IDatabaseStructure> ExtractAndSaveAsync(IDatabase database, CancellationToken cancellationToken)
    {
        if (database.ConnectionSettings is not { ConnectionSettingsJson: not null } settings)
            throw new InvalidOperationException("The connection settings are missing or cannot be read with this Windows account. Edit the connection to enter them again.");

        var structure = await _analysis.ExtractStructureAsync(settings);

        // Without a reason, the user would be invited to analyze again, which would change nothing.
        var objects = structure.Schemas.SelectMany(schema => schema.Views
            .Concat<IDependentObject>(schema.StoredProcedures)
            .Concat(schema.Functions));
        foreach (var item in objects.Where(item => item.Dependencies is null))
            item.DependenciesError ??= "This type of database does not provide them.";

        // The same for the columns: a module that does not know them would not know them better next time.
        foreach (var dependencies in objects.Select(item => item.Dependencies).OfType<IDependencies>())
        {
            foreach (var table in dependencies.Tables.Where(table => !dependencies.UsedColumns.ContainsKey(table)))
                dependencies.UsedColumns.Add(table, null);
        }

        var analyzedAt = _time.GetUtcNow();
        await _repository.SaveStructureAsync(database, structure, analyzedAt, cancellationToken);
        database.LastAnalyzedAt = analyzedAt;
        return structure;
    }
}
