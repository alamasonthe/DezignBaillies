using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Contributions;

public interface IDiagramGeneration : IContributionSettings
{
    /// <param name="structure">See <see cref="IDiagramContent.Structure"/>.</param>
    /// <param name="tableIds">Id to write for each table, so that a viewer can recognize it.</param>
    /// <param name="columnIds">Id to write for each shown column, for the same reason.</param>
    /// <param name="settingsJson">Settings of the diagram format. A missing value means the default of the generator.</param>
    Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds,
        IDictionary<IColumn, string> columnIds, IDiagramOptions options, string settingsJson);
}
