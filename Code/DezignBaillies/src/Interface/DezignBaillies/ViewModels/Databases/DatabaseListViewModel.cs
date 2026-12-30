using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Databases;

/// <summary>Reads the saved databases and makes the rows that every list of databases shows.</summary>
public class DatabaseListViewModel(IDatabaseService databases, IDatabaseStructureService structures, IDisplayModelService displayModels,
    IFeatureCatalog catalog, TimeProvider time, AnalysisService analysis, ILogger logger)
{
    /// <returns>The databases with the state of their analysis, or no database and the reason of the failure.</returns>
    public async Task<(IList<DatabaseItemViewModel> Databases, string? Error)> LoadAsync()
    {
        try
        {
            var rows = await CreateRowsAsync();
            foreach (var row in rows)
                row.TakeAnalysis(analysis);
            return (rows, null);
        }
        catch (Exception error)
        {
            logger.Log(LogLevelEnum.Error, $"The saved databases could not be read: {error}");
            return ([], "The saved databases could not be read. The details are in the log file of the application.");
        }
    }

    private async Task<IList<DatabaseItemViewModel>> CreateRowsAsync()
    {
        var tableCounts = await structures.GetTableCountsAsync();
        var borrowedModels = await displayModels.GetBorrowedAsync();

        // The last opened first. The versions that did not save the opening saved the analysis.
        // The analyzed databases without a known date come next, then the others.
        return (await databases.GetAllAsync())
            .OrderByDescending(database => database.LastOpenedAt ?? database.LastAnalyzedAt)
            .ThenByDescending(database => DatabaseAdapter.IsAnalyzed(database, tableCounts))
            .ThenByDescending(database => database.Id)
            .Select(database => DatabaseAdapter.CreateItem(database, tableCounts, borrowedModels, catalog, time.LocalTimeZone))
            .ToList();
    }
}
