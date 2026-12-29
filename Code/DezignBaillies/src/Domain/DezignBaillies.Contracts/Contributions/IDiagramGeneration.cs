using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Contributions;

public interface IDiagramGeneration : IContributionSettings
{
    /// <param name="structure">See <see cref="IDiagramContent.Structure"/>.</param>
    /// <param name="tableIds">Id to write for each table, so that a viewer can recognize it.</param>
    /// <param name="settingsJson">Settings of the diagram format. A missing value means the default of the generator.</param>
    Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds, IDiagramOptions options, string settingsJson);
}
